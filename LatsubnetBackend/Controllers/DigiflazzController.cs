using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting("Inquiry")]
public class DigiflazzController(IDigiflazzService digiflazzService, AppDbContext db) : ControllerBase
{
    public record InquiryPlnRequest(string CustomerNo);
    public record InquiryPostpaidRequest(Guid ProductId, string CustomerNo);

    [HttpPost("inquiry-pln")]
    [ProducesResponseType<DigiflazzPlnInquiryResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DigiflazzPlnInquiryResult>> InquiryPln([FromBody] InquiryPlnRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.CustomerNo))
        {
            return BadRequest(new { message = "Nomor pelanggan PLN wajib diisi." });
        }

        var result = await digiflazzService.InquiryPlnAsync(request.CustomerNo.Trim(), ct);
        return Ok(result);
    }

    [HttpPost("inquiry-postpaid")]
    [ProducesResponseType<DigiflazzPostpaidInquiryResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DigiflazzPostpaidInquiryResult>> InquiryPostpaid([FromBody] InquiryPostpaidRequest request, CancellationToken ct)
    {
        var product = await db.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId, ct);
        if (product is null)
        {
            return NotFound(new { message = "Produk tidak ditemukan." });
        }

        var refId = $"PPOB-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(1000, 9999)}";
        var result = await digiflazzService.InquirePostpaidAsync(product.BuyerSkuCode, request.CustomerNo.Trim(), refId, ct);
        return Ok(result);
    }
}
