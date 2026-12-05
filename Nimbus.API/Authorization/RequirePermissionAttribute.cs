using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.IdentityModel.Tokens;
using Nimbus.Domain.Common;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Enums;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.API.Authorization;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequirePermissionAttribute(PermissionFunction function, PermissionAction action)
    : Attribute, IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var httpContext = context.HttpContext;
        var user = httpContext.User;
        if (!user.Identities.Any(identity => identity.IsAuthenticated))
        {
            var authentication = await httpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme);
            var returnCode = authentication.Failure is SecurityTokenExpiredException
                ? ReturnCodes.TokenExpired
                : ReturnCodes.Unauthorized;

            httpContext.Response.Headers.WWWAuthenticate = JwtBearerDefaults.AuthenticationScheme;
            context.Result = CreateErrorResult(returnCode);
            return;
        }

        var userIdValue = user.FindFirstValue(ClaimTypes.NameIdentifier) ?? user.FindFirstValue("sub");
        if (!Guid.TryParse(userIdValue, out var userId))
        {
            context.Result = CreateErrorResult(ReturnCodes.Forbidden);
            return;
        }

        var permissions = httpContext.RequestServices.GetRequiredService<IAuthorizationPermissionService>();
        if (!await permissions.HasPermissionAsync(userId, function, action, httpContext.RequestAborted))
            context.Result = CreateErrorResult(ReturnCodes.Forbidden);
    }

    private static ObjectResult CreateErrorResult(ReturnCode returnCode)
    {
        var error = new ErrorDetail(returnCode.ErrorCode, returnCode.Message);
        return new ObjectResult(ApiResponse<object>.Failure(error, returnCode.HttpCode))
        {
            StatusCode = returnCode.HttpCode,
        };
    }
}
