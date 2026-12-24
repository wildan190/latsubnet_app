using System.Security.Claims;
using LatsubnetBackend.Application.DTOs;
using LatsubnetBackend.Application.Features.Auth;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LatsubnetBackend.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController(IMediator mediator) : ControllerBase
{
    public record AdminLoginRequest(string Email, string Password);
    public record SendOtpRequest(string PhoneNumber, string Mode, string? FullName = null);
    public record VerifyOtpRequest(Guid ChallengeId, string Code);

    [HttpPost("admin/login")]
    [EnableRateLimiting("Auth")]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponseDto>> LoginAdmin([FromBody] AdminLoginRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new AdminPasswordLoginCommand(request.Email, request.Password), ct);
        return Ok(result);
    }

    [HttpPost("otp/send")]
    [EnableRateLimiting("OtpSend")]
    [ProducesResponseType<OtpChallengeDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<OtpChallengeDto>> SendOtp([FromBody] SendOtpRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(
            new RequestOtpCommand(request.PhoneNumber, request.Mode, request.FullName),
            ct);
        return Ok(result);
    }

    [HttpPost("otp/verify")]
    [EnableRateLimiting("OtpVerify")]
    [ProducesResponseType<AuthResponseDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResponseDto>> VerifyOtp([FromBody] VerifyOtpRequest request, CancellationToken ct)
    {
        var result = await mediator.Send(new VerifyOtpCommand(request.ChallengeId, request.Code), ct);
        return Ok(result);
    }

    [Authorize]
    [HttpGet("me")]
    [EnableRateLimiting("Auth")]
    [ProducesResponseType<UserDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId))
        {
            return Unauthorized();
        }

        var user = await mediator.Send(new GetCurrentUserQuery(userId), ct);
        return user is null ? NotFound() : Ok(user);
    }
}
