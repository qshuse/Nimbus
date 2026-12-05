using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nimbus.Domain.Entities;
using Nimbus.Domain.Enums;
using Nimbus.Domain.Settings;
using Nimbus.Infrastructure.Data;
using Nimbus.Infrastructure.Services.Interfaces;
using StackExchange.Redis;

namespace Nimbus.Infrastructure.Services;

public sealed class AuthorizationPermissionService(
    IApplicationDbContext context,
    IConnectionMultiplexer redis,
    IOptions<AuthSettings> authOptions) : IAuthorizationPermissionService
{
    private readonly IDatabase _database = redis.GetDatabase();

    public async Task<IReadOnlyList<string>> GetPermissionsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var cacheKey = $"auth:permissions:{userId}";
        var cached = await _database.StringGetAsync(cacheKey);
        if (cached.HasValue)
            return JsonSerializer.Deserialize<string[]>(cached.ToString()) ?? [];

        var permissions = await context.Set<UserRole>()
            .Where(x => x.UserId == userId)
            .SelectMany(x => x.Role.Permissions)
            .Select(x => x.Function + ":" + x.Action)
            .Distinct()
            .ToArrayAsync(cancellationToken);

        var cacheMinutes = Math.Max(1, authOptions.Value.PermissionCacheMinutes);
        await _database.StringSetAsync(cacheKey, JsonSerializer.Serialize(permissions), TimeSpan.FromMinutes(cacheMinutes));
        return permissions;
    }

    public async Task<bool> HasPermissionAsync(Guid userId, PermissionFunction function, PermissionAction action, CancellationToken cancellationToken = default)
    {
        var permissions = await GetPermissionsAsync(userId, cancellationToken);

        if (permissions.Contains("*:*", StringComparer.Ordinal)) return true;
        return permissions.Contains($"{ToStoredName(function)}:{ToStoredName(action)}", StringComparer.Ordinal);
    }

    public async Task<bool> IsRevokedAsync(string tokenId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return await _database.KeyExistsAsync($"auth:revoked:{tokenId}");
    }

    public async Task RevokeAsync(string tokenId, DateTime expiresAtUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ttl = expiresAtUtc - DateTime.UtcNow;
        if (ttl > TimeSpan.Zero)
            await _database.StringSetAsync($"auth:revoked:{tokenId}", "1", ttl);
    }

    public async Task InvalidateUserCacheAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await _database.KeyDeleteAsync($"auth:permissions:{userId}");
    }

    public async Task InvalidateRoleCacheAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        var userIds = await context.Set<UserRole>().Where(x => x.RoleId == roleId)
            .Select(x => x.UserId).Distinct().ToArrayAsync(cancellationToken);
        if (userIds.Length == 0) return;
        var keys = userIds.Select(id => (RedisKey)$"auth:permissions:{id}").ToArray();
        await _database.KeyDeleteAsync(keys);
    }

    public static string ToStoredName<TEnum>(TEnum value) where TEnum : struct, Enum
        => value.ToString() == "All" ? "*" : value.ToString();
}
