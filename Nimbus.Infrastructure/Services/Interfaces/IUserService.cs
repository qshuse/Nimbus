using Nimbus.Domain.Dtos.Auth;

namespace Nimbus.Infrastructure.Services.Interfaces;

public interface IUserService
{
    Task<ManagedUserDto> BootstrapAdminAsync(BootstrapAdminRequest request, CancellationToken cancellationToken = default);
    Task<ManagedUserDto> CreateUserAsync(CreateUserRequest request, CancellationToken cancellationToken = default);
    Task<ManagedUserDto> ReplaceUserRolesAsync(Guid userId, ReplaceUserRolesRequest request, CancellationToken cancellationToken = default);
    Task<ManagedRoleDto> CreateRoleAsync(CreateRoleRequest request, CancellationToken cancellationToken = default);
    Task<ManagedRoleDto> ReplaceRolePermissionsAsync(Guid roleId, ReplaceRolePermissionsRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagedUserDto>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ManagedRoleDto>> GetRolesAsync(CancellationToken cancellationToken = default);
}
