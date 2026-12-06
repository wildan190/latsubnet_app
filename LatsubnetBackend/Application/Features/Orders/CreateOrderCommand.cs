using System.Text.RegularExpressions;
using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record CreateOrderCommand(
    Guid? UserId,
    Guid ProductId,
    string CustomerNo,
    string CustomerEmail,
    string? CustomerPhone,
    string PaymentMethod) : IRequest<OrderDto>;

public class CreateOrderCommandValidator : AbstractValidator<CreateOrderCommand>
{
    private static readonly string[] AllowedMethods = ["QRIS", "BCA_VA", "BNI_VA", "BRI_VA", "GOPAY", "SHOPEEPAY"];

    public CreateOrderCommandValidator()
    {
        RuleFor(x => x.ProductId).NotEmpty().WithMessage("Produk wajib dipilih.");

        RuleFor(x => x.CustomerNo)
            .NotEmpty().WithMessage("ID Game / Nomor tujuan wajib diisi.")
            .MinimumLength(4).WithMessage("ID Game / Nomor tujuan terlalu pendek.")
            .MaximumLength(100);

        RuleFor(x => x.CustomerEmail)
            .NotEmpty().WithMessage("Email wajib diisi.")
            .EmailAddress().WithMessage("Format email tidak valid.");

        RuleFor(x => x.PaymentMethod)
            .NotEmpty()
            .Must(m => AllowedMethods.Contains(m.ToUpperInvariant()))
            .WithMessage("Metode pembayaran tidak didukung. Pilih: QRIS, BCA_VA, BNI_VA, BRI_VA, GOPAY, atau SHOPEEPAY.");
    }
}

public class CreateOrderCommandHandler(
    AppDbContext db,
    IMidtransService midtransService,
    IDigiflazzService digiflazzService,
    IConfiguration configuration,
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
            throw new ValidationException($"Format ID tujuan tidak valid untuk {product.Category}. {product.InputHint}");
        }

        var orderCode = $"PPOB-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        var publicBaseUrl = (configuration["App:PublicBaseUrl"] ?? "http://localhost:5000").TrimEnd('/');
        var notificationUrl = $"{publicBaseUrl}/api/webhooks/midtrans";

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
            PaymentMethod = request.PaymentMethod.Trim().ToUpperInvariant(),
            PaymentGateway = "Midtrans",
            PaymentStatus = "Pending",
            DigiflazzStatus = "Pending"
        };

        db.Orders.Add(order);
        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "OrderCreated",
            Source = "System",
            Status = "Pending",
            Message = $"Order {orderCode} dibuat untuk {product.Name} ke tujuan {customerNo}."
        });

        var snap = await midtransService.CreateSnapTransactionAsync(
            order.OrderCode,
            order.Amount,
            order.ProductName,
            order.CustomerEmail,
            order.CustomerPhone,
            order.PaymentMethod,
            notificationUrl,
            cancellationToken);

        if (!snap.Success)
        {
            db.TransactionLogs.Add(new TransactionLog
            {
                OrderId = order.Id,
                EventType = "Error",
                Source = "Midtrans",
                Status = "Failed",
                Message = snap.Message,
                PayloadJson = snap.RawJson
            });
            await db.SaveChangesAsync(cancellationToken);
            throw new InvalidOperationException($"Gagal membuat transaksi pembayaran: {snap.Message}");
        }

        order.MidtransSnapToken = snap.Token;
        order.MidtransRedirectUrl = snap.RedirectUrl;
        order.UpdatedAt = DateTime.UtcNow;

        db.TransactionLogs.Add(new TransactionLog
        {
            OrderId = order.Id,
            EventType = "MidtransSnapCreated",
            Source = "Midtrans",
            Status = "Pending",
            Message = $"Snap token dibuat. Notification URL: {notificationUrl}",
            PayloadJson = snap.RawJson
        });

        await db.SaveChangesAsync(cancellationToken);

        var created = await db.Orders
            .Include(o => o.TransactionLogs)
            .AsNoTracking()
            .FirstAsync(o => o.Id == order.Id, cancellationToken);

        return mapper.Map<OrderDto>(created);
    }
}
