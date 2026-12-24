using System.Security.Claims;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Orders;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class OrdersController(IMediator mediator) : ControllerBase
{
    public record CreateOrderRequest(
        Guid ProductId,
        string CustomerNo,
        string? CustomerEmail,
        string? CustomerPhone,
        string PaymentMethod = "WALLET",
        string? VoucherCode = null);

    [AllowAnonymous]
    [HttpPost]
    [EndpointSummary("Beli Produk PPOB (Guest via Midtrans atau Member via Saldo/Midtrans)")]
    [EndpointDescription("Nomor WhatsApp Indonesia wajib diisi; email notifikasi opsional. Guest dapat langsung bertransaksi menggunakan Midtrans Snap (QRIS/VA/E-Wallet). Member yang login dapat memilih bayar via Saldo Akun (DB Transaction) atau Midtrans Snap.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrderDto>> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
    {
        Guid? userId = null;
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (Guid.TryParse(sub, out var parsed))
        {
            userId = parsed;
        }

        var order = await mediator.Send(new CreateOrderCommand(
            userId,
            request.ProductId,
            request.CustomerNo,
            request.CustomerEmail,
            request.CustomerPhone,
            request.PaymentMethod,
            request.VoucherCode), ct);

        return CreatedAtAction(nameof(GetByCode), new { orderCode = order.OrderCode }, order);
    }

    [HttpGet("{orderCode}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> GetByCode(string orderCode, CancellationToken ct)
    {
        var order = await mediator.Send(new GetOrderByCodeQuery(orderCode), ct);
        if (order is null) return NotFound();

        var isAdmin = User.IsInRole("Admin");
        var isOwner = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) && order.UserId == uid;

        if (!isAdmin && !isOwner)
        {
            // Lindungi PII & raw webhook payload untuk akses publik tanpa login
            var maskedLogs = order.Logs?
                .Select(l => l with { PayloadJson = null })
                .ToList();
            order = order with
            {
                CustomerEmail = MaskEmail(order.CustomerEmail),
                CustomerPhone = string.IsNullOrEmpty(order.CustomerPhone) ? null : "***",
                Logs = maskedLogs
            };
        }

        return Ok(order);
    }

    [AllowAnonymous]
    [HttpPost("{orderCode}/check-status")]
    [EndpointSummary("Cek Status Transaksi ke Digiflazz")]
    [EndpointDescription("Mengecek ulang status transaksi Prepaid maupun Pascabayar (status-pasca) ke Digiflazz. Jika status berubah Gagal, dana otomatis di-refund.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> CheckStatus(string orderCode, CancellationToken ct)
    {
        var existing = await mediator.Send(new GetOrderByCodeQuery(orderCode), ct);
        if (existing is null) return NotFound();

        if (existing.UserId.HasValue)
        {
            var isAdmin = User.IsInRole("Admin");
            var isOwner = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) && existing.UserId == uid;
            if (!isAdmin && !isOwner)
            {
                return Forbid();
            }
        }

        var order = await mediator.Send(new CheckOrderStatusCommand(orderCode), ct);
        return Ok(order);
    }

    private static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email)) return string.Empty;

        var at = email.IndexOf('@');
        if (at <= 1) return "***";
        return $"{email[0]}***{email[at..]}";
    }

    [Authorize]
    [HttpGet("my")]
    [ProducesResponseType<List<OrderDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<OrderDto>>> GetMyOrders(CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId))
        {
            return Unauthorized();
        }

        var orders = await mediator.Send(new GetOrdersQuery(userId), ct);
        return Ok(orders);
    }
}
