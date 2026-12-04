using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Nimbus.Domain.Dtos.Auth;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Exceptions;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Settings;
using Nimbus.Infrastructure.Data;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.Infrastructure.Services;

public sealed class AuthService(
    IApplicationDbContext context,
    IPasswordHasher<ApplicationUser> passwordHasher,
    IOptions<JwtSettings> jwtOptions,
    IAuthorizationPermissionService permissionService) : IAuthService
{
    public async Task<CurrentUserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await context.Set<ApplicationUser>().SingleOrDefaultAsync(x => x.Id == userId && x.IsActive, cancellationToken)
            ?? throw new AppException(ReturnCodes.Unauthorized);
        return new CurrentUserResponse(user.Id, user.Username, await permissionService.GetPermissionsAsync(user.Id, cancellationToken));
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var username = request.Username.Trim();
        var user = await context.Set<ApplicationUser>()
            .SingleOrDefaultAsync(x => x.Username == username, cancellationToken);

        if (user is null || !user.IsActive || passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password) == PasswordVerificationResult.Failed)
            throw new AppException(ReturnCodes.InvalidCredentials);

        var settings = jwtOptions.Value;
        var now = DateTime.UtcNow;
        var expires = now.AddMinutes(settings.ExpiryMinutes);
        var tokenId = Guid.CreateVersion7().ToString();
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, tokenId),
            new Claim(ClaimTypes.Name, user.Username),
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SecretKey));
        var token = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expires, user.Username);
    }

    public Task RevokeAsync(string tokenId, DateTime expiresAtUtc, CancellationToken cancellationToken = default)
        => permissionService.RevokeAsync(tokenId, expiresAtUtc, cancellationToken);
}
