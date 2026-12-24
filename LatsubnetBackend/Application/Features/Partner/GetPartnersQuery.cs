using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Partner;

public record PartnerDto(
    Guid Id,
    string Name,
    string Email,
    bool IsActive,
    int ActiveApiKeys,
    DateTime? LastUsedAt,
    string? CallbackUrl,
    DateTime CreatedAt);

public record GetPartnersQuery : IRequest<List<PartnerDto>>;

public class GetPartnersQueryHandler(AppDbContext db) : IRequestHandler<GetPartnersQuery, List<PartnerDto>>
{
    public async Task<List<PartnerDto>> Handle(GetPartnersQuery request, CancellationToken cancellationToken)
    {
        return await db.Users.AsNoTracking()
            .Where(u => u.Role == "Partner")
            .OrderByDescending(u => u.CreatedAt)
            .Select(u => new PartnerDto(
                u.Id,
                u.FullName,
                u.Email ?? string.Empty,
                u.IsActive,
                u.ApiKeys.Count(k => k.IsActive),
                u.ApiKeys.Max(k => (DateTime?)k.LastUsedAt),
                u.CallbackUrl,
                u.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
