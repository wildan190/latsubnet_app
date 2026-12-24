using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Partner;

public record ApiRequestLogDto(
    Guid Id,
    Guid? UserId,
    string PartnerName,
    string Method,
    string Path,
    string? RefId,
    int StatusCode,
    string? IpAddress,
    long DurationMs,
    bool IsError,
    DateTime CreatedAt);

/// <summary>
/// Riwayat "transaksi API" partner: setiap request ke /api/v1/open/* beserta status,
/// latency, dan IP. Dipakai untuk audit & pemantauan integrasi partner.
/// </summary>
public record GetApiRequestLogsQuery(int Limit = 100) : IRequest<List<ApiRequestLogDto>>;

public class GetApiRequestLogsQueryHandler(AppDbContext db) : IRequestHandler<GetApiRequestLogsQuery, List<ApiRequestLogDto>>
{
    public async Task<List<ApiRequestLogDto>> Handle(GetApiRequestLogsQuery request, CancellationToken cancellationToken)
    {
        var limit = Math.Clamp(request.Limit, 1, 500);

        return await db.ApiRequestLogs.AsNoTracking()
            .OrderByDescending(l => l.CreatedAt)
            .Take(limit)
            .Select(l => new ApiRequestLogDto(
                l.Id,
                l.UserId,
                l.PartnerName,
                l.Method,
                l.Path,
                l.RefId,
                l.StatusCode,
                l.IpAddress,
                l.DurationMs,
                l.IsError,
                l.CreatedAt))
            .ToListAsync(cancellationToken);
    }
}
