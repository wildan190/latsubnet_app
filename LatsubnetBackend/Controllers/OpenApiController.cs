using System.Security.Claims;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Orders;
using LatsubnetBackend.Application.Features.Products;
using LatsubnetBackend.Infrastructure.Persistence;
using LatsubnetBackend.Infrastructure.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/v1/open")]
[Authorize(AuthenticationSchemes = ApiKeyAuthenticationHandler.SchemeName)]
[EnableRateLimiting("OpenApi")]
[Tags("Open API v1 (Partner Integration)")]
public class OpenApiController(
    IMediator mediator,
    IDigiflazzService digiflazzService,
    AppDbContext db) : ControllerBase
{
    public record OpenBalanceResponse(Guid UserId, string Email, string FullName, decimal Balance);
    public record OpenProductsPageResponse(int Page, int PageSize, int TotalItems, List<ProductDto> Items);
    public record OpenInquiryPlnRequest(string CustomerNo);
    public record OpenInquiryPostpaidRequest(string Sku, string CustomerNo);
    public record OpenCreateOrderRequest(
        string Sku,
        string CustomerNo,
        string? CustomerEmail = null,
        string? CustomerPhone = null);

    [HttpGet("balance")]
    [EndpointSummary("Open API: Cek Saldo Partner")]
    [EndpointDescription("Mengembalikan saldo akun partner yang akan dipakai untuk transaksi melalui Open API.")]
    [ProducesResponseType<OpenBalanceResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OpenBalanceResponse>> GetBalance(CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new OpenBalanceResponse(u.Id, u.Email, u.FullName, u.Balance))
            .FirstOrDefaultAsync(ct);

        return user is null ? Unauthorized() : Ok(user);
    }

    [HttpGet("products")]
    [EndpointSummary("Open API: Daftar Produk & Harga")]
    [EndpointDescription("Mengambil katalog produk PPOB aktif lengkap dengan SKU, harga jual, dan stok. Mendukung filter category, search, dan pagination.")]
    [ProducesResponseType<OpenProductsPageResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OpenProductsPageResponse>> GetProducts(
        [FromQuery] string? category,
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        var all = await mediator.Send(new GetProductsQuery(category, search, OnlyActive: true), ct);
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 200);
        var items = all.Skip((safePage - 1) * safeSize).Take(safeSize).ToList();

        return Ok(new OpenProductsPageResponse(safePage, safeSize, all.Count, items));
    }

    [HttpPost("inquiry-pln")]
    [EndpointSummary("Open API: Validasi ID Pelanggan PLN")]
    [ProducesResponseType<DigiflazzPlnInquiryResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DigiflazzPlnInquiryResult>> InquiryPln([FromBody] OpenInquiryPlnRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerNo))
        {
            return BadRequest(new { message = "CustomerNo wajib diisi." });
        }

        var result = await digiflazzService.InquiryPlnAsync(request.CustomerNo.Trim(), ct);
        return Ok(result);
    }

    [HttpPost("inquiry-postpaid")]
    [EndpointSummary("Open API: Cek Tagihan Pascabayar")]
    [ProducesResponseType<DigiflazzPostpaidInquiryResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DigiflazzPostpaidInquiryResult>> InquiryPostpaid([FromBody] OpenInquiryPostpaidRequest request, CancellationToken ct)
    {
        var sku = request.Sku.Trim().ToUpperInvariant();
        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.BuyerSkuCode == sku && p.IsActive, ct);
        if (product is null)
        {
            return NotFound(new { message = $"SKU {sku} tidak ditemukan atau nonaktif." });
        }

        var refId = $"INQ-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        var result = await digiflazzService.InquirePostpaidAsync(product.BuyerSkuCode, request.CustomerNo.Trim(), refId, ct);
        return Ok(result);
    }

    [HttpPost("orders")]
    [EndpointSummary("Open API: Buat Transaksi PPOB")]
    [EndpointDescription("Membuat transaksi pembelian produk PPOB memakai SKU dan Saldo Akun Partner (DB Transaction + auto-refund ke saldo jika gagal di Digiflazz).")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrderDto>> CreateOrder([FromBody] OpenCreateOrderRequest request, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var emailClaim = User.FindFirstValue(ClaimTypes.Email);
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var sku = request.Sku.Trim().ToUpperInvariant();
        var product = await db.Products.AsNoTracking()
            .FirstOrDefaultAsync(p => p.BuyerSkuCode == sku, ct);
        if (product is null)
        {
            return NotFound(new { message = $"Produk dengan SKU '{sku}' tidak ditemukan." });
        }

        var order = await mediator.Send(new CreateOrderCommand(
            userId,
            product.Id,
            request.CustomerNo,
            string.IsNullOrWhiteSpace(request.CustomerEmail) ? (emailClaim ?? "partner@latsubnet.id") : request.CustomerEmail,
            request.CustomerPhone,
            "WALLET"), ct);

        return CreatedAtAction(nameof(GetOrder), new { orderCode = order.OrderCode }, order);
    }

    [HttpGet("orders/{orderCode}")]
    [EndpointSummary("Open API: Cek Status Order Partner")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> GetOrder(string orderCode, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var order = await mediator.Send(new GetOrderByCodeQuery(orderCode), ct);
        if (order is null || order.UserId != userId)
        {
            return NotFound();
        }

        return Ok(order);
    }

    [HttpPost("orders/{orderCode}/check-status")]
    [EndpointSummary("Open API: Re-sync Status Transaksi ke Digiflazz")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> CheckStatus(string orderCode, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var existing = await mediator.Send(new GetOrderByCodeQuery(orderCode), ct);
        if (existing is null || existing.UserId != userId)
        {
            return NotFound();
        }

        var order = await mediator.Send(new CheckOrderStatusCommand(orderCode), ct);
        return Ok(order);
    }
}
