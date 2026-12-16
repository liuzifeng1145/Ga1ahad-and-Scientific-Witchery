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
        Timeout = TimeSpan.FromMilliseconds(2500),
    };

    /// <summary>Agent may bind another port (config httpPort); read it instead of assuming 8901.</summary>
    public string BaseUrl
    {
        get
        {
            try
            {
                var cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GASW", "config.json");
                if (File.Exists(cfg))
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(cfg));
                    if (doc.RootElement.TryGetProperty("httpPort", out var port) && port.TryGetInt32(out var n) && n > 0)
                        return $"http://127.0.0.1:{n}/";
                }
            }
            catch { }
            return "http://127.0.0.1:8901/";
        }
    }

    public async Task<JsonElement?> GetAsync(string path)
    {
        try
        {
            var text = await _http.GetStringAsync(new Uri(BaseUrl + path.TrimStart('/'))).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(text);
            return doc.RootElement.Clone();
        }
        catch
        {
            return null;
        }
    }

    public async Task<JsonElement?> PostAsync(string path, object payload)
    {
        try
        {
            var body = JsonSerializer.Serialize(payload);
            using var content = new StringContent(body, Encoding.UTF8, "application/json");
            using var res = await _http.PostAsync(new Uri(BaseUrl + path.TrimStart('/')), content).ConfigureAwait(false);
            var text = await res.Content.ReadAsStringAsync().ConfigureAwait(false);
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
            using var res = await _http.PostAsync(new Uri(BaseUrl + "api/capabilities/invoke"), content).ConfigureAwait(false);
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
