using System;
using System.Diagnostics;
using System.IO;

namespace GASW.Core
{
    /// <summary>
    /// Starts the PowerShell SMTC bridge once per machine. The bridge is what
    /// actually talks to Windows GlobalSystemMediaTransportControls; the agent
    /// only writes smtc-cmd.txt and reads smtc.json.
    /// </summary>
    internal static class SmtcBridge
    {
        public static void EnsureStarted()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string runtime = Path.Combine(baseDir, "runtime");
                string bridge = Path.Combine(runtime, "smtc-bridge.ps1");
                if (!File.Exists(bridge)) bridge = Path.Combine(baseDir, "smtc-bridge.ps1");
                if (!File.Exists(bridge))
                {
                    Log.Info("smtc bridge missing; media sessions will be empty");
                    return;
                }

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + bridge + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = Path.GetDirectoryName(bridge) ?? baseDir,
                };
                Process.Start(psi);
                Log.Info("smtc bridge started: " + bridge);
            }
            catch (Exception ex)
            {
                Log.Warn("smtc bridge failed: " + ex.Message);
            }
        }
    }
}
