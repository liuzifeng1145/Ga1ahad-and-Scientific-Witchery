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
    private string _currentTag = "overview";

    public MainWindow(string startPage = "overview")
    {
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        SystemBackdrop = new MicaBackdrop();

        AppWindow.Title = "Ga1ahad and Scientific Witchery · WinUI 3";
        AppWindow.Resize(new SizeInt32(1280, 840));
        try
        {
            // Window / taskbar icon (unpackaged installer and MSIX both ship Assets\AppIcon.ico).
            var iconPath = System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.ico");
            if (System.IO.File.Exists(iconPath)) AppWindow.SetIcon(iconPath);
        }
        catch { }

        Nav.SelectedItem = NavOverview;
        if (ContentFrame.CurrentSourcePageType != typeof(OverviewPage)) ContentFrame.Navigate(typeof(OverviewPage));
        ApplyLanguage();
        ApplyAppearance();
        NavigateTo(startPage);
    }

    public Image BackgroundImage => BgImage;
    public Border BackgroundDim => BgDim;

    /// <summary>Tag of the page currently shown ("overview", "settings", ...).</summary>
    public string CurrentPageTag => _currentTag;

    /// <summary>The page instance currently hosted by the content frame (used to report language-save state).</summary>
    public object? CurrentPage => ContentFrame.Content;

    public void ApplyAppearance(bool rebuildPage = false)
    {
        Appearance.Apply(this);
        if (rebuildPage) ReloadCurrentPage();
    }

    /// <summary>Refresh the window chrome (title bar badge, Agent status, navigation labels) for the active language.</summary>
    public void ApplyLanguage()
    {
        TitleBadge.Text = Loc.T("Main.NativeBadge");
        TitleStatus.Text = Loc.F("Main.AgentStatus", AgentClient.Shared.BaseUrl.Replace("http://", "").TrimEnd('/'));
        NavOverview.Content = Loc.T("Nav.Overview");
        NavSensors.Content = Loc.T("Nav.Sensors");
        NavProcesses.Content = Loc.T("Nav.Processes");
        NavHistory.Content = Loc.T("Nav.History");
        NavSources.Content = Loc.T("Nav.Sources");
        NavCapabilities.Content = Loc.T("Nav.Capabilities");
        NavQuick.Content = Loc.T("Nav.QuickLaunch");
        NavSettings.Content = Loc.T("Nav.Settings");
    }

    /// <summary>
    /// Re-create the page currently shown. XAML markup-extension strings and code-built strings
    /// are both evaluated on construction, so this switches every visible string on the page.
    /// </summary>
    public void ReloadCurrentPage()
    {
        // A unique parameter guarantees a fresh page instance (and journal entry) even when the
        // target type equals the current page type; pages do not consume the parameter.
        ContentFrame.Navigate(PageTypeFor(_currentTag), Guid.NewGuid().ToString("N"));
    }

    private static Type PageTypeFor(string tag) => tag switch
    {
        "sensors" => typeof(SensorsPage),
        "processes" => typeof(ProcessesPage),
        "history" => typeof(HistoryPage),
        "sources" => typeof(SourcesPage),
        "capabilities" => typeof(CapabilitiesPage),
        "quick" or "quicklaunch" => typeof(QuickLaunchPage),
        "settings" => typeof(SettingsPage),
        _ => typeof(OverviewPage),
    };

    private void NavigateTo(string tag)
    {
        var item = tag switch
        {
            "sensors" => NavSensors,
            "processes" => NavProcesses,
            "history" => NavHistory,
            "sources" => NavSources,
            "capabilities" => NavCapabilities,
            "quicklaunch" or "quick" => NavQuick,
            "settings" => NavSettings,
            _ => NavOverview,
        };
        _currentTag = item.Tag as string ?? "overview";
        Nav.SelectedItem = item;
        if (ContentFrame.CurrentSourcePageType != PageTypeFor(_currentTag)) ContentFrame.Navigate(PageTypeFor(_currentTag));
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is not NavigationViewItem item) return;
        _currentTag = item.Tag as string ?? "overview";
        var page = PageTypeFor(_currentTag);
        if (ContentFrame.CurrentSourcePageType != page) ContentFrame.Navigate(page);
    }
}
