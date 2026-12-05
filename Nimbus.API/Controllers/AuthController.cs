using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nimbus.Domain.Common;
using Nimbus.Domain.Dtos.Auth;
using Nimbus.Domain.Exceptions;
using Nimbus.Domain.Constants;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class AuthController(IAuthService authService) : ControllerBase
{
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(User.FindFirstValue(JwtRegisteredClaimNames.Sub), out var userId))
            throw new AppException(ReturnCodes.Unauthorized);
        return Ok(ApiResponse<CurrentUserResponse>.Success(await authService.GetCurrentUserAsync(userId, cancellationToken)));
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<LoginResponse>.Success(await authService.LoginAsync(request, cancellationToken)));

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var tokenId = User.FindFirstValue(JwtRegisteredClaimNames.Jti);
        var expiryValue = User.FindFirstValue(JwtRegisteredClaimNames.Exp);
        if (string.IsNullOrWhiteSpace(tokenId) || !long.TryParse(expiryValue, out var expiry))
            throw new AppException(ReturnCodes.Unauthorized);

        await authService.RevokeAsync(tokenId, DateTimeOffset.FromUnixTimeSeconds(expiry).UtcDateTime, cancellationToken);
        return Ok(ApiResponse<bool>.Success(true));
    }
}
