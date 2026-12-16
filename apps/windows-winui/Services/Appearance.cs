using System.Globalization;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace Gasw.WinUI.Services;

public sealed class AppearanceSettings
{
    /// <summary>Accent color as #RRGGBB. Legacy preset names (teal/gold/blue/pink) are still accepted on load.</summary>
    public string Accent { get; set; } = "#5EEAD4";
    public double CardOpacity { get; set; } = 0.82;    // used only while a background image is set: 0.35 .. 1.0
    public string Glass { get; set; } = "mica";        // mica | acrylic | none
    public string BackgroundPath { get; set; } = "";
    public double BackgroundOpacity { get; set; } = 0.55;
}

/// <summary>
/// WinUI 3 appearance: custom accent color, Mica/Acrylic glass, optional background image and
/// the panel opacity that only applies while that background image is present.
///
/// Important implementation detail: WinUI controls resolve <c>{ThemeResource ...}</c> brushes
/// when they are created and keep the brush instance. Replacing a brush in Application.Resources
/// therefore has no visible effect on existing controls. We keep one brush instance per resource
/// key and mutate its Color in place, so opacity/accent changes apply live. Native controls that
/// cache accent values are refreshed by re-creating the current page after accent/theme changes.
/// </summary>
public static class Appearance
{
    public static AppearanceSettings Current { get; private set; } = Load();

    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GASW", "winui-appearance.json");

    private static readonly string[] PresetHex = { "#5EEAD4", "#E7C27A", "#7DD3FC", "#F472B2" };

    private static AppearanceSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var s = JsonSerializer.Deserialize<AppearanceSettings>(File.ReadAllText(FilePath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
                s.Accent = NormalizeAccent(s.Accent);
                return s;
            }
        }
        catch { }
        return new();
    }

    public static void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { }
    }

    /// <summary>Map preset names / malformed values to a valid #RRGGBB string.</summary>
    public static string NormalizeAccent(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return PresetHex[0];
        var v = raw.Trim();
        return v.ToLowerInvariant() switch
        {
            "teal" => PresetHex[0],
            "gold" => PresetHex[1],
            "blue" => PresetHex[2],
            "pink" => PresetHex[3],
            _ => TryHex(v, out var c) ? HexOf(c) : PresetHex[0],
        };
    }

    public static bool TryHex(string? raw, out Color color)
    {
        color = default;
        var v = (raw ?? "").Trim();
        if (v.StartsWith('#')) v = v[1..];
        if (v.Length == 3) v = string.Concat(v[0], v[0], v[1], v[1], v[2], v[2]);
        if (v.Length != 6 || !int.TryParse(v, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n)) return false;
        color = Color.FromArgb(255, (byte)((n >> 16) & 0xFF), (byte)((n >> 8) & 0xFF), (byte)(n & 0xFF));
        return true;
    }

    public static string HexOf(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Color AccentColor() => TryHex(NormalizeAccent(Current.Accent), out var c) ? c : Color.FromArgb(255, 94, 234, 212);

    public static bool HasBackground => !string.IsNullOrWhiteSpace(Current.BackgroundPath) && File.Exists(Current.BackgroundPath);

    /// <summary>Get-or-create a brush in Application.Resources, then update its Color in place.</summary>
    private static SolidColorBrush Brush(string key, Color color)
    {
        var res = Application.Current.Resources;
        if (res.TryGetValue(key, out var existing) && existing is SolidColorBrush sb)
        {
            sb.Color = color;
            return sb;
        }
        var brush = new SolidColorBrush(color);
        res[key] = brush;
        return brush;
    }

    public static void Apply(MainWindow window)
    {
        var a = Current;
        var c = AccentColor();
        var res = Application.Current.Resources;

        // 1) Accent: update scalar resources for newly created controls and mutate shared brushes
        //    for controls that already exist.
        res["SystemAccentColor"] = c;
        res["SystemAccentColorLight1"] = c;
        res["SystemAccentColorLight2"] = c;
        res["SystemAccentColorLight3"] = c;
        res["SystemAccentColorDark1"] = c;
        res["SystemAccentColorDark2"] = c;
        res["SystemAccentColorDark3"] = c;
        Brush("AccentFillColorDefaultBrush", c);
        Brush("AccentFillColorSecondaryBrush", Color.FromArgb(230, c.R, c.G, c.B));
        Brush("AccentFillColorTertiaryBrush", Color.FromArgb(70, c.R, c.G, c.B));
        Brush("AccentTextFillColorPrimaryBrush", Color.FromArgb(255, 255, 255, 255));
        Brush("AccentTextFillColorSecondaryBrush", Color.FromArgb(220, 255, 255, 255));

        // 2) Theme + opacity. Opacity only applies with a background image; without one the
        //    cards keep a fixed glass alpha so Mica/Acrylic remains visible and the slider is inert.
        var hasBg = HasBackground;
        var dark = (window.Content as FrameworkElement)?.ActualTheme == ElementTheme.Dark;
        var opacity = hasBg ? Math.Clamp(a.CardOpacity, 0.35, 1.0) : 0.86;
        var alpha = (byte)Math.Clamp(opacity * 255, 60, 255);
        var paneAlpha = (byte)Math.Clamp(alpha + 12, 0, 255);
        res["NavigationViewContentBackground"] = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        if (dark)
        {
            Brush("CardBackgroundFillColorDefaultBrush", Color.FromArgb(alpha, 16, 24, 20));
            Brush("CardBackgroundFillColorSecondaryBrush", Color.FromArgb(alpha, 22, 32, 27));
            Brush("LayerFillColorDefaultBrush", Color.FromArgb(alpha, 10, 16, 13));
            Brush("NavigationViewDefaultPaneBackground", Color.FromArgb(paneAlpha, 12, 20, 16));
            Brush("NavigationViewExpandedPaneBackground", Color.FromArgb(paneAlpha, 12, 20, 16));
        }
        else
        {
            Brush("CardBackgroundFillColorDefaultBrush", Color.FromArgb(alpha, 252, 253, 252));
            Brush("CardBackgroundFillColorSecondaryBrush", Color.FromArgb(alpha, 246, 249, 247));
            Brush("LayerFillColorDefaultBrush", Color.FromArgb(alpha, 255, 255, 255));
            Brush("NavigationViewDefaultPaneBackground", Color.FromArgb(paneAlpha, 244, 247, 245));
            Brush("NavigationViewExpandedPaneBackground", Color.FromArgb(paneAlpha, 244, 247, 245));
        }

        // 3) Backdrop / background image.
        if (hasBg)
        {
            var uri = new Uri("file:///" + a.BackgroundPath.Replace("\\", "/"));
            window.BackgroundImage.Source = new BitmapImage(uri);
            window.BackgroundImage.Opacity = Math.Clamp(a.BackgroundOpacity, 0.1, 1);
            window.BackgroundImage.Visibility = Visibility.Visible;
            window.BackgroundDim.Visibility = Visibility.Visible;
            window.SystemBackdrop = null;
        }
        else
        {
            window.BackgroundImage.Visibility = Visibility.Collapsed;
            window.BackgroundDim.Visibility = Visibility.Collapsed;
            window.SystemBackdrop = a.Glass switch
            {
                "acrylic" => new DesktopAcrylicBackdrop(),
                "none" => null,
                _ => new MicaBackdrop(),
            };
        }
    }
}
