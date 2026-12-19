namespace LatsubnetBackend.Application.DTOs;

public record CustomerDto(
    string Key,
    Guid? UserId,
    string? FullName,
    string Email,
    string? PhoneNumber,
    bool IsRegistered,
    decimal? Balance,
    int TotalOrders,
    decimal TotalSpent,
    string? LastOrderCode,
    string? LastProductName,
    decimal? LastOrderAmount,
    DateTime? LastOrderAt);
