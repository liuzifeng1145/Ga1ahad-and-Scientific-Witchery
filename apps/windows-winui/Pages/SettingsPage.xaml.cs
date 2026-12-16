using System.Text.Json;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Gasw.WinUI.Pages;

public sealed partial class SettingsPage : Page
{
    public SettingsPage()
    {
        InitializeComponent();
        ThemeSystem.IsChecked = true;
        Loaded += async (_, _) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var state = await AgentClient.Shared.GetAsync("api/state");
        if (state is null)
        {
            AgentLine.Text = AgentClient.Shared.BaseUrl.Replace("http://", "").TrimEnd('/') + " · 未连接（请先启动 GASW.Agent）";
            AgentDevice.Text = "—";
            return;
        }
        var device = state.Value.GetProperty("snapshot").GetProperty("device");
        AgentLine.Text = $"{AgentClient.Shared.BaseUrl.Replace("http://", "").TrimEnd('/')} · 已连接 · Agent {S(device, "agentVersion")}";
        AgentDevice.Text = $"{S(device, "name")} · {S(device, "os")}";
    }

    private void Theme_Checked(object sender, RoutedEventArgs e)
    {
        if (App.MainWindow?.Content is not FrameworkElement root) return;
        if (ThemeLight.IsChecked == true) root.RequestedTheme = ElementTheme.Light;
        else if (ThemeDark.IsChecked == true) root.RequestedTheme = ElementTheme.Dark;
        else root.RequestedTheme = ElementTheme.Default;
    }

    private static string S(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
}
