using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record GetOrderByCodeQuery(string OrderCode) : IRequest<OrderDto?>;

public class GetOrderByCodeQueryHandler(AppDbContext db, IMapper mapper)
    : IRequestHandler<GetOrderByCodeQuery, OrderDto?>
{
    public async Task<OrderDto?> Handle(GetOrderByCodeQuery request, CancellationToken cancellationToken)
    {
        var order = await db.Orders
            .Include(o => o.TransactionLogs)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.OrderCode == request.OrderCode, cancellationToken);

        return order is null ? null : mapper.Map<OrderDto>(order);
    }
}
