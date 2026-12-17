using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Infrastructure.Persistence;
using MapsterMapper;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Application.Features.Orders;

public record RefundOrderCommand(string OrderCode, bool ForceManualMark = false, string? Note = null) : IRequest<OrderDto>;

public class RefundOrderCommandHandler(
    AppDbContext db,
    IMidtransService midtransService,
    IRedisCacheService cache,
    IMapper mapper) : IRequestHandler<RefundOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(RefundOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await db.Orders
            .Include(o => o.TransactionLogs)
            .FirstOrDefaultAsync(o => o.OrderCode == request.OrderCode, cancellationToken)
            ?? throw new KeyNotFoundException($"Order {request.OrderCode} tidak ditemukan.");

        if (order.PaymentStatus == "Refunded")
        {
            return mapper.Map<OrderDto>(order);
        }

        if (order.PaymentStatus is not ("Paid" or "RefundPending"))
        {
            throw new InvalidOperationException($"Order dengan status pembayaran '{order.PaymentStatus}' tidak dapat di-refund.");
        }

        if (request.ForceManualMark && !order.UserId.HasValue)
        {
            order.PaymentStatus = "Refunded";
            order.UpdatedAt = DateTime.UtcNow;
            db.TransactionLogs.Add(new Domain.Entities.TransactionLog
            {
                OrderId = order.Id,
                EventType = "ManualRefund",
                Source = "Admin",
                Status = "Refunded",
                Message = string.IsNullOrWhiteSpace(request.Note)
                    ? $"Admin menandai refund manual order Guest Rp {order.Amount:N0} selesai."
                    : $"Refund manual admin: {request.Note.Trim()}"
            });
            await db.SaveChangesAsync(cancellationToken);
            return mapper.Map<OrderDto>(order);
        }

        await OrderCompensationHelper.CompensateFailedFulfillmentAsync(
            db,
            midtransService,
            cache,
            order,
            request.Note ?? "Refund ke Saldo Akun oleh Admin",
            restoreStock: false,
            cancellationToken);

        return mapper.Map<OrderDto>(order);
    }
}
