using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Products;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProductsController(IMediator mediator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<List<ProductDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ProductDto>>> GetAll(
        [FromQuery] string? category,
        [FromQuery] string? search,
        [FromQuery] bool includeInactive = false,
        CancellationToken ct = default)
    {
        var onlyActive = !includeInactive || !User.IsInRole("Admin");
        var products = await mediator.Send(new GetProductsQuery(category, search, onlyActive), ct);
        return Ok(products);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet("digiflazz-catalog")]
    [EndpointSummary("Cari Produk dari Katalog Digiflazz")]
    [EndpointDescription("Mengambil daftar SKU dari katalog Digiflazz (prepaid/pasca), di-cache di Redis (±30 menit) dan otomatis memakai data cache lama bila Digiflazz menolak (mis. limit pricelist).")]
    [ProducesResponseType<List<DigiflazzCatalogSearchItem>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<DigiflazzCatalogSearchItem>>> SearchDigiflazzCatalog(
        [FromQuery] string? search,
        [FromQuery] string cmd = "prepaid",
        CancellationToken ct = default)
    {
        var items = await mediator.Send(new SearchDigiflazzCatalogQuery(search, cmd), ct);
        return Ok(items);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductDto>> Create([FromBody] CreateProductCommand command, CancellationToken ct)
    {
        var created = await mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<ProductDto>> Update(Guid id, [FromBody] UpdateProductCommand command, CancellationToken ct)
    {
        var updated = await mediator.Send(command with { Id = id }, ct);
        return Ok(updated);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await mediator.Send(new DeleteProductCommand(id), ct);
        return deleted ? NoContent() : NotFound();
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("sync-digiflazz")]
    [EndpointSummary("Sinkronisasi Katalog & Stok dari Digiflazz")]
    [EndpointDescription("Menarik daftar harga Prepaid & Pascabayar dari Digiflazz, memperbarui harga modal/stok, dan membersihkan produk lama yang tidak tersedia.")]
    [ProducesResponseType<SyncProductsResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SyncProductsResult>> SyncDigiflazz([FromQuery] decimal markup = 1500m, CancellationToken ct = default)
    {
        var result = await mediator.Send(new SyncDigiflazzProductsCommand(markup), ct);
        return Ok(result);
    }

    public record ApplyMarginRequest(decimal MarkupAmount = 0m, decimal? MarkupPercent = null, string? Category = null);

    [Authorize(Roles = "Admin")]
    [HttpPost("apply-margin")]
    [EndpointSummary("Terapkan Margin Harga Jual Massal")]
    [EndpointDescription("Mengatur harga jual produk secara massal (nominal tetap atau persentase seperti 3%) untuk semua produk atau per kategori.")]
    [ProducesResponseType<object>(StatusCodes.Status200OK)]
    public async Task<IActionResult> ApplyMargin([FromBody] ApplyMarginRequest request, CancellationToken ct)
    {
        var updatedCount = await mediator.Send(new ApplyMarginCommand(request.MarkupAmount, request.MarkupPercent, request.Category), ct);
        return Ok(new { updatedCount });
    }
}
