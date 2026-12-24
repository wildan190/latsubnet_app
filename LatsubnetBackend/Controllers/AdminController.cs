using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Customers;
using LatsubnetBackend.Application.Features.Orders;
using LatsubnetBackend.Application.Features.Partner;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController(IMediator mediator, IDigiflazzService digiflazzService) : ControllerBase
{
    public record DepositRequest(decimal Amount, string Bank, string OwnerName);
    public record RefundOrderRequest(bool ForceManualMark = false, string? Note = null);
    public record IssuePartnerKeyRequest(string? Name);
    public record UpdatePartnerWebhookRequest(string? CallbackUrl);
    [HttpGet("orders")]
    [ProducesResponseType<List<OrderDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<OrderDto>>> GetAllOrders([FromQuery] string? status, CancellationToken ct)
    {
        var orders = await mediator.Send(new GetOrdersQuery(null, status), ct);
        return Ok(orders);
    }

    [HttpGet("customers")]
    [EndpointSummary("Daftar Pelanggan (Terdaftar & Guest)")]
    [EndpointDescription("Menghimpun pelanggan dari akun terdaftar (Buyer) dan riwayat order guest. Menampilkan status registrasi, pembelian terakhir, dan saldo akun.")]
    [ProducesResponseType<List<CustomerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<CustomerDto>>> GetCustomers(CancellationToken ct)
    {
        var customers = await mediator.Send(new GetCustomersQuery(), ct);
        return Ok(customers);
    }

    [HttpPost("orders/{orderCode}/refund")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> RefundOrder(string orderCode, [FromBody] RefundOrderRequest? request, CancellationToken ct)
    {
        var result = await mediator.Send(new RefundOrderCommand(
            orderCode,
            request?.ForceManualMark ?? false,
            request?.Note), ct);
        return Ok(result);
    }

    [HttpGet("digiflazz-balance")]
    [ProducesResponseType<DigiflazzBalanceResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DigiflazzBalanceResult>> GetDigiflazzBalance(CancellationToken ct)
    {
        var result = await mediator.Send(new GetDigiflazzBalanceQuery(), ct);
        return Ok(result);
    }

    [HttpGet("logs")]
    [ProducesResponseType<List<TransactionLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<TransactionLogDto>>> GetLogs([FromQuery] int limit = 100, CancellationToken ct = default)
    {
        var logs = await mediator.Send(new GetTransactionLogsQuery(limit), ct);
        return Ok(logs);
    }

    [HttpPost("digiflazz-deposit")]
    [ProducesResponseType<DigiflazzDepositResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<DigiflazzDepositResult>> RequestDeposit([FromBody] DepositRequest request, CancellationToken ct)
    {
        if (request.Amount < 10_000)
        {
            return BadRequest(new { message = "Minimal nominal deposit Rp 10.000." });
        }

        var result = await digiflazzService.RequestDepositAsync(request.Amount, request.Bank, request.OwnerName, ct);
        return Ok(result);
    }

    [HttpGet("partners")]
    [EndpointSummary("Daftar Akun Partner Open API")]
    [ProducesResponseType<List<PartnerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<PartnerDto>>> GetPartners(CancellationToken ct)
        => Ok(await mediator.Send(new GetPartnersQuery(), ct));

    [HttpPost("partners")]
    [EndpointSummary("Onboard Partner Baru + API Key Pertama")]
    [EndpointDescription("Membuat akun partner (Role \"Partner\") dan menerbitkan API Key pertamanya. Key asli hanya ditampilkan sekali.")]
    [ProducesResponseType<PartnerAccountDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<PartnerAccountDto>> CreatePartner([FromBody] CreatePartnerAccountCommand request, CancellationToken ct)
    {
        var result = await mediator.Send(request, ct);
        return CreatedAtAction(nameof(GetPartners), null, result);
    }

    [HttpPost("partners/{userId:guid}/keys")]
    [EndpointSummary("Terbitkan API Key Baru untuk Partner")]
    [ProducesResponseType<CreateApiKeyResponseDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<CreateApiKeyResponseDto>> IssuePartnerKey(Guid userId, [FromBody] IssuePartnerKeyRequest? request, CancellationToken ct)
    {
        var result = await mediator.Send(new IssuePartnerApiKeyCommand(userId, request?.Name), ct);
        return CreatedAtAction(nameof(GetPartners), null, result);
    }

    [HttpGet("api-logs")]
    [EndpointSummary("Riwayat Transaksi API Partner")]
    [EndpointDescription("Menampilkan log setiap request ke Open API partner (/api/v1/open/* dan /api/v2/open/*) beserta status, latency, dan IP.")]
    [ProducesResponseType<List<ApiRequestLogDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<ApiRequestLogDto>>> GetApiLogs([FromQuery] int limit = 100, CancellationToken ct = default)
        => Ok(await mediator.Send(new GetApiRequestLogsQuery(limit), ct));

    [HttpPut("partners/{userId:guid}/webhook")]
    [EndpointSummary("Atur URL Webhook Callback Partner")]
    [EndpointDescription("Menyetel CallbackUrl partner untuk menerima callback status order (Success/Failed). Kirim CallbackUrl kosong untuk menonaktifkan. Secret HMAC dibuat otomatis.")]
    [ProducesResponseType<PartnerWebhookConfigDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<PartnerWebhookConfigDto>> SetPartnerWebhook(Guid userId, [FromBody] UpdatePartnerWebhookRequest? request, CancellationToken ct)
        => Ok(await mediator.Send(new UpdatePartnerWebhookCommand(userId, request?.CallbackUrl), ct));
}
