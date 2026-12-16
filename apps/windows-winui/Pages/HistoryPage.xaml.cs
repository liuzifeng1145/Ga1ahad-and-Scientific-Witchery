using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace Gasw.WinUI.Pages;

public sealed partial class HistoryPage : Page
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(4) };
    private JsonElement? _series;
    private int _range = 3600;
    private int _step;
    private bool _busy;

    private static readonly Color CpuColor = Hex("#5EEAD4");
    private static readonly Color GpuColor = Hex("#7DD3FC");
    private static readonly Color MemColor = Hex("#E7C27A");
    private static readonly Color TempCpuColor = Hex("#FB7185");
    private static readonly Color TempGpuColor = Hex("#7DD3FC");
    private static readonly Color DownColor = Hex("#FBBF24");
    private static readonly Color UpColor = Hex("#F472B6");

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
            _range = s;
            await LoadAsync();
        }
    }

    private async Task LoadAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var h = await AgentClient.Shared.GetAsync($"api/history?seconds={_range}");
            if (h is null)
            {
                RangeInfo.Text = Loc.T("Common.AgentOffline");
                return;
            }
            _series = h.Value.TryGetProperty("series", out var s) ? s.Clone() : null;
            _step = h.Value.TryGetProperty("step", out var st) && st.ValueKind == JsonValueKind.Number ? st.GetInt32() : 0;
            var rangeKey = _range == 3600 ? "History.Range1h" : _range == 21600 ? "History.Range6h" : "History.Range24h";
            RangeInfo.Text = Loc.T(rangeKey) + " 路 " + Loc.F("History.StepLine", _step, Count("cpu"));
            DrawAll();
            Stats();
            var state = await AgentClient.Shared.GetAsync("api/state");
            RenderDevices(state);
        }
        finally { _busy = false; }
    }

    private int Count(string key) => _series is { } s && s.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array ? a.GetArrayLength() : 0;

    private void Chart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawAll();

    private void DrawAll()
    {
        if (_series is not { } s) return;
        DrawChart(LoadCanvas, new[]
        {
            (Vals(s, "cpu"), CpuColor),
            (Vals(s, "gpu"), GpuColor),
            (Vals(s, "memPct"), MemColor),
        }, 100, "History.NoLoad");
        DrawChart(TempCanvas, new[]
        {
            (Positive(Vals(s, "tempCpu")), TempCpuColor),
            (Positive(Vals(s, "tempGpu")), TempGpuColor),
        }, 100, "History.NoTemp");
        var down = Vals(s, "netDown");
        var up = Vals(s, "netUp");
        var peak = Math.Max(1, Math.Max(down.DefaultIfEmpty(0).Max(), up.DefaultIfEmpty(0).Max())) * 1.1;
        DrawChart(NetCanvas, new[] { (down, DownColor), (up, UpColor) }, peak, "History.NoNet");
    }

    private static List<double> Vals(JsonElement s, string key)
    {
        if (!s.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) return new();
        return arr.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).Where(v => !double.IsNaN(v) && !double.IsInfinity(v)).ToList();
    }

    private static List<double> Positive(List<double> vals) => vals.Any(v => v > 0) ? vals.Select(v => v > 0 ? v : double.NaN).ToList() : new();

    private static Color Hex(string hex) => Color.FromArgb(255, Convert.ToByte(hex.Substring(1, 2), 16), Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16));

    /// <summary>Smooth Catmull-Rom 鈫?cubic Bezier chart with a dashed grid and a localized empty state.</summary>
    private static void DrawChart(Canvas canvas, (List<double> vals, Color color)[] series, double max, string emptyKey)
    {
        canvas.Children.Clear();
        var w = canvas.ActualWidth > 20 ? canvas.ActualWidth : 900;
        var h = canvas.ActualHeight > 20 ? canvas.ActualHeight : 190;
        var active = series.Where(x => x.vals.Count >= 2).ToList();
        if (active.Count == 0)
        {
            canvas.Children.Add(new TextBlock { Text = Loc.T(emptyKey), FontSize = 12, Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"] });
            Canvas.SetLeft(canvas.Children[^1] as TextBlock, 12);
            Canvas.SetTop(canvas.Children[^1] as TextBlock, h / 2 - 10);
            return;
        }

        var grid = new SolidColorBrush(Color.FromArgb(34, 128, 128, 128));
        for (var i = 0; i <= 4; i++)
        {
            var y = 8 + i * (h - 24) / 4.0;
            canvas.Children.Add(new Line { X1 = 0, X2 = w - 44, Y1 = y, Y2 = y, Stroke = grid, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 2, 5 } });
        }

        foreach (var (vals, color) in active)
        {
            var n = vals.Count;
            var pts = new List<Point>();
            for (var i = 0; i < n; i++)
            {
                var v = double.IsNaN(vals[i]) ? 0 : vals[i];
                pts.Add(new Point(i * (w - 44.0) / (n - 1), 8 + (1 - Math.Clamp(v / Math.Max(1, max), 0, 1)) * (h - 24)));
            }
            // Break the curve at missing values (NaN) by splitting into runs.
            var runs = new List<List<Point>>();
            var current = new List<Point>();
            for (var i = 0; i < n; i++)
            {
                if (double.IsNaN(vals[i]))
                {
                    if (current.Count >= 2) runs.Add(current);
                    current = new List<Point>();
                }
                else current.Add(pts[i]);
            }
            if (current.Count >= 2) runs.Add(current);

            foreach (var run in runs)
            {
                var fig = new PathFigure { StartPoint = run[0], IsClosed = false };
                for (var i = 0; i < run.Count - 1; i++)
                {
                    var p0 = run[Math.Max(i - 1, 0)];
                    var p1 = run[i];
                    var p2 = run[i + 1];
                    var p3 = run[Math.Min(i + 2, run.Count - 1)];
                    var c1 = new Point(p1.X + (p2.X - p0.X) / 6.0, p1.Y + (p2.Y - p0.Y) / 6.0);
                    var c2 = new Point(p2.X - (p3.X - p1.X) / 6.0, p2.Y - (p3.Y - p1.Y) / 6.0);
                    fig.Segments.Add(new BezierSegment { Point1 = c1, Point2 = c2, Point3 = p2 });
                }
                var geo = new PathGeometry();
                geo.Figures.Add(fig);
                canvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
                {
                    Stroke = new SolidColorBrush(color),
                    StrokeThickness = 2.2,
                    StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Data = geo,
                });
            }
        }
    }

    private void Stats()
    {
        if (_series is not { } s) return;
        static string Rate(List<double> v, string label) => v.Count == 0 ? $"{label}  {Loc.T("History.NoReading")}" : $"{label}  " + Loc.F("History.StatsRate", Fmt0(v[^1]), Fmt0(v.Average()), Fmt0(v.Max()), Fmt0(v.Min()));
        static string Temp(List<double> v, string label) { var p = v.Where(x => x > 0).ToList(); return p.Count == 0 ? $"{label}  {Loc.T("History.NoReading")}" : $"{label}  " + Loc.F("History.StatsTemp", Fmt0(p[^1]), Fmt0(p.Average()), Fmt0(p.Max()), Fmt0(p.Min())); }
        LoadStats.Text = string.Join("\n", new[]
        {
            Rate(Vals(s, "cpu"), Loc.T("History.CpuLoad")),
            Rate(Vals(s, "gpu"), Loc.T("History.GpuLoad")),
            Rate(Vals(s, "memPct"), Loc.T("History.LegendMemRate")),
        });
        TempStats.Text = string.Join("\n", new[]
        {
            Temp(Vals(s, "tempCpu"), Loc.T("History.LegendCpuTemp")),
            Temp(Vals(s, "tempGpu"), Loc.T("History.LegendGpuTemp")),
        });
        var down = Vals(s, "netDown"); var up = Vals(s, "netUp");
        NetStats.Text = down.Count == 0 && up.Count == 0
            ? Loc.T("History.NoReading")
            : Loc.F("History.StatsNet",
                down.Count > 0 ? FmtRate(down[^1]) : "—", down.Count > 0 ? FmtRate(down.Max()) : "—",
                up.Count > 0 ? FmtRate(up[^1]) : "—", up.Count > 0 ? FmtRate(up.Max()) : "—");
    }

    private static string Fmt0(double v) => v.ToString("0");

    private static string FmtRate(double bps) => bps >= 1048576 ? $"{bps / 1048576:0.0} MiB/s" : bps >= 1024 ? $"{bps / 1024:0.0} KiB/s" : $"{bps:0} B/s";

    private void RenderDevices(JsonElement? state)
    {
        DevicesPanel.Children.Clear();
        var list = new List<(string Kind, string Name, string Detail)>();
        if (state is { } st)
        {
            try
            {
                if (st.GetProperty("tick").GetProperty("metrics").TryGetProperty("externalDevices", out var arr) && arr.ValueKind == JsonValueKind.Array)
                    foreach (var d in arr.EnumerateArray())
                        list.Add((Str(d, "kind"), Str(d, "name"), Str(d, "detail")));
            }
            catch { }
        }
        DevicesInfo.Text = list.Count > 0 ? Loc.F("History.DeviceCount", list.Count) : Loc.T("History.ConnectedOnly");
        if (list.Count == 0)
        {
            DevicesPanel.Children.Add(new TextBlock { Text = Loc.T("History.NoDevices"), FontSize = 12, Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] });
            return;
        }
        foreach (var (kind, name, detail) in list)
        {
            var row = new Grid { ColumnSpacing = 8 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var key = kind switch { "storage" => "History.KindStorage", "usb" => "History.KindUsb", "bluetooth" => "History.KindBluetooth", "gamepad" => "History.KindGamepad", _ => "" };
            var badgeText = key.Length > 0 ? Loc.T(key) : kind;
            var badge = new Border
            {
                Background = (Brush)Application.Current.Resources["AccentFillColorTertiaryBrush"],
                CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2), VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock { Text = badgeText, FontSize = 11 },
            };
            row.Children.Add(badge);
            var nm = new TextBlock { Text = name, FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(nm, 1); row.Children.Add(nm);
            var dt = new TextBlock { Text = detail, FontSize = 11, Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"], VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 420 };
            Grid.SetColumn(dt, 2); row.Children.Add(dt);
            DevicesPanel.Children.Add(new Border
            {
                Background = (Brush)Application.Current.Resources["LayerFillColorDefaultBrush"],
                BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 7, 10, 7), Child = row,
            });
        }
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}

