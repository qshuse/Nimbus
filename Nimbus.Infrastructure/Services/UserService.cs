using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Nimbus.Domain.Constants;
using Nimbus.Domain.Dtos.Auth;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Enums;
using Nimbus.Domain.Exceptions;
using Nimbus.Infrastructure.Data;
using Nimbus.Infrastructure.Services.Interfaces;

namespace Nimbus.Infrastructure.Services;

public sealed class UserService(
    ApplicationDbContext context,
    IPasswordHasher<ApplicationUser> passwordHasher,
    IAuthorizationPermissionService permissionService) : IUserService
{
    public async Task<ManagedUserDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        var username = NormalizeUsername(request.Username);
        ValidatePassword(request.Password);
        if (await context.Set<ApplicationUser>().AnyAsync(x => x.Username == username, cancellationToken))
            throw new AppException(ReturnCodes.Conflict, message: "Username đã tồn tại.");
        var roles = await ResolveRolesAsync(request.RoleIds, cancellationToken);
        if (roles.Any(IsAdministratorRole))
            throw new AppException(ReturnCodes.Forbidden, "roleIds", "Không thể tạo tài khoản quản trị viên từ API này.");

        var user = new ApplicationUser { Username = username };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        context.Set<ApplicationUser>().Add(user);
        foreach (var role in roles) context.Set<UserRole>().Add(new UserRole { User = user, Role = role });
        await context.SaveChangesAsync(cancellationToken);
        return new ManagedUserDto(user.Id, user.Username, user.IsActive, roles.Select(x => x.Name).ToArray());
    }

    public async Task<ManagedUserDto> ReplaceUserRolesAsync(Guid userId, ReplaceUserRolesRequest request, CancellationToken cancellationToken = default)
    {
        var user = await context.Set<ApplicationUser>().Include(x => x.UserRoles).ThenInclude(x => x.Role).ThenInclude(x => x.Permissions)
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken)
            ?? throw new AppException(ReturnCodes.NotFound, "user");
        var roles = await ResolveRolesAsync(request.RoleIds, cancellationToken);
        var currentRoleIds = user.UserRoles.Select(x => x.RoleId).ToHashSet();
        if (roles.Any(role => !currentRoleIds.Contains(role.Id) && IsAdministratorRole(role)))
            throw new AppException(ReturnCodes.Forbidden, "roleIds", "Không thể gán vai trò quản trị viên từ API này.");

        var desiredRoles = roles.Concat(user.UserRoles.Select(x => x.Role).Where(IsAdministratorRole))
            .DistinctBy(role => role.Id).ToArray();
        var desiredRoleIds = desiredRoles.Select(x => x.Id).ToHashSet();
        context.Set<UserRole>().RemoveRange(user.UserRoles.Where(x => !desiredRoleIds.Contains(x.RoleId)).ToArray());
        foreach (var role in desiredRoles.Where(role => !currentRoleIds.Contains(role.Id)))
            context.Set<UserRole>().Add(new UserRole { UserId = userId, RoleId = role.Id });
        await context.SaveChangesAsync(cancellationToken);
        await permissionService.InvalidateUserCacheAsync(userId, CancellationToken.None);
        return new ManagedUserDto(user.Id, user.Username, user.IsActive, desiredRoles.Select(x => x.Name).ToArray());
    }

    public async Task<ManagedRoleDto> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken = default)
    {
        var name = request.Name.Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100) throw new AppException(ReturnCodes.BadRequest, "role", "Tên role phải từ 1 đến 100 ký tự.");
        if (await context.Set<ApplicationRole>().AnyAsync(x => x.Name == name, cancellationToken))
            throw new AppException(ReturnCodes.Conflict, message: "Role đã tồn tại.");
        var role = new ApplicationRole { Name = name };
        context.Set<ApplicationRole>().Add(role);
        foreach (var permission in NormalizePermissions(request.Permissions))
            context.Set<RolePermission>().Add(new RolePermission { Role = role, Function = permission.Function, Action = permission.Action });
        await context.SaveChangesAsync(cancellationToken);
        return await GetRoleAsync(role.Id, cancellationToken);
    }

    public async Task<ManagedRoleDto> ReplaceRolePermissionsAsync(Guid roleId, ReplaceRolePermissionsRequest request, CancellationToken cancellationToken = default)
    {
        var role = await context.Set<ApplicationRole>().Include(x => x.Permissions)
            .SingleOrDefaultAsync(x => x.Id == roleId, cancellationToken)
            ?? throw new AppException(ReturnCodes.NotFound, "role");
        if (IsAdministratorRole(role))
            throw new AppException(ReturnCodes.Forbidden, "roleId", "Không thể sửa quyền của vai trò quản trị viên từ API này.");

        var permissions = NormalizePermissions(request.Permissions);
        context.Set<RolePermission>().RemoveRange(role.Permissions);
        foreach (var permission in permissions)
            context.Set<RolePermission>().Add(new RolePermission { RoleId = roleId, Function = permission.Function, Action = permission.Action });
        await context.SaveChangesAsync(cancellationToken);
        await permissionService.InvalidateRoleCacheAsync(roleId, CancellationToken.None);
        return await GetRoleAsync(roleId, cancellationToken);
    }

    public async Task<IReadOnlyList<ManagedUserDto>> GetUsersAsync(CancellationToken cancellationToken = default)
    {
        var users = await context.Set<ApplicationUser>().AsNoTracking().Include(x => x.UserRoles).ThenInclude(x => x.Role)
            .OrderBy(x => x.Username).ToListAsync(cancellationToken);
        return users.Select(x => new ManagedUserDto(x.Id, x.Username, x.IsActive, x.UserRoles.Select(ur => ur.Role.Name).ToArray())).ToArray();
    }

    public async Task<IReadOnlyList<ManagedRoleDto>> GetRolesAsync(CancellationToken cancellationToken = default)
    {
        var roles = await context.Set<ApplicationRole>().AsNoTracking().Include(x => x.Permissions)
            .OrderBy(x => x.Name).ToListAsync(cancellationToken);
        return roles.Select(x => new ManagedRoleDto(x.Id, x.Name, x.Permissions.Select(p => p.Function + ":" + p.Action).ToArray())).ToArray();
    }

    private async Task<ManagedRoleDto> GetRoleAsync(Guid roleId, CancellationToken cancellationToken)
    {
        var role = await context.Set<ApplicationRole>().AsNoTracking().Include(x => x.Permissions)
            .SingleAsync(x => x.Id == roleId, cancellationToken);
        return new ManagedRoleDto(role.Id, role.Name, role.Permissions.Select(p => p.Function + ":" + p.Action).ToArray());
    }

    private async Task<List<ApplicationRole>> ResolveRolesAsync(IReadOnlyList<Guid> roleIds, CancellationToken cancellationToken)
    {
        var ids = roleIds.Distinct().ToArray();
        var roles = await context.Set<ApplicationRole>().Include(x => x.Permissions)
            .Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
        if (roles.Count != ids.Length) throw new AppException(ReturnCodes.BadRequest, "roleIds", "Một hoặc nhiều role không tồn tại.");
        return roles;
    }

    private static bool IsAdministratorRole(ApplicationRole role)
        => role.Permissions.Any(permission => permission.Function == "*" && permission.Action == "*");

    private static List<(string Function, string Action)> NormalizePermissions(IReadOnlyList<PermissionGrantDto> values)
    {
        var result = new HashSet<(string Function, string Action)>();
        foreach (var value in values)
        {
            if (!Enum.IsDefined(value.Function) || !Enum.IsDefined(value.Action))
                throw new AppException(ReturnCodes.BadRequest, "permissions", "Quyền không hợp lệ.");
            if (value.Function == PermissionFunction.All || value.Action == PermissionAction.All)
                throw new AppException(ReturnCodes.Forbidden, "permissions", "Quyền toàn hệ thống chỉ dành cho vai trò quản trị viên có sẵn.");
            result.Add((AuthorizationPermissionService.ToStoredName(value.Function), AuthorizationPermissionService.ToStoredName(value.Action)));
        }
        return result.ToList();
    }

    private static string NormalizeUsername(string username)
    {
        var value = username.Trim();
        if (string.IsNullOrWhiteSpace(value) || value.Length > 100)
            throw new AppException(ReturnCodes.BadRequest, "username", "Username phải từ 1 đến 100 ký tự.");
        return value;
    }

    private static void ValidatePassword(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12 || password.Length > 256)
            throw new AppException(ReturnCodes.BadRequest, "password", "Password phải từ 12 đến 256 ký tự.");
    }
}
