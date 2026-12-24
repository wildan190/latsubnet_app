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

namespace LatsubnetBackend.Application.Features.Partner;

/// <summary>
/// Membuat order atas nama akun partner (Role "Partner") TANPA memotong saldo / menagih
/// pembayaran apa pun. Pembayaran ke partner (saldo + Midtrans) sepenuhnya ditangani di
/// aplikasi client masing-masing. Di sisi kita: validasi produk, potong stok, teruskan ke
/// Digiflazz, lalu catat semua jejaknya di TransactionLog.
///
/// Idempotency: bila partner mengirim <c>RefId</c>, request dengan RefId yang sama akan
/// mengembalikan order yang sudah ada (tidak menembak Digiflazz dua kali).
///
/// Sandbox: bila <c>Testing = true</c>, order diproses memakai simulator (tanpa transaksi
/// nyata ke Digiflazz) sehingga partner bisa mencoba alur integrasi dengan aman.
/// </summary>
public record CreatePartnerOrderCommand(
    Guid PartnerUserId,
    Guid? ApiKeyId,
    string? RefId,
    string Sku,
    string CustomerNo,
    string? CustomerEmail = null,
    string? CustomerPhone = null,
    bool Testing = false) : IRequest<OrderDto>;

public class CreatePartnerOrderCommandValidator : AbstractValidator<CreatePartnerOrderCommand>
{
    public CreatePartnerOrderCommandValidator()
    {
        RuleFor(x => x.Sku)
            .NotEmpty().WithMessage("SKU wajib diisi.")
            .MaximumLength(64);

        RuleFor(x => x.CustomerNo)
            .NotEmpty().WithMessage("Nomor tujuan wajib diisi.")
            .MinimumLength(4).WithMessage("Nomor tujuan terlalu pendek.")
            .MaximumLength(100);

        RuleFor(x => x.RefId)
            .MaximumLength(100);

        RuleFor(x => x.CustomerEmail)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.CustomerEmail))
            .WithMessage("Format email tidak valid.");
    }
}

public class CreatePartnerOrderCommandHandler(
    AppDbContext db,
    IDigiflazzService digiflazzService,
    IRedisCacheService cache,
    IPartnerWebhookService webhook,
    IMapper mapper) : IRequestHandler<CreatePartnerOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(CreatePartnerOrderCommand request, CancellationToken cancellationToken)
    {
        var partner = await db.Users.FirstOrDefaultAsync(u => u.Id == request.PartnerUserId, cancellationToken)
            ?? throw new UnauthorizedAccessException("Akun partner tidak ditemukan.");

        if (!partner.IsActive)
        {
            throw new UnauthorizedAccessException("Akun partner sedang nonaktif.");
        }

        var refId = string.IsNullOrWhiteSpace(request.RefId) ? null : request.RefId.Trim();

        // Idempotency: RefId sama dari partner yang sama => kembalikan order yang sudah ada.
        if (refId is not null)
        {
            var existing = await db.Orders.AsNoTracking()
                .FirstOrDefaultAsync(o => o.UserId == partner.Id && o.PartnerRefId == refId, cancellationToken);
            if (existing is not null)
            {
                return mapper.Map<OrderDto>(existing);
            }
        }

        var sku = request.Sku.Trim().ToUpperInvariant();
        var product = await db.Products.FirstOrDefaultAsync(p => p.BuyerSkuCode == sku, cancellationToken)
            ?? throw new KeyNotFoundException($"Produk dengan SKU '{sku}' tidak ditemukan.");

        if (!product.IsActive)
        {
            throw new InvalidOperationException("Produk sedang tidak aktif / gangguan.");
        }

        if (!product.UnlimitedStock && product.Stock <= 0)
        {
            throw new InvalidOperationException("Stok produk sedang habis.");
        }

        var customerNo = request.CustomerNo.Trim();
        if (!string.IsNullOrWhiteSpace(product.InputPattern) &&
            !Regex.IsMatch(customerNo, product.InputPattern))
        {
            throw new ValidationException(
                [new FluentValidation.Results.ValidationFailure(nameof(request.CustomerNo),
                    $"Format ID tujuan tidak valid untuk {product.Category}. {product.InputHint}")]);
        }

        var orderCode = $"API-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        var basePrice = product.BasePrice;
        var amount = product.SellingPrice;
        var isPostpaid = string.Equals(product.Type, "Pascabayar", StringComparison.OrdinalIgnoreCase);

        if (isPostpaid && !request.Testing)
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
            UserId = partner.Id,
            ProductId = product.Id,
            BuyerSkuCode = product.BuyerSkuCode,
            ProductName = product.Name,
            CustomerNo = customerNo,
            CustomerEmail = string.IsNullOrWhiteSpace(request.CustomerEmail)
                ? partner.Email ?? string.Empty
                : request.CustomerEmail.Trim().ToLowerInvariant(),
            CustomerPhone = string.IsNullOrWhiteSpace(request.CustomerPhone) ? partner.PhoneNumber : request.CustomerPhone.Trim(),
            BasePrice = basePrice,
            Amount = amount,
            PaymentMethod = "PARTNER",
            PaymentGateway = "Partner (No Charge)",
            PaymentStatus = "Paid",
            PaidAt = DateTime.UtcNow,
            PartnerRefId = refId,
            DigiflazzRefId = orderCode,
            DigiflazzStatus = "Processing"
        };

        // Simpan order + potong stok (TANPA mutasi saldo partner).
        await using (var dbTx = await db.Database.BeginTransactionAsync(cancellationToken))
        {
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
                    throw new InvalidOperationException("Stok produk baru saja habis.");
                }

                await cache.RemoveAsync(GetProductsQueryHandler.ProductCatalogCacheKey, cancellationToken);
            }

            db.Orders.Add(order);
            db.TransactionLogs.Add(new TransactionLog
            {
                OrderId = order.Id,
                EventType = "PartnerOrderCreated",
                Source = "ApiPartner",
                Status = "Processing",
                Message = $"Order partner {orderCode} diterima via API (SKU {order.BuyerSkuCode}) untuk {customerNo}."
                    + (refId is not null ? $" RefId partner: {refId}." : string.Empty)
            });

            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await dbTx.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException) when (refId is not null)
            {
                // Race idempotency: proses lain menyelesaikan RefId yang sama lebih dulu.
                await dbTx.RollbackAsync(cancellationToken);
                var raced = await db.Orders.AsNoTracking()
                    .FirstOrDefaultAsync(o => o.UserId == partner.Id && o.PartnerRefId == refId, cancellationToken);
                if (raced is not null)
                {
                    return mapper.Map<OrderDto>(raced);
                }
                throw;
            }
        }

        DigiflazzOrderResult digiResult;

        if (request.Testing)
        {
            // Sandbox: tidak menyentuh Digiflazz, status ditentukan simulator.
            digiResult = PartnerSandboxSimulator.SimulatePrepaid(order.BuyerSkuCode, order.CustomerNo, orderCode);
            db.TransactionLogs.Add(new TransactionLog
            {
                OrderId = order.Id,
                EventType = "PartnerSandboxOrder",
                Source = "Sandbox",
                Status = digiResult.Status,
                Message = $"Order sandbox (testing) untuk {customerNo}: {digiResult.Message}",
                PayloadJson = digiResult.RawJson
            });
        }
        else
        {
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
                await MarkFailedAsync(
                    order,
                    balanceResult.Success
                        ? "Saldo akun Digiflazz tidak mencukupi untuk memproses pesanan."
                        : $"Gagal cek saldo Digiflazz: {balanceResult.Message}",
                    restoreStock: !product.UnlimitedStock,
                    cancellationToken);
                await PartnerOrderHelper.DispatchFinalWebhookAsync(db, webhook, order, cancellationToken);
                return mapper.Map<OrderDto>(order);
            }

            try
            {
                digiResult = isPostpaid
                    ? await digiflazzService.PayPostpaidAsync(order.BuyerSkuCode, order.CustomerNo, orderCode, cancellationToken)
                    : await digiflazzService.CreateTransactionAsync(order.BuyerSkuCode, order.CustomerNo, orderCode, maxPrice: amount, cancellationToken: cancellationToken);
            }
            catch (Exception ex)
            {
                digiResult = new DigiflazzOrderResult(true, "Pending", null, $"Timeout / gangguan jaringan saat menghubungi Digiflazz: {ex.Message}");
            }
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
            await MarkFailedAsync(order, $"Top-up Digiflazz gagal: {digiResult.Message}", restoreStock: !product.UnlimitedStock, cancellationToken);
        }

        await PartnerOrderHelper.DispatchFinalWebhookAsync(db, webhook, order, cancellationToken);
        return mapper.Map<OrderDto>(order);
    }

    /// <summary>
    /// Menandai order partner gagal + mengembalikan stok. Tidak ada refund dana
    /// karena partner tidak pernah ditagih (payment method PARTNER / no charge).
    /// </summary>
    private async Task MarkFailedAsync(Order order, string reason, bool restoreStock, CancellationToken cancellationToken)
    {
        order.DigiflazzStatus = "Failed";
        order.DigiflazzMessage = reason;
        order.UpdatedAt = DateTime.UtcNow;

        if (restoreStock)
        {
            await db.Products
                .Where(p => p.Id == order.ProductId && !p.UnlimitedStock)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.Stock, p => p.Stock + 1)
                    .SetProperty(p => p.UpdatedAt, DateTime.UtcNow), cancellationToken);

            await cache.RemoveAsync(GetProductsQueryHandler.ProductCatalogCacheKey, cancellationToken);
        }

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "PartnerOrderFailed",
            Source = "ApiPartner",
            Status = "Failed",
            Message = reason
        });

        await db.SaveChangesAsync(cancellationToken);
    }
}
