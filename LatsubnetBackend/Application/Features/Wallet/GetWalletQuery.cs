using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Wallet;

public record GetWalletQuery(Guid UserId) : IRequest<WalletSummaryDto>;

public class GetWalletQueryHandler(AppDbContext db, IMapper mapper) : IRequestHandler<GetWalletQuery, WalletSummaryDto>
{
    public async Task<WalletSummaryDto> Handle(GetWalletQuery request, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken)
            ?? throw new KeyNotFoundException("User tidak ditemukan.");

        var txList = await db.WalletTransactions.AsNoTracking()
            .Where(w => w.UserId == request.UserId)
            .OrderByDescending(w => w.CreatedAt)
            .Take(50)
            .ToListAsync(cancellationToken);

        return new WalletSummaryDto(user.Balance, mapper.Map<List<WalletTransactionDto>>(txList));
    }
}
