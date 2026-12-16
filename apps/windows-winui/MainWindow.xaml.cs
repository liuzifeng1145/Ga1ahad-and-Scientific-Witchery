using Gasw.WinUI.Pages;
using Gasw.WinUI.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace Gasw.WinUI;

public sealed partial class MainWindow : Window
{
    public MainWindow(string startPage = "overview")
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        SystemBackdrop = new MicaBackdrop();

        AppWindow.Title = "GASW · WinUI 3";
        AppWindow.Resize(new SizeInt32(1280, 840));
        TitleStatus.Text = "本地 Agent · " + AgentClient.Shared.BaseUrl.Replace("http://", "").TrimEnd('/');

        Nav.SelectedItem = NavOverview;
        ContentFrame.Navigate(typeof(OverviewPage));
        ApplyAppearance();
        NavigateTo(startPage);
    }

    public Image BackgroundImage => BgImage;
    public Border BackgroundDim => BgDim;

    public void ApplyAppearance()
    {
        Appearance.Apply(this);
    }

    private void NavigateTo(string tag)
    {
        var item = tag switch
        {
            "sensors" => NavSensors,
            "processes" => NavProcesses,
            "history" => NavHistory,
            "sources" => NavSources,
            "capabilities" => NavCapabilities,
            "quicklaunch" => NavQuick,
            "settings" => NavSettings,
            _ => NavOverview,
        };
        Nav.SelectedItem = item;
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
        var page = item.Tag switch
        {
            "sensors" => typeof(SensorsPage),
            "processes" => typeof(ProcessesPage),
            "history" => typeof(HistoryPage),
            "sources" => typeof(SourcesPage),
            "capabilities" => typeof(CapabilitiesPage),
            "quick" => typeof(QuickLaunchPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(OverviewPage),
        };
        if (ContentFrame.CurrentSourcePageType != page) ContentFrame.Navigate(page);
    }
}
