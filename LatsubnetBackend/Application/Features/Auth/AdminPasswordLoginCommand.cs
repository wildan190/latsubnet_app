using FluentValidation;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Auth;

public record AdminPasswordLoginCommand(string Email, string Password) : IRequest<AuthResponseDto>;

public class AdminPasswordLoginCommandValidator : AbstractValidator<AdminPasswordLoginCommand>
{
    public AdminPasswordLoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public class AdminPasswordLoginCommandHandler(
    AppDbContext db,
    IJwtTokenService jwtTokenService,
    IMapper mapper) : IRequestHandler<AdminPasswordLoginCommand, AuthResponseDto>
{
    private const string AdminEmail = "admin@latsubnet.id";

    public async Task<AuthResponseDto> Handle(
        AdminPasswordLoginCommand request,
        CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        var user = string.Equals(email, AdminEmail, StringComparison.OrdinalIgnoreCase)
            ? await db.Users.SingleOrDefaultAsync(
                account => account.Email == AdminEmail && account.Role == "Admin",
                cancellationToken)
            : null;

        if (user is null ||
            !user.IsActive ||
            string.IsNullOrWhiteSpace(user.PasswordHash) ||
            !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            throw new UnauthorizedAccessException("Email atau password admin tidak valid.");
        }

        var (token, expiresAt) = jwtTokenService.GenerateToken(user);
        return new AuthResponseDto(token, expiresAt, mapper.Map<UserDto>(user));
    }
}
