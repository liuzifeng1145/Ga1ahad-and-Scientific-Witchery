using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Gasw.WinUI.Pages;

public sealed partial class OverviewPage : Page
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<string> _quickNames = new();
    private bool _busy;
    private bool _mediaPlaying;

    public OverviewPage()
    {
        InitializeComponent();
        Loaded += (_, _) => { _timer.Tick += Timer_Tick; _timer.Start(); _ = RefreshAsync(); };
        Unloaded += (_, _) => { _timer.Stop(); _timer.Tick -= Timer_Tick; };
    }

    private async void Timer_Tick(object? sender, object e) => await RefreshAsync();

    private static string FmtBytes(double bytes) => bytes >= 1073741824 ? $"{bytes / 1073741824:0.0} GiB" : $"{bytes / 1048576:0} MiB";

    private async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var state = await AgentClient.Shared.GetAsync("api/state");
            if (state is null)
            {
                OfflineBar.IsOpen = true;
                StatusText.Text = Loc.T("Overview.StatusOffline");
                DeviceName.Text = Loc.T("Overview.WaitingAgent");
                return;
            }
            OfflineBar.IsOpen = false;
            var root = state.Value;
            var snap = root.GetProperty("snapshot");
            var tick = root.GetProperty("tick");
            var device = snap.GetProperty("device");
            var metrics = tick.GetProperty("metrics");

            DeviceName.Text = Str(device, "name", "Ga1ahad and Scientific Witchery");
            DeviceSub.Text = $"{Str(device, "os", "Windows")} · {Str(device, "cpuModel", "")} · {Str(device, "gpuModel", "")}";
            StatusText.Text = Loc.F("Overview.StatusLive", Str(device, "agentVersion", "?"));
            UptimeText.Text = Loc.F("Overview.Uptime", FormatUptime(Double(tick, "uptimeSec", 0)));

            var cpu = metrics.GetProperty("cpu");
            var gpu = metrics.GetProperty("gpu");
            var mem = metrics.GetProperty("memory");
            CpuLoadText.Text = Double(cpu, "load", 0).ToString("0") + "%";
            CpuSubText.Text = $"{Double(cpu, "temp", 0):0} °C · {Double(cpu, "clock", 0):0} MHz · {Double(cpu, "power", 0):0.0} W";
            GpuLoadText.Text = Double(gpu, "load", 0).ToString("0") + "%";
            GpuSubText.Text = $"{Double(gpu, "temp", 0):0} °C · {Double(gpu, "power", 0):0.0} W · {Double(gpu, "clock", 0):0} MHz";
            var used = Double(mem, "used", 0);
            var total = Double(mem, "total", 0);
            MemText.Text = FmtBytes(used);
            MemSubText.Text = total > 0
                ? Loc.F("Overview.MemSub", $"{used / total * 100:0}", FmtBytes(total))
                : "—";
            TempText.Text = Double(cpu, "temp", 0).ToString("0") + " °C";
            TempSubText.Text = Loc.F("Overview.TempSub", $"{Double(gpu, "temp", 0):0}", $"{Double(gpu, "hotspot", 0):0}");

            RenderDetails(metrics, tick);
            UpdateMediaCard(metrics);

            var quick = await AgentClient.Shared.GetAsync("api/quicklaunch");
            if (quick is not null && quick.Value.TryGetProperty("apps", out var apps) && apps.ValueKind == JsonValueKind.Array)
            {
                var names = apps.EnumerateArray().Select(a => Str(a, "name", "")).Where(n => n.Length > 0).ToList();
                if (!names.SequenceEqual(_quickNames))
                {
                    _quickNames.Clear();
                    _quickNames.AddRange(names);
                    QuickPanel.Children.Clear();
                    foreach (var name in names) QuickPanel.Children.Add(MakeQuickButton(name));
                }
                QuickSummary.Text = names.Count > 0
                    ? Loc.F("Overview.QuickConfigured", names.Count)
                    : Loc.T("Overview.QuickNotConfigured");
            }
        }
        catch { OfflineBar.IsOpen = true; }
        finally { _busy = false; }
    }


    private void RenderDetails(JsonElement metrics, JsonElement tick)
    {
        DetailPanel.Children.Clear();
        var cpu = metrics.GetProperty("cpu");
        var gpu = metrics.GetProperty("gpu");
        var mem = metrics.GetProperty("memory");
        var net = metrics.GetProperty("network");
        var hist = tick.TryGetProperty("hist", out var h) ? h : default;
        var powerTotals = metrics.TryGetProperty("powerTotals", out var pt) ? pt : default;
        var power = metrics.TryGetProperty("power", out var pw) ? pw : default;

        var vram = (Double(gpu, "memUsed", 0) / 1024).ToString("0") + " MB / " + (Double(gpu, "memTotal", 0) / 1073741824).ToString("0.0") + " GB";
        var r1 = Row(); r1.Children.Add(Card(Loc.T("Overview.Processor"), Stack(
            Big(Double(cpu, "load", 0).ToString("0") + "%", Loc.T("Overview.Load"), Loc.T("Overview.CpuModelSub")),
            Mini(hist, "cpu", "#5eead4"),
            Line(Loc.T("Overview.Temp"), Double(cpu, "temp", 0).ToString("0") + " °C", Loc.T("Overview.Freq"), Double(cpu, "clock", 0).ToString("0") + " MHz"),
            Line(Loc.T("Overview.Power"), Double(cpu, "power", 0).ToString("0.0") + " W", Loc.T("Overview.Voltage"), Double(cpu, "voltage", 0).ToString("0.000") + " V"))));
        r1.Children.Add(Card(Loc.T("Overview.Gpu"), Stack(
            Big(Double(gpu, "load", 0).ToString("0") + "%", Loc.T("Overview.Load"), Str(gpu, "name", "GPU")),
            Mini(hist, "gpu", "#7dd3fc"),
            Line(Loc.T("Overview.Temp"), Double(gpu, "temp", 0).ToString("0") + " °C", Loc.T("Overview.Hotspot"), Double(gpu, "hotspot", 0).ToString("0") + " °C"),
            Line(Loc.T("Overview.Power"), Double(gpu, "power", 0).ToString("0.0") + " W", Loc.T("Overview.Freq"), Double(gpu, "clock", 0).ToString("0") + " MHz"),
            Line(Loc.T("Overview.Vram"), vram, Loc.T("Overview.Fan"), Double(gpu, "fanPercent", 0).ToString("0") + "%"))));
        Column(r1); DetailPanel.Children.Add(r1);

        var r2 = Row();
        r2.Children.Add(Card(Loc.T("Overview.Power"), Stack(
            Big(Double(powerTotals, "estimate", 0).ToString("0") + " W", Loc.T("Overview.SystemEstimate"), Loc.T("Overview.SystemEstimateSub")),
            Line("CPU", Double(powerTotals, "cpu", 0).ToString("0.0") + " W", "GPU", Double(powerTotals, "gpu", 0).ToString("0.0") + " W"),
            Line(Loc.T("Overview.PowerSupply"), power.ValueKind == JsonValueKind.Object && power.TryGetProperty("plugged", out var pg) && pg.ValueKind == JsonValueKind.True ? Loc.T("Overview.Ac") : Loc.T("Overview.Battery"), "PSU", powerTotals.ValueKind == JsonValueKind.Object && powerTotals.TryGetProperty("psu", out var psu) && psu.ValueKind == JsonValueKind.Number ? psu.GetDouble().ToString("0") + " W" : "—"))));
        var used = Double(mem, "used", 0); var total = Double(mem, "total", 0);
        var mp = Stack(
            Big(FmtBytes(used), Loc.F("Overview.MemUsed", $"{(total > 0 ? used / total * 100 : 0):0}"), Loc.F("Overview.MemTotal", FmtBytes(total))),
            Bar(total > 0 ? used / total * 100 : 0),
            Line(Loc.T("Overview.MemCache"), FmtBytes(Double(mem, "cached", 0)), Loc.T("Overview.Speed"), Double(mem, "speed", 0).ToString("0") + " MT/s"));
        if (mem.TryGetProperty("slots", out var slots) && slots.ValueKind == JsonValueKind.Array)
            foreach (var sl in slots.EnumerateArray())
                mp.Children.Add(new TextBlock { Text = $"{Str(sl, "name", "")} · {FmtBytes(Double(sl, "size", 0))} · {Str(sl, "type", "")} · {Str(sl, "vendor", "")}", FontSize = 11, Foreground = Muted() });
        r2.Children.Add(Card(Loc.T("Overview.Mem"), mp));
        Column(r2); DetailPanel.Children.Add(r2);

        var r3 = Row();
        r3.Children.Add(Card(Loc.T("Overview.Network"), Stack(
            Big(FmtRate(Double(net, "downBps", 0)), Loc.T("Overview.DownLabel"), Loc.F("Overview.UploadSub", FmtRate(Double(net, "upBps", 0)))),
            Line(Loc.T("Overview.Nic"), Str(net, "ifaceName", "—"), "IP", Str(net, "ifaceIp", "—")),
            Line(Loc.T("Overview.Type"), Str(net, "ifaceType", "—"), Loc.T("Overview.LinkSpeed"), Double(net, "linkMbps", 0) > 0 ? Double(net, "linkMbps", 0).ToString("0") + " Mbps" : "—"))));
        var dp = Stack();
        if (metrics.TryGetProperty("storage", out var st1) && st1.ValueKind == JsonValueKind.Array)
            foreach (var d in st1.EnumerateArray())
            {
                dp.Children.Add(new TextBlock
                {
                    Text = Loc.F("Overview.DiskReadWriteActivity", DriveName(d), FmtRate(Double(d, "readBps", 0)), FmtRate(Double(d, "writeBps", 0)), $"{Double(d, "busy", 0):0}"),
                    FontSize = 12,
                    Foreground = Muted(),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });
                dp.Children.Add(Bar(Double(d, "busy", 0)));
            }
        r3.Children.Add(Card(Loc.T("Overview.DiskActivityTitle"), dp));
        Column(r3); DetailPanel.Children.Add(r3);

        var r4 = Row();
        var sp = Stack();
        if (metrics.TryGetProperty("storage", out var st2) && st2.ValueKind == JsonValueKind.Array)
            foreach (var d in st2.EnumerateArray())
            {
                var u = Double(d, "used", 0); var t = Double(d, "total", 0);
                sp.Children.Add(new TextBlock
                {
                    Text = Loc.F("Overview.StorageLine", DriveName(d), FmtBytes(u), FmtBytes(t), FmtBytes(Double(d, "free", 0)), $"{Double(d, "temp", 0):0}"),
                    FontSize = 12,
                    Foreground = Muted(),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                });
                sp.Children.Add(Bar(t > 0 ? u / t * 100 : 0));
            }
        r4.Children.Add(Card(Loc.T("Overview.StorageSpace"), sp));
        var fp = Stack();
        if (metrics.TryGetProperty("fans", out var fans) && fans.ValueKind == JsonValueKind.Array)
            foreach (var f in fans.EnumerateArray())
                fp.Children.Add(Line(Str(f, "name", Loc.T("Overview.Fan")), Double(f, "rpm", 0).ToString("0") + " RPM", Loc.T("Overview.GpuDuty"), Double(gpu, "fanPercent", 0).ToString("0") + "%"));
        fp.Children.Add(Line(Loc.T("Overview.PowerSupply"), power.ValueKind == JsonValueKind.Object && power.TryGetProperty("plugged", out var pl) && pl.ValueKind == JsonValueKind.True ? Loc.T("Overview.AcPlugged") : Loc.T("Overview.BatteryPower"), Loc.T("Overview.Battery"), power.ValueKind == JsonValueKind.Object && power.TryGetProperty("batteryPercent", out var bp) && bp.ValueKind == JsonValueKind.Number ? bp.GetDouble().ToString("0") + "%" : "—"));
        r4.Children.Add(Card(Loc.T("Overview.FansPower"), fp));
        Column(r4); DetailPanel.Children.Add(r4);
    }

    /// <summary>
    /// Render the media card from Agent metrics.media. The Agent reports status as the Windows
    /// SMTC enum (Playing / Paused / Stopped / Unknown / ...), so it is mapped onto localized
    /// state labels and the main button becomes Pause while playing. Called on every refresh,
    /// including when media disappears, so stale "playing" text can never stick around.
    /// </summary>
    private void UpdateMediaCard(JsonElement metrics)
    {
        var hasMedia = metrics.TryGetProperty("media", out var media) && media.ValueKind == JsonValueKind.Object;
        var rawTitle = hasMedia ? Str(media, "title", "").Trim() : "";
        var rawArtist = hasMedia ? Str(media, "artist", "").Trim() : "";
        var rawStatus = hasMedia ? Str(media, "status", "").Trim().ToLowerInvariant() : "";
        var playing = rawStatus is "playing" or "play";
        var paused = rawStatus is "paused" or "pause";
        var active = playing || paused;

        _mediaPlaying = playing;
        if (MediaPlayButton.Content is SymbolIcon icon)
            icon.Symbol = playing ? Symbol.Pause : Symbol.Play;

        var stateLabel = playing
            ? Loc.T("Overview.MediaPlaying")
            : paused
                ? Loc.T("Overview.MediaPaused")
                : Loc.T("Overview.MediaStopped");

        // Never claim "not playing" while the Agent reports playback: if the session has no title
        // yet, show the localized playback state itself instead of falling back to the idle text.
        MediaTitle.Text = rawTitle.Length > 0
            ? rawTitle
            : active
                ? stateLabel
                : Loc.T("Overview.NotPlaying");

        // Artist line: "artist · localized state". When the title itself is the state label
        // (title missing), don't repeat the state; fall back to "—" if there is nothing else.
        var parts = new List<string>();
        if (rawArtist.Length > 0) parts.Add(rawArtist);
        if (hasMedia && rawTitle.Length > 0) parts.Add(stateLabel);
        MediaArtist.Text = parts.Count > 0 ? string.Join(" · ", parts) : "—";
    }

    /// <summary>Drive label for the disk/storage rows: "C: 64WinXP"; falls back to the id alone when the volume has no label.</summary>
    private static string DriveName(JsonElement d)
    {
        var id = Str(d, "id", "");
        // Volume labels are data and stay as-is; the only generic Agent label in this slot is
        // the "磁盘" fallback, which Loc.Agent localizes (unknown labels fall through unchanged).
        var label = Loc.Agent(Str(d, "label", "").Trim());
        return label.Length == 0 ? id : $"{id} {label}";
    }

    private static Grid Row() { var g = new Grid { ColumnSpacing = 12 }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); return g; }
    private static void Column(Grid g) { if (g.Children.Count > 1) Grid.SetColumn((FrameworkElement)g.Children[1], 1); }
    private static Brush Muted() => (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];
    private static Border Card(string title, UIElement body) { var sp = new StackPanel { Spacing = 8 }; sp.Children.Add(new TextBlock { Text = title, FontSize = 12, Foreground = Muted() }); sp.Children.Add(body); return new Border { Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"], BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"], BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(18), Child = sp }; }
    private static StackPanel Stack(params UIElement[] items) { var sp = new StackPanel { Spacing = 7 }; foreach (var it in items) sp.Children.Add(it); return sp; }
    private static UIElement Big(string value, string label, string sub) { var sp = new StackPanel { Spacing = 2 }; var h = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 }; h.Children.Add(new TextBlock { Text = value, FontSize = 30, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold }); h.Children.Add(new TextBlock { Text = label, FontSize = 12, VerticalAlignment = VerticalAlignment.Bottom, Foreground = Muted(), Margin = new Thickness(0, 0, 0, 7) }); sp.Children.Add(h); if (!string.IsNullOrWhiteSpace(sub)) sp.Children.Add(new TextBlock { Text = sub, FontSize = 12, Foreground = Muted(), TextTrimming = TextTrimming.CharacterEllipsis }); return sp; }
    private static UIElement Line(string k1, string v1, string k2, string v2) { var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }); g.Children.Add(new TextBlock { Text = $"{k1}  {v1}", FontSize = 12, Foreground = Muted(), TextTrimming = TextTrimming.CharacterEllipsis }); var t = new TextBlock { Text = $"{k2}  {v2}", FontSize = 12, Foreground = Muted(), TextTrimming = TextTrimming.CharacterEllipsis }; Grid.SetColumn(t, 1); g.Children.Add(t); return g; }
    private static ProgressBar Bar(double pct, double height = 8) => new() { Minimum = 0, Maximum = 100, Value = Math.Clamp(pct, 0, 100), Height = height };
    private static Canvas Mini(JsonElement hist, string key, string color) { var canvas = new Canvas { Height = 46, Width = 560 }; if (hist.ValueKind != JsonValueKind.Object || !hist.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) return canvas; var vals = arr.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).ToList(); if (vals.Count < 2) return canvas; var max = Math.Max(100, vals.Max()); var poly = new Polyline { Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(255, Convert.ToByte(color.Substring(1, 2), 16), Convert.ToByte(color.Substring(3, 2), 16), Convert.ToByte(color.Substring(5, 2), 16))), StrokeThickness = 1.8, Points = new PointCollection() }; for (var i = 0; i < vals.Count; i++) poly.Points.Add(new Point(i * 560.0 / (vals.Count - 1), 46 - Math.Min(1, vals[i] / max) * 40 - 3)); canvas.Children.Add(poly); return canvas; }
    private static string FmtRate(double bps) => bps >= 1048576 ? $"{bps / 1048576:0.0} MiB/s" : bps >= 1024 ? $"{bps / 1024:0.0} KiB/s" : $"{bps:0} B/s";

    private Button MakeQuickButton(string name)
    {
        var text = new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis };
        var btn = new Button
        {
            Content = text,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            Padding = new Thickness(12, 8, 12, 8),
        };
        btn.Click += async (_, _) =>
        {
            btn.IsEnabled = false;
            await AgentClient.Shared.InvokeAsync("process.launch", new() { ["target"] = name });
            btn.IsEnabled = true;
        };
        return btn;
    }

    private static string Str(JsonElement e, string name, string fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;

    private static double Double(JsonElement e, string name, double fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) ? d : fallback;

    private static string FormatUptime(double sec)
    {
        var t = TimeSpan.FromSeconds(sec);
        return t.TotalHours >= 1
            ? Loc.F("Overview.UptimeHM", (int)t.TotalHours, t.Minutes)
            : Loc.F("Overview.UptimeMS", t.Minutes, t.Seconds);
    }

    private async void MediaPlay_Click(object sender, RoutedEventArgs e)
    {
        var before = _mediaPlaying;
        var ok = await AgentClient.Shared.InvokeAsync("media.transport", new() { ["action"] = "playpause" });
        // The Agent's SMTC bridge consumes commands on a ~2 s loop; poll until the reported
        // state flips so the icon / state label reflect the toggle even before the next tick.
        if (ok) await RefreshAfterTransportAsync(() => _mediaPlaying != before);
    }

    private async void MediaNext_Click(object sender, RoutedEventArgs e) => await TransportAndRefreshAsync("next");
    private async void MediaPrev_Click(object sender, RoutedEventArgs e) => await TransportAndRefreshAsync("prev");

    private async Task TransportAndRefreshAsync(string action)
    {
        var ok = await AgentClient.Shared.InvokeAsync("media.transport", new() { ["action"] = action });
        if (ok) await RefreshAfterTransportAsync();
    }

    private async Task RefreshAfterTransportAsync(Func<bool>? until = null)
    {
        for (var i = 0; i < 6; i++)
        {
            await Task.Delay(500);
            await RefreshAsync();
            if (until is not null && until()) return;
        }
    }
}
