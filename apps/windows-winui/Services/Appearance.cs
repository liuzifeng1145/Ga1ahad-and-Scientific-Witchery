using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.UI;

namespace Gasw.WinUI.Services;

public sealed class AppearanceSettings
{
    public string Accent { get; set; } = "teal";       // teal | gold | blue | pink
    public double CardOpacity { get; set; } = 0.82;    // 0.35 .. 1.0
    public string Glass { get; set; } = "mica";        // mica | acrylic | none
    public string BackgroundPath { get; set; } = "";
    public double BackgroundOpacity { get; set; } = 0.55;
}

/// <summary>WinUI 3-only appearance: Mica/Acrylic glass, accent, panel opacity and custom background image.</summary>
public static class Appearance
{
    public static AppearanceSettings Current { get; private set; } = Load();

    private static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GASW", "winui-appearance.json");

    private static AppearanceSettings Load()
    {
        try { if (File.Exists(FilePath)) return JsonSerializer.Deserialize<AppearanceSettings>(File.ReadAllText(FilePath), new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new(); }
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

    public static Color AccentColor()
    {
        return Current.Accent switch
        {
            "gold" => Color.FromArgb(255, 231, 194, 122),
            "blue" => Color.FromArgb(255, 125, 211, 252),
            "pink" => Color.FromArgb(255, 244, 114, 182),
            _ => Color.FromArgb(255, 94, 234, 212),
        };
    }

    public static void Apply(MainWindow window)
    {
        var a = Current;
        var c = AccentColor();
        var res = Application.Current.Resources;
        res["SystemAccentColor"] = c;
        res["SystemAccentColorLight1"] = c;
        res["SystemAccentColorLight2"] = c;
        res["SystemAccentColorLight3"] = c;
        res["SystemAccentColorDark1"] = c;
        res["SystemAccentColorDark2"] = c;
        res["SystemAccentColorDark3"] = c;
        res["AccentFillColorDefaultBrush"] = new SolidColorBrush(c);
        res["AccentFillColorSecondaryBrush"] = new SolidColorBrush(Color.FromArgb(230, c.R, c.G, c.B));
        res["AccentFillColorTertiaryBrush"] = new SolidColorBrush(Color.FromArgb(70, c.R, c.G, c.B));

        res["NavigationViewContentBackground"] = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        var alpha = (byte)Math.Clamp(a.CardOpacity * 255, 80, 255);
        var paneAlpha = (byte)Math.Clamp(alpha + 20, 0, 255);
        var dark = (window.Content as FrameworkElement)?.ActualTheme == ElementTheme.Dark;
        if (dark)
        {
            res["CardBackgroundFillColorDefaultBrush"] = new SolidColorBrush(Color.FromArgb(alpha, 16, 24, 20));
            res["CardBackgroundFillColorSecondaryBrush"] = new SolidColorBrush(Color.FromArgb(alpha, 22, 32, 27));
            res["LayerFillColorDefaultBrush"] = new SolidColorBrush(Color.FromArgb(alpha, 10, 16, 13));
            res["NavigationViewDefaultPaneBackground"] = new SolidColorBrush(Color.FromArgb(paneAlpha, 12, 20, 16));
            res["NavigationViewExpandedPaneBackground"] = new SolidColorBrush(Color.FromArgb(paneAlpha, 12, 20, 16));
        }
        else
        {
            res["CardBackgroundFillColorDefaultBrush"] = new SolidColorBrush(Color.FromArgb(alpha, 252, 253, 252));
            res["CardBackgroundFillColorSecondaryBrush"] = new SolidColorBrush(Color.FromArgb(alpha, 246, 249, 247));
            res["LayerFillColorDefaultBrush"] = new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255));
            res["NavigationViewDefaultPaneBackground"] = new SolidColorBrush(Color.FromArgb(paneAlpha, 244, 247, 245));
            res["NavigationViewExpandedPaneBackground"] = new SolidColorBrush(Color.FromArgb(paneAlpha, 244, 247, 245));
        }

        var hasBg = !string.IsNullOrWhiteSpace(a.BackgroundPath) && File.Exists(a.BackgroundPath);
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

