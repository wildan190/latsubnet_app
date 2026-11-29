namespace LatsubnetBackend.Application.DTOs;

public record UserDto(
    Guid Id,
    string FullName,
    string Email,
    string? PhoneNumber,
    string Role,
    bool IsActive,
    DateTime CreatedAt);

public record AuthResponseDto(
    string Token,
    DateTime ExpiresAt,
    UserDto User);
