using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace Gasw.WinUI.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _loaded;

    public SettingsPage()
    {
        InitializeComponent();
        ThemeSystem.IsChecked = true;
        Loaded += async (_, _) => { await LoadAsync(); _loaded = true; };
    }

    private void LoadAppearance()
    {
        var a = Appearance.Current;
        SelectByTag(AccentBox, a.Accent);
        SelectByTag(GlassBox, a.Glass);
        OpacitySlider.Value = Math.Clamp(a.CardOpacity * 100, 35, 100);
        OpacityLabel.Text = $"{OpacitySlider.Value:0}%";
        BgLabel.Text = string.IsNullOrWhiteSpace(a.BackgroundPath) ? "当前：无（使用 Mica/Acrylic）" : "当前：" + a.BackgroundPath;
    }

    private void Appearance_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_loaded) return;
        if (AccentBox.SelectedItem is ComboBoxItem ac && ac.Tag is not null) Appearance.Current.Accent = ac.Tag.ToString()!;
        if (GlassBox.SelectedItem is ComboBoxItem gl && gl.Tag is not null) Appearance.Current.Glass = gl.Tag.ToString()!;
        Appearance.Save();
        App.ApplyAppearance();
    }

    private void Opacity_Changed(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        OpacityLabel.Text = $"{OpacitySlider.Value:0}%";
        if (!_loaded) return;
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
            BgLabel.Text = "当前：" + dest;
        }
        catch (Exception ex) { BgLabel.Text = "选择失败：" + ex.Message; }
    }

    private void ClearBg_Click(object sender, RoutedEventArgs e)
    {
        Appearance.Current.BackgroundPath = "";
        Appearance.Save();
        App.ApplyAppearance();
        BgLabel.Text = "当前：无（使用 Mica/Acrylic）";
    }

    private async Task LoadAsync()
    {
        var st = await AgentClient.Shared.GetAsync("api/settings");
        if (st is null)
        {
            AgentLine.Text = AgentClient.Shared.BaseUrl.Replace("http://", "").TrimEnd('/') + " · 未连接（请先启动 GASW.Agent）";
            RelayLine.Text = "中继：—";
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
            AgentLine.Text = $"{AgentClient.Shared.BaseUrl.Replace("http://", "").TrimEnd('/')} · Agent {S(device, "agentVersion")} · {S(device, "name")} · {S(device, "os")}";
        }
        LoadAppearance();
        var relay = await AgentClient.Shared.GetAsync("api/relay/status");
        RelayLine.Text = relay is not null
            ? $"中继：{S(relay.Value, "state")} · {S(relay.Value, "detail")} · {S(relay.Value, "relayUrl")}"
            : "中继：未连接";
    }

    private static void SelectByTag(ComboBox box, string tag)
    {
        foreach (var item in box.Items.OfType<ComboBoxItem>())
            if (item.Tag?.ToString() == tag) { box.SelectedItem = item; return; }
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
        DispatcherQueue.TryEnqueue(() => App.ApplyAppearance());
    }

    private static string S(JsonElement e, string name, string fallback = "") =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;
    private static double D(JsonElement e, string name, double fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : fallback;
    private static bool B(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}
