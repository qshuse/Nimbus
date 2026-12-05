using Microsoft.AspNetCore.Authorization;
using Nimbus.Domain.Enums;

namespace Nimbus.API.Authorization;

public sealed class RequirePermissionAttribute : AuthorizeAttribute
{
    public const string PolicyPrefix = "Permission:";

    public RequirePermissionAttribute(PermissionFunction function, PermissionAction action)
        => Policy = $"{PolicyPrefix}{function}:{action}";
}
