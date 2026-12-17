namespace LatsubnetBackend.Application.DTOs;

public record ApiKeyDto(
    Guid Id,
    string Name,
    string KeyPrefix,
    bool IsActive,
    DateTime? LastUsedAt,
    DateTime CreatedAt);

public record CreateApiKeyResponseDto(
    Guid Id,
    string Name,
    string KeyPrefix,
    string ApiKey,
    DateTime CreatedAt);
