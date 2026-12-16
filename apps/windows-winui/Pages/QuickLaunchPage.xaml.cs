using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gasw.WinUI.Pages;

public sealed partial class QuickLaunchPage : Page
{
    public QuickLaunchPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var name = NewName.Text.Trim();
        var path = NewPath.Text.Trim();
        if (name.Length == 0 || path.Length == 0) return;
        await AgentClient.Shared.PostAsync("api/quicklaunch/add", new { name, path });
        NewName.Text = ""; NewPath.Text = "";
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        QuickList.Children.Clear();
        var r = await AgentClient.Shared.GetAsync("api/quicklaunch");
        if (r is null || !r.Value.TryGetProperty("apps", out var apps) || apps.ValueKind != JsonValueKind.Array)
        {
            QuickInfo.IsOpen = true;
            return;
        }
        QuickInfo.IsOpen = false;
        var count = 0;
        foreach (var a in apps.EnumerateArray())
        {
            var name = S(a, "name");
            var path = S(a, "path");
            if (name.Length == 0) continue;
            count++;
            var row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = new StackPanel { Spacing = 2 };
            text.Children.Add(new TextBlock { Text = name, FontSize = 15, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            text.Children.Add(new TextBlock { Text = path, FontSize = 11, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorTertiaryBrush"], TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(text);
            var btn = new Button { Content = Loc.T("Common.Launch"), VerticalAlignment = VerticalAlignment.Center };
            var del = new Button { Content = Loc.T("Common.Delete"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) };
            del.Click += async (_, _) => { del.IsEnabled = false; await AgentClient.Shared.PostAsync("api/quicklaunch/remove", new { id = S(a, "id") }); await LoadAsync(); };
            var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            acts.Children.Add(btn); acts.Children.Add(del);
            Grid.SetColumn(acts, 1);
            btn.Click += async (_, _) => { btn.IsEnabled = false; await AgentClient.Shared.InvokeAsync("process.launch", new() { ["target"] = name }); btn.IsEnabled = true; };
            row.Children.Add(acts);
            QuickList.Children.Add(new Border
            {
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
                BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(16, 12, 16, 12),
                Child = row,
            });
        }
        if (count == 0)
            QuickList.Children.Add(new TextBlock { Text = Loc.T("QuickLaunch.Empty"), FontSize = 13, Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["TextFillColorSecondaryBrush"], TextWrapping = TextWrapping.Wrap });
    }

    private static string S(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
