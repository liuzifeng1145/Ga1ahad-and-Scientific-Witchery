using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Gasw.WinUI.Pages;

public sealed partial class HistoryPage : Page
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(4) };
    private JsonElement? _series;
    private int _seconds = 300;

    public HistoryPage()
    {
        InitializeComponent();
        Loaded += (_, _) => { _timer.Tick += Timer_Tick; _timer.Start(); _ = LoadAsync(); };
        Unloaded += (_, _) => { _timer.Stop(); _timer.Tick -= Timer_Tick; };
    }

    private async void Timer_Tick(object? sender, object e) => await LoadAsync();

    private async void Range_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (RangeBox.SelectedItem is ComboBoxItem item && int.TryParse(item.Tag?.ToString(), out var s))
        {
            _seconds = s;
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        var h = await AgentClient.Shared.GetAsync($"api/history?seconds={_seconds}");
        if (h is null) { HistorySub.Text = "Agent 未连接"; return; }
        _series = h.Value.TryGetProperty("series", out var s) ? s.Clone() : null;
        var step = h.Value.TryGetProperty("step", out var st) ? st.GetInt32() : 0;
        HistorySub.Text = $"步长 {step}s · 数据点 {Count("cpu")} · 实时刷新";
        Draw();
        Stats();
    }

    private int Count(string key) => _series is { } s && s.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array ? a.GetArrayLength() : 0;

    private void Draw()
    {
        ChartCanvas.Children.Clear();
        if (_series is not { } s || ChartCanvas.ActualWidth < 10) return;
        var w = ChartCanvas.ActualWidth;
        var h = ChartCanvas.ActualHeight;
        var lines = new[] { ("cpu", "#5eead4"), ("gpu", "#7dd3fc"), ("mem", "#e7c27a") };
        foreach (var (key, color) in lines)
        {
            if (!s.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
            var vals = arr.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).ToList();
            if (vals.Count < 2) continue;
            var max = Math.Max(100, vals.Max());
            var poly = new Polyline
            {
                Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(255, Convert.ToByte(color.Substring(1, 2), 16), Convert.ToByte(color.Substring(3, 2), 16), Convert.ToByte(color.Substring(5, 2), 16))),
                StrokeThickness = 2,
                Points = new PointCollection(),
            };
            for (var i = 0; i < vals.Count; i++)
                poly.Points.Add(new Point(i * w / (vals.Count - 1), h - Math.Min(1, vals[i] / max) * (h - 8) - 4));
            ChartCanvas.Children.Add(poly);
        }
    }

    private void Stats()
    {
        HistoryStats.Children.Clear();
        if (_series is not { } s) return;
        foreach (var (key, label) in new[] { ("cpu", "CPU 负载"), ("gpu", "GPU 负载"), ("mem", "内存占用") })
        {
            if (!s.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
            var vals = arr.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).ToList();
            if (vals.Count == 0) continue;
            HistoryStats.Children.Add(new Border
            {
                Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 10, 14, 10),
                Child = new TextBlock { Text = $"{label}   当前 {vals[^1]:0.#}   平均 {vals.Average():0.#}   最高 {vals.Max():0.#}   最低 {vals.Min():0.#}", FontSize = 13 },
            });
        }
    }

    private void Chart_SizeChanged(object sender, SizeChangedEventArgs e) => Draw();
}
