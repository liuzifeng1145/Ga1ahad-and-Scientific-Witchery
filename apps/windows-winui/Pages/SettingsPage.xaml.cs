using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Gasw.WinUI.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _loaded;
    private readonly List<TextBox> _curveT = new();
    private readonly List<TextBox> _curveP = new();
    private bool _curveReady;

    public SettingsPage()
    {
        InitializeComponent();
        RestoreThemeSelection();
        SelectByTag(LanguageBox, Loc.CurrentTag);
        Loaded += async (_, _) => { await LoadAsync(); _loaded = true; };
    }

    private static string Host => AgentClient.Shared.BaseUrl.Replace("http://", "").TrimEnd('/');

    /// <summary>
    /// Keep the theme the user picked before the page was rebuilt. Changing language rebuilds
    /// the current page; without this, the radio buttons would reset the window to "System".
    /// On first construction (or when App.MainWindow is not assigned yet) the theme is the default.
    /// </summary>
    private void RestoreThemeSelection()
    {
        var theme = (App.MainWindow?.Content as FrameworkElement)?.RequestedTheme ?? ElementTheme.Default;
        if (theme == ElementTheme.Light) ThemeLight.IsChecked = true;
        else if (theme == ElementTheme.Dark) ThemeDark.IsChecked = true;
        else ThemeSystem.IsChecked = true;
    }

    private async void Language_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loaded) return;
        if (LanguageBox.SelectedItem is not ComboBoxItem { Tag: string tag } || tag == Loc.CurrentTag) return;
        await App.ChangeLanguageAsync(tag);
    }

    /// <summary>
    /// Called after POST /api/settings {lang} finishes, which may be after the language change
    /// already rebuilt this page. Shows whether the choice reached the Agent or only applies
    /// to this session (Agent offline).
    /// </summary>
    public void ShowLanguageSaveState(bool saved)
    {
        LanguageHint.Text = Loc.T(saved ? "Settings.LanguageSaved" : "Settings.LanguageOffline");
    }

    private static readonly (string Tag, string Hex)[] AccentPresets =
    {
        ("teal", "#5EEAD4"), ("gold", "#E7C27A"), ("blue", "#7DD3FC"), ("pink", "#F472B2"),
    };

    private void LoadAppearance()
    {
        var a = Appearance.Current;
        var hex = Appearance.NormalizeAccent(a.Accent);
        var preset = AccentPresets.FirstOrDefault(p => p.Hex == hex);
        if (preset.Tag is not null) SelectByTag(AccentBox, preset.Tag); else AccentBox.SelectedItem = null;
        AccentHexBox.Text = hex;
        AccentSwatch.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Appearance.AccentColor());
        AccentHint.Text = "";
        SelectByTag(GlassBox, a.Glass);
        OpacitySlider.Value = Math.Clamp(a.CardOpacity * 100, 35, 100);
        RefreshOpacityState();
        BgLabel.Text = string.IsNullOrWhiteSpace(a.BackgroundPath)
            ? Loc.T("Settings.CurrentNone")
            : Loc.F("Settings.CurrentPath", a.BackgroundPath);
    }

    /// <summary>Panel opacity is only meaningful with a background image; without one Mica/Acrylic uses a fixed glass alpha.</summary>
    private void RefreshOpacityState()
    {
        if (OpacitySlider is null || OpacityLabel is null) return;
        var hasBg = Appearance.HasBackground;
        OpacitySlider.IsEnabled = hasBg;
        OpacityLabel.Text = hasBg ? $"{OpacitySlider.Value:0}%" : Loc.T("Settings.OpacityRequiresBackground");
    }

    private void Appearance_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loaded) return;
        var accentChanged = false;
        if (ReferenceEquals(sender, AccentBox) || ReferenceEquals(sender, GlassBox))
        {
            if (AccentBox.SelectedItem is ComboBoxItem ac && ac.Tag is string tag && AccentPresets.Any(p => p.Tag == tag))
            {
                Appearance.Current.Accent = AccentPresets.First(p => p.Tag == tag).Hex;
                if (AccentHexBox is not null) AccentHexBox.Text = Appearance.Current.Accent;
                accentChanged = true;
            }
            if (GlassBox.SelectedItem is ComboBoxItem gl && gl.Tag is not null) Appearance.Current.Glass = gl.Tag.ToString()!;
            Appearance.Save();
            if (accentChanged)
            {
                AccentSwatch.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Appearance.AccentColor());
                AccentHint.Text = "";
                App.ApplyAppearance(rebuildPage: true);
            }
            else App.ApplyAppearance();
        }
    }

    private void ApplyAccentHex_Click(object sender, RoutedEventArgs e)
    {
        var raw = AccentHexBox.Text.Trim();
        if (!Appearance.TryHex(raw, out _))
        {
            AccentHint.Text = Loc.T("Settings.InvalidHex");
            return;
        }
        Appearance.Current.Accent = Appearance.NormalizeAccent(raw);
        AccentHexBox.Text = Appearance.Current.Accent;
        AccentSwatch.Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Appearance.AccentColor());
        AccentHint.Text = "";
        // Clear preset selection when a custom hex is used.
        var preset = AccentPresets.FirstOrDefault(p => p.Hex == Appearance.Current.Accent);
        if (preset.Tag is not null) SelectByTag(AccentBox, preset.Tag); else AccentBox.SelectedItem = null;
        Appearance.Save();
        App.ApplyAppearance(rebuildPage: true);
    }

    private void Opacity_Changed(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (OpacityLabel is null) return;
        if (Appearance.HasBackground) OpacityLabel.Text = $"{OpacitySlider.Value:0}%";
        if (!_loaded) return;
        if (!Appearance.HasBackground) return;
        Appearance.Current.CardOpacity = Math.Clamp(OpacitySlider.Value / 100.0, 0.35, 1.0);
        Appearance.Save();
        App.ApplyAppearance();
    }

    private async void PickBg_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".png"); picker.FileTypeFilter.Add(".jpg"); picker.FileTypeFilter.Add(".jpeg"); picker.FileTypeFilter.Add(".webp");
            InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindow));
            var file = await picker.PickSingleFileAsync();
            if (file is null) return;
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GASW");
            Directory.CreateDirectory(dir);
            var dest = Path.Combine(dir, "winui-background" + Path.GetExtension(file.Name));
            File.Copy(file.Path, dest, true);
            Appearance.Current.BackgroundPath = dest;
            Appearance.Save();
            App.ApplyAppearance();
            RefreshOpacityState();
            BgLabel.Text = Loc.F("Settings.CurrentPath", dest);
        }
        catch (Exception ex) { BgLabel.Text = Loc.F("Settings.BgPickFailed", ex.Message); }
    }

    private void ClearBg_Click(object sender, RoutedEventArgs e)
    {
        Appearance.Current.BackgroundPath = "";
        Appearance.Save();
        App.ApplyAppearance();
        RefreshOpacityState();
        BgLabel.Text = Loc.T("Settings.CurrentNone");
    }

    private async Task LoadAsync()
    {
        // Appearance and language are local/WinUI concerns; load them even when the Agent is offline.
        LoadAppearance();
        var st = await AgentClient.Shared.GetAsync("api/settings");
        if (st is null)
        {
            AgentLine.Text = Loc.F("Settings.AgentOfflineLine", Host);
            RelayLine.Text = Loc.T("Settings.RelayDash");
            RenderThresholds(null);
            return;
        }
        var s = st.Value;
        DeviceNameBox.Text = S(s, "deviceName");
        var sample = (int)D(s, "sampleMs", 1000);
        SelectByTag(SampleBox, sample.ToString());
        SelectByTag(SourceBox, S(s, "sourcePreference", "auto"));
        QuietSwitch.IsOn = B(s, "quietEnabled");
        QuietStart.Text = ((int)D(s, "quietStart", 0)).ToString();
        QuietEnd.Text = ((int)D(s, "quietEnd", 6)).ToString();
        QuietMax.Text = ((int)D(s, "quietMax", 50)).ToString();
        AutoStartSwitch.IsOn = B(s, "autoStart");

        var state = await AgentClient.Shared.GetAsync("api/state");
        if (state is not null)
        {
            var device = state.Value.GetProperty("snapshot").GetProperty("device");
            AgentLine.Text = $"{Host} · Agent {S(device, "agentVersion")} · {S(device, "name")} · {S(device, "os")}";
        }
        RenderCurveEditor(S(s, "fanCurve", ""));
        FanSlider.Value = Math.Clamp(D(s, "fanPercent", 50), 30, 100);
        FanStateLine.Text = Loc.F(
            "Settings.FanState",
            $"{D(s, "fanPercent", 50):0}",
            Loc.T(S(s, "fanCurve", "").Length > 0 ? "Settings.CurveConfigured" : "Settings.CurveNotConfigured"),
            S(s, "fanProfile", "—"));
        FanPresetHint.Text = Loc.T(B(s, "afterburnerInstalled") ? "Settings.AfterburnerDetected" : "Settings.AfterburnerMissing");
        RenderThresholds(state);
        var relay = await AgentClient.Shared.GetAsync("api/relay/status");
        if (relay is not null)
        {
            // state/detail are Agent-served (zh-CN); localize them and show the detail when present
            // (it describes the state, e.g. "Online via relay"), otherwise the state label. relayUrl
            // is data. AgentLine above intentionally keeps the device name untranslated: it is data.
            var relayParts = new List<string>();
            var relayDetail = Loc.Agent(S(relay.Value, "detail"));
            var relayState = Loc.State(S(relay.Value, "state"));
            if (relayDetail.Length > 0) relayParts.Add(relayDetail);
            else if (relayState.Length > 0) relayParts.Add(relayState);
            var relayUrl = S(relay.Value, "relayUrl");
            if (relayUrl.Length > 0) relayParts.Add(relayUrl);
            RelayLine.Text = relayParts.Count > 0
                ? Loc.F("Settings.RelayLine", string.Join(" · ", relayParts))
                : Loc.T("Settings.RelayOffline");
        }
        else RelayLine.Text = Loc.T("Settings.RelayOffline");
    }


    private static readonly int[][] DefaultCurve = { new[]{30,30}, new[]{35,40}, new[]{40,45}, new[]{45,55}, new[]{50,65}, new[]{55,75}, new[]{60,90}, new[]{65,100} };

    private void RenderCurveEditor(string spec)
    {
        var pts = spec.Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split(':'))
            .Where(a => a.Length == 2 && int.TryParse(a[0], out _) && int.TryParse(a[1], out _))
            .Select(a => new[] { int.Parse(a[0]), int.Parse(a[1]) }).ToList();
        if (pts.Count < 2) pts = DefaultCurve.ToList();
        if (_curveReady) return;
        _curveReady = true;
        _curveT.Clear(); _curveP.Clear(); CurvePanel.Children.Clear();
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        head.Children.Add(new TextBlock { Text = Loc.T("Settings.TempAxis"), Width = 60, FontSize = 11, Foreground = Secondary() });
        foreach (var pt in pts) head.Children.Add(new TextBlock { Text = pt[0].ToString(), Width = 72, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, Foreground = Secondary() });
        CurvePanel.Children.Add(head);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row.Children.Add(new TextBlock { Text = Loc.T("Settings.SpeedAxis"), Width = 60, FontSize = 11, VerticalAlignment = VerticalAlignment.Center, Foreground = Secondary() });
        foreach (var pt in pts)
        {
            var t = new TextBox { Width = 72, Text = pt[0].ToString(), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
            _curveT.Add(t);
            row.Children.Add(t);
        }
        CurvePanel.Children.Add(row);
        var row2 = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        row2.Children.Add(new TextBlock { Text = Loc.T("Settings.SpeedAxis"), Width = 60, FontSize = 11, Foreground = Secondary() });
        foreach (var pt in pts)
        {
            var p = new TextBox { Width = 72, Text = pt[1].ToString(), FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center };
            _curveP.Add(p);
            row2.Children.Add(p);
        }
        CurvePanel.Children.Add(row2);
    }

    private async void SaveCurve_Click(object sender, RoutedEventArgs e)
    {
        var pts = new List<int[]>();
        for (var i = 0; i < _curveT.Count && i < _curveP.Count; i++)
            if (int.TryParse(_curveT[i].Text, out var t) && int.TryParse(_curveP[i].Text, out var p))
                pts.Add(new[] { Math.Clamp(t, 20, 100), Math.Clamp(p, 30, 100) });
        pts = pts.OrderBy(x => x[0]).ToList();
        var r = await AgentClient.Shared.PostAsync("api/fan", new { curve = true, points = pts });
        CurveHint.Text = Loc.T(r is not null ? "Settings.CurveSaved" : "Settings.CurveSaveFailed");
    }

    private void ResetCurve_Click(object sender, RoutedEventArgs e)
    {
        for (var i = 0; i < _curveT.Count && i < DefaultCurve.Length; i++) { _curveT[i].Text = DefaultCurve[i][0].ToString(); _curveP[i].Text = DefaultCurve[i][1].ToString(); }
        CurveHint.Text = Loc.T("Settings.CurveDefaultsFilled");
    }

    private void FanSlider_Changed(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (FanPctLabel is not null) FanPctLabel.Text = $"{FanSlider.Value:0}%";
    }

    private async void ManualFan_Click(object sender, RoutedEventArgs e)
    {
        var r = await AgentClient.Shared.PostAsync("api/fan", new { percent = (int)FanSlider.Value });
        CurveHint.Text = r is not null ? Loc.F("Settings.ManualSet", $"{FanSlider.Value:0}") : Loc.T("Settings.ManualSetFailed");
        await LoadAsync();
    }

    private async void CurveFan_Click(object sender, RoutedEventArgs e)
    {
        var r = await AgentClient.Shared.PostAsync("api/fan", new { curve = true });
        CurveHint.Text = Loc.T(r is not null ? "Settings.CurveEnabled" : "Settings.CurveEnableFailed");
        await LoadAsync();
    }

    private async void AutoFan_Click(object sender, RoutedEventArgs e)
    {
        var r = await AgentClient.Shared.PostAsync("api/fan", new { auto = true });
        CurveHint.Text = Loc.T(r is not null ? "Settings.FirmwareControl" : "Settings.FirmwareFailed");
        await LoadAsync();
    }

    private async void Preset_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag } || !int.TryParse(tag, out var n)) return;
        var r = await AgentClient.Shared.PostAsync("api/fan", new { profile = n });
        FanPresetHint.Text = r is null ? Loc.T("Settings.PresetFailed") : Loc.F("Settings.PresetSwitched", n);
    }

    private void RenderThresholds(JsonElement? state)
    {
        ThresholdList.Children.Clear();
        if (state is null) { ThresholdList.Children.Add(new TextBlock { Text = Loc.T("Common.AgentOffline"), FontSize = 12, Foreground = Secondary() }); return; }
        try
        {
            var snap = state.Value.GetProperty("snapshot");
            var metrics = state.Value.GetProperty("tick").GetProperty("metrics");
            var cpuTemp = metrics.GetProperty("cpu").GetProperty("temp").GetDouble();
            var gpuTemp = metrics.GetProperty("gpu").GetProperty("temp").GetDouble();
            if (snap.TryGetProperty("thresholds", out var th) && th.ValueKind == JsonValueKind.Array)
                foreach (var t in th.EnumerateArray())
                {
                    var key = S(t, "key");
                    var label = key == "cpu.temp" ? Loc.T("Settings.CpuTemp") : key == "gpu.temp" ? Loc.T("Settings.GpuTemp") : key;
                    var cur = key.StartsWith("gpu") ? gpuTemp : cpuTemp;
                    ThresholdList.Children.Add(new TextBlock
                    {
                        Text = Loc.F("Settings.ThresholdLine", label, $"{D(t, "warn", 85):0}", $"{D(t, "crit", 95):0}", $"{cur:0}"),
                        FontSize = 13,
                        Foreground = Secondary(),
                    });
                }
        }
        catch { ThresholdList.Children.Add(new TextBlock { Text = Loc.T("Settings.ThresholdReadFailed"), FontSize = 12, Foreground = Secondary() }); }
    }

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        UpdateLine.Text = Loc.T("Settings.Checking");
        var u = await AgentClient.Shared.GetAsync("api/update");
        if (u is null) { UpdateLine.Text = Loc.T("Settings.CheckFailed"); return; }
        var current = S(u.Value, "current", "?");
        var latest = S(u.Value, "latest", "?");
        var available = u.Value.TryGetProperty("available", out var av) && av.ValueKind == JsonValueKind.True;
        UpdateLine.Text = available
            ? Loc.F("Settings.UpdateAvailable", latest, current)
            : Loc.F("Settings.UpdateLatest", current, latest);
        InstallUpdateBtn.IsEnabled = available;
    }

    private async void InstallUpdate_Click(object sender, RoutedEventArgs e)
    {
        UpdateLine.Text = Loc.T("Settings.Downloading");
        var r = await AgentClient.Shared.PostAsync("api/update/install", new { });
        UpdateLine.Text = Loc.T(r is null ? "Settings.InstallFailed" : "Settings.InstallSubmitted");
    }

    private static Brush Secondary() => (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];

    private static void SelectByTag(ComboBox box, string tag)
    {
        foreach (var item in box.Items.OfType<ComboBoxItem>())
            if (item.Tag?.ToString() == tag) { box.SelectedItem = item; return; }
    }

    private async void SaveExactSample_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(SampleExact.Text.Trim(), out var ms)) { UpdateLine.Text = Loc.T("Settings.SampleInteger"); return; }
        ms = Math.Clamp(ms, 200, 10000);
        await AgentClient.Shared.PostAsync("api/settings", new { sampleMs = ms });
        await LoadAsync();
    }

    private async void SaveDevice_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(DeviceNameBox.Text)) return;
        await AgentClient.Shared.PostAsync("api/settings", new { deviceName = DeviceNameBox.Text.Trim() });
        await LoadAsync();
    }

    private async void SaveSampling_Click(object sender, RoutedEventArgs e)
    {
        var payload = new Dictionary<string, object?>();
        if (SampleBox.SelectedItem is ComboBoxItem s && s.Tag is not null) payload["sampleMs"] = int.Parse(s.Tag.ToString()!);
        if (SourceBox.SelectedItem is ComboBoxItem src && src.Tag is not null) payload["sourcePreference"] = src.Tag.ToString();
        if (payload.Count > 0) await AgentClient.Shared.PostAsync("api/settings", payload);
        await LoadAsync();
    }

    private async void SaveQuiet_Click(object sender, RoutedEventArgs e)
    {
        await AgentClient.Shared.PostAsync("api/settings", new
        {
            quietEnabled = QuietSwitch.IsOn,
            quietStart = int.TryParse(QuietStart.Text, out var qs) ? qs : 0,
            quietEnd = int.TryParse(QuietEnd.Text, out var qe) ? qe : 6,
            quietMax = int.TryParse(QuietMax.Text, out var qm) ? qm : 50,
        });
        await LoadAsync();
    }

    private async void SaveAutoStart_Click(object sender, RoutedEventArgs e)
    {
        await AgentClient.Shared.PostAsync("api/settings", new { autoStart = AutoStartSwitch.IsOn });
        await LoadAsync();
    }

    private void Theme_Checked(object sender, RoutedEventArgs e)
    {
        if (App.MainWindow?.Content is not FrameworkElement root) return;
        if (ThemeLight.IsChecked == true) root.RequestedTheme = ElementTheme.Light;
        else if (ThemeDark.IsChecked == true) root.RequestedTheme = ElementTheme.Dark;
        else root.RequestedTheme = ElementTheme.Default;
        if (!_loaded) return;
        // Re-create the current page after the theme has settled so text/brushes resolve for the
        // new theme and native controls pick up the custom accent color.
        DispatcherQueue.TryEnqueue(() => App.ApplyAppearance(rebuildPage: true));
    }

    private static string S(JsonElement e, string name, string fallback = "") =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;
    private static double D(JsonElement e, string name, double fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : fallback;
    private static bool B(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
