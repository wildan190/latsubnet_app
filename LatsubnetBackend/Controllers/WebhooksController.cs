using System.Text.Json;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Orders;
using LatsubnetBackend.Application.Features.Wallet;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class WebhooksController(IMediator mediator, IConfiguration configuration) : ControllerBase
{
    public record MidtransNotificationPayload(
        string order_id,
        string transaction_status,
        string status_code,
        string gross_amount,
        string signature_key,
        string? fraud_status);

    public record DigiflazzWebhookData(
        string ref_id,
        string customer_no,
        string buyer_sku_code,
        string status,
        string message,
        string? sn);

    public record DigiflazzWebhookPayload(DigiflazzWebhookData data);

    public record SimulatePaymentRequest(string OrderCode, string Status = "settlement");
    public record SimulateDigiflazzRequest(string OrderCode, string Status = "Sukses", string? Sn = null);

    /// <summary>
    /// Embedded Payment Notification & Webhook URLs for website display and Midtrans/Digiflazz configuration.
    /// </summary>
    [HttpGet("config")]
    [ProducesResponseType<WebhookConfigDto>(StatusCodes.Status200OK)]
    public ActionResult<WebhookConfigDto> GetWebhookConfig()
    {
        var requestBase = $"{Request.Scheme}://{Request.Host}";
        var configuredBase = configuration["App:PublicBaseUrl"];
        var publicBase = string.IsNullOrWhiteSpace(configuredBase) ? requestBase : configuredBase.TrimEnd('/');

        return Ok(new WebhookConfigDto(
            publicBase,
            $"{publicBase}/api/webhooks/midtrans",
            $"{publicBase}/api/webhooks/digiflazz",
            configuration["Midtrans:ClientKey"] ?? "",
            bool.TryParse(configuration["Midtrans:UseSandboxSimulator"], out var mSim) && mSim,
            bool.TryParse(configuration["Digiflazz:UseSandboxSimulator"], out var dSim) && dSim,
            bool.TryParse(configuration["Midtrans:IsProduction"], out var mProd) && mProd));
    }

    [HttpPost("midtrans")]
    [EndpointSummary("Webhook Notifikasi Midtrans (Top-Up Saldo)")]
    [EndpointDescription("Menerima callback Midtrans untuk TOPUP-... (mengkredit Saldo Akun secara atomik) maupun order PPOB.")]
    public async Task<IActionResult> MidtransNotification(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var raw = await reader.ReadToEndAsync(ct);

        var payload = JsonSerializer.Deserialize<MidtransNotificationPayload>(raw, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (payload is null || string.IsNullOrWhiteSpace(payload.order_id))
        {
            return BadRequest("Payload Midtrans tidak valid.");
        }

        if (payload.order_id.StartsWith("TOPUP-", StringComparison.OrdinalIgnoreCase))
        {
            var topupResult = await mediator.Send(new ProcessTopUpNotificationCommand(
                payload.order_id,
                payload.transaction_status,
                payload.status_code,
                payload.gross_amount,
                payload.signature_key,
                payload.fraud_status), ct);

            return Ok(topupResult);
        }

        var result = await mediator.Send(new ProcessMidtransNotificationCommand(
            payload.order_id,
            payload.transaction_status,
            payload.status_code,
            payload.gross_amount,
            payload.signature_key,
            payload.fraud_status,
            raw), ct);

        return Ok(result);
    }

    [HttpPost("digiflazz")]
    [HttpPost("/payload")]
    [EndpointSummary("Webhook Callback Digiflazz")]
    [EndpointDescription("Menerima callback status Sukses/Gagal dari Digiflazz (verifikasi X-Hub-Signature HMAC-SHA1). Jika Gagal, dana otomatis di-refund ke Saldo Akun.")]
    public async Task<IActionResult> DigiflazzWebhook(CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body);
        var raw = await reader.ReadToEndAsync(ct);
        var signature = Request.Headers["X-Hub-Signature"].FirstOrDefault();

        var payload = JsonSerializer.Deserialize<DigiflazzWebhookPayload>(raw, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        if (payload?.data is null || string.IsNullOrWhiteSpace(payload.data.ref_id))
        {
            return BadRequest("Payload Digiflazz tidak valid.");
        }

        var result = await mediator.Send(new ProcessDigiflazzWebhookCommand(
            payload.data.ref_id,
            payload.data.status,
            payload.data.sn,
            payload.data.message,
            signature,
            raw), ct);

        return Ok(result);
    }

    /// <summary>
    /// Dummy payment simulator for testing without real funds (only active when UseSandboxSimulator=true).
    /// </summary>
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
    [HttpPost("simulate/midtrans")]
    public async Task<IActionResult> SimulateMidtrans([FromBody] SimulatePaymentRequest request, CancellationToken ct)
    {
        if (!bool.TryParse(configuration["Midtrans:UseSandboxSimulator"], out var simEnabled) || !simEnabled)
        {
            return Forbid();
        }
        if (request.OrderCode.StartsWith("TOPUP-", StringComparison.OrdinalIgnoreCase))
        {
            var topupResult = await mediator.Send(new ProcessTopUpNotificationCommand(
                request.OrderCode,
                request.Status,
                "200",
                "0",
                "SIMULATOR",
                "accept"), ct);

            return Ok(topupResult);
        }

        var order = await mediator.Send(new GetOrderByCodeQuery(request.OrderCode), ct);
        if (order is null) return NotFound("Order tidak ditemukan.");

        var raw = JsonSerializer.Serialize(new
        {
            order_id = order.OrderCode,
            transaction_status = request.Status,
            status_code = "200",
            gross_amount = ((long)order.Amount).ToString(),
            signature_key = "SIMULATOR",
            fraud_status = "accept"
        });

        var result = await mediator.Send(new ProcessMidtransNotificationCommand(
            order.OrderCode,
            request.Status,
            "200",
            ((long)order.Amount).ToString(),
            "SIMULATOR",
            "accept",
            raw), ct);

        return Ok(result);
    }

    /// <summary>
    /// Dummy Digiflazz callback simulator for testing order completion.
    /// </summary>
    [Microsoft.AspNetCore.Authorization.Authorize(Roles = "Admin")]
    [HttpPost("simulate/digiflazz")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OrderDto>> SimulateDigiflazz([FromBody] SimulateDigiflazzRequest request, CancellationToken ct)
    {
        if (!bool.TryParse(configuration["Digiflazz:UseSandboxSimulator"], out var simEnabled) || !simEnabled)
        {
            return Forbid();
        }
        var sn = request.Sn ?? $"SN-OK-{DateTime.UtcNow:yyyyMMddHHmmss}";
        var raw = JsonSerializer.Serialize(new
        {
            data = new
            {
                ref_id = request.OrderCode,
                status = request.Status,
                sn,
                message = request.Status == "Sukses" ? "Transaksi Sukses (Simulator)" : "Transaksi Gagal (Simulator)"
            }
        });

        var result = await mediator.Send(new ProcessDigiflazzWebhookCommand(
            request.OrderCode,
            request.Status,
            sn,
            request.Status == "Sukses" ? "Transaksi Sukses (Simulator)" : "Transaksi Gagal (Simulator)",
            null,
            raw), ct);

        return Ok(result);
    }
}
