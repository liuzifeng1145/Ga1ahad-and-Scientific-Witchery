using Gasw.WinUI.Pages;
using Gasw.WinUI.Services;
using Microsoft.UI.Xaml;

namespace Gasw.WinUI;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public static void ApplyAppearance(bool rebuildPage = false)
    {
        if (MainWindow is MainWindow mw) mw.ApplyAppearance(rebuildPage);
    }

    public App()
    {
        InitializeComponent();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        var startArgs = Environment.GetCommandLineArgs();
        var startPage = "overview";
        for (var i = 0; i < startArgs.Length - 1; i++) if (startArgs[i] == "--page") startPage = startArgs[i + 1];

        // Store/full package: make sure the shared Agent is present and running before reading
        // shared settings. The MSIX embeds the Agent runtime in Assets/agent.zip; the first launch
        // extracts it to %LOCALAPPDATA%\Programs\GASW (or reuses an existing standard-edition Agent).
        await AgentBootstrap.EnsureRunningAsync();

        // Resolve the language from the shared Agent settings (fallback: Windows display
        // language, then zh-CN) before the window is built, so the very first frame — including
        // XAML markup-extension strings — already uses the right locale.
        await Loc.InitializeAsync();

        MainWindow = new MainWindow(startPage);
        MainWindow.Activate();
    }

    /// <summary>
    /// Apply a language picked in Settings: switch in memory, refresh the window chrome, rebuild
    /// the current page immediately, then persist with POST /api/settings {lang}. If the Agent is
    /// offline the choice still applies to the running client and Settings shows an offline hint.
    /// </summary>
    public static async Task ChangeLanguageAsync(string tag)
    {
        var normalized = Loc.Normalize(tag);
        if (normalized is null || normalized == Loc.CurrentTag) return;

        Loc.SetLanguage(normalized);
        if (MainWindow is MainWindow mw)
        {
            mw.ApplyLanguage();
            mw.ReloadCurrentPage();
        }

        var saved = await Loc.PersistAsync(normalized);
        if (MainWindow is MainWindow current && current.CurrentPage is SettingsPage settings)
            settings.ShowLanguageSaveState(saved);
    }
}
