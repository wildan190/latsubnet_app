using System.Security.Claims;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Vouchers;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VouchersController(IMediator mediator) : ControllerBase
{
    public record ValidateVoucherRequest(string Code, decimal Amount);

    [Authorize(Roles = "Admin")]
    [HttpGet]
    [ProducesResponseType<List<VoucherDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<VoucherDto>>> GetAll(CancellationToken ct)
    {
        var vouchers = await mediator.Send(new GetVouchersQuery(), ct);
        return Ok(vouchers);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [EndpointSummary("Buat Kode Voucher Diskon")]
    [ProducesResponseType<VoucherDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<VoucherDto>> Create([FromBody] CreateVoucherCommand command, CancellationToken ct)
    {
        var created = await mediator.Send(command, ct);
        return CreatedAtAction(nameof(GetAll), new { id = created.Id }, created);
    }

    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    [ProducesResponseType<VoucherDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<VoucherDto>> Update(Guid id, [FromBody] UpdateVoucherCommand command, CancellationToken ct)
    {
        var updated = await mediator.Send(command with { Id = id }, ct);
        return Ok(updated);
    }

    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var deleted = await mediator.Send(new DeleteVoucherCommand(id), ct);
        return deleted ? NoContent() : NotFound();
    }

    [Authorize]
    [HttpPost("validate")]
    [EndpointSummary("Validasi Kode Voucher untuk Pembayaran Saldo")]
    [EndpointDescription("Memeriksa kelayakan voucher dan menghitung potongan harga. Voucher hanya berlaku untuk pembayaran Saldo Akun (WALLET).")]
    [ProducesResponseType<VoucherValidationDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<VoucherValidationDto>> Validate([FromBody] ValidateVoucherRequest request, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId))
        {
            return Unauthorized();
        }

        var result = await mediator.Send(new ValidateVoucherQuery(userId, request.Code, request.Amount), ct);
        return Ok(result);
    }
}
