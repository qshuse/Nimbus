using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Nimbus.Domain.Enums;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.API.Authorization;

public sealed class RequirePermissionFilter(
    PermissionFunction function,
    PermissionAction action,
    IAuthorizationPermissionService permissions) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var httpContext = context.HttpContext;
        var user = httpContext.User;
        if (!user.Identities.Any(identity => identity.IsAuthenticated))
        {
            context.Result = new ChallengeResult(JwtBearerDefaults.AuthenticationScheme);
            return;
        }

        var userIdValue = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        if (!Guid.TryParse(userIdValue, out var userId) ||
            !await permissions.HasPermissionAsync(userId, function, action, httpContext.RequestAborted))
        {
            context.Result = new ForbidResult(JwtBearerDefaults.AuthenticationScheme);
        }
    }
}
