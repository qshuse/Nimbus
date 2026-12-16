using Microsoft.AspNetCore.Mvc;
using Nimbus.Domain.Enums;

namespace Nimbus.API.Authorization;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequirePermissionAttribute : TypeFilterAttribute<RequirePermissionFilter>
{
    public RequirePermissionAttribute(PermissionFunction function, PermissionAction action)
    {
        Arguments = [function, action];
    }
}
