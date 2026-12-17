using System.Security.Claims;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Wallet;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class WalletController(IMediator mediator) : ControllerBase
{
    public record TopUpRequest(decimal Amount, string PaymentMethod = "QRIS");

    [HttpGet]
    [EndpointSummary("Lihat Saldo & Mutasi Wallet")]
    [EndpointDescription("Mengambil saldo akun user yang sedang login beserta 50 riwayat mutasi terakhir (TopUp, Debit, Refund).")]
    [ProducesResponseType<WalletSummaryDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<WalletSummaryDto>> GetWallet(CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId))
        {
            return Unauthorized();
        }

        var summary = await mediator.Send(new GetWalletQuery(userId), ct);
        return Ok(summary);
    }

    [HttpPost("topup")]
    [EndpointSummary("Buat Tagihan Top-Up Saldo (Midtrans Snap)")]
    [EndpointDescription("Membuat transaksi Top-Up saldo minimal Rp 10.000 via Midtrans Snap (kode referensi TOPUP-...). Saldo bertambah otomatis setelah webhook Midtrans settlement.")]
    [ProducesResponseType<WalletTransactionDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<WalletTransactionDto>> CreateTopUp([FromBody] TopUpRequest request, CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId))
        {
            return Unauthorized();
        }

        var result = await mediator.Send(new CreateTopUpCommand(userId, request.Amount, request.PaymentMethod), ct);
        return Ok(result);
    }
}
