using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using LatsubnetBackend.Application.Common.Exceptions;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Domain.ValueObjects;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;

namespace LatsubnetBackend.Application.Features.Auth;

public record RequestOtpCommand(string PhoneNumber, string Mode, string? FullName)
    : IRequest<OtpChallengeDto>;

public class RequestOtpCommandValidator : AbstractValidator<RequestOtpCommand>
{
    public RequestOtpCommandValidator()
    {
        RuleFor(x => x.PhoneNumber)
            .Must(phone => WhatsAppPhoneNumber.TryNormalize(phone, out _))
            .WithMessage("Masukkan nomor WhatsApp yang valid dari Indonesia, Malaysia, Yaman, Arab Saudi, atau Mesir.");

        RuleFor(x => x.Mode)
            .Must(mode => mode is "login" or "register")
            .WithMessage("Mode autentikasi tidak valid.");

        RuleFor(x => x.FullName)
            .NotEmpty()
            .MaximumLength(150)
            .When(x => x.Mode == "register")
            .WithMessage("Nama lengkap wajib diisi.");
    }
}

public class RequestOtpCommandHandler(
    AppDbContext db,
    IDistributedCache cache,
    IWhatsAppOtpSender otpSender,
    IConfiguration configuration) : IRequestHandler<RequestOtpCommand, OtpChallengeDto>
{
    private static readonly TimeSpan ChallengeLifetime = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(60);

    public async Task<OtpChallengeDto> Handle(
        RequestOtpCommand request,
        CancellationToken cancellationToken)
    {
        if (!WhatsAppPhoneNumber.TryNormalize(request.PhoneNumber, out var phone))
        {
            throw new InvalidOperationException("Masukkan nomor WhatsApp yang valid dari Indonesia, Malaysia, Yaman, Arab Saudi, atau Mesir.");
        }

        var isRegister = request.Mode == "register";
        var fullName = isRegister ? request.FullName?.Trim() : null;
        if (isRegister && string.IsNullOrWhiteSpace(fullName))
        {
            throw new InvalidOperationException("Nama lengkap wajib diisi.");
        }

        var existingUsers = await FindUsersByPhoneAsync(db, phone, cancellationToken);
        if (isRegister && existingUsers.Count > 0)
        {
            throw new InvalidOperationException("Nomor WhatsApp sudah terdaftar.");
        }

        var eligible = isRegister
            ? existingUsers.Count == 0
            : existingUsers.Count == 1 && existingUsers[0].IsActive;

        var phoneHash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(phone)));
        var cooldownKey = $"auth:otp:cooldown:{phoneHash}";
        if (await cache.GetStringAsync(cooldownKey, cancellationToken) is not null)
        {
            throw new InvalidOperationException("Tunggu sebentar sebelum meminta kode OTP baru.");
        }

        var challengeId = Guid.NewGuid();
        var expiresAt = DateTime.UtcNow.Add(ChallengeLifetime);
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var state = new OtpChallengeState(
            phone,
            isRegister ? "register" : "login",
            fullName,
            OtpChallengeCrypto.HashOtp(
                challengeId,
                code,
                configuration["Jwt:Key"] ?? throw new InvalidOperationException("JWT signing key is not configured.")),
            expiresAt,
            0,
            eligible);
        var stateKey = OtpChallengeCrypto.StateKey(challengeId);
        var latestKey = $"auth:otp:latest:{phoneHash}";
        var cacheOptions = new DistributedCacheEntryOptions
        {
            AbsoluteExpiration = expiresAt
        };

        await cache.SetStringAsync(
            stateKey,
            JsonSerializer.Serialize(state),
            cacheOptions,
            cancellationToken);
        await cache.SetStringAsync(
            latestKey,
            challengeId.ToString("N"),
            cacheOptions,
            cancellationToken);
        await cache.SetStringAsync(
            cooldownKey,
            "1",
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = ResendCooldown
            },
            cancellationToken);

        try
        {
            if (eligible)
            {
                await otpSender.SendOtpAsync(phone, code, cancellationToken);
            }
        }
        catch (Exception exception) when (
            exception is ExternalServiceException or HttpRequestException or JsonException or TaskCanceledException)
        {
            await cache.RemoveAsync(stateKey, CancellationToken.None);
            await cache.RemoveAsync(latestKey, CancellationToken.None);
            await cache.RemoveAsync(cooldownKey, CancellationToken.None);
            throw;
        }

        return new OtpChallengeDto(
            challengeId,
            expiresAt,
            "Jika nomor memenuhi syarat, kode OTP akan dikirim melalui WhatsApp.");
    }

    internal static async Task<List<User>> FindUsersByPhoneAsync(
        AppDbContext db,
        string normalizedPhone,
        CancellationToken cancellationToken)
    {
        var legacyVariants = WhatsAppPhoneNumber.LegacyVariants(normalizedPhone);
        var internationalPhone = legacyVariants[0];
        var normalizedLegacyPhone = legacyVariants[1];
        var nationalPhone = legacyVariants[2];
        return await db.Users
            .Where(user =>
                user.PhoneNumberNormalized == normalizedPhone ||
                user.PhoneNumber == internationalPhone ||
                user.PhoneNumber == normalizedLegacyPhone ||
                user.PhoneNumber == nationalPhone)
            .ToListAsync(cancellationToken);
    }

}

internal sealed record OtpChallengeState(
    string PhoneNumberNormalized,
    string Mode,
    string? FullName,
    string CodeHash,
    DateTime ExpiresAt,
    int Attempts,
    bool IsEligible);

internal static class OtpChallengeCrypto
{
    public static string StateKey(Guid challengeId) =>
        $"auth:otp:challenge:{challengeId:N}";

    public static string HashOtp(Guid challengeId, string code, string signingKey)
    {
        var key = Encoding.UTF8.GetBytes(signingKey);
        return Convert.ToHexStringLower(HMACSHA256.HashData(
            key,
            Encoding.UTF8.GetBytes($"{challengeId:N}:{code}")));
    }
}
