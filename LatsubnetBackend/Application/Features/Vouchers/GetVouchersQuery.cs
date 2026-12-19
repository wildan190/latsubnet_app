using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Vouchers;

public record GetVouchersQuery : IRequest<List<VoucherDto>>;

public class GetVouchersQueryHandler(AppDbContext db, IMapper mapper)
    : IRequestHandler<GetVouchersQuery, List<VoucherDto>>
{
    public async Task<List<VoucherDto>> Handle(GetVouchersQuery request, CancellationToken cancellationToken)
    {
        var vouchers = await db.Vouchers.AsNoTracking()
            .OrderByDescending(v => v.CreatedAt)
            .ToListAsync(cancellationToken);

        return mapper.Map<List<VoucherDto>>(vouchers);
    }
}
