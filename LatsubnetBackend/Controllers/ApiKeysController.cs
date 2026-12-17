using System.Security.Claims;
using System.Security.Cryptography;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using LatsubnetBackend.Infrastructure.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ApiKeysController(AppDbContext db) : ControllerBase
{
    public record CreateApiKeyRequest(string Name);

    [HttpGet]
    [EndpointSummary("Daftar API Key Milik User")]
    [ProducesResponseType<List<ApiKeyDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ApiKeyDto>>> List(CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var keys = await db.ApiKeys.AsNoTracking()
            .Where(k => k.UserId == userId)
            .OrderByDescending(k => k.CreatedAt)
            .Select(k => new ApiKeyDto(k.Id, k.Name, k.KeyPrefix, k.IsActive, k.LastUsedAt, k.CreatedAt))
            .ToListAsync(ct);

        return Ok(keys);
    }

    [HttpPost]
    [EndpointSummary("Generate API Key Baru untuk Open API")]
    [EndpointDescription("Membuat API Key baru (header X-Api-Key). Key asli hanya ditampilkan 1 kali saat dibuat.")]
    [ProducesResponseType<CreateApiKeyResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CreateApiKeyResponseDto>> Create([FromBody] CreateApiKeyRequest request, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var name = string.IsNullOrWhiteSpace(request.Name) ? "Default Partner Key" : request.Name.Trim();
        if (name.Length > 100) name = name[..100];

        var activeCount = await db.ApiKeys.CountAsync(k => k.UserId == userId && k.IsActive, ct);
        if (activeCount >= 10)
        {
            return BadRequest(new { message = "Maksimal 10 API Key aktif per akun." });
        }

        var rawSecret = $"lsub_live_{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(20))}";
        var prefix = rawSecret[..16];
        var hash = ApiKeyAuthenticationHandler.ComputeSha256Hex(rawSecret);

        var entity = new ApiKey
        {
            UserId = userId,
            Name = name,
            KeyPrefix = prefix,
            KeyHash = hash,
            IsActive = true
        };

        db.ApiKeys.Add(entity);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(List), new CreateApiKeyResponseDto(
            entity.Id,
            entity.Name,
            entity.KeyPrefix,
            rawSecret,
            entity.CreatedAt));
    }

    [HttpDelete("{id:guid}")]
    [EndpointSummary("Cabut / Hapus API Key")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var deleted = await db.ApiKeys
            .Where(k => k.Id == id && k.UserId == userId)
            .ExecuteDeleteAsync(ct);

        return deleted > 0 ? NoContent() : NotFound();
    }
}
