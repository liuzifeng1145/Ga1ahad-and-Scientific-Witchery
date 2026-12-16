using System.Diagnostics;
using System.IO.Compression;
using Microsoft.Win32;
using Windows.ApplicationModel;

namespace Gasw.WinUI.Services;

/// <summary>
/// Makes the Store (MSIX) build a self-contained "full edition": the package embeds the shared
/// Agent runtime in Assets/agent.zip. On first launch the client extracts it to the same
/// %LOCALAPPDATA%\Programs\GASW directory the standard installer uses and starts the Agent,
/// so the Store app works out of the box with no separate installer. If a standard-edition
/// Agent is already installed, the client simply shares it (same data, config and relay binding).
/// </summary>
public static class AgentBootstrap
{
    private static readonly string AgentDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "GASW");
    private static readonly string AgentExe = Path.Combine(AgentDir, "GASW.Agent.exe");

    public static async Task EnsureRunningAsync()
    {
        // Auto-start registrations (Agent + relay watchdog + this app at logon) are
        // idempotent and are refreshed on every launch, including upgrades.
        try { EnsureAutoStart(); } catch { }
        if (await AgentClient.Shared.PingAsync()) return;
        try
        {
            if (!File.Exists(AgentExe))
            {
                var zip = FindBundledAgentZip();
                if (zip is not null) ExtractZip(zip, AgentDir);
            }
            if (!File.Exists(AgentExe)) return;

            if (Process.GetProcessesByName("GASW.Agent").Length == 0)
            {
                Process.Start(new ProcessStartInfo(AgentExe, "--minimized")
                {
                    WorkingDirectory = AgentDir,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                });
            }

            // First launch just extracted the Agent + relay scripts; register auto-start now
            // that the files exist on disk.
            try { EnsureAutoStart(); } catch { }

            for (var i = 0; i < 35; i++)
            {
                await Task.Delay(400);
                if (await AgentClient.Shared.PingAsync()) return;
            }
        }
        catch
        {
            // Keep the client usable even if the bootstrap fails; pages show the Agent-offline hint.
        }
    }

    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>
    /// Registers logon auto-start for the shared Agent, relay boot/watchdog and (when packaged)
    /// the WinUI 3 app itself, so a machine restart comes back with the whole stack running.
    /// </summary>
    private static void EnsureAutoStart()
    {
        try
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKeyPath);
            if (run is not null)
            {
                if (File.Exists(AgentExe))
                    run.SetValue("Ga1ahad and Scientific Witchery", "\"" + AgentExe + "\" --minimized");
                var runtime = Path.Combine(AgentDir, "runtime");
                var boot = Path.Combine(runtime, "relay-boot.ps1");
                var watch = Path.Combine(runtime, "relay-watchdog.ps1");
                if (File.Exists(boot))
                    run.SetValue("GASW Relay Boot", "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + boot + "\"");
                if (File.Exists(watch))
                    run.SetValue("GASW Relay Watchdog", "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + watch + "\"");
            }
        }
        catch { }

        // Background-only auto-start: do NOT open the WinUI 3 window at logon. Remove any
        // legacy Startup shortcut created by earlier builds; the app's own background
        // auto-start / tray residency is planned for 1.0.
        try
        {
            var startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            var legacy = Path.Combine(startup, "Ga1ahad and Scientific Witchery (WinUI 3).lnk");
            if (File.Exists(legacy)) File.Delete(legacy);
        }
        catch { }

        // Bring the relay/tunnel up now if the scripts are present; the watchdog keeps it alive.
        try
        {
            var runtime = Path.Combine(AgentDir, "runtime");
            var boot = Path.Combine(runtime, "relay-boot.ps1");
            if (File.Exists(boot))
                Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + boot + "\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = runtime,
                });
        }
        catch { }
    }

    private static string? FindBundledAgentZip()
    {
        var candidates = new List<string>();
        try
        {
            candidates.Add(Path.Combine(Package.Current.InstalledLocation.Path, "Assets", "agent.zip"));
        }
        catch
        {
            // Not running from an MSIX package (e.g. unpackaged dev run).
        }
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "Assets", "agent.zip"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "agent.zip"));
        return candidates.FirstOrDefault(File.Exists);
    }

    private static void ExtractZip(string zipPath, string destDir)
    {
        Directory.CreateDirectory(destDir);
        using var archive = ZipFile.OpenRead(zipPath);
        var root = Path.GetFullPath(destDir);
        foreach (var entry in archive.Entries)
        {
            var dest = Path.GetFullPath(Path.Combine(destDir, entry.FullName.Replace('/', Path.DirectorySeparatorChar)));
            if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(dest);
            }
            else
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                entry.ExtractToFile(dest, true);
            }
        }
    }
}
