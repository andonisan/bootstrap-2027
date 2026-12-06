using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace Bootstrap.Modules.Notifications.FunctionalTests;

public sealed class Mailpit(Uri baseAddress) : IDisposable
{
    private readonly HttpClient _http = new() { BaseAddress = baseAddress };

    public Task<string[]> SubjectsSentToAsync(string address, CancellationToken cancellationToken) =>
        SubjectsAsync($"to:\"{address}\"", cancellationToken);

    public async Task<string[]> SubjectsAsync(string query, CancellationToken cancellationToken)
    {
        var result = await _http.GetFromJsonAsync<SearchResult>($"/api/v1/search?query={Uri.EscapeDataString(query)}", cancellationToken);
        return [.. result!.Messages.Select(message => message.Subject)];
    }

    public void Dispose() => _http.Dispose();

    private sealed record SearchResult([property: JsonPropertyName("messages")] Message[] Messages);

    private sealed record Message([property: JsonPropertyName("Subject")] string Subject);
}
