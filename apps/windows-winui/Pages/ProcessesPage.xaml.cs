using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gasw.WinUI.Pages;

public sealed partial class ProcessesPage : Page
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(2) };
    private bool _busy;

    public ProcessesPage()
    {
        InitializeComponent();
        Loaded += (_, _) => { _timer.Tick += Timer_Tick; _timer.Start(); _ = LoadAsync(); };
        Unloaded += (_, _) => { _timer.Stop(); _timer.Tick -= Timer_Tick; };
    }

    private async void Timer_Tick(object? sender, object e) => await LoadAsync();

    private async Task LoadAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var state = await AgentClient.Shared.GetAsync("api/state");
            if (state is null) { ProcCount.Text = Loc.T("Common.AgentOffline"); return; }
            var procs = state.Value.GetProperty("tick").GetProperty("processes").EnumerateArray()
                .Select(p => new
                {
                    Name = Str(p, "name"),
                    Pid = p.TryGetProperty("pid", out var pid) && pid.TryGetInt32(out var pi) ? pi : 0,
                    Cpu = p.TryGetProperty("cpu", out var c) && c.TryGetDouble(out var cv) ? cv : 0,
                    Mem = p.TryGetProperty("mem", out var m) && m.TryGetDouble(out var mv) ? mv : 0,
                })
                .OrderByDescending(p => p.Cpu).ThenByDescending(p => p.Mem).Take(20).ToList();
            ProcCount.Text = Loc.F("Processes.Count", procs.Count);
            ProcList.Children.Clear();
            foreach (var p in procs)
            {
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });
                var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
                name.Children.Add(new TextBlock { Text = p.Name, FontSize = 14, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                name.Children.Add(new TextBlock { Text = $"PID {p.Pid}", FontSize = 11, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorTertiaryBrush"], VerticalAlignment = VerticalAlignment.Center });
                row.Children.Add(name);
                var cpu = new TextBlock { Text = $"{p.Cpu:0.0}% CPU", FontSize = 13, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(cpu, 1); row.Children.Add(cpu);
                var mem = new TextBlock { Text = $"{p.Mem / 1048576:0} MB", FontSize = 13, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] };
                Grid.SetColumn(mem, 2); row.Children.Add(mem);
                ProcList.Children.Add(new Border
                {
                    Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                    BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 8, 14, 8), Child = row,
                });
            }
        }
        finally { _busy = false; }
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
