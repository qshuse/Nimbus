using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Nimbus.Domain.Dtos.Chats;

namespace Nimbus.Infrastructure.Rag;

public sealed class LightRagClient(HttpClient httpClient) : ILightRagClient
{
    public Task<HttpResponseMessage> QueryStreamAsync(
        string query,
        string mode,
        IReadOnlyList<LightRagHistoryItem> history,
        CancellationToken cancellationToken = default)
    {
        var body = new QueryStreamBody(
            query,
            mode,
            Stream: true,
            IncludeReferences: mode != ChatModes.Bypass,
            history.Select(x => new HistoryEntry(x.Role, x.Content)).ToArray());

        var request = new HttpRequestMessage(HttpMethod.Post, "query/stream")
        {
            Content = JsonContent.Create(body),
        };

        return httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
    }

    private sealed record QueryStreamBody(
        [property: JsonPropertyName("query")] string Query,
        [property: JsonPropertyName("mode")] string Mode,
        [property: JsonPropertyName("stream")] bool Stream,
        [property: JsonPropertyName("include_references")] bool IncludeReferences,
        [property: JsonPropertyName("conversation_history")] IReadOnlyList<HistoryEntry> ConversationHistory);

    private sealed record HistoryEntry(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);
}
