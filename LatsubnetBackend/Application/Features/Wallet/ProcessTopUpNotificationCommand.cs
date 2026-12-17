using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Wallet;

public record ProcessTopUpNotificationCommand(
    string ReferenceCode,
    string TransactionStatus,
    string StatusCode,
    string GrossAmount,
    string SignatureKey,
    string? FraudStatus) : IRequest<WalletTransactionDto>;

public class ProcessTopUpNotificationCommandHandler(
    AppDbContext db,
    IMidtransService midtransService,
    IMapper mapper) : IRequestHandler<ProcessTopUpNotificationCommand, WalletTransactionDto>
{
    public async Task<WalletTransactionDto> Handle(ProcessTopUpNotificationCommand request, CancellationToken cancellationToken)
    {
        if (!midtransService.VerifyNotificationSignature(
                request.ReferenceCode,
                request.StatusCode,
                request.GrossAmount,
                request.SignatureKey))
        {
            throw new UnauthorizedAccessException("Signature Midtrans tidak valid.");
        }

        var topup = await db.WalletTransactions
            .FirstOrDefaultAsync(w => w.ReferenceCode == request.ReferenceCode && w.Type == "TopUp", cancellationToken)
            ?? throw new KeyNotFoundException($"Top-Up {request.ReferenceCode} tidak ditemukan.");

        var txStatus = request.TransactionStatus.ToLowerInvariant();
        var isSettled = txStatus == "settlement" ||
                        (txStatus == "capture" && request.FraudStatus?.ToLowerInvariant() == "accept");

        if (isSettled)
        {
            if (decimal.TryParse(request.GrossAmount, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var grossAmt)
                && grossAmt > 0
                && grossAmt < topup.Amount)
            {
                throw new InvalidOperationException("Nominal pembayaran Midtrans lebih kecil dari nominal top-up.");
            }

            await using var dbTx = await db.Database.BeginTransactionAsync(cancellationToken);

            // Atomic claim: hanya 1 notifikasi yang boleh mengkredit saldo
            var claimed = await db.WalletTransactions
                .Where(w => w.Id == topup.Id && w.Status == "Pending")
                .ExecuteUpdateAsync(s => s
                    .SetProperty(w => w.Status, "Success")
                    .SetProperty(w => w.UpdatedAt, DateTime.UtcNow), cancellationToken);

            if (claimed > 0)
            {
                await db.Users
                    .Where(u => u.Id == topup.UserId)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(u => u.Balance, u => u.Balance + topup.Amount)
                        .SetProperty(u => u.UpdatedAt, DateTime.UtcNow), cancellationToken);

                var newBalance = await db.Users
                    .Where(u => u.Id == topup.UserId)
                    .Select(u => u.Balance)
                    .FirstAsync(cancellationToken);

                await db.WalletTransactions
                    .Where(w => w.Id == topup.Id)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(w => w.BalanceAfter, newBalance), cancellationToken);
            }

            await dbTx.CommitAsync(cancellationToken);
            await db.Entry(topup).ReloadAsync(cancellationToken);
        }
        else if (txStatus is "expire" or "cancel" or "deny" or "failure")
        {
            topup.Status = txStatus == "expire" ? "Expired" : "Failed";
            topup.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }

        return mapper.Map<WalletTransactionDto>(topup);
    }
}
