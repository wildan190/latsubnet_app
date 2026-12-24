using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Customers;

public record GetCustomersQuery : IRequest<List<CustomerDto>>;

public class GetCustomersQueryHandler(AppDbContext db)
    : IRequestHandler<GetCustomersQuery, List<CustomerDto>>
{
    public async Task<List<CustomerDto>> Handle(GetCustomersQuery request, CancellationToken cancellationToken)
    {
        // Pelanggan terdaftar (Buyer) — dasar daftar
        var users = await db.Users.AsNoTracking()
            .Where(u => u.Role != "Admin")
            .ToListAsync(cancellationToken);

        var aggregates = new Dictionary<string, CustomerAggregate>(StringComparer.OrdinalIgnoreCase);
        var keyByUserId = new Dictionary<Guid, string>();

        foreach (var user in users)
        {
            var key = user.Email?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(key))
            {
                key = $"user:{user.Id}";
            }

            if (aggregates.ContainsKey(key))
            {
                continue;
            }

            aggregates[key] = new CustomerAggregate
            {
                Key = key,
                UserId = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                UserPhone = user.PhoneNumber,
                IsRegistered = true,
                Balance = user.Balance
            };
            keyByUserId[user.Id] = key;
        }

        // Riwayat order (guest & member) sebagai pelengkap data pelanggan.
        // Tidak memakai ORDER BY: agregasi (total order, total belanja, order
        // terakhir) dihitung di memori dari kolom CreatedAt, sehingga MySQL
        // tidak perlu filesort + random lookup ke seluruh tabel orders.
        var orders = await db.Orders.AsNoTracking()
            .Select(o => new
            {
                o.UserId,
                o.CustomerEmail,
                o.CustomerPhone,
                o.OrderCode,
                o.ProductName,
                o.Amount,
                o.PaymentStatus,
                o.CreatedAt
            })
            .ToListAsync(cancellationToken);

        foreach (var order in orders)
        {
            var key = order.UserId.HasValue && keyByUserId.TryGetValue(order.UserId.Value, out var mappedKey)
                ? mappedKey
                : (order.CustomerEmail ?? string.Empty).Trim().ToLowerInvariant();

            if (string.IsNullOrEmpty(key))
            {
                continue;
            }

            if (!aggregates.TryGetValue(key, out var aggregate))
            {
                aggregate = new CustomerAggregate
                {
                    Key = key,
                    Email = order.CustomerEmail ?? string.Empty,
                    IsRegistered = order.UserId.HasValue
                };
                aggregates[key] = aggregate;
            }

            aggregate.TotalOrders += 1;
            if (order.PaymentStatus == "Paid")
            {
                aggregate.TotalSpent += order.Amount;
            }

            if (aggregate.LastOrderAt is null || order.CreatedAt > aggregate.LastOrderAt.Value)
            {
                aggregate.LastOrderAt = order.CreatedAt;
                aggregate.LastOrderCode = order.OrderCode;
                aggregate.LastProductName = order.ProductName;
                aggregate.LastOrderAmount = order.Amount;
            }

            // Simpan nomor HP dari order terbaru yang punya nomor (dipakai hanya
            // bila akun terdaftar tidak memiliki nomor HP).
            if (!string.IsNullOrWhiteSpace(order.CustomerPhone) &&
                (aggregate.OrderPhoneAt is null || order.CreatedAt > aggregate.OrderPhoneAt.Value))
            {
                aggregate.OrderPhone = order.CustomerPhone;
                aggregate.OrderPhoneAt = order.CreatedAt;
            }
        }

        return aggregates.Values
            .OrderByDescending(a => a.LastOrderAt ?? DateTime.MinValue)
            .ThenBy(a => a.Email)
            .Select(a => new CustomerDto(
                a.Key,
                a.UserId,
                a.FullName,
                a.Email,
                a.UserPhone ?? a.OrderPhone,
                a.IsRegistered,
                a.Balance,
                a.TotalOrders,
                a.TotalSpent,
                a.LastOrderCode,
                a.LastProductName,
                a.LastOrderAmount,
                a.LastOrderAt))
            .ToList();
    }

    private sealed class CustomerAggregate
    {
        public string Key { get; set; } = string.Empty;
        public Guid? UserId { get; set; }
        public string? FullName { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? UserPhone { get; set; }
        public string? OrderPhone { get; set; }
        public DateTime? OrderPhoneAt { get; set; }
        public bool IsRegistered { get; set; }
        public decimal? Balance { get; set; }
        public int TotalOrders { get; set; }
        public decimal TotalSpent { get; set; }
        public string? LastOrderCode { get; set; }
        public string? LastProductName { get; set; }
        public decimal? LastOrderAmount { get; set; }
        public DateTime? LastOrderAt { get; set; }
    }
}
