using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nimbus.API.Authorization;
using Nimbus.Domain.Common;
using Nimbus.Domain.Dtos.Auth;
using Nimbus.Domain.Enums;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.API.Controllers;

[ApiController]
[Route("api")]
public sealed class UsersController(IUserService userService) : ControllerBase
{
    /// <summary>Creates the first administrator; this endpoint is disabled as soon as any user exists.</summary>
    [AllowAnonymous]
    [HttpPost("users/bootstrap-admin")]
    public async Task<IActionResult> BootstrapAdmin([FromBody] BootstrapAdminRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created,
            ApiResponse<ManagedUserDto>.Success(await userService.BootstrapAdminAsync(request, cancellationToken), StatusCodes.Status201Created));

    [RequirePermission(PermissionFunction.Users, PermissionAction.Manage)]
    [HttpGet("users")]
    public async Task<IActionResult> GetUsers(CancellationToken cancellationToken)
        => Ok(ApiResponse<IReadOnlyList<ManagedUserDto>>.Success(await userService.GetUsersAsync(cancellationToken)));

    [RequirePermission(PermissionFunction.Users, PermissionAction.Manage)]
    [HttpPost("users")]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created,
            ApiResponse<ManagedUserDto>.Success(await userService.CreateUserAsync(request, cancellationToken), StatusCodes.Status201Created));

    [RequirePermission(PermissionFunction.Users, PermissionAction.Manage)]
    [HttpPut("users/{userId:guid}/roles")]
    public async Task<IActionResult> ReplaceUserRoles(Guid userId, [FromBody] ReplaceUserRolesRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<ManagedUserDto>.Success(await userService.ReplaceUserRolesAsync(userId, request, cancellationToken)));

    [RequirePermission(PermissionFunction.Roles, PermissionAction.Manage)]
    [HttpGet("roles")]
    public async Task<IActionResult> GetRoles(CancellationToken cancellationToken)
        => Ok(ApiResponse<IReadOnlyList<ManagedRoleDto>>.Success(await userService.GetRolesAsync(cancellationToken)));

    [RequirePermission(PermissionFunction.Roles, PermissionAction.Manage)]
    [HttpGet("roles/permission-catalog")]
    public IActionResult GetPermissionCatalog()
    {
        var functions = Enum.GetValues<PermissionFunction>().Where(value => value != PermissionFunction.All);
        var actions = Enum.GetValues<PermissionAction>().Where(value => value != PermissionAction.All);
        var catalog = functions
            .SelectMany(function => actions.Select(action => new PermissionCatalogItemDto(
                $"{function}:{action}", function, action)))
            .Append(new PermissionCatalogItemDto("*:*", PermissionFunction.All, PermissionAction.All))
            .ToArray();
        return Ok(ApiResponse<IReadOnlyList<PermissionCatalogItemDto>>.Success(catalog));
    }

    [RequirePermission(PermissionFunction.Roles, PermissionAction.Manage)]
    [HttpPost("roles")]
    public async Task<IActionResult> CreateRole([FromBody] CreateRoleRequest request, CancellationToken cancellationToken)
        => StatusCode(StatusCodes.Status201Created,
            ApiResponse<ManagedRoleDto>.Success(await userService.CreateRoleAsync(request, cancellationToken), StatusCodes.Status201Created));

    [RequirePermission(PermissionFunction.Roles, PermissionAction.Manage)]
    [HttpPut("roles/{roleId:guid}/permissions")]
    public async Task<IActionResult> ReplaceRolePermissions(Guid roleId, [FromBody] ReplaceRolePermissionsRequest request, CancellationToken cancellationToken)
        => Ok(ApiResponse<ManagedRoleDto>.Success(await userService.ReplaceRolePermissionsAsync(roleId, request, cancellationToken)));
}
