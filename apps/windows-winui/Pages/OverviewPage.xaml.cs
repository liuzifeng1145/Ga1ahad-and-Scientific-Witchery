using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Gasw.WinUI.Pages;

public sealed partial class OverviewPage : Page
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<string> _quickNames = new();
    private bool _busy;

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
                StatusText.Text = "未连接";
                DeviceName.Text = "等待 GASW Agent…";
                return;
            }
            OfflineBar.IsOpen = false;
            var root = state.Value;
            var snap = root.GetProperty("snapshot");
            var tick = root.GetProperty("tick");
            var device = snap.GetProperty("device");
            var metrics = tick.GetProperty("metrics");

            DeviceName.Text = Str(device, "name", "GASW");
            DeviceSub.Text = $"{Str(device, "os", "Windows")} · {Str(device, "cpuModel", "")} · {Str(device, "gpuModel", "")}";
            StatusText.Text = "实时 · Agent " + Str(device, "agentVersion", "?");
            UptimeText.Text = "运行时间 " + FormatUptime(Double(tick, "uptimeSec", 0));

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
            MemSubText.Text = total > 0 ? $"{used / total * 100:0}% · 总计 {FmtBytes(total)}" : "—";
            TempText.Text = Double(cpu, "temp", 0).ToString("0") + " °C";
            TempSubText.Text = $"GPU {Double(gpu, "temp", 0):0} °C · 热点 {Double(gpu, "hotspot", 0):0} °C";

            if (metrics.TryGetProperty("media", out var media))
            {
                var title = Str(media, "title", "");
                MediaTitle.Text = string.IsNullOrWhiteSpace(title) ? "未在播放" : title;
                MediaArtist.Text = Str(media, "artist", "") + (Str(media, "status", "") is { Length: > 0 } st ? " · " + st : "");
            }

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
                QuickSummary.Text = names.Count > 0 ? $"已配置 {names.Count} 项，点击直接启动" : "PC 尚未配置快捷启动";
            }
        }
        catch { OfflineBar.IsOpen = true; }
        finally { _busy = false; }
    }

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
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} 小时 {t.Minutes} 分" : $"{t.Minutes} 分 {t.Seconds} 秒";
    }

    private async void MediaPlay_Click(object sender, RoutedEventArgs e) => await AgentClient.Shared.InvokeAsync("media.transport", new() { ["action"] = "playpause" });
    private async void MediaNext_Click(object sender, RoutedEventArgs e) => await AgentClient.Shared.InvokeAsync("media.transport", new() { ["action"] = "next" });
    private async void MediaPrev_Click(object sender, RoutedEventArgs e) => await AgentClient.Shared.InvokeAsync("media.transport", new() { ["action"] = "prev" });
}
