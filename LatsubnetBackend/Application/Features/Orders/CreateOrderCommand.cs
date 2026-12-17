using System.Text.RegularExpressions;
using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Products;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record CreateOrderCommand(
    Guid UserId,
    Guid ProductId,
    string CustomerNo,
    string CustomerEmail,
    string? CustomerPhone,
    string PaymentMethod = "WALLET") : IRequest<OrderDto>;

public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    public CreateOrderCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty().WithMessage("Silakan login terlebih dahulu untuk membayar dengan saldo.");
        RuleFor(x => x.ProductId).NotEmpty().WithMessage("Produk wajib dipilih.");

        RuleFor(x => x.CustomerNo)
            .NotEmpty().WithMessage("ID Game / Nomor tujuan wajib diisi.")
            .MinimumLength(4).WithMessage("ID Game / Nomor tujuan terlalu pendek.")
            .MaximumLength(100);

        RuleFor(x => x.CustomerEmail)
            .NotEmpty().WithMessage("Email wajib diisi.")
            .EmailAddress().WithMessage("Format email tidak valid.");
    }
}

public class CreateOrderCommandHandler(
    AppDbContext db,
    IDigiflazzService digiflazzService,
    IRedisCacheService cache,
    IMapper mapper) : IRequestHandler<CreateOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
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

        var order = new Order
        {
            OrderCode = orderCode,
            UserId = request.UserId,
            ProductId = product.Id,
            BuyerSkuCode = product.BuyerSkuCode,
            ProductName = product.Name,
            CustomerNo = customerNo,
            CustomerEmail = request.CustomerEmail.Trim().ToLowerInvariant(),
            CustomerPhone = request.CustomerPhone?.Trim(),
            BasePrice = basePrice,
            Amount = amount,
            PaymentMethod = "WALLET",
            PaymentGateway = "Saldo Akun",
            PaymentStatus = "Paid",
            PaidAt = DateTime.UtcNow,
            DigiflazzRefId = orderCode,
            DigiflazzStatus = "Processing"
        };

        // 1. DB Transaction: potong saldo user + kurangi stok (jika terbatas) + simpan Order & mutasi Wallet secara atomik
        await using (var dbTx = await db.Database.BeginTransactionAsync(cancellationToken))
        {
            var deducted = await db.Users
                .Where(u => u.Id == request.UserId && u.IsActive && u.Balance >= amount)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(u => u.Balance, u => u.Balance - amount)
                    .SetProperty(u => u.UpdatedAt, DateTime.UtcNow), cancellationToken);

            if (deducted == 0)
            {
                await dbTx.RollbackAsync(cancellationToken);
                throw new InvalidOperationException("Saldo akun tidak mencukupi. Silakan top-up saldo terlebih dahulu.");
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

                await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);
            }

            var newBalance = await db.Users
                .Where(u => u.Id == request.UserId)
                .Select(u => u.Balance)
                .FirstAsync(cancellationToken);

            db.Orders.Add(order);
            db.WalletTransactions.Add(new WalletTransaction
            {
                UserId = request.UserId,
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
                Message = $"Saldo terpotong Rp {amount:N0} (sisa saldo: Rp {newBalance:N0})."
            });

            await db.SaveChangesAsync(cancellationToken);
            await dbTx.CommitAsync(cancellationToken);
        }

        // 2. Cek saldo Digiflazz & teruskan order (di luar DB lock agar tidak menahan lock selama HTTP call)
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
                db, cache, order, order.DigiflazzMessage, restoreStock: !product.UnlimitedStock, cancellationToken);

            return mapper.Map<OrderDto>(order);
        }

        DigiflazzOrderResult digiResult;
        try
        {
            digiResult = isPostpaid
                ? await digiflazzService.PayPostpaidAsync(order.BuyerSkuCode, order.CustomerNo, orderCode, cancellationToken)
                : await digiflazzService.CreateTransactionAsync(order.BuyerSkuCode, order.CustomerNo, orderCode, maxPrice: order.Amount, cancellationToken: cancellationToken);
        }
        catch (Exception ex)
        {
            // Pada timeout/network error, pertahankan status Processing (jangan auto-refund agar tidak double-spend jika Digiflazz sudah memproses)
            digiResult = new DigiflazzOrderResult(true, "Pending", null, $"Timeout / gangguan jaringan saat menghubungi Digiflazz: {ex.Message}");
        }

        // Catat harga modal aktual dari respons Digiflazz agar perhitungan revenue & margin akurat
        if (digiResult.Price.HasValue && digiResult.Price.Value > 0)
        {
            order.BasePrice = digiResult.Price.Value;
            if (product.BasePrice != digiResult.Price.Value)
            {
                product.BasePrice = digiResult.Price.Value;
                product.UpdatedAt = DateTime.UtcNow;
                await cache.RemoveAsync(GetProductsQueryHandler.ActiveProductsCacheKey, cancellationToken);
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
                db, cache, order, $"Top-up Digiflazz gagal: {digiResult.Message}", restoreStock: !product.UnlimitedStock, cancellationToken);
        }

        return mapper.Map<OrderDto>(order);
    }
}
