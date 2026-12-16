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
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(5) };
    private JsonElement? _series;
    private int _range = 1800;
    private int _step;
    private long _from, _to;
    private long _domainFrom, _domainTo;
    private int _k;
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
            var state = await AgentClient.Shared.GetAsync("api/state");
            double uptime = 0;
            if (state is { } st0) { try { uptime = st0.GetProperty("tick").GetProperty("uptimeSec").GetDouble(); } catch { } }
            double sel = _range == 0 ? 86400 : _range;
            // The window is measured on the BOOT timeline: "since boot" = machine uptime; 1h/6h/24h are capped by uptime.
            double eff = Math.Max(5, Math.Min(sel, uptime > 0 ? uptime : sel));
            _uptime = uptime;
            var reqSeconds = (int)Math.Ceiling(eff);
            var h = await AgentClient.Shared.GetAsync($"api/history?seconds={reqSeconds}");
            if (h is null)
            {
                RangeInfo.Text = Loc.T("Common.AgentOffline");
                return;
            }
            _series = h.Value.TryGetProperty("series", out var s) ? s.Clone() : null;
            _step = h.Value.TryGetProperty("step", out var stp) && stp.ValueKind == JsonValueKind.Number ? stp.GetInt32() : 5;
            if (_step < 1) _step = 5;
            _to = h.Value.TryGetProperty("to", out var t) && t.ValueKind == JsonValueKind.Number ? t.GetInt64() : DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            int n = Count("cpu");
            _k = n;
            _effSpan = (long)Math.Ceiling(eff);
            _domainTo = _to;
            _domainFrom = _to - _effSpan;
            _from = _domainFrom;
            var rangeKey = _range == 1800 ? "History.Range30m" : _range == 3600 ? "History.Range1h" : _range == 21600 ? "History.Range6h" : "History.Range24h";
            string label = sel <= eff + _step * 1.5 ? Loc.T(rangeKey) : Loc.F("History.SinceBootSpan", FmtDur(_effSpan));
            var dataSpan = Math.Max(0, (n - 1) * (double)_step);
            var dataStartUptime = Math.Max(0, uptime - dataSpan);
            var info = label + " · " + Loc.F("History.StepLine", _step, n);
            if (dataSpan > 0 && dataSpan < eff - _step * 2) info += " · " + Loc.F("History.DataSince", "-" + FmtUptime(dataSpan));
            RangeInfo.Text = info;
            DrawAll();
            Stats();
            RenderDevices(state);
        }
        finally { _busy = false; }
    }

    private long _effSpan;
    private double _uptime;

    private static string FmtUptime(double sec)
    {
        if (sec <= 0) return "0h";
        var totalMin = (long)Math.Round(sec / 60.0);
        var hh = totalMin / 60; var mm = totalMin % 60;
        if (hh > 0) return mm > 0 ? $"{hh}h{mm:00}m" : $"{hh}h";
        return $"{Math.Max(1, mm)}m";
    }

    private static string FmtDur(long sec)
    {
        if (sec < 60) return Loc.F("Time.Seconds", sec);
        if (sec < 3600) return Loc.F("Time.Minutes", sec / 60);
        var totalMin = sec / 60; var hh = totalMin / 60; var mm = totalMin % 60;
        return mm > 0 ? Loc.F("Time.HoursMinutes", hh, mm) : Loc.F("Time.Hours", hh);
    }

    private List<double> TrimVals(string key)
    {
        var v = Vals(_series ?? default, key);
        if (_k > 0 && v.Count > _k) v = v.Skip(v.Count - _k).ToList();
        return v;
    }

    private int Count(string key) => _series is { } s && s.TryGetProperty(key, out var a) && a.ValueKind == JsonValueKind.Array ? a.GetArrayLength() : 0;

    private void Chart_SizeChanged(object sender, SizeChangedEventArgs e) => DrawAll();

    private void DrawAll()
    {
        if (_series is not { } s) return;
        // Same curve language as 0.3/0.4 Web: smooth Catmull-Rom + area gradient + fixed 0-100 scale.
        DrawChart(LoadCanvas, new[] { (Vals(_series ?? default, "cpu"), CpuColor), (Vals(_series ?? default, "gpu"), GpuColor), (Vals(_series ?? default, "memPct"), MemColor) }, 100, "%", "History.NoLoad");
        DrawChart(TempCanvas, new[] { (Positive(Vals(_series ?? default, "tempCpu")), TempCpuColor), (Positive(Vals(_series ?? default, "tempGpu")), TempGpuColor) }, 100, "°C", "History.NoTemp");
        var down = Vals(_series ?? default, "netDown");
        var up = Vals(_series ?? default, "netUp");
        var peak = Math.Max(1, Math.Max(down.DefaultIfEmpty(0).Max(), up.DefaultIfEmpty(0).Max()));
        DrawChart(NetCanvas, new[] { (down, DownColor), (up, UpColor) }, peak, "rate", "History.NoNet");
    }

    private static List<double> Vals(JsonElement s, string key)
    {
        if (!s.TryGetProperty(key, out var arr) || arr.ValueKind != JsonValueKind.Array) return new();
        return arr.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDouble()).Where(v => !double.IsNaN(v) && !double.IsInfinity(v)).ToList();
    }

    private static List<double> Positive(List<double> vals) => vals.Any(v => v > 0) ? vals.Select(v => v > 0 ? v : double.NaN).ToList() : new();

    private static Color Hex(string hex) => Color.FromArgb(255, Convert.ToByte(hex.Substring(1, 2), 16), Convert.ToByte(hex.Substring(3, 2), 16), Convert.ToByte(hex.Substring(5, 2), 16));

    /// <summary>
    /// 0.3/0.4 Web-style history chart: smooth Catmull-Rom through the real samples, area gradient,
    /// fixed Y scale (load/temperature 0-100; network 0-peak) and 3 Y-axis labels.
    /// </summary>
    private void DrawChart(Canvas canvas, (List<double> vals, Color color)[] series, double max, string unit, string emptyKey)
    {
        canvas.Children.Clear();
        var w = canvas.ActualWidth > 20 ? canvas.ActualWidth : 900;
        var h = canvas.ActualHeight > 20 ? canvas.ActualHeight : 170;
        var active = series.Where(x => x.vals.Count >= 2).ToList();
        if (active.Count == 0)
        {
            var empty = new TextBlock { Text = Loc.T(emptyKey), FontSize = 12, Foreground = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"] };
            canvas.Children.Add(empty);
            Canvas.SetLeft(empty, 12);
            Canvas.SetTop(empty, h / 2 - 10);
            return;
        }

        const double padL = 2, padR = 52, padT = 8, padB = 22;
        var plotW = w - padL - padR;
        var plotH = h - padT - padB;
        var grid = new SolidColorBrush(Color.FromArgb(30, 128, 128, 128));
        var axisBrush = (Brush)Application.Current.Resources["TextFillColorTertiaryBrush"];
        for (var i = 0; i <= 2; i++)
        {
            var y = padT + i * plotH / 2.0;
            if (i == 1) canvas.Children.Add(new Line { X1 = padL, X2 = w - padR, Y1 = y, Y2 = y, Stroke = grid, StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 2, 5 } });
            var val = max - max * i / 2.0;
            var label = new TextBlock { Text = AxisText(val, unit), FontSize = 10, Foreground = axisBrush };
            canvas.Children.Add(label);
            Canvas.SetLeft(label, w - padR + 6);
            Canvas.SetTop(label, y - 7);
        }

        if (_domainTo > _domainFrom)
        {
            for (var i = 0; i <= 3; i++)
            {
                var ago = (_domainTo - _domainFrom) * (3 - i) / 3.0;
                var tl = new TextBlock { Text = i == 3 ? Loc.T("History.Now") : "-" + FmtUptime(ago), FontSize = 10, Foreground = axisBrush };
                canvas.Children.Add(tl);
                var tx = padL + plotW * i / 3.0;
                Canvas.SetLeft(tl, Math.Clamp(tx - (i == 0 ? 0 : i == 3 ? 38 : 19), 0, w - 44));
                Canvas.SetTop(tl, h - 15);
            }
        }

        foreach (var (vals, color) in active)
        {
            var n = vals.Count;
            var pts = new List<Point>();
            for (var i = 0; i < n; i++)
            {
                var v = double.IsNaN(vals[i]) ? 0 : vals[i];
                var xspan = Math.Max(1, _domainTo - _domainFrom);
                var dataStart = _to - (n - 1) * (double)_step;
                pts.Add(new Point(padL + Math.Clamp((dataStart + i * (double)_step - _domainFrom) / xspan, 0, 1) * plotW, padT + (1 - Math.Clamp(v / Math.Max(1, max), 0, 1)) * plotH));
            }
            // Split into runs so a missing reading (NaN) breaks the curve instead of drawing 0.
            var runs = new List<List<Point>>();
            var current = new List<Point>();
            for (var i = 0; i < n; i++)
            {
                if (double.IsNaN(vals[i])) { if (current.Count >= 2) runs.Add(current); current = new List<Point>(); }
                else current.Add(pts[i]);
            }
            if (current.Count >= 2) runs.Add(current);

            foreach (var run in runs)
            {
                // Area fill first.
                var fillGeo = CurveGeometry(run, h - padB);
                var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
                grad.GradientStops.Add(new GradientStop { Color = Color.FromArgb(76, color.R, color.G, color.B), Offset = 0 });
                grad.GradientStops.Add(new GradientStop { Color = Color.FromArgb(0, color.R, color.G, color.B), Offset = 1 });
                canvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path { Fill = grad, Data = fillGeo });
                // Then the smooth line.
                canvas.Children.Add(new Microsoft.UI.Xaml.Shapes.Path
                {
                    Stroke = new SolidColorBrush(color), StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    Data = CurveGeometry(run, null),
                });
            }
        }
    }

    /// <summary>Catmull-Rom -> cubic Bezier through the points (same math as the 0.3/0.4 Web chart).</summary>
    private static PathGeometry CurveGeometry(List<Point> run, double? baseY)
    {
        var fig = new PathFigure { StartPoint = baseY.HasValue ? new Point(run[0].X, baseY.Value) : run[0], IsClosed = baseY.HasValue };
        if (baseY.HasValue) fig.Segments.Add(new LineSegment { Point = run[0] });
        for (var i = 0; i < run.Count - 1; i++)
        {
            var p0 = run[Math.Max(i - 1, 0)];
            var p1 = run[i];
            var p2 = run[i + 1];
            var p3 = run[Math.Min(i + 2, run.Count - 1)];
            fig.Segments.Add(new BezierSegment
            {
                Point1 = new Point(p1.X + (p2.X - p0.X) / 6.0, p1.Y + (p2.Y - p0.Y) / 6.0),
                Point2 = new Point(p2.X - (p3.X - p1.X) / 6.0, p2.Y - (p3.Y - p1.Y) / 6.0),
                Point3 = p2,
            });
        }
        if (baseY.HasValue) fig.Segments.Add(new LineSegment { Point = new Point(run[^1].X, baseY.Value) });
        var geo = new PathGeometry();
        geo.Figures.Add(fig);
        return geo;
    }

    private static string AxisText(double val, string unit)
    {
        if (unit == "%") return $"{val:0}%";
        if (unit == "°C") return $"{val:0}°C";
        return FmtRate(val);
    }

    private static double NiceCeil(double v)
    {
        if (v <= 1) return 1;
        var mag = Math.Pow(10, Math.Floor(Math.Log10(v)));
        var norm = v / mag;
        var nice = norm <= 1 ? 1 : norm <= 2 ? 2 : norm <= 5 ? 5 : 10;
        return nice * mag;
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
