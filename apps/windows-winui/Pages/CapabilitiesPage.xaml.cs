using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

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
        if (r is null) { CapInfo.IsOpen = true; return; }
        CapInfo.IsOpen = false;
        if (!r.Value.TryGetProperty("capabilities", out var caps) || caps.ValueKind != JsonValueKind.Array) return;
        foreach (var c in caps.EnumerateArray()) CapList.Children.Add(BuildCard(c));
    }

    private Border BuildCard(JsonElement c)
    {
        var id = S(c, "id");
        var panel = new StackPanel { Spacing = 6 };
        var head = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        head.Children.Add(new TextBlock { Text = S(c, "name"), FontSize = 16, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        head.Children.Add(new Border
        {
            Background = (Brush)Application.Current.Resources["AccentFillColorTertiaryBrush"],
            CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 2),
            Child = new TextBlock { Text = S(c, "state") + " · 风险 " + S(c, "risk"), FontSize = 11 },
        });
        panel.Children.Add(head);
        panel.Children.Add(new TextBlock { Text = $"{id} · {S(c, "group")} · 目标 {S(c, "target")}", FontSize = 12, Foreground = Secondary() });
        panel.Children.Add(new TextBlock { Text = S(c, "description"), FontSize = 13, TextWrapping = TextWrapping.Wrap, Foreground = Secondary() });

        var controls = new Dictionary<string, Func<object?>>();
        var values = new Dictionary<string, Control>();
        string? enumKey = null, enumTarget = null;

        if (c.TryGetProperty("params", out var ps) && ps.ValueKind == JsonValueKind.Array)
        {
            foreach (var p in ps.EnumerateArray())
            {
                var pname = S(p, "name");
                var ptype = S(p, "type");
                var pdesc = S(p, "description");
                var row = new StackPanel { Spacing = 3, Margin = new Thickness(0, 4, 0, 0) };
                row.Children.Add(new TextBlock { Text = $"{pname}  ·  {ptype}  ·  {pdesc}", FontSize = 11, Foreground = Secondary(), TextWrapping = TextWrapping.Wrap });
                if (ptype == "enum" && p.TryGetProperty("options", out var opts) && opts.ValueKind == JsonValueKind.Array)
                {
                    var options = opts.EnumerateArray().Select(o => o.GetString() ?? "").ToList();
                    var combo = new ComboBox { ItemsSource = options, SelectedIndex = 0, MinWidth = 180 };
                    row.Children.Add(combo);
                    values[pname] = combo;
                    controls[pname] = () => combo.SelectedItem as string;
                }
                else if (ptype == "bool")
                {
                    var sw = new ToggleSwitch { IsOn = false };
                    row.Children.Add(sw);
                    values[pname] = sw;
                    controls[pname] = () => sw.IsOn;
                }
                else if (ptype is "int" or "number")
                {
                    var tb = new TextBox { PlaceholderText = p.TryGetProperty("default", out var d) ? d.ToString() : "数值", MinWidth = 180 };
                    if (p.TryGetProperty("default", out var dv) && dv.ValueKind == JsonValueKind.Number) tb.Text = dv.GetDouble().ToString("0.##");
                    row.Children.Add(tb);
                    controls[pname] = () => double.TryParse(tb.Text, out var n) ? n : 0d;
                }
                else
                {
                    var tb = new TextBox { PlaceholderText = pdesc, MinWidth = 240 };
                    if (p.TryGetProperty("default", out var dv) && dv.ValueKind == JsonValueKind.String) tb.Text = dv.GetString();
                    row.Children.Add(tb);
                    controls[pname] = () => tb.Text;
                }
                panel.Children.Add(row);
            }
        }

        var footer = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 8, 0, 0) };
        var invoke = new Button { Content = "调用能力" };
        var result = new TextBlock { Text = "", FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Foreground = Secondary() };
        invoke.Click += async (_, _) =>
        {
            invoke.IsEnabled = false; result.Text = "调用中…";
            var p = new Dictionary<string, object?>();
            foreach (var kv in controls) p[kv.Key] = kv.Value();
            var ok = await AgentClient.Shared.InvokeAsync(id, p);
            result.Text = ok ? "调用成功" : "调用失败";
            invoke.IsEnabled = true;
        };
        footer.Children.Add(invoke);
        footer.Children.Add(result);
        panel.Children.Add(footer);

        return new Border
        {
            Background = (Brush)Application.Current.Resources["CardBackgroundFillColorDefaultBrush"],
            BorderBrush = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"],
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(18),
            Child = panel,
        };
    }

    private static Brush Secondary() => (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"];

    private static string S(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
