using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using LatsubnetBackend.Infrastructure.Security;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Partner;

/// <summary>
/// Menerbitkan API Key tambahan untuk akun partner (mis. rotasi key).
/// </summary>
public record IssuePartnerApiKeyCommand(Guid PartnerUserId, string? Name) : IRequest<CreateApiKeyResponseDto>;

public class IssuePartnerApiKeyCommandHandler(AppDbContext db)
    : IRequestHandler<IssuePartnerApiKeyCommand, CreateApiKeyResponseDto>
{
    public async Task<CreateApiKeyResponseDto> Handle(IssuePartnerApiKeyCommand request, CancellationToken cancellationToken)
    {
        var partner = await db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == request.PartnerUserId, cancellationToken)
            ?? throw new KeyNotFoundException("Akun partner tidak ditemukan.");

        if (!string.Equals(partner.Role, "Partner", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Akun ini bukan partner.");
        }

        var activeCount = await db.ApiKeys.CountAsync(k => k.UserId == partner.Id && k.IsActive, cancellationToken);
        if (activeCount >= ApiKeyFactory.MaxActiveKeysPerUser)
        {
            throw new InvalidOperationException($"Maksimal {ApiKeyFactory.MaxActiveKeysPerUser} API Key aktif per akun.");
        }

        var name = string.IsNullOrWhiteSpace(request.Name) ? "Partner Key" : request.Name.Trim();
        if (name.Length > 100)
        {
            name = name[..100];
        }

        var (rawKey, prefix, hash) = ApiKeyFactory.Generate();
        var entity = new ApiKey
        {
            UserId = partner.Id,
            Name = name,
            KeyPrefix = prefix,
            KeyHash = hash,
            IsActive = true
        };

        db.ApiKeys.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        return new CreateApiKeyResponseDto(entity.Id, entity.Name, entity.KeyPrefix, rawKey, entity.CreatedAt);
    }
}
