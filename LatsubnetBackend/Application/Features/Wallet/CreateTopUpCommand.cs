using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Wallet;

public record CreateTopUpCommand(
    Guid UserId,
    decimal Amount,
    string PaymentMethod) : IRequest<WalletTransactionDto>;

public class CreateTopUpCommandValidator : AbstractValidator<CreateTopUpCommand>
{
    private static readonly string[] AllowedMethods = ["QRIS", "BCA_VA", "BNI_VA", "BRI_VA", "GOPAY", "SHOPEEPAY"];

    public CreateTopUpCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Amount)
            .GreaterThanOrEqualTo(10_000m).WithMessage("Minimal top-up saldo Rp 10.000.")
            .LessThanOrEqualTo(50_000_000m).WithMessage("Maksimal top-up saldo Rp 50.000.000.");
        RuleFor(x => x.PaymentMethod)
            .NotEmpty()
            .Must(m => AllowedMethods.Contains(m.ToUpperInvariant()))
            .WithMessage("Metode pembayaran tidak didukung.");
    }
}

public class CreateTopUpCommandHandler(
    AppDbContext db,
    IMidtransService midtransService,
    IConfiguration configuration,
    IMapper mapper) : IRequestHandler<CreateTopUpCommand, WalletTransactionDto>
{
    public async Task<WalletTransactionDto> Handle(CreateTopUpCommand request, CancellationToken cancellationToken)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw new KeyNotFoundException("User tidak ditemukan.");

        var refCode = $"TOPUP-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        var publicBaseUrl = (configuration["App:PublicBaseUrl"] ?? "http://localhost:5001").TrimEnd('/');
        var notificationUrl = $"{publicBaseUrl}/api/webhooks/midtrans";

        var tx = new WalletTransaction
        {
            UserId = user.Id,
            Type = "TopUp",
            Amount = request.Amount,
            BalanceAfter = user.Balance,
            ReferenceCode = refCode,
            Status = "Pending",
            PaymentMethod = request.PaymentMethod.Trim().ToUpperInvariant(),
            Description = $"Top-Up Saldo Rp {request.Amount:N0} via {request.PaymentMethod.Trim().ToUpperInvariant()}"
        };

        var snap = await midtransService.CreateSnapTransactionAsync(
            refCode,
            request.Amount,
            $"Top-Up Saldo Latsubnet Rp {request.Amount:N0}",
            user.Email,
            user.PhoneNumber,
            tx.PaymentMethod,
            notificationUrl,
            cancellationToken);

        if (!snap.Success)
        {
            throw new InvalidOperationException($"Gagal membuat tagihan Midtrans: {snap.Message}");
        }

        tx.MidtransSnapToken = snap.Token;
        tx.MidtransRedirectUrl = snap.RedirectUrl;
        db.WalletTransactions.Add(tx);
        await db.SaveChangesAsync(cancellationToken);

        return mapper.Map<WalletTransactionDto>(tx);
    }
}
