using System.Text.RegularExpressions;
using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Products;
using LatsubnetBackend.Application.Features.Vouchers;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Domain.ValueObjects;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record CreateOrderCommand(
    Guid? UserId,
    Guid ProductId,
    string CustomerNo,
    string? CustomerEmail,
    string? CustomerPhone,
    string PaymentMethod = "WALLET",
    string? VoucherCode = null) : IRequest<OrderDto>;

public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    private static readonly string[] AllowedMethods = ["WALLET", "QRIS", "BCA_VA", "BNI_VA", "BRI_VA", "GOPAY", "SHOPEEPAY"];

    public CreateOrderCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty().WithMessage("Produk wajib dipilih.");

        RuleFor(x => x.CustomerNo)
            .NotEmpty().WithMessage("ID Game / Nomor tujuan wajib diisi.")
            .MinimumLength(4).WithMessage("ID Game / Nomor tujuan terlalu pendek.")
            .MaximumLength(100);

        RuleFor(x => x.CustomerEmail)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.CustomerEmail))
            .WithMessage("Format email tidak valid.");

        RuleFor(x => x.CustomerPhone)
            .Must(phone => WhatsAppPhoneNumber.TryNormalize(phone, out _))
            .WithMessage("Nomor WhatsApp dari Indonesia, Malaysia, Yaman, Arab Saudi, atau Mesir wajib diisi dan harus valid.");

        RuleFor(x => x.PaymentMethod)
            .NotEmpty()
            .Must(m => AllowedMethods.Contains(m.Trim().ToUpperInvariant()))
            .WithMessage("Metode pembayaran tidak didukung. Pilih: WALLET, QRIS, BCA_VA, BNI_VA, BRI_VA, GOPAY, atau SHOPEEPAY.");
    }
}

public class CreateOrderCommandHandler(
    AppDbContext db,
    IMidtransService midtransService,
    IDigiflazzService digiflazzService,
    IRedisCacheService cache,
    IConfiguration configuration,
    IMapper mapper) : IRequestHandler<CreateOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        if (!WhatsAppPhoneNumber.TryNormalize(request.CustomerPhone, out var normalizedCustomerPhone))
        {
            throw new ValidationException(
                [new FluentValidation.Results.ValidationFailure(nameof(request.CustomerPhone),
                    "Nomor WhatsApp dari Indonesia, Malaysia, Yaman, Arab Saudi, atau Mesir wajib diisi dan harus valid.")]);
        }

        var method = request.PaymentMethod.Trim().ToUpperInvariant();
        var customerEmail = request.CustomerEmail?.Trim().ToLowerInvariant() ?? string.Empty;
        var customerPhone = $"+{normalizedCustomerPhone}";
        if (method == "WALLET" && !request.UserId.HasValue)
        {
            throw new InvalidOperationException("Guest tidak memiliki saldo akun. Silakan pilih metode pembayaran QRIS / Virtual Account / E-Wallet.");
        }

        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId, cancellationToken)
            ?? throw new KeyNotFoundException("Produk tidak ditemukan.");

        if (!product.IsActive)
        {
            throw new InvalidOperationException("Produk sedang tidak aktif / gangguan.");
        }

        if (!product.UnlimitedStock && product.Stock <= 0)
        {
            throw new InvalidOperationException("Stok produk di Digiflazz sedang habis.");
        }

        var customerNo = request.CustomerNo.Trim();
        if (!string.IsNullOrWhiteSpace(product.InputPattern) &&
            !Regex.IsMatch(customerNo, product.InputPattern))
        {
            throw new ValidationException(
                [new FluentValidation.Results.ValidationFailure(nameof(request.CustomerNo), $"Format ID tujuan tidak valid untuk {product.Category}. {product.InputHint}")]);
        }

        var orderCode = $"PPOB-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        var basePrice = product.BasePrice;
        var amount = product.SellingPrice;
        var isPostpaid = string.Equals(product.Type, "Pascabayar", StringComparison.OrdinalIgnoreCase);

        if (isPostpaid)
        {
            var inquiry = await digiflazzService.InquirePostpaidAsync(product.BuyerSkuCode, customerNo, orderCode, cancellationToken);
            if (!inquiry.Success)
            {
                throw new InvalidOperationException($"Cek tagihan gagal: {inquiry.Message}");
            }

            basePrice = inquiry.Price;
            var margin = Math.Max(0m, product.SellingPrice - product.BasePrice);
            amount = (inquiry.SellingPrice > 0 ? inquiry.SellingPrice : inquiry.Price) + margin;
        }

        // Harga sebelum diskon, dipakai sebagai max_price ke Digiflazz agar fulfillment tetap aman saat ada voucher.
        var grossAmount = amount;

        // Jalur A: Pembayaran langsung via Midtrans Snap (untuk Guest atau User yang memilih QRIS/VA/E-Wallet)
        if (method != "WALLET")
        {
            var publicBaseUrl = (configuration["App:PublicBaseUrl"] ?? "https://api-latsubnet.phoenixtech.web.id").TrimEnd('/');
            var notificationUrl = $"{publicBaseUrl}/api/webhooks/midtrans";

            var guestOrder = new Order
            {
                OrderCode = orderCode,
                UserId = request.UserId,
                ProductId = product.Id,
                BuyerSkuCode = product.BuyerSkuCode,
                ProductName = product.Name,
                CustomerNo = customerNo,
                CustomerEmail = customerEmail,
                CustomerPhone = customerPhone,
                BasePrice = basePrice,
                Amount = amount,
                PaymentMethod = method,
                PaymentGateway = "Midtrans",
                PaymentStatus = "Pending",
                DigiflazzStatus = "Pending"
            };

            var snap = await midtransService.CreateSnapTransactionAsync(
                guestOrder.OrderCode,
                guestOrder.Amount,
                guestOrder.ProductName,
                guestOrder.CustomerEmail,
                guestOrder.CustomerPhone,
                guestOrder.PaymentMethod,
                notificationUrl,
                cancellationToken);

            if (!snap.Success)
            {
                throw new InvalidOperationException($"Gagal membuat tagihan Midtrans: {snap.Message}");
            }

            guestOrder.MidtransSnapToken = snap.Token;
            guestOrder.MidtransRedirectUrl = snap.RedirectUrl;
            db.Orders.Add(guestOrder);
            db.TransactionLogs.Add(new TransactionLog
            {
                OrderId = guestOrder.Id,
                EventType = "OrderCreated",
                Source = request.UserId.HasValue ? "Member" : "Guest",
                Status = "Pending",
                Message = $"Order {orderCode} dibuat via Midtrans ({method}), menunggu pembayaran."
            });

            await db.SaveChangesAsync(cancellationToken);
            return mapper.Map<OrderDto>(guestOrder);
        }

        // Jalur B: Pembayaran Saldo Akun (User Login) dengan DB Transaction atomik
        var userId = request.UserId!.Value;

        // Voucher hanya berlaku untuk pembayaran Saldo Akun.
        var voucherCode = string.IsNullOrWhiteSpace(request.VoucherCode)
            ? null
            : request.VoucherCode.Trim().ToUpperInvariant();
        decimal discountAmount = 0m;
        Voucher? voucher = null;

        if (voucherCode is not null)
        {
            voucher = await db.Vouchers.FirstOrDefaultAsync(v => v.Code == voucherCode, cancellationToken)
                ?? throw new InvalidOperationException("Kode voucher tidak ditemukan.");

            var usedByUser = await db.Orders.CountAsync(
                o => o.VoucherCode == voucherCode && o.UserId == userId, cancellationToken);

            var evaluation = VoucherEvaluator.Evaluate(voucher, amount, usedByUser, DateTime.UtcNow);
            if (!evaluation.IsValid)
            {
                throw new InvalidOperationException(evaluation.Message);
            }

            discountAmount = evaluation.DiscountAmount;
            amount = Math.Max(0m, amount - discountAmount);
        }

        var order = new Order
        {
            OrderCode = orderCode,
            UserId = userId,
            ProductId = product.Id,
            BuyerSkuCode = product.BuyerSkuCode,
            ProductName = product.Name,
            CustomerNo = customerNo,
            CustomerEmail = customerEmail,
            CustomerPhone = customerPhone,
            BasePrice = basePrice,
            Amount = amount,
            VoucherCode = voucherCode,
            DiscountAmount = discountAmount,
            PaymentMethod = "WALLET",
            PaymentGateway = "Saldo Akun",
            PaymentStatus = "Paid",
            PaidAt = DateTime.UtcNow,
            DigiflazzRefId = orderCode,
            DigiflazzStatus = "Processing"
        };

        await using (var dbTx = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var deducted = await db.Users
                .Where(u => u.Id == userId && u.IsActive && u.Balance >= amount)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.Balance, u => u.Balance - amount)
                    .SetProperty(u => u.UpdatedAt, DateTime.UtcNow), cancellationToken);

            if (deducted == 0)
            {
                await dbTx.RollbackAsync(cancellationToken);
                throw new InvalidOperationException("Saldo akun tidak mencukupi. Silakan top-up saldo atau pilih pembayaran Midtrans.");
            }

            if (!product.UnlimitedStock)
            {
                var stockOk = await db.Products
                    .Where(p => p.Id == product.Id && p.Stock > 0)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(p => p.Stock, p => p.Stock - 1)
                        .SetProperty(p => p.UpdatedAt, DateTime.UtcNow), cancellationToken);

                if (stockOk == 0)
                {
                    await dbTx.RollbackAsync(cancellationToken);
                    throw new InvalidOperationException("Stok produk di Digiflazz baru saja habis.");
                }

                await cache.RemoveAsync(GetProductsQueryHandler.ProductCatalogCacheKey, cancellationToken);
            }

            var newBalance = await db.Users
                .Where(u => u.Id == userId)
                .Select(u => u.Balance)
                .FirstAsync(cancellationToken);

            db.Orders.Add(order);
            if (voucher is not null)
            {
                voucher.UsedCount += 1;
                voucher.UpdatedAt = DateTime.UtcNow;
            }
            db.WalletTransactions.Add(new WalletTransaction
            {
                UserId = userId,
                Type = "Debit",
                Amount = -amount,
                BalanceAfter = newBalance,
                ReferenceCode = orderCode,
                Status = "Success",
                PaymentMethod = "WALLET",
                Description = $"Pembelian {product.Name} ke {customerNo}"
            });
            db.TransactionLogs.Add(new TransactionLog
            {
                OrderId = order.Id,
                EventType = "WalletPaid",
                Source = "Wallet",
                Status = "Paid",
                Message = discountAmount > 0
                    ? $"Saldo terpotong Rp {amount:N0} setelah diskon voucher {voucherCode} (Rp {discountAmount:N0}). Sisa saldo: Rp {newBalance:N0}."
                    : $"Saldo terpotong Rp {amount:N0} (sisa saldo: Rp {newBalance:N0})."
            });

            await db.SaveChangesAsync(cancellationToken);
            await dbTx.CommitAsync(cancellationToken);
        }

        DigiflazzBalanceResult balanceResult;
        try
        {
            balanceResult = await digiflazzService.CheckBalanceAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            balanceResult = new DigiflazzBalanceResult(false, 0, $"Koneksi ke Digiflazz gagal: {ex.Message}");
        }

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "DigiflazzBalanceCheck",
            Source = "Digiflazz",
            Status = balanceResult.Success ? "OK" : "Error",
            Message = balanceResult.Success
                ? $"Saldo Digiflazz: Rp {balanceResult.Balance:N0} (Dibutuhkan: Rp {order.BasePrice:N0})"
                : balanceResult.Message,
            PayloadJson = balanceResult.RawJson
        });

        if (!balanceResult.Success || balanceResult.Balance < order.BasePrice)
        {
            order.DigiflazzStatus = "Failed";
            order.DigiflazzMessage = balanceResult.Success
                ? "Saldo akun Digiflazz tidak mencukupi untuk memproses pesanan."
                : $"Gagal cek saldo Digiflazz: {balanceResult.Message}";
            order.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);

            await OrderCompensationHelper.CompensateFailedFulfillmentAsync(
                db, midtransService, cache, order, order.DigiflazzMessage, restoreStock: !product.UnlimitedStock, cancellationToken);

            return mapper.Map<OrderDto>(order);
        }

        DigiflazzOrderResult digiResult;
        try
        {
            digiResult = isPostpaid
                ? await digiflazzService.PayPostpaidAsync(order.BuyerSkuCode, order.CustomerNo, orderCode, cancellationToken)
                : await digiflazzService.CreateTransactionAsync(order.BuyerSkuCode, order.CustomerNo, orderCode, maxPrice: grossAmount, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            digiResult = new DigiflazzOrderResult(true, "Pending", null, $"Timeout / gangguan jaringan saat menghubungi Digiflazz: {ex.Message}");
        }

        if (digiResult.Price.HasValue && digiResult.Price.Value > 0)
        {
            order.BasePrice = digiResult.Price.Value;
            if (product.BasePrice != digiResult.Price.Value)
            {
                product.BasePrice = digiResult.Price.Value;
                product.UpdatedAt = DateTime.UtcNow;
                await cache.RemoveAsync(GetProductsQueryHandler.ProductCatalogCacheKey, cancellationToken);
            }
        }

        order.DigiflazzStatus = digiResult.Status.Trim().ToLowerInvariant() switch
        {
            "sukses" or "success" => "Success",
            "gagal" or "failed" => "Failed",
            _ => "Processing"
        };
        order.DigiflazzSn = digiResult.Sn;
        order.DigiflazzMessage = digiResult.Message;
        if (order.DigiflazzStatus == "Success")
        {
            order.CompletedAt = DateTime.UtcNow;
        }
        order.UpdatedAt = DateTime.UtcNow;

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "DigiflazzOrderSent",
            Source = "Digiflazz",
            Status = order.DigiflazzStatus,
            Message = digiResult.Message,
            PayloadJson = digiResult.RawJson
        });
        await db.SaveChangesAsync(cancellationToken);

        if (order.DigiflazzStatus == "Failed")
        {
            await OrderCompensationHelper.CompensateFailedFulfillmentAsync(
                db, midtransService, cache, order, $"Top-up Digiflazz gagal: {digiResult.Message}", restoreStock: !product.UnlimitedStock, cancellationToken);
        }

        return mapper.Map<OrderDto>(order);
    }
}
