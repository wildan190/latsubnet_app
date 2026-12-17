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
        string CustomerEmail,
        string? CustomerPhone,
        string PaymentMethod = "WALLET");

    [Authorize]
    [HttpPost]
    [EndpointSummary("Beli Produk PPOB Pakai Saldo Akun")]
    [EndpointDescription("Memotong Saldo Akun & stok secara atomik (DB Transaction), mencatat mutasi Debit, lalu meneruskan order ke Digiflazz. Jika Digiflazz gagal, dana otomatis di-refund ke Saldo Akun.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrderDto>> Create([FromBody] CreateOrderRequest request, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId))
        {
            return Unauthorized();
        }

        var order = await mediator.Send(new CreateOrderCommand(
            userId,
            request.ProductId,
            request.CustomerNo,
            request.CustomerEmail,
            request.CustomerPhone,
            request.PaymentMethod), ct);

        return CreatedAtAction(nameof(GetByCode), new { orderCode = order.OrderCode }, order);
    }

    [HttpGet("{orderCode}")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> GetByCode(string orderCode, CancellationToken ct)
    {
        var order = await mediator.Send(new GetOrderByCodeQuery(orderCode), ct);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpPost("{orderCode}/check-status")]
    [EndpointSummary("Cek Status Transaksi ke Digiflazz")]
    [EndpointDescription("Mengecek ulang status transaksi Prepaid maupun Pascabayar (status-pasca) ke Digiflazz. Jika status berubah Gagal, saldo otomatis di-refund ke Saldo Akun.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> CheckStatus(string orderCode, CancellationToken ct)
    {
        var order = await mediator.Send(new CheckOrderStatusCommand(orderCode), ct);
        return Ok(order);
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
