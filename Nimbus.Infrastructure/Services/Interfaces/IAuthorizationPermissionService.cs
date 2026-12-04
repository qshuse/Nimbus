using Nimbus.Domain.Enums;

namespace Nimbus.Infrastructure.Services.Interfaces;

public interface IAuthorizationPermissionService
{
    Task<IReadOnlyList<string>> GetPermissionsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> HasPermissionAsync(Guid userId, PermissionFunction function, PermissionAction action, CancellationToken cancellationToken = default);
    Task<bool> IsRevokedAsync(string tokenId, CancellationToken cancellationToken = default);
    Task RevokeAsync(string tokenId, DateTime expiresAtUtc, CancellationToken cancellationToken = default);
    Task InvalidateUserCacheAsync(Guid userId, CancellationToken cancellationToken = default);
    Task InvalidateRoleCacheAsync(Guid roleId, CancellationToken cancellationToken = default);
}
