using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace GASW.Core
{
    /// <summary>
    /// Quick-launch aliases for the PC console and the process.launch capability.
    /// Only known local applications are accepted; this is not an arbitrary shell.
    /// </summary>
    internal static class QuickLaunch
    {
        sealed class AppDef
        {
            public string Id;
            public string Name;
            public string[] Paths;
            public string Args;
        }

        static readonly AppDef[] Defs =
        {
            new AppDef { Id = "qq", Name = "QQ", Paths = new[] {
                @"C:\Program Files\Tencent\QQNT\QQ.exe",
                @"C:\Program Files (x86)\Tencent\QQNT\QQ.exe",
                @"C:\Program Files (x86)\Tencent\QQ\Bin\QQ.exe",
                @"C:\Program Files\Tencent\QQ\Bin\QQ.exe",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Tencent\QQ\QQ.exe"),
            } },
            new AppDef { Id = "wechat", Name = "微信", Paths = new[] {
                @"C:\Program Files\Tencent\WeChat\WeChat.exe",
                @"C:\Program Files (x86)\Tencent\WeChat\WeChat.exe",
                @"C:\Program Files\Tencent\Weixin\Weixin.exe",
                @"C:\Program Files (x86)\Tencent\Weixin\Weixin.exe",
            } },
            new AppDef { Id = "steam", Name = "Steam", Paths = new[] {
                @"C:\Program Files (x86)\Steam\steam.exe",
                @"C:\Program Files\Steam\steam.exe",
            } },
            new AppDef { Id = "chrome", Name = "Chrome", Paths = new[] {
                @"C:\Program Files\Google\Chrome\Application\chrome.exe",
                @"C:\Program Files (x86)\Google\Chrome\Application\chrome.exe",
            } },
            new AppDef { Id = "edge", Name = "Edge", Paths = new[] {
                @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe",
                @"C:\Program Files\Microsoft\Edge\Application\msedge.exe",
            } },
            new AppDef { Id = "explorer", Name = "文件资源管理器", Paths = new[] { "explorer.exe" } },
        };

        static string Resolve(AppDef def, out string path)
        {
            path = null;
            foreach (var candidate in def.Paths)
            {
                try
                {
                    if (candidate.IndexOf(Path.DirectorySeparatorChar) < 0 || File.Exists(candidate))
                    {
                        path = candidate;
                        return null;
                    }
                }
                catch { }
            }
            return "not_installed";
        }

        public static List<Dictionary<string, object>> List()
        {
            var result = new List<Dictionary<string, object>>();
            foreach (var def in Defs)
            {
                string path;
                if (Resolve(def, out path) != null) continue;
                result.Add(Json.O("id", def.Id, "name", def.Name, "path", path));
            }
            return result;
        }

        public static string Launch(string id)
        {
            string key = (id ?? "").Trim().ToLowerInvariant();
            foreach (var def in Defs)
            {
                if (!string.Equals(def.Id, key, StringComparison.OrdinalIgnoreCase)) continue;
                string path;
                string error = Resolve(def, out path);
                if (error != null) return error;
                try
                {
                    var psi = new ProcessStartInfo(path)
                    {
                        UseShellExecute = true,
                        WorkingDirectory = Path.GetDirectoryName(path) ?? "",
                        Arguments = def.Args ?? "",
                    };
                    Process.Start(psi);
                    Log.Info("quick launch: " + def.Id);
                    return null;
                }
                catch (Exception ex)
                {
                    return ex.Message;
                }
            }
            return "unknown_target";
        }
    }
}
