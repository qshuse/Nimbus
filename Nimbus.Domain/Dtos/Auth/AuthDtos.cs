namespace Nimbus.Domain.Dtos.Auth;

public sealed record LoginRequest(string Username, string Password);
public sealed record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, string Username);
public sealed record CurrentUserResponse(Guid UserId, string Username, IReadOnlyList<string> Permissions);
