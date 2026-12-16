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
    private const string CacheMarkerPrefix = "refresh:";
    private readonly IDatabase _database = redis.GetDatabase();
    private readonly TimeSpan _cacheTtl = TimeSpan.FromMinutes(Math.Max(1, authOptions.Value.PermissionCacheMinutes));

    public async Task<IReadOnlyList<string>> GetPermissionsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var cacheKey = PermissionCacheKey(userId);
        for (var attempt = 0; attempt < 2; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var cached = await _database.StringGetAsync(cacheKey);
            if (cached.HasValue && !cached.ToString().StartsWith(CacheMarkerPrefix, StringComparison.Ordinal))
                return JsonSerializer.Deserialize<string[]>(cached.ToString()) ?? [];

            if (!cached.HasValue)
            {
                cached = NewCacheMarker();
                if (!await _database.StringSetAsync(cacheKey, cached, _cacheTtl, when: When.NotExists))
                    continue;
            }

            var permissions = await ReadPermissionsAsync(userId, cancellationToken);
            var transaction = _database.CreateTransaction();
            transaction.AddCondition(Condition.StringEqual(cacheKey, cached));
            var write = transaction.StringSetAsync(cacheKey, JsonSerializer.Serialize(permissions), _cacheTtl);
            if (await transaction.ExecuteAsync() && await write)
                return permissions;
        }

        return await ReadPermissionsAsync(userId, cancellationToken);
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
        await _database.StringSetAsync(PermissionCacheKey(userId), NewCacheMarker(), _cacheTtl);
    }

    public async Task InvalidateRoleCacheAsync(Guid roleId, CancellationToken cancellationToken = default)
    {
        var userIds = await context.Set<UserRole>().Where(x => x.RoleId == roleId)
            .Select(x => x.UserId).Distinct().ToArrayAsync(cancellationToken);
        var marker = NewCacheMarker();
        await Task.WhenAll(userIds.Select(id => _database.StringSetAsync(PermissionCacheKey(id), marker, _cacheTtl)));
    }

    private Task<string[]> ReadPermissionsAsync(Guid userId, CancellationToken cancellationToken)
        => context.Set<UserRole>()
            .Where(x => x.UserId == userId && x.User.IsActive)
            .SelectMany(x => x.Role.Permissions)
            .Select(x => x.Function + ":" + x.Action)
            .Distinct()
            .ToArrayAsync(cancellationToken);

    private static RedisKey PermissionCacheKey(Guid userId) => $"auth:permissions:v2:{userId}";

    private static RedisValue NewCacheMarker() => $"{CacheMarkerPrefix}{Guid.NewGuid():N}";

    public static string ToStoredName<TEnum>(TEnum value) where TEnum : struct, Enum
        => value.ToString() == "All" ? "*" : value.ToString();
}
