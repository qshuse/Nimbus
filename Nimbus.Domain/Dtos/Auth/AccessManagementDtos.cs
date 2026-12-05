using Nimbus.Domain.Enums;

namespace Nimbus.Domain.Dtos.Auth;

public sealed record PermissionGrantDto(PermissionFunction Function, PermissionAction Action);
public sealed record PermissionCatalogItemDto(string Key, PermissionFunction Function, PermissionAction Action);
public sealed record BootstrapAdminRequest(string Username, string Password);
public sealed record CreateUserRequest(string Username, string Password, IReadOnlyList<Guid> RoleIds);
public sealed record ReplaceUserRolesRequest(IReadOnlyList<Guid> RoleIds);
public sealed record CreateRoleRequest(string Name, IReadOnlyList<PermissionGrantDto> Permissions);
public sealed record ReplaceRolePermissionsRequest(IReadOnlyList<PermissionGrantDto> Permissions);
public sealed record ManagedUserDto(Guid Id, string Username, bool IsActive, IReadOnlyList<string> Roles);
public sealed record ManagedRoleDto(Guid Id, string Name, IReadOnlyList<string> Permissions);
