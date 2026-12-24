using System.Security.Claims;
using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Orders;
using LatsubnetBackend.Application.Features.Partner;
using LatsubnetBackend.Application.Features.Products;
using LatsubnetBackend.Infrastructure.Persistence;
using LatsubnetBackend.Infrastructure.Security;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Controllers;

/// <summary>
/// Open API v2 — versi khusus partner (aplikasi client yang punya user & saldo sendiri).
/// Autentikasi memakai header <c>X-Api-Key</c>. Endpoint v1 tetap tersedia; v2 menambah
/// pencarian order via RefId partner, mode sandbox (<c>testing: true</c>), dan info test case.
/// </summary>
[ApiController]
[Route("api/v2/open")]
[Authorize(AuthenticationSchemes = ApiKeyAuthenticationHandler.SchemeName)]
[EnableRateLimiting("OpenApi")]
[Tags("Open API v2 (Partner)")]
public class OpenApiV2Controller(
    IMediator mediator,
    IDigiflazzService digiflazzService,
    AppDbContext db) : ControllerBase
{
    public record OpenBalanceResponse(Guid UserId, string? Email, string FullName, decimal Balance);
    public record OpenProductsPageResponse(int Page, int PageSize, int TotalItems, List<PartnerProductDto> Items);
    public record OpenInquiryPlnRequest(string CustomerNo);
    public record OpenInquiryPostpaidRequest(string Sku, string CustomerNo);
    public record OpenCreateOrderRequest(
        string Sku,
        string CustomerNo,
        string? RefId = null,
        string? CustomerEmail = null,
        string? CustomerPhone = null,
        bool Testing = false);
    public record SandboxExample(string Sku, string CustomerNo, string ExpectedStatus, string Note);
    public record SandboxInfoResponse(string Mode, string Note, List<SandboxScenario> Rules, List<SandboxExample> Examples);

    [HttpGet("balance")]
    [EndpointSummary("v2: Cek Akun Partner")]
    [EndpointDescription("Mengembalikan identitas & saldo akun partner yang sedang terautentikasi.")]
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
    [EndpointSummary("v2: Daftar Produk & Harga")]
    [EndpointDescription("Katalog produk PPOB aktif lengkap dengan SKU dan harga jual (tanpa harga modal). Mendukung filter category, search, dan pagination.")]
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
        var items = all
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .Select(p => new PartnerProductDto(
                p.BuyerSkuCode,
                p.Name,
                p.Category,
                p.Brand,
                p.Type,
                p.SellingPrice,
                p.IsActive,
                p.UnlimitedStock,
                p.Stock,
                p.Multi,
                p.Description,
                p.InputHint,
                p.InputPattern,
                p.IsGlobal,
                p.UpdatedAt))
            .ToList();

        return Ok(new OpenProductsPageResponse(safePage, safeSize, all.Count, items));
    }

    [HttpPost("inquiry-pln")]
    [EndpointSummary("v2: Validasi ID Pelanggan PLN")]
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
    [EndpointSummary("v2: Cek Tagihan Pascabayar")]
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
    [EndpointSummary("v2: Buat Transaksi PPOB")]
    [EndpointDescription("Membuat transaksi PPOB. Partner (Role \"Partner\") tidak ditagih oleh platform dan dapat memakai nomor WhatsApp akun partner; Buyer wajib mengirim nomor WhatsApp Indonesia dan email bersifat opsional. Kirim RefId untuk idempotency (retry tidak dobel). Set testing=true untuk uji coba tanpa transaksi nyata (status ditentukan digit terakhir CustomerNo).")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrderDto>> CreateOrder([FromBody] OpenCreateOrderRequest request, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var emailClaim = User.FindFirstValue(ClaimTypes.Email);
        var role = User.FindFirstValue(ClaimTypes.Role) ?? string.Empty;
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var sku = request.Sku.Trim().ToUpperInvariant();

        // Jalur partner: fulfil + log saja, tanpa saldo/tagihan di sisi kita.
        if (string.Equals(role, "Partner", StringComparison.OrdinalIgnoreCase))
        {
            Guid? apiKeyId = Guid.TryParse(User.FindFirstValue("api_key_id"), out var kid) ? kid : null;

            var partnerOrder = await mediator.Send(new CreatePartnerOrderCommand(
                userId,
                apiKeyId,
                request.RefId,
                sku,
                request.CustomerNo,
                request.CustomerEmail,
                request.CustomerPhone,
                request.Testing), ct);

            return CreatedAtAction(nameof(GetOrder), new { refId = partnerOrder.PartnerRefId ?? partnerOrder.OrderCode }, partnerOrder);
        }

        // Jalur non-partner (Buyer dengan API key): tetap memakai Saldo Akun seperti sebelumnya.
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

        return CreatedAtAction(nameof(GetOrder), new { refId = order.OrderCode }, order);
    }

    [HttpGet("orders/{refId}")]
    [EndpointSummary("v2: Cek Status Order (via RefId atau OrderCode)")]
    [EndpointDescription("Mencari order partner memakai RefId yang partner kirim saat order, atau memakai OrderCode internal.")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> GetOrder(string refId, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return Unauthorized();

        var order = await mediator.Send(new GetPartnerOrderQuery(userId, refId), ct);
        if (order is null || order.UserId != userId)
        {
            return NotFound();
        }

        return Ok(order);
    }

    [HttpPost("orders/{orderCode}/check-status")]
    [EndpointSummary("v2: Re-sync Status Transaksi ke Digiflazz")]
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

    [HttpGet("sandbox/test-cases")]
    [EndpointSummary("v2: Info Test Case Sandbox")]
    [EndpointDescription("Petunjuk uji coba integrasi tanpa uang nyata. Kirim testing=true pada POST /orders; status hasil ditentukan digit terakhir CustomerNo.")]
    [ProducesResponseType<SandboxInfoResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SandboxInfoResponse>> GetSandboxTestCases(CancellationToken ct)
    {
        var sampleSku = await db.Products.AsNoTracking()
            .Where(p => p.IsActive && p.Type != "Pascabayar")
            .OrderBy(p => p.BuyerSkuCode)
            .Select(p => p.BuyerSkuCode)
            .FirstOrDefaultAsync(ct) ?? "SEMUA-SKU-AKTIF";

        var examples = new List<SandboxExample>
        {
            new(sampleSku, "081234567890", "Success", "Diakhiri 0 => Sukses."),
            new(sampleSku, "081234567892", "Failed", "Diakhiri 2 => Gagal (stok dikembalikan)."),
            new(sampleSku, "081234567893", "Pending", "Diakhiri 3 => Pending.")
        };

        return Ok(new SandboxInfoResponse(
            "sandbox",
            PartnerSandboxSimulator.RuleNote,
            PartnerSandboxSimulator.Scenarios.ToList(),
            examples));
    }
}
