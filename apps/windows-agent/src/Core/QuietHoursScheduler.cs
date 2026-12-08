using System;
using System.Diagnostics;
using System.IO;

namespace GASW.Core
{
    /// <summary>Optional Windows Task Scheduler transport for 0.3.1 quiet hours.</summary>
    internal static class QuietHoursScheduler
    {
        const string TaskName = "GASW Quiet Hours";

        public static bool IsInstalled()
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", "/Query /TN \"" + TaskName + "\"")
                { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi)) { p.WaitForExit(4000); return p.ExitCode == 0; }
            }
            catch { return false; }
        }

        public static bool Apply(bool enabled)
        {
            try
            {
                string exe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (enabled)
                {
                    var psi = new ProcessStartInfo("schtasks.exe",
                        "/Create /F /SC MINUTE /MO 1 /TN \"" + TaskName + "\" /TR \"\\\"" + exe + "\\\" --quiet-check\"")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                    using (var p = Process.Start(psi)) { p.WaitForExit(6000); return p.ExitCode == 0; }
                }
                else
                {
                    var psi = new ProcessStartInfo("schtasks.exe", "/Delete /F /TN \"" + TaskName + "\"")
                    { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                    using (var p = Process.Start(psi)) { p.WaitForExit(6000); return true; }
                }
            }
            catch { return false; }
        }
    }
}
