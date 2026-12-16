using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml.Markup;

namespace Gasw.WinUI.Services;

/// <summary>
/// WinUI 3 localization layer.
///
/// * Locale codes match the Agent / Web / Android: zh-CN (source), zh-TW, zh-HK, en, ja.
/// * Static XAML text uses <c>{loc:Loc Key=...}</c> (see <see cref="LocExtension"/>).
/// * Dynamic strings built in code use <see cref="Loc.T"/> / <see cref="Loc.F"/>.
/// * The current language comes from GET /api/settings (<c>lang</c>) and changes are
///   persisted with POST /api/settings <c>{ lang }</c>, so all GASW clients stay in sync.
///   When the Agent is offline we fall back to the Windows display language, then zh-CN.
/// </summary>
public static class Loc
{
    public const string DefaultTag = "zh-CN";

    /// <summary>Supported BCP-47 tags, in picker order (same order as the Web console).</summary>
    public static IReadOnlyList<string> SupportedTags { get; } = new[] { "zh-CN", "zh-TW", "zh-HK", "en", "ja" };

    /// <summary>Active language tag. Set by <see cref="InitializeAsync"/> or <see cref="SetLanguage"/>.</summary>
    public static string CurrentTag { get; private set; } = DefaultTag;

    /// <summary>True when the last <see cref="PersistAsync"/> call failed (Agent offline). UI may show a hint.</summary>
    public static bool LastPersistFailed { get; private set; }

    // Serialize POST /api/settings calls so rapid language changes land in the Agent in the
    // order the user picked them (the last request wins).
    private static readonly SemaphoreSlim PersistGate = new(1, 1);

    /// <summary>
    /// Resolve the startup language: Agent settings first (source of truth), then the
    /// system display language, then zh-CN. Never throws.
    /// </summary>
    public static async Task InitializeAsync()
    {
        string? tag = null;
        try
        {
            var settings = await AgentClient.Shared.GetAsync("api/settings");
            if (settings is { } s && s.TryGetProperty("lang", out var lang) && lang.ValueKind == JsonValueKind.String)
                tag = Normalize(lang.GetString());
        }
        catch
        {
            // Agent offline / malformed settings: fall through to the system language.
        }
        CurrentTag = tag ?? DetectSystemLanguage();
        LastPersistFailed = false;
    }

    /// <summary>Map any Agent / system / config language value onto one of our five tags. Null = unsupported.</summary>
    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var tag = raw.Trim().Replace('_', '-').ToLowerInvariant();
        return tag switch
        {
            "zh" or "zh-cn" or "zh-hans" or "zh-hans-cn" or "zh-sg" or "zh-hans-sg" => "zh-CN",
            "zh-tw" or "zh-hant" or "zh-hant-tw" => "zh-TW",
            "zh-hk" or "zh-mo" or "zh-hant-hk" or "zh-hant-mo" => "zh-HK",
            "en" => "en",
            "ja" => "ja",
            _ when tag.StartsWith("en-", StringComparison.Ordinal) => "en",
            _ when tag.StartsWith("ja-", StringComparison.Ordinal) => "ja",
            _ => null,
        };
    }

    /// <summary>System display language, mapped onto a supported tag; unsupported systems fall back to zh-CN.</summary>
    public static string DetectSystemLanguage()
    {
        foreach (var culture in new[] { CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture, CultureInfo.InstalledUICulture })
        {
            var tag = Normalize(culture.Name);
            if (tag is not null) return tag;
        }
        return DefaultTag;
    }

    /// <summary>Switch the in-memory language (no I/O). Returns false for unsupported tags.</summary>
    public static bool SetLanguage(string? tag)
    {
        var normalized = Normalize(tag);
        if (normalized is null) return false;
        CurrentTag = normalized;
        return true;
    }

    /// <summary>Persist the language through the Agent (POST /api/settings {lang}). Returns false when offline.</summary>
    public static async Task<bool> PersistAsync(string? tag)
    {
        var normalized = Normalize(tag);
        if (normalized is null) return false;
        await PersistGate.WaitAsync().ConfigureAwait(false);
        try
        {
            JsonElement? result = null;
            try
            {
                result = await AgentClient.Shared.PostAsync("api/settings", new { lang = normalized }).ConfigureAwait(false);
            }
            catch
            {
                result = null;
            }
            LastPersistFailed = result is null;
            return result is not null;
        }
        finally
        {
            PersistGate.Release();
        }
    }

    /// <summary>Translate a semantic key for the active language. Unknown keys return the key (and log in Debug).</summary>
    public static string T(string key)
    {
        if (!LocalizationStrings.All.TryGetValue(key, out var text))
        {
            Debug.WriteLine($"[Loc] missing localization key: {key}");
            return key;
        }
        return Pick(text);
    }

    /// <summary>Translate a key containing composite format placeholders ({0}, {1}, ...).</summary>
    public static string F(string key, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, T(key), args);

    /// <summary>
    /// Translate human-readable text served by the Agent API (capability registry, relay/source
    /// status, GASW-native sensor names). Unknown strings are treated as data and returned as-is.
    /// See <see cref="AgentTexts"/> for the source-keyed table and the dynamic rules
    /// ("已登录 …", "设备绑定失败：…", "中继连接失败：…", "shared memory · N 项", "C: 已用/读取/写入").
    /// </summary>
    public static string Agent(string? text)
    {
        if (string.IsNullOrEmpty(text)) return text ?? "";
        if (CurrentTag == "zh-CN") return text;

        if (AgentTexts.All.TryGetValue(text, out var exact)) return Pick(exact);

        foreach (var rule in AgentTexts.PrefixRules)
        {
            if (!text.StartsWith(rule.Prefix, StringComparison.Ordinal)) continue;
            var tail = text[rule.Prefix.Length..];
            return CurrentTag switch
            {
                "en" => rule.En + tail,
                "ja" => rule.JaSuffix ? tail + rule.Ja : rule.Ja + tail,
                "zh-TW" => rule.ZhTw + tail,
                "zh-HK" => rule.ZhHk + tail,
                _ => text,
            };
        }

        // "shared memory · N 项" (HWiNFO live detail; the count is a sensor count, not data to translate)
        if (text.StartsWith(AgentTexts.SharedMemoryPrefix, StringComparison.Ordinal) &&
            text.EndsWith(AgentTexts.SharedMemorySuffix, StringComparison.Ordinal))
        {
            var n = text[AgentTexts.SharedMemoryPrefix.Length..^AgentTexts.SharedMemorySuffix.Length];
            if (int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            {
                return CurrentTag switch
                {
                    "en" => $"shared memory · {n} items",
                    "ja" => $"共有メモリ · {n} 件",
                    "zh-TW" => $"共用記憶體 · {n} 項",
                    "zh-HK" => $"共用記憶體 · {n} 項",
                    _ => text,
                };
            }
        }

        // Drive-name sensor labels from the native provider: "C: 已用" / "C: 读取" / "C: 写入".
        if (text.Length >= 5 && text[0] is >= 'A' and <= 'Z' && text[1] == ':' && text[2] == ' ')
        {
            var drive = text[..2];
            var rest = text[3..];
            foreach (var s in AgentTexts.DriveSuffixes)
            {
                if (!string.Equals(rest, s.Suffix, StringComparison.Ordinal)) continue;
                return CurrentTag switch
                {
                    "en" => $"{drive} {s.En}",
                    "ja" => $"{drive} {s.Ja}",
                    "zh-TW" => $"{drive} {s.ZhTw}",
                    "zh-HK" => $"{drive} {s.ZhHk}",
                    _ => text,
                };
            }
        }

        return text;
    }

    /// <summary>
    /// Translate an Agent state token ("live", "online", "stale", "absent", "error", "connecting",
    /// "awaitinglogin", "offline") into the localized label the Web console uses. Unknown tokens
    /// are returned as-is.
    /// </summary>
    public static string State(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw ?? "";
        var token = raw.Trim().ToLowerInvariant().Replace("_", "").Replace("-", "").Replace(" ", "");
        return AgentTexts.States.TryGetValue(token, out var text) ? Pick(text) : raw;
    }

    private static string Pick(LocalizedText text) => CurrentTag switch
    {
        "zh-TW" => text.ZhTw,
        "zh-HK" => text.ZhHk,
        "en" => text.En,
        "ja" => text.Ja,
        _ => text.ZhCn,
    };
}

/// <summary>
/// XAML markup extension for static strings: <c>Text="{loc:Loc Key=Overview.DeviceOverview}"</c>.
/// Evaluated when a Window/Page is constructed, so changing language rebuilds the current page
/// and the new instance picks up the new locale. Dynamic strings (cards, counts, toasts) use
/// <see cref="Loc.T"/> / <see cref="Loc.F"/>.
/// </summary>
[MarkupExtensionReturnType(ReturnType = typeof(string))]
public sealed class LocExtension : MarkupExtension
{
    public string Key { get; set; } = "";

    public LocExtension()
    {
    }

    public LocExtension(string key)
    {
        Key = key;
    }

    protected override object ProvideValue() => Loc.T(Key);
}
