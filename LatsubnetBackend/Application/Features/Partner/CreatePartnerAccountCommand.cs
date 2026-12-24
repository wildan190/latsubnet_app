using System.Security.Cryptography;
using FluentValidation;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using LatsubnetBackend.Infrastructure.Security;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Partner;

public record PartnerAccountDto(
    Guid UserId,
    string Name,
    string Email,
    string ApiKey,
    string KeyPrefix,
    string CallbackSecret,
    DateTime CreatedAt);

/// <summary>
/// Membuat akun partner baru (User dengan Role "Partner") sekaligus menerbitkan
/// API Key pertamanya. Partner tidak memakai saldo/registrasi publik — dia mengakses
/// layanan lewat Open API memakai header X-Api-Key.
/// </summary>
public record CreatePartnerAccountCommand(string Name, string Email) : IRequest<PartnerAccountDto>;

public class CreatePartnerAccountCommandValidator : AbstractValidator<CreatePartnerAccountCommand>
{
    public CreatePartnerAccountCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Nama partner wajib diisi.")
            .MaximumLength(150);

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email partner wajib diisi.")
            .EmailAddress().WithMessage("Format email tidak valid.")
            .MaximumLength(180);
    }
}

public class CreatePartnerAccountCommandHandler(AppDbContext db)
    : IRequestHandler<CreatePartnerAccountCommand, PartnerAccountDto>
{
    public async Task<PartnerAccountDto> Handle(CreatePartnerAccountCommand request, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var exists = await db.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("Email sudah terdaftar.");
        }

        var user = new User
        {
            FullName = request.Name.Trim(),
            Email = normalizedEmail,
            // Partner bertransaksi lewat API Key, bukan login; password acak agar tidak ada kredensial lemah.
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(Convert.ToHexString(RandomNumberGenerator.GetBytes(16))),
            Role = "Partner",
            IsActive = true,
            // Secret HMAC untuk verifikasi signature webhook callback ke partner.
            CallbackSecret = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(24))
        };
        db.Users.Add(user);

        var (rawKey, prefix, hash) = ApiKeyFactory.Generate();
        db.ApiKeys.Add(new ApiKey
        {
            UserId = user.Id,
            Name = "Partner Default Key",
            KeyPrefix = prefix,
            KeyHash = hash,
            IsActive = true
        });

        await db.SaveChangesAsync(cancellationToken);

        return new PartnerAccountDto(user.Id, user.FullName, user.Email, rawKey, prefix, user.CallbackSecret!, user.CreatedAt);
    }
}
