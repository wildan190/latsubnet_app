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
public class AdminController(IMediator mediator) : ControllerBase
{
    [HttpGet("orders")]
    [ProducesResponseType<List<OrderDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<OrderDto>>> GetAllOrders([FromQuery] string? status, CancellationToken ct)
    {
        var orders = await mediator.Send(new GetOrdersQuery(null, status), ct);
        return Ok(orders);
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
}
