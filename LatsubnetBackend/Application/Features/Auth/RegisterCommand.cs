using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Domain.Entities;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Auth;

public record RegisterCommand(
    string FullName,
    string Email,
    string Password,
    string? PhoneNumber) : IRequest<AuthResponseDto>;

public class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.FullName)
            .NotEmpty().WithMessage("Nama lengkap wajib diisi.")
            .MaximumLength(150);

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email wajib diisi.")
            .EmailAddress().WithMessage("Format email tidak valid.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("Password wajib diisi.")
            .MinimumLength(8).WithMessage("Password minimal 8 karakter.");

        RuleFor(x => x.PhoneNumber)
            .Matches(@"^(\+62|62|0)8\d{7,12}$")
            .When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber))
            .WithMessage("Format nomor HP Indonesia tidak valid.");
    }
}

public class RegisterCommandHandler(
    AppDbContext db,
    IJwtTokenService jwtTokenService,
    IMapper mapper) : IRequestHandler<RegisterCommand, AuthResponseDto>
{
    public async Task<AuthResponseDto> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();
        var exists = await db.Users.AnyAsync(u => u.Email == normalizedEmail, cancellationToken);
        if (exists)
        {
            throw new InvalidOperationException("Email sudah terdaftar.");
        }

        var user = new User
        {
            FullName = request.FullName.Trim(),
            Email = normalizedEmail,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            PhoneNumber = request.PhoneNumber?.Trim(),
            Role = "Buyer",
            IsActive = true
        };

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        var (token, expiresAt) = jwtTokenService.GenerateToken(user);
        return new AuthResponseDto(token, expiresAt, mapper.Map<UserDto>(user));
    }
}
