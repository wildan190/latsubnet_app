using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record GetTransactionLogsQuery(int Limit = 100) : IRequest<List<TransactionLogDto>>;

public class GetTransactionLogsQueryHandler(AppDbContext db, IMapper mapper)
    : IRequestHandler<GetTransactionLogsQuery, List<TransactionLogDto>>
{
    public async Task<List<TransactionLogDto>> Handle(GetTransactionLogsQuery request, CancellationToken cancellationToken)
    {
        var logs = await db.TransactionLogs
            .AsNoTracking()
            .OrderByDescending(l => l.CreatedAt)
            .Take(Math.Clamp(request.Limit, 1, 200))
            .ToListAsync(cancellationToken);

        return mapper.Map<List<TransactionLogDto>>(logs);
    }
}
