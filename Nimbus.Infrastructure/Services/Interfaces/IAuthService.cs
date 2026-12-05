using Nimbus.Domain.Dtos.Auth;

namespace Nimbus.Infrastructure.Services.Interfaces;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default);
    Task<CurrentUserResponse> GetCurrentUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task RevokeAsync(string tokenId, DateTime expiresAtUtc, CancellationToken cancellationToken = default);
}
