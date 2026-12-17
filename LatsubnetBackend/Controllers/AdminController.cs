using LatsubnetBackend.Application.Common.Interfaces;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Orders;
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
    [HttpGet("orders")]
    [ProducesResponseType<List<OrderDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<OrderDto>>> GetAllOrders([FromQuery] string? status, CancellationToken ct)
    {
        var orders = await mediator.Send(new GetOrdersQuery(null, status), ct);
        return Ok(orders);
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
}
