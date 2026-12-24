using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Partner;

/// <summary>
/// Mengambil order partner berdasarkan RefId milik partner (idempotency key) atau
/// OrderCode internal kita, dibatasi hanya untuk order milik partner tersebut.
/// </summary>
public record GetPartnerOrderQuery(Guid PartnerUserId, string RefId) : IRequest<OrderDto?>;

public class GetPartnerOrderQueryHandler(AppDbContext db, IMapper mapper)
    : IRequestHandler<GetPartnerOrderQuery, OrderDto?>
{
    public async Task<OrderDto?> Handle(GetPartnerOrderQuery request, CancellationToken cancellationToken)
    {
        var key = request.RefId.Trim();

        var order = await db.Orders
            .Include(o => o.TransactionLogs)
            .AsNoTracking()
            .FirstOrDefaultAsync(o => o.UserId == request.PartnerUserId
                && (o.PartnerRefId == key || o.OrderCode == key), cancellationToken);

        return order is null ? null : mapper.Map<OrderDto>(order);
    }
}
