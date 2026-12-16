using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Gasw.WinUI.Pages;

public sealed partial class SourcesPage : Page
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };

    public SourcesPage()
    {
        InitializeComponent();
        Loaded += (_, _) => { _timer.Tick += Timer_Tick; _timer.Start(); _ = LoadAsync(); };
        Unloaded += (_, _) => { _timer.Stop(); _timer.Tick -= Timer_Tick; };
    }

    private async void Timer_Tick(object? sender, object e) => await LoadAsync();

    private async Task LoadAsync()
    {
        var state = await AgentClient.Shared.GetAsync("api/state");
        SourceList.Children.Clear();
        if (state is not null)
        {
            try
            {
                var src = state.Value.GetProperty("snapshot").GetProperty("sources");
                if (src.TryGetProperty("items", out var items))
                {
                    foreach (var it in items.EnumerateArray())
                    {
                        var name = Str(it, "label");
                        var st = Str(it, "state");
                        var detail = Str(it, "detail");
                        var count = it.TryGetProperty("sensors", out var sc) && sc.TryGetInt32(out var n) ? n : 0;
                        var parts = new List<string>();
                        if (st.Length > 0) parts.Add(st);
                        if (detail.Length > 0) parts.Add(detail);
                        parts.Add(Loc.F("Sources.ReadingCount", count));
                        SourceList.Children.Add(new Border
                        {
                            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 16, 12),
                            Child = new StackPanel
                            {
                                Spacing = 3,
                                Children =
                                {
                                    new TextBlock { Text = name, FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                                    new TextBlock { Text = string.Join(" · ", parts), FontSize = 12, Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] },
                                },
                            },
                        });
                    }
                }
            }
            catch { }
        }

        var pair = await AgentClient.Shared.GetAsync("api/pair");
        if (pair is not null)
        {
            PairPin.Text = "PIN " + Str(pair.Value, "pin");
            var eps = pair.Value.TryGetProperty("endpoints", out var e) && e.ValueKind == JsonValueKind.Array
                ? string.Join("   ", e.EnumerateArray().Select(x => x.GetString()))
                : "";
            PairEndpoints.Text = eps;
        }
        else { PairPin.Text = "PIN —"; PairEndpoints.Text = Loc.T("Common.AgentOffline"); }

        var relay = await AgentClient.Shared.GetAsync("api/relay/status");
        if (relay is not null) { RelayState.Text = Str(relay.Value, "state") + " · " + Str(relay.Value, "detail"); RelayDetail.Text = Str(relay.Value, "relayUrl"); }
        else { RelayState.Text = Loc.T("Common.AgentOffline"); RelayDetail.Text = ""; }
    }

    private static string Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
