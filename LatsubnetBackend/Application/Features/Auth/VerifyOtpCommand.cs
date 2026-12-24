using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using MySqlConnector;

namespace LatsubnetBackend.Application.Features.Auth;

public record VerifyOtpCommand(Guid ChallengeId, string Code) : IRequest<AuthResponseDto>;

public class VerifyOtpCommandValidator : AbstractValidator<VerifyOtpCommand>
{
    public VerifyOtpCommandValidator()
    {
        RuleFor(x => x.ChallengeId).NotEmpty();
        RuleFor(x => x.Code)
            .NotEmpty()
            .Matches(@"^\d{6}$")
            .WithMessage("Masukkan kode OTP 6 digit.");
    }
}

public class VerifyOtpCommandHandler(
    AppDbContext db,
    IDistributedCache cache,
    IJwtTokenService jwtTokenService,
    IConfiguration configuration,
    MapsterMapper.IMapper mapper) : IRequestHandler<VerifyOtpCommand, AuthResponseDto>
{
    private const int MaxAttempts = 5;

    public async Task<AuthResponseDto> Handle(
        VerifyOtpCommand request,
        CancellationToken cancellationToken)
    {
        var challengeKey = OtpChallengeCrypto.StateKey(request.ChallengeId);
        var serializedState = await cache.GetStringAsync(challengeKey, cancellationToken);
        if (serializedState is null)
        {
            throw InvalidOtp();
        }

        var state = JsonSerializer.Deserialize<OtpChallengeState>(serializedState);
        if (state is null || state.ExpiresAt <= DateTime.UtcNow)
        {
            await cache.RemoveAsync(challengeKey, cancellationToken);
            throw InvalidOtp();
        }

        var phoneHash = Convert.ToHexStringLower(
            SHA256.HashData(Encoding.UTF8.GetBytes(state.PhoneNumberNormalized)));
        var latestChallenge = await cache.GetStringAsync(
            $"auth:otp:latest:{phoneHash}",
            cancellationToken);
        if (!string.Equals(latestChallenge, request.ChallengeId.ToString("N"), StringComparison.Ordinal))
        {
            throw InvalidOtp();
        }

        if (!IsCodeValid(request.ChallengeId, request.Code, state.CodeHash))
        {
            var attempts = state.Attempts + 1;
            if (attempts >= MaxAttempts)
            {
                await cache.RemoveAsync(challengeKey, cancellationToken);
                await cache.RemoveAsync($"auth:otp:latest:{phoneHash}", cancellationToken);
            }
            else
            {
                var updatedState = state with { Attempts = attempts };
                await cache.SetStringAsync(
                    challengeKey,
                    JsonSerializer.Serialize(updatedState),
                    new DistributedCacheEntryOptions { AbsoluteExpiration = state.ExpiresAt },
                    cancellationToken);
            }

            throw InvalidOtp();
        }

        await cache.RemoveAsync(challengeKey, cancellationToken);
        await cache.RemoveAsync($"auth:otp:latest:{phoneHash}", cancellationToken);

        if (!state.IsEligible)
        {
            throw InvalidOtp();
        }

        var user = await AuthenticateOrRegisterAsync(state, cancellationToken);
        var (token, expiresAt) = jwtTokenService.GenerateToken(user);
        return new AuthResponseDto(token, expiresAt, mapper.Map<UserDto>(user));
    }

    private async Task<User> AuthenticateOrRegisterAsync(
        OtpChallengeState state,
        CancellationToken cancellationToken)
    {
        var existingUsers = await RequestOtpCommandHandler.FindUsersByPhoneAsync(
            db,
            state.PhoneNumberNormalized,
            cancellationToken);

        if (state.Mode == "register")
        {
            if (existingUsers.Count > 0)
            {
                throw new InvalidOperationException("Nomor WhatsApp sudah terdaftar.");
            }

            var user = new User
            {
                FullName = state.FullName!,
                Email = null,
                PasswordHash = null,
                PhoneNumber = $"+{state.PhoneNumberNormalized}",
                PhoneNumberNormalized = state.PhoneNumberNormalized,
                Role = "Buyer",
                IsActive = true
            };

            db.Users.Add(user);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 })
            {
                throw new InvalidOperationException("Nomor WhatsApp sudah terdaftar.", exception);
            }

            return user;
        }

        if (existingUsers.Count != 1 || !existingUsers[0].IsActive)
        {
            throw InvalidOtp();
        }

        var existingUser = existingUsers[0];
        existingUser.PhoneNumber = $"+{state.PhoneNumberNormalized}";
        existingUser.PhoneNumberNormalized = state.PhoneNumberNormalized;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is MySqlException { Number: 1062 })
        {
            throw InvalidOtp();
        }

        return existingUser;
    }

    private bool IsCodeValid(Guid challengeId, string code, string expectedHash)
    {
        var signingKey = configuration["Jwt:Key"];
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            throw new InvalidOperationException("JWT signing key is not configured.");
        }

        var actualHash = Convert.FromHexString(
            OtpChallengeCrypto.HashOtp(challengeId, code, signingKey));
        var expectedHashBytes = Convert.FromHexString(expectedHash);
        return CryptographicOperations.FixedTimeEquals(actualHash, expectedHashBytes);
    }

    private static UnauthorizedAccessException InvalidOtp() =>
        new("Kode OTP tidak valid atau sudah kedaluwarsa.");
}
