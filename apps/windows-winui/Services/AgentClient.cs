using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Gasw.WinUI.Services;

/// <summary>Thin client for the shared GASW Agent HTTP API (same backend as the WebView2 edition).</summary>
public sealed class AgentClient
{
    public static AgentClient Shared { get; } = new();

    private readonly HttpClient _http = new()
    {
        BaseAddress = new Uri("http://127.0.0.1:8901/"),
        Timeout = TimeSpan.FromMilliseconds(2500),
    };

    public async Task<JsonElement?> GetAsync(string path)
    {
        try
        {
            var text = await _http.GetStringAsync(path).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> PingAsync() => (await GetAsync("api/ping")) is not null;

    public async Task<bool> InvokeAsync(string id, Dictionary<string, object?>? parameters = null)
    {
        try
        {
            var body = JsonSerializer.Serialize(new { id, @params = parameters ?? new Dictionary<string, object?>() });
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var res = await _http.PostAsync("api/capabilities/invoke", content).ConfigureAwait(false);
            if (!res.IsSuccessStatusCode) return false;
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync().ConfigureAwait(false));
            return doc.RootElement.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True;
        }
        catch
        {
            return false;
        }
    }
}
