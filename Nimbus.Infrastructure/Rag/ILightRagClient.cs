namespace Nimbus.Infrastructure.Rag;

public sealed record LightRagHistoryItem(string Role, string Content);

public interface ILightRagClient
{
    Task<HttpResponseMessage> QueryStreamAsync(
        string query,
        string mode,
        IReadOnlyList<LightRagHistoryItem> history,
        CancellationToken cancellationToken = default);
}
