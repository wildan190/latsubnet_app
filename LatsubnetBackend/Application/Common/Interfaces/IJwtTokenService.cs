using LatsubnetBackend.Domain.Entities;

namespace LatsubnetBackend.Application.Common.Interfaces;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAt) GenerateToken(User user);
}
