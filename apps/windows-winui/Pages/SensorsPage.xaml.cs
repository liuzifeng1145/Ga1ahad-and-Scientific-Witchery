using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gasw.WinUI.Pages;

public sealed partial class SensorsPage : Page
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly List<(string Id, string Name, string Source, string Unit)> _meta = new();
    private Dictionary<string, double> _values = new();
    private bool _loadedMeta;

    public SensorsPage()
    {
        InitializeComponent();
        Loaded += (_, _) => { _timer.Tick += Timer_Tick; _timer.Start(); _ = LoadAsync(); };
        Unloaded += (_, _) => { _timer.Stop(); _timer.Tick -= Timer_Tick; };
    }

    private async void Timer_Tick(object? sender, object e) => await LoadAsync();

    private async Task LoadAsync()
    {
        var state = await AgentClient.Shared.GetAsync("api/state");
        if (state is null) { SensorCount.Text = "Agent 未连接"; return; }
        var root = state.Value;
        if (!_loadedMeta)
        {
            try
            {
                var sensors = root.GetProperty("snapshot").GetProperty("sensors");
                foreach (var s in sensors.EnumerateArray())
                    _meta.Add((Str(s, "id"), Str(s, "name"), Str(s, "source"), Str(s, "unit")));
                _loadedMeta = true;
            }
            catch { }
        }
        _values = new();
        try
        {
            foreach (var p in root.GetProperty("tick").GetProperty("sensors").EnumerateObject())
                if (p.Value.ValueKind == JsonValueKind.Number) _values[p.Name] = p.Value.GetDouble();
        }
        catch { }
        Render();
    }

    private void Render()
    {
        var q = SearchBox.Text?.Trim() ?? "";
        var rows = _meta.Where(m => q.Length == 0 || m.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || m.Id.Contains(q, StringComparison.OrdinalIgnoreCase)).Take(80).ToList();
        SensorCount.Text = $"共 {_meta.Count} 项 · 显示 {rows.Count} 项 · 来自 AIDA64 / HWiNFO / 内置引擎";
        SensorList.Children.Clear();
        foreach (var m in rows)
        {
            var val = _values.TryGetValue(m.Id, out var v) ? v.ToString("0.##") : "—";
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { Spacing = 1 };
            left.Children.Add(new TextBlock { Text = m.Name, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            left.Children.Add(new TextBlock { Text = $"{m.Id} · {m.Source}", FontSize = 11, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorTertiaryBrush"] });
            row.Children.Add(left);
            var right = new TextBlock { Text = $"{val} {m.Unit}".Trim(), FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(right, 1);
            row.Children.Add(right);
            SensorList.Children.Add(new Border
            {
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 9, 14, 9), Child = row,
            });
        }
    }

    private void Search_Changed(object sender, TextChangedEventArgs e) => Render();

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
