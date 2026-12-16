using System.Diagnostics;
using System.IO.Compression;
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
