using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gasw.WinUI.Pages;

public sealed partial class CapabilitiesPage : Page
{
    public CapabilitiesPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        CapList.Children.Clear();
        var r = await AgentClient.Shared.GetAsync("api/capabilities");
        if (r is null)
        {
            CapInfo.IsOpen = true;
            return;
        }
        CapInfo.IsOpen = false;
        if (!r.Value.TryGetProperty("capabilities", out var caps) || caps.ValueKind != JsonValueKind.Array) return;
        foreach (var c in caps.EnumerateArray())
        {
            var id = S(c, "id");
            var name = S(c, "name");
            var group = S(c, "group");
            var state = S(c, "state");
            var risk = S(c, "risk");
            var desc = S(c, "description");

            var panel = new StackPanel { Spacing = 6 };
            var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
            head.Children.Add(new TextBlock { Text = name, FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            head.Children.Add(new Border
            {
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["AccentFillColorTertiaryBrush"],
                CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2),
                Child = new TextBlock { Text = state, FontSize = 11 },
            });
            panel.Children.Add(head);
            panel.Children.Add(new TextBlock { Text = $"{id}  ·  {group}  ·  风险 {risk}", FontSize = 12, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] });
            panel.Children.Add(new TextBlock { Text = desc, FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"] });

            if (id == "media.transport")
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 6, 0, 0) };
                row.Children.Add(ActionButton("上一首", "prev"));
                row.Children.Add(ActionButton("播放/暂停", "playpause"));
                row.Children.Add(ActionButton("下一首", "next"));
                panel.Children.Add(row);
            }

            CapList.Children.Add(new Border
            {
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(18),
                Child = panel,
            });
        }
    }

    private Button ActionButton(string text, string action)
    {
        var b = new Button { Content = text };
        b.Click += async (_, _) => await AgentClient.Shared.InvokeAsync("media.transport", new() { ["action"] = action });
        return b;
    }

    private static string S(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
