using System.Security.Cryptography;
using FluentValidation;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Partner;

public record PartnerWebhookConfigDto(Guid UserId, string? CallbackUrl, string CallbackSecret);

/// <summary>
/// Mengatur URL webhook partner (callback status order). Secret HMAC dibuat otomatis
/// bila belum ada, dan dipakai partner untuk memverifikasi signature X-Callback-Signature.
/// </summary>
public record UpdatePartnerWebhookCommand(Guid PartnerUserId, string? CallbackUrl) : IRequest<PartnerWebhookConfigDto>;

public class UpdatePartnerWebhookCommandValidator : AbstractValidator<UpdatePartnerWebhookCommand>
{
    public UpdatePartnerWebhookCommandValidator()
    {
        RuleFor(x => x.CallbackUrl)
            .Must(BeValidHttpUrl)
            .When(x => !string.IsNullOrWhiteSpace(x.CallbackUrl))
            .WithMessage("CallbackUrl harus berupa URL http/https yang valid.")
            .MaximumLength(500);
    }

    private static bool BeValidHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}

public class UpdatePartnerWebhookCommandHandler(AppDbContext db)
    : IRequestHandler<UpdatePartnerWebhookCommand, PartnerWebhookConfigDto>
{
    public async Task<PartnerWebhookConfigDto> Handle(UpdatePartnerWebhookCommand request, CancellationToken cancellationToken)
    {
        var partner = await db.Users.FirstOrDefaultAsync(u => u.Id == request.PartnerUserId, cancellationToken)
            ?? throw new KeyNotFoundException("Akun partner tidak ditemukan.");

        if (!string.Equals(partner.Role, "Partner", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Akun ini bukan partner.");
        }

        partner.CallbackUrl = string.IsNullOrWhiteSpace(request.CallbackUrl) ? null : request.CallbackUrl.Trim();
        if (string.IsNullOrWhiteSpace(partner.CallbackSecret))
        {
            partner.CallbackSecret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24));
        }
        partner.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync(cancellationToken);

        return new PartnerWebhookConfigDto(partner.Id, partner.CallbackUrl, partner.CallbackSecret);
    }
}
