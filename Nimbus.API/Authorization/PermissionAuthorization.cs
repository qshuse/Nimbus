using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Nimbus.Domain.Enums;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.API.Authorization;

public sealed record PermissionRequirement(PermissionFunction Function, PermissionAction Action) : IAuthorizationRequirement;

public sealed class PermissionPolicyProvider(IOptions<AuthorizationOptions> options) : DefaultAuthorizationPolicyProvider(options)
{
    public override Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (!policyName.StartsWith(RequirePermissionAttribute.PolicyPrefix, StringComparison.Ordinal))
            return base.GetPolicyAsync(policyName);

        var values = policyName[RequirePermissionAttribute.PolicyPrefix.Length..].Split(':', 2);
        if (values.Length != 2 || !Enum.TryParse<PermissionFunction>(values[0], out var function) ||
            !Enum.TryParse<PermissionAction>(values[1], out var action))
            return Task.FromResult<AuthorizationPolicy?>(null);

        var policy = new AuthorizationPolicyBuilder()
            .RequireAuthenticatedUser()
            .AddRequirements(new PermissionRequirement(function, action))
            .Build();
        return Task.FromResult<AuthorizationPolicy?>(policy);
    }
}

public sealed class PermissionAuthorizationHandler(IAuthorizationPermissionService permissions)
    : AuthorizationHandler<PermissionRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        var userIdValue = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        if (Guid.TryParse(userIdValue, out var userId) &&
            await permissions.HasPermissionAsync(userId, requirement.Function, requirement.Action))
            context.Succeed(requirement);
    }
}
