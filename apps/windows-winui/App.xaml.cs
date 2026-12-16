using Microsoft.UI.Xaml;

namespace Gasw.WinUI;

public partial class App : Application
{
    public static Window? MainWindow { get; private set; }

    public static void ApplyAppearance()
    {
        if (MainWindow is MainWindow mw) mw.ApplyAppearance();
    }

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var startArgs = Environment.GetCommandLineArgs();
        var startPage = "overview";
        for (var i = 0; i < startArgs.Length - 1; i++) if (startArgs[i] == "--page") startPage = startArgs[i + 1];
        MainWindow = new MainWindow(startPage);
        MainWindow.Activate();
    }
}
