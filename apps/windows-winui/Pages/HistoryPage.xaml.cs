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
        if (h is null) { HistorySub.Text = Loc.T("Common.AgentOffline"); return; }
        _series = h.Value.TryGetProperty("series", out var s) ? s.Clone() : null;
        var step = h.Value.TryGetProperty("step", out var st) ? st.GetInt32() : 0;
        HistorySub.Text = Loc.F("History.Step", step, Count("cpu"));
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
            var memSeries = key == "mem";
            if (memSeries) vals = vals.Select(v => v / 1073741824.0).ToList();
            var max = memSeries ? 32 : Math.Max(100, vals.Max());
            // WinUI 3: smooth Catmull-Rom -> cubic Bezier curve (the Web version uses straight segments).
            var pts = new List<Point>();
            for (var i = 0; i < vals.Count; i++)
                pts.Add(new Point(i * w / (vals.Count - 1), h - Math.Min(1, vals[i] / max) * (h - 8) - 4));
            var fig = new PathFigure { StartPoint = pts[0], IsClosed = false };
            for (var i = 0; i < pts.Count - 1; i++)
            {
                var p0 = pts[Math.Max(i - 1, 0)];
                var p1 = pts[i];
                var p2 = pts[i + 1];
                var p3 = pts[Math.Min(i + 2, pts.Count - 1)];
                var c1 = new Point(p1.X + (p2.X - p0.X) / 6.0, p1.Y + (p2.Y - p0.Y) / 6.0);
                var c2 = new Point(p2.X - (p3.X - p1.X) / 6.0, p2.Y - (p3.Y - p1.Y) / 6.0);
                fig.Segments.Add(new BezierSegment { Point1 = c1, Point2 = c2, Point3 = p2 });
            }
            var geo = new PathGeometry();
            geo.Figures.Add(fig);
            ChartCanvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
            {
                Stroke = new SolidColorBrush(Windows.UI.Color.FromArgb(255, Convert.ToByte(color.Substring(1, 2), 16), Convert.ToByte(color.Substring(3, 2), 16), Convert.ToByte(color.Substring(5, 2), 16))),
                StrokeThickness = 2.2,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Data = geo,
            });
        }
    }

    private void Stats()
    {
        HistoryStats.Children.Clear();
        if (_series is not { } s) return;
        foreach (var (key, label) in new[] { ("cpu", Loc.T("History.CpuLoad")), ("gpu", Loc.T("History.GpuLoad")), ("mem", Loc.T("History.MemUsage")) })
        {
            if (!s.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) continue;
            var vals = arr.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).ToList();
            if (vals.Count == 0) continue;
            var unit = key == "mem" ? " (GiB)" : "";
            if (key == "mem") vals = vals.Select(v => v / 1073741824.0).ToList();
            var text = Loc.F(
                "History.Stats",
                label,
                unit,
                vals[^1].ToString("0.#"),
                vals.Average().ToString("0.#"),
                vals.Max().ToString("0.#"),
                vals.Min().ToString("0.#"));
            HistoryStats.Children.Add(new Border
            {
                Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 10, 14, 10),
                Child = new TextBlock { Text = text, FontSize = 13 },
            });
        }
    }

    private void Chart_SizeChanged(object sender, SizeChangedEventArgs e) => Draw();
}
