using System.Data;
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
    public async Task<ManagedUserDto> BootstrapAdminAsync(BootstrapAdminRequest request, CancellationToken cancellationToken = default)
    {
        var username = NormalizeUsername(request.Username);
        ValidatePassword(request.Password);
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        if (await context.Set<ApplicationUser>().AnyAsync(cancellationToken))
            throw new AppException(ReturnCodes.Conflict, message: "Bootstrap đã hoàn tất; database đã có user.");

        var role = await context.Set<ApplicationRole>().SingleOrDefaultAsync(x => x.Name == "Administrators", cancellationToken);
        if (role is null)
        {
            role = new ApplicationRole { Name = "Administrators" };
            context.Set<ApplicationRole>().Add(role);
        }
        if (!await context.Set<RolePermission>().AnyAsync(x => x.RoleId == role.Id && x.Function == "*" && x.Action == "*", cancellationToken))
            context.Set<RolePermission>().Add(new RolePermission { Role = role, Function = "*", Action = "*" });

        var user = new ApplicationUser { Username = username };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        context.Set<ApplicationUser>().Add(user);
        context.Set<UserRole>().Add(new UserRole { User = user, Role = role });
        try
        {
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            throw new AppException(ReturnCodes.Conflict, message: "Không thể tạo admin đầu tiên; hãy kiểm tra username hoặc thử lại.", innerException: ex);
        }
        return new ManagedUserDto(user.Id, user.Username, user.IsActive, [role.Name]);
    }

    public async Task<ManagedUserDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default)
    {
        var username = NormalizeUsername(request.Username);
        ValidatePassword(request.Password);
        if (await context.Set<ApplicationUser>().AnyAsync(x => x.Username == username, cancellationToken))
            throw new AppException(ReturnCodes.Conflict, message: "Username đã tồn tại.");
        var roles = await ResolveRolesAsync(request.RoleIds, cancellationToken);
        var user = new ApplicationUser { Username = username };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);
        context.Set<ApplicationUser>().Add(user);
        foreach (var role in roles) context.Set<UserRole>().Add(new UserRole { User = user, Role = role });
        await context.SaveChangesAsync(cancellationToken);
        await permissionService.InvalidateUserCacheAsync(user.Id, cancellationToken);
        return new ManagedUserDto(user.Id, user.Username, user.IsActive, roles.Select(x => x.Name).ToArray());
    }

    public async Task<ManagedUserDto> ReplaceUserRolesAsync(Guid userId, ReplaceUserRolesRequest request, CancellationToken cancellationToken = default)
    {
        var user = await context.Set<ApplicationUser>().Include(x => x.UserRoles).ThenInclude(x => x.Role)
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken)
            ?? throw new AppException(ReturnCodes.NotFound, "user");
        var roles = await ResolveRolesAsync(request.RoleIds, cancellationToken);
        context.Set<UserRole>().RemoveRange(user.UserRoles);
        foreach (var role in roles) context.Set<UserRole>().Add(new UserRole { UserId = userId, RoleId = role.Id });
        await context.SaveChangesAsync(cancellationToken);
        await permissionService.InvalidateUserCacheAsync(userId, cancellationToken);
        return new ManagedUserDto(user.Id, user.Username, user.IsActive, roles.Select(x => x.Name).ToArray());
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
        var permissions = NormalizePermissions(request.Permissions);
        context.Set<RolePermission>().RemoveRange(role.Permissions);
        foreach (var permission in permissions)
            context.Set<RolePermission>().Add(new RolePermission { RoleId = roleId, Function = permission.Function, Action = permission.Action });
        await context.SaveChangesAsync(cancellationToken);
        await permissionService.InvalidateRoleCacheAsync(roleId, cancellationToken);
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
        var roles = await context.Set<ApplicationRole>().Where(x => ids.Contains(x.Id)).ToListAsync(cancellationToken);
        if (roles.Count != ids.Length) throw new AppException(ReturnCodes.BadRequest, "roleIds", "Một hoặc nhiều role không tồn tại.");
        return roles;
    }

    private static List<(string Function, string Action)> NormalizePermissions(IReadOnlyList<PermissionGrantDto> values)
    {
        var result = new HashSet<(string Function, string Action)>();
        foreach (var value in values)
        {
            if (!Enum.IsDefined(value.Function) || !Enum.IsDefined(value.Action) ||
                (value.Function == PermissionFunction.All) != (value.Action == PermissionAction.All))
                throw new AppException(ReturnCodes.BadRequest, "permissions", "All chỉ hợp lệ khi Function và Action cùng là All.");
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
