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
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}
