using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Net;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GASW.Setup
{
    internal static class Program
    {
        public const string ProductName = "Ga1ahad and Scientific Witchery";
        public const string Version = "0.5";
        /// <summary>
        /// 安装/覆盖前先结束旧的 node 与 cloudflared，避免文件占用导致覆盖失败。
        /// node 只杀「可执行文件在我们安装目录里」的实例，不动用户自己的 node 服务。
        /// </summary>


        static void KillStaleProcesses()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (var name in new[] { "GASW.Agent", "node", "cloudflared" })
            {
                foreach (var proc in Process.GetProcessesByName(name))
                {
                    try
                    {
                        string path = null;
                        try { path = proc.MainModule != null ? proc.MainModule.FileName : null; } catch { }
                        bool ours = path == null
                            || path.IndexOf("Exc", StringComparison.OrdinalIgnoreCase) >= 0
                            || path.StartsWith(home, StringComparison.OrdinalIgnoreCase)
                            || name == "cloudflared";
                        if (!ours) continue;
                        proc.Kill();
                        proc.WaitForExit(3000);
                        EarlyLog("killed " + name + " pid=" + proc.Id);
                    }
                    catch (Exception ex) { EarlyLog("kill " + name + " failed: " + ex.Message); }
                }
            }
            Thread.Sleep(400);
        }


        static bool IsUninstallerName()
        {
            try
            {
                string exe = Environment.GetCommandLineArgs()[0];
                string name = Path.GetFileNameWithoutExtension(exe) ?? "";
                return name.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase)
                    || name.StartsWith("卸载", StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GASW";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string AppExe = "GASW.Agent.exe";
        public const string PayloadResource = "payload.zip";

        public static string DefaultDir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "GASW");
            }
        }

        static bool DebugLogging
        {
            get
            {
                try { return Environment.GetEnvironmentVariable("GASW_SETUP_DEBUG") == "1"; }
                catch { return false; }
            }
        }


        /// <summary>任何未处理异常（含后台线程）都写日志 + 弹窗，避免"点了安装直接消失"。</summary>
        static void InstallCrashGuard()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                EarlyLog("FATAL(unhandled): " + (ex == null ? "(null)" : ex.ToString()));
                try
                {
                    MessageBox.Show("安装过程中出现错误，已记录到日志：\n%TEMP%\\gasw-setup.log\n\n"
                        + (ex == null ? "" : ex.Message), Program.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                catch { }
            };
        }

        static void EarlyLog(string message)
        {
            if (!DebugLogging) return;
            try
            {
                string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "setup-start.log");
                File.AppendAllText(path, DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine);
            }
            catch { }
        }

        [STAThread]
        static int Main(string[] args)
        {
            InstallCrashGuard();
            EarlyLog("main start, base=" + AppDomain.CurrentDomain.BaseDirectory);
            try
            {
                return MainCore(args);
            }
            catch (Exception ex)
            {
                EarlyLog("fatal: " + ex);
                return 3;
            }
        }

        static int MainCore(string[] args)
        {
            EarlyLog("args: " + string.Join(" | ", args));
            bool silent = false;
            bool uninstall = false;
            string dir = null;
            bool run = true;

            foreach (string raw in args)
            {
                string a = raw.ToLowerInvariant();
                if (a == "/s" || a == "/silent" || a == "--silent") silent = true;
                else if (a == "--uninstall" || a == "/uninstall") uninstall = true;
                else if (a == "--no-run" || a == "/norestart") run = false;
                else if (raw.StartsWith("/D=", StringComparison.OrdinalIgnoreCase)) dir = raw.Substring(3).Trim('"');
            }

            Installer.Log("args: " + string.Join(" | ", args) + " -> silent=" + silent + " uninstall=" + uninstall +
                          " dir=" + (dir ?? "(default)") + " run=" + run);

            // 双击 Uninstall.exe（没带参数）时也走卸载流程，而不是弹出安装向导
            if (!uninstall && IsUninstallerName()) uninstall = true;
            if (!uninstall) KillStaleProcesses();
            if (uninstall) return Uninstaller.Run(silent);
            if (silent) return Installer.Run(dir ?? DefaultDir, true, false, false, run, true);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
            return 0;
        }
    }

    internal static class Installer
    {
        static readonly object Gate = new object();

        /// <summary>Register the agent as an auto-start Windows service (needs admin).</summary>
        public static bool InstallService(string targetDir, out string detail)
        {
            string exe = Path.Combine(targetDir, Program.AppExe);
            try
            {
                string args = "create \"GASW\" binPath= \"\\\"" + exe + "\\\" --service\" start= auto DisplayName= \"Ga1ahad and Scientific Witchery 硬件监控\"";
                var psi = new ProcessStartInfo("sc.exe", args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true,
                };
                using (var proc = Process.Start(psi))
                {
                    if (proc == null) { detail = "sc.exe not available"; return false; }
                    string output = proc.StandardOutput.ReadToEnd() + proc.StandardError.ReadToEnd();
                    proc.WaitForExit(20000);
                    if (proc.ExitCode != 0 && !output.Contains("已存在") && !output.Contains("already exists"))
                    {
                        detail = output.Trim();
                        return false;
                    }
                }
                Run("sc.exe", "start \"GASW\"");
                detail = "service installed";
                return true;
            }
            catch (Exception ex)
            {
                detail = ex.Message;
                return false;
            }
        }

        public static bool RemoveService()
        {
            try
            {
                Run("sc.exe", "stop \"GASW\"");
                Thread.Sleep(500);
                Run("sc.exe", "delete \"GASW\"");
                return true;
            }
            catch { return false; }
        }

        static void Run(string file, string args)
        {
            var psi = new ProcessStartInfo(file, args)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using (var proc = Process.Start(psi))
            {
                if (proc == null) return;
                proc.StandardOutput.ReadToEnd();
                proc.StandardError.ReadToEnd();
                proc.WaitForExit(15000);
            }
        }

        /// <summary>Spawns runtime\start-relay.ps1 detached and polls relay-port.txt (never blocks the install).</summary>
        /// <summary>可选数据源组件：AIDA64 官方直链下载后静默安装，HWiNFO 打开官方下载页。</summary>
        public static void InstallExtras(bool silent)
        {
            if (silent) return;
            try
            {
                var answer = MessageBox.Show(
                    "是否同时安装数据源组件？\n\n" +
                    "  • AIDA64 Extreme — 自动下载并安装（约 60 MB）\n" +
                    "  • HWiNFO64 — 打开官方下载页，点 Download 即可\n\n" +
                    "不装也能用内置引擎，只是拿不到风扇 / 电压 / 功耗的细项。",
                    "Ga1ahad and Scientific Witchery · 数据源组件",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button1);
                if (answer != DialogResult.Yes) return;

                string temp = Path.Combine(Path.GetTempPath(), "aida64extreme840.exe");
                bool downloaded = File.Exists(temp) && new FileInfo(temp).Length > 1024 * 1024;
                if (!downloaded)
                {
                    try
                    {
                        using (var client = new WebClient())
                            client.DownloadFile("https://download.aida64.com/aida64extreme840.exe", temp);
                        downloaded = File.Exists(temp) && new FileInfo(temp).Length > 1024 * 1024;
                    }
                    catch { downloaded = false; }
                }

                if (downloaded)
                {
                    try { Process.Start(temp, "/SILENT /NORESTART"); }
                    catch { try { Process.Start(new ProcessStartInfo(temp) { UseShellExecute = true }); } catch { } }
                }
                else
                {
                    try { Process.Start(new ProcessStartInfo("https://www.aida64.com/downloads") { UseShellExecute = true }); } catch { }
                }

                try { Process.Start(new ProcessStartInfo("https://www.hwinfo.com/download/") { UseShellExecute = true }); } catch { }
            }
            catch (Exception ex) { Log("extras: " + ex.Message); }
        }

        /// <summary>安装完成后运行 runtime\autostart.ps1（起中继 + 固定域名隧道）。</summary>
        public static void RunAutostart(string targetDir)
        {
            try
            {
                string script = Path.Combine(targetDir, "runtime", "autostart.ps1");
                if (!File.Exists(script)) return;
                var psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File " + (char)34 + script + (char)34)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = Path.Combine(targetDir, "runtime"),
                };
                Process.Start(psi);
                Log("autostart launched");
            }
            catch (Exception ex) { Log("autostart failed: " + ex.Message); }
        }

        public static void TryStartRelay(string targetDir)
        {
            try
            {
                string runtimeDir = Path.Combine(targetDir, "runtime");
                string script = Path.Combine(runtimeDir, "start-relay.ps1");
                if (!File.Exists(script)) return;

                string portFile = Path.Combine(runtimeDir, "relay-port.txt");
                try { if (File.Exists(portFile)) File.Delete(portFile); } catch { }

                var psi = new ProcessStartInfo("powershell.exe",
                    "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\"")
                {
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                    WorkingDirectory = runtimeDir,
                };
                Process.Start(psi);

                for (int i = 0; i < 20; i++)
                {
                    Thread.Sleep(500);
                    try
                    {
                        if (!File.Exists(portFile)) continue;
                        string port = File.ReadAllText(portFile).Trim();
                        if (port.Length > 0 && Regex.IsMatch(port, "^\\d+$"))
                        {
                            WriteRelayUrl("http://127.0.0.1:" + port);
                            Log("relay started on port " + port);
                            return;
                        }
                    }
                    catch { }
                }
                Log("relay start: no port file after 10s");
            }
            catch (Exception ex) { Log("relay start failed: " + ex.Message); }
        }

        static void WriteRelayUrl(string url)
        {
            try
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GASW");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "config.json");
                string json = File.Exists(file) ? File.ReadAllText(file) : "{}";
                if (json.Contains("\"relayUrl\""))
                {
                    json = Regex.Replace(json, "\"relayUrl\"\\s*:\\s*\"[^\"]*\"", "\"relayUrl\": \"" + url + "\"");
                }
                else
                {
                    string trimmed = json.Trim();
                    if (trimmed == "{}" || trimmed == "") json = "{\n  \"relayUrl\": \"" + url + "\"\n}\n";
                    else json = trimmed.TrimEnd('}').TrimEnd() + ",\n  \"relayUrl\": \"" + url + "\"\n}\n";
                }
                File.WriteAllText(file, json, new UTF8Encoding(false));
            }
            catch (Exception ex) { Log("write relayUrl failed: " + ex.Message); }
        }

        public static bool IsElevated()
        {
            try
            {
                using (var identity = System.Security.Principal.WindowsIdentity.GetCurrent())
                {
                    var principal = new System.Security.Principal.WindowsPrincipal(identity);
                    return principal.IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        public static void Log(string message)
        {
            if (Environment.GetEnvironmentVariable("GASW_SETUP_DEBUG") != "1") return;
            lock (Gate)
            {
                string line = DateTime.Now.ToString("HH:mm:ss.fff") + " " + message + Environment.NewLine;
                foreach (string dir in new[]
                {
                    AppDomain.CurrentDomain.BaseDirectory,
                    Path.GetTempPath(),
                })
                {
                    try
                    {
                        File.AppendAllText(Path.Combine(dir, "gasw-setup.log"), line);
                        return;
                    }
                    catch { }
                }
            }
        }

        /// <summary>把安装时选择的界面语言写进 agent 的 config.json。</summary>
        public static void WriteLanguage(string targetDir, string lang)
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GASW");
                Directory.CreateDirectory(dir);
                string file = Path.Combine(dir, "config.json");
                string json = File.Exists(file) ? File.ReadAllText(file) : "{}";
                var dict = new System.Collections.Generic.Dictionary<string, object>();
                if (json.Trim().Length > 2)
                {
                    try
                    {
                        var parsed = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string, object>>(json);
                        if (parsed != null) dict = parsed;
                    }
                    catch { }
                }
                dict["lang"] = lang;
                File.WriteAllText(file, new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(dict));
                Installer.Log("lang written: " + lang);
            }
            catch (Exception ex) { Installer.Log("lang write failed: " + ex.Message); }
        }

        /// <summary>安装前磁盘空间检查：目标盘剩余不足 200 MB 直接中止。</summary>
        public static bool HasEnoughSpace(string dir, out long freeMb)
        {
            freeMb = 0;
            try
            {
                var root = Path.GetPathRoot(Path.GetFullPath(dir));
                if (string.IsNullOrEmpty(root)) return true;
                var drive = new DriveInfo(root);
                freeMb = drive.AvailableFreeSpace / (1024L * 1024L);
                return freeMb >= 200;
            }
            catch { return true; }
        }

        private static bool IsPreservedUserData(string relative)
        {
            string rel = (relative ?? "").Replace('\\', '/').TrimStart('/');
            if (rel.Length == 0) return false;
            return rel.Equals("data", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("data/", StringComparison.OrdinalIgnoreCase)
                || rel.Equals("logs", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("logs/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("runtime/relay-data/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("relay-data/", StringComparison.OrdinalIgnoreCase);
        }

        public static int Run(string targetDir, bool desktopShortcut, bool autoStart, bool startMenu,
                              bool launch, bool silent, Action<int, string> progress = null, bool asService = false)
        {
            void Report(int pct, string message)
            {
                Log(pct + "% " + message);
                if (progress != null) progress(pct, message);
            }

            try
            {
                bool upgrading = File.Exists(Path.Combine(targetDir, Program.AppExe));
                Report(4, upgrading ? "检测到已有安装，将覆盖程序文件并保留用户数据" : "准备安装目录…");
                Directory.CreateDirectory(targetDir);

                Report(10, "释放程序文件…");
                using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(Program.PayloadResource))
                {
                    if (resource == null) throw new InvalidOperationException("安装包损坏：缺少 payload");
                    using (var archive = new ZipArchive(resource, ZipArchiveMode.Read))
                    {
                    int total = Math.Max(1, archive.Entries.Count);
                    int done = 0;
                    foreach (var entry in archive.Entries)
                    {
                        done++;
                        string relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                        string destPath = Path.GetFullPath(Path.Combine(targetDir, relative));
                        if (!destPath.StartsWith(Path.GetFullPath(targetDir), StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.IsNullOrEmpty(entry.Name))
                        {
                            Directory.CreateDirectory(destPath);
                        }
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(destPath));
                            // 覆盖安装时保留用户数据：便携 data/、日志和 relay 账号绑定。
                            if (File.Exists(destPath) && IsPreservedUserData(relative))
                                continue;
                            entry.ExtractToFile(destPath, true);
                        }
                        if (done % 4 == 0) Report(10 + (int)(70.0 * done / total), "释放 " + entry.Name);
                    }
                    }
                }

                Report(82, "写入卸载程序…");
                string self = Process.GetCurrentProcess().MainModule.FileName;
                string uninstaller = Path.Combine(targetDir, "Uninstall.exe");
                if (!string.Equals(self, uninstaller, StringComparison.OrdinalIgnoreCase))
                    File.Copy(self, uninstaller, true);

                Report(86, "创建快捷方式…");
                string exe = Path.Combine(targetDir, Program.AppExe);
                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Program.ProductName);
                if (startMenu)
                {
                    Directory.CreateDirectory(startMenuDir);
                    Shortcut.Create(Path.Combine(startMenuDir, Program.ProductName + ".lnk"), exe, targetDir,
                        "Ga1ahad and Scientific Witchery 硬件监控控制台");
                    Shortcut.Create(Path.Combine(startMenuDir, "卸载 Ga1ahad and Scientific Witchery.lnk"), uninstaller, targetDir,
                        "卸载 Ga1ahad and Scientific Witchery", "--uninstall");
                }
                if (desktopShortcut)
                {
                    string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    Shortcut.Create(Path.Combine(desktop, Program.ProductName + ".lnk"), exe, targetDir,
                        "Ga1ahad and Scientific Witchery 硬件监控控制台");
                }

                Report(90, "登记卸载信息…");
                try
                {
                using (var key = Registry.CurrentUser.CreateSubKey(Program.UninstallKey))
                {
                    if (key != null)
                    {
                        key.SetValue("DisplayName", Program.ProductName);
                        key.SetValue("DisplayVersion", Program.Version);
                        key.SetValue("Publisher", "Ga1ahad and Scientific Witchery");
                        key.SetValue("DisplayIcon", exe + ",0");
                        key.SetValue("InstallLocation", targetDir);
                        key.SetValue("UninstallString", "\"" + uninstaller + "\" --uninstall");
                        key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" --uninstall /s");
                        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                        try
                        {
                            long size = 0;
                            foreach (var f in Directory.GetFiles(targetDir, "*", SearchOption.AllDirectories))
                                size += new FileInfo(f).Length;
                            key.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
                        }
                        catch { }
                    }
                }

                using (var run = Registry.CurrentUser.OpenSubKey(Program.RunKey, true) ??
                                 Registry.CurrentUser.CreateSubKey(Program.RunKey))
                {
                    if (run != null)
                    {
                        if (autoStart && !asService) run.SetValue(Program.ProductName, "\"" + exe + "\" --minimized");
                        else run.DeleteValue(Program.ProductName, false);
                    }
                }
                }
                catch (Exception ex)
                {
                    Log("registry step skipped: " + ex.Message);
                }

                TryStartRelay(targetDir);
                RunAutostart(targetDir);
                InstallExtras(silent);

                if (asService)
                {
                    string detail;
                    bool ok = InstallService(targetDir, out detail);
                    Log("service install: " + ok + " " + detail);
                    if (!ok)
                    {
                        // fall back to per-user autostart so the user is never left without a running agent
                        try
                        {
                            using (var run = Registry.CurrentUser.CreateSubKey(Program.RunKey))
                                run?.SetValue(Program.ProductName, "\"" + exe + "\" --minimized");
                        }
                        catch { }
                    }
                }

                Report(96, "完成");
                if (launch)
                {
                    try { Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = targetDir, UseShellExecute = true }); }
                    catch { }
                }
                Report(100, "安装完成");
                return 0;
            }
            catch (Exception ex)
            {
                Log("FAILED: " + ex);
                if (!silent)
                    MessageBox.Show("安装失败：\n\n" + ex.Message, Program.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }

    internal static class Uninstaller
    {
        public static int Run(bool silent)
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            if (!silent)
            {
                var answer = MessageBox.Show(
                    "确定要卸载 Ga1ahad and Scientific Witchery 吗？\n\n安装目录：" + dir + "\n\n" +
                    "卸载会删除程序文件和快捷方式；%LOCALAPPDATA%\\GASW 下的配置与日志会保留。",
                    "卸载 Ga1ahad and Scientific Witchery", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (answer != DialogResult.Yes) return 0;
            }

            Installer.Log("uninstall: " + dir);
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(Program.UninstallKey, true))
                    key?.DeleteSubKeyTree("", false);
            }
            catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(Program.UninstallKey, false); } catch { }
            try
            {
                using (var run = Registry.CurrentUser.OpenSubKey(Program.RunKey, true))
                    run?.DeleteValue(Program.ProductName, false);
            }
            catch { }

            try
            {
                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Program.ProductName);
                for (int attempt = 0; attempt < 4 && Directory.Exists(startMenuDir); attempt++)
                {
                    try { Directory.Delete(startMenuDir, true); }
                    catch { Thread.Sleep(350); }
                }
            }
            catch { }
            try
            {
                string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Program.ProductName + ".lnk");
                if (File.Exists(link)) File.Delete(link);
            }
            catch { }

            try
            {
                // kill a running agent so files are not locked
                foreach (var p in Process.GetProcessesByName("GASW.Agent"))
                {
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                }
            }
            catch { }

            // delete the directory from a detached shell once this process is gone
            try
            {
                string args = "/c timeout /t 2 /nobreak >nul & rd /s /q \"" + dir + "\"";
                Process.Start(new ProcessStartInfo("cmd.exe", args)
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetTempPath(),
                });
            }
            catch (Exception ex)
            {
                Installer.Log("self-delete failed: " + ex.Message);
            }

            if (!silent)
                MessageBox.Show("Ga1ahad and Scientific Witchery 已卸载。", Program.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 0;
        }
    }

    internal static class Shortcut
    {
        public static void Create(string linkPath, string target, string workingDir, string description, string args = null)
        {
            try
            {
                Type type = Type.GetTypeFromProgID("WScript.Shell");
                if (type == null) return;
                dynamic shell = Activator.CreateInstance(type);
                dynamic link = shell.CreateShortcut(linkPath);
                link.TargetPath = target;
                link.WorkingDirectory = workingDir;
                link.Description = description;
                link.IconLocation = target + ",0";
                if (!string.IsNullOrEmpty(args)) link.Arguments = args;
                link.Save();
            }
            catch { }
        }
    }

    internal sealed class SetupForm : Form
    {
        readonly Label _title;
        readonly Label _subtitle;
        readonly TextBox _path;
        readonly Button _browse;
        readonly CheckBox _desktop;
        readonly CheckBox _autoStart;
        readonly CheckBox _run;
        readonly CheckBox _service;
        readonly ComboBox _langBox;
        readonly ProgressBar _bar;
        readonly ProgressBarPaint _barPaint;
        readonly Label _status;
        readonly Button _install;
        readonly Button _cancel;
        readonly Panel _header;
        readonly Image _mark = LoadMark();
        bool _busy;
        bool _done;

        public SetupForm()
        {
            Text = "Ga1ahad and Scientific Witchery 安装程序";
            // 高度不足会把「安装/取消」按钮裁掉（高 DPI 下更明显）
            ClientSize = new Size(620, 500);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoScaleDimensions = new SizeF(96F, 96F);
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(8, 17, 13);
            ForeColor = Color.FromArgb(244, 245, 242);
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _header = new Panel { Dock = DockStyle.Top, Height = 144, BackColor = Color.FromArgb(10, 20, 15) };
            _header.Paint += PaintHeader;
            _header.MouseDown += HeaderMouseDown;
            _header.MouseMove += HeaderMouseMove;
            _header.MouseUp += (s, e) => _dragging = false;
            _header.Cursor = Cursors.Default;
            Controls.Add(_header);
            Controls.Add(_langBox);

            _title = new Label
            {
                Text = "Ga1ahad and Scientific Witchery",
                Font = new Font("Segoe UI Semibold", 23f, FontStyle.Bold),
                ForeColor = Color.FromArgb(244, 245, 247),
                AutoSize = true,
                Location = new Point(96, 60),
                BackColor = Color.Transparent,
            };
            _subtitle = new Label
            {
                Text = "能力 · 场景 · 自动化 · Windows 主端 " + Program.Version,
                ForeColor = Color.FromArgb(154, 168, 160),
                AutoSize = true,
                Location = new Point(99, 100),
                BackColor = Color.Transparent,
            };
            _header.Controls.Add(_title);
            _header.Controls.Add(_subtitle);

            var pathLabel = new Label { Text = "安装位置", AutoSize = true, Location = new Point(28, 160), ForeColor = Color.FromArgb(154, 168, 160) };
            _path = new TextBox { Text = Program.DefaultDir, Location = new Point(28, 182), Width = 480, BackColor = Color.FromArgb(20, 29, 24), ForeColor = Color.FromArgb(244, 245, 247), BorderStyle = BorderStyle.FixedSingle };
            _browse = new Button { Text = "浏览…", Location = new Point(516, 180), Width = 76, Height = 26, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(20, 29, 24), ForeColor = Color.FromArgb(244, 245, 247) };
            _browse.FlatAppearance.BorderColor = Color.FromArgb(38, 58, 48);
            _browse.Click += (s, e) =>
            {
                using (var dialog = new FolderBrowserDialog { SelectedPath = _path.Text })
                {
                    if (dialog.ShowDialog(this) == DialogResult.OK) _path.Text = dialog.SelectedPath;
                }
            };

            _desktop = new CheckBox { Text = "创建桌面快捷方式", Location = new Point(28, 224), AutoSize = true, Checked = true, ForeColor = Color.FromArgb(220, 228, 222) };
            _autoStart = new CheckBox { Text = "登录 Windows 时自动启动（最小化到托盘）", Location = new Point(28, 250), AutoSize = true, Checked = true, ForeColor = Color.FromArgb(220, 228, 222) };
            _run = new CheckBox { Text = "安装完成后立即打开控制台", Location = new Point(28, 276), AutoSize = true, Checked = true, ForeColor = Color.FromArgb(220, 228, 222) };

            _service = new CheckBox
            {
                Text = "作为 Windows 服务运行（随系统启动，需管理员）",
                Location = new Point(28, 346),
                AutoSize = true,
                ForeColor = Color.FromArgb(220, 228, 222),
                Checked = Installer.IsElevated(),
                Enabled = Installer.IsElevated(),
            };

            var dataHint = new Label
            {
                Text = "数据源（温度/风扇/电压需要）：",
                Location = new Point(28, 378),
                AutoSize = true,
                ForeColor = Color.FromArgb(154, 168, 160),
            };
            var aida = new LinkLabel
            {
                Text = "下载 AIDA64",
                Location = new Point(246, 376),
                AutoSize = true,
                LinkColor = Color.FromArgb(231, 194, 122),
                ActiveLinkColor = Color.FromArgb(245, 214, 154),
                VisitedLinkColor = Color.FromArgb(231, 194, 122),
            };
            aida.LinkClicked += (s2, e2) => OpenUrl("https://www.aida64.com/downloads/latesta64xe");
            var hwinfo = new LinkLabel
            {
                Text = "下载 HWiNFO64",
                Location = new Point(350, 376),
                AutoSize = true,
                LinkColor = Color.FromArgb(94, 234, 212),
                ActiveLinkColor = Color.FromArgb(148, 242, 226),
                VisitedLinkColor = Color.FromArgb(94, 234, 212),
            };
            hwinfo.LinkClicked += (s2, e2) => OpenUrl("https://www.hwinfo.com/download/");

            _bar = new ProgressBar { Location = new Point(-10, -10), Width = 1, Height = 1, Visible = false };
            _barPaint = new ProgressBarPaint { Location = new Point(28, 396), Width = 564, Height = 8 };
            _status = new Label { Text = "准备安装", Location = new Point(28, 412), AutoSize = true, ForeColor = Color.FromArgb(154, 168, 160) };

            _install = new Button
            {
                Text = "安装",
                Location = new Point(420, 436),
                Width = 84,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(231, 194, 122),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
            };
            _install.FlatAppearance.BorderSize = 0;
            _install.Click += (s, e) => StartInstall();

            _cancel = new Button
            {
                Text = "取消",
                Location = new Point(512, 436),
                Width = 80,
                Height = 34,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(20, 29, 24),
                ForeColor = Color.FromArgb(220, 228, 222),
                DialogResult = DialogResult.Cancel,
            };
            _cancel.FlatAppearance.BorderColor = Color.FromArgb(38, 58, 48);
            _cancel.Click += (s, e) => { if (!_busy) Close(); };

            Controls.Add(pathLabel);
            Controls.Add(_path);
            Controls.Add(_browse);
            Controls.Add(_desktop);
            Controls.Add(_autoStart);
            Controls.Add(_run);
            Controls.Add(_service);
            Controls.Add(dataHint);
            Controls.Add(aida);
            Controls.Add(hwinfo);
            Controls.Add(_barPaint);
            Controls.Add(_status);
            Controls.Add(_install);
            Controls.Add(_cancel);

            FormClosing += (s, e) =>
            {
                if (_busy) e.Cancel = true;
            };
            // 按实际客户区摆放按钮：无论 DPI 缩放多少，都贴着右下角
            void LayoutButtons()
            {
                int pad = 20;
                _cancel.Location = new Point(
                    Math.Max(pad, ClientSize.Width - pad - _cancel.Width),
                    Math.Max(pad, ClientSize.Height - pad - _cancel.Height));
                _install.Location = new Point(
                    Math.Max(pad, _cancel.Left - 12 - _install.Width),
                    _cancel.Top);
            }
            Load += (s3, e3) => LayoutButtons();
            Resize += (s3, e3) => LayoutButtons();
            LayoutButtons();

            AcceptButton = _install;
            CancelButton = _cancel;
            Load += (s, e) => { ApplyDarkTitleBar(); ApplyRoundedCorners(); };
            Paint += (s, e) =>
            {
                using (var pen = new Pen(Color.FromArgb(32, 52, 42), 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            };
        }
        static Image LoadMark()
        {
            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("mark.png"))
                {
                    if (stream == null) return null;
                    using (var image = Image.FromStream(stream))
                        return new Bitmap(image);
                }
            }
            catch { return null; }
        }

        bool _dragging;
        Point _dragOrigin;

        void HeaderMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Y <= 38 && e.X >= _header.Width - 46) { Close(); return; }
            if (e.Y <= 38)
            {
                _dragging = true;
                _dragOrigin = e.Location;
            }
        }

        void HeaderMouseMove(object sender, MouseEventArgs e)
        {
            if (!_dragging) return;
            Location = new Point(Location.X + e.X - _dragOrigin.X, Location.Y + e.Y - _dragOrigin.Y);
        }

        void PaintHeader(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

            using (var brush = new LinearGradientBrush(new Rectangle(0, 0, _header.Width, _header.Height),
                       Color.FromArgb(16, 35, 27), Color.FromArgb(8, 17, 13), 20f))
            {
                g.FillRectangle(brush, 0, 0, _header.Width, _header.Height);
            }
            using (var barBrush = new SolidBrush(Color.FromArgb(6, 10, 8)))
            {
                g.FillRectangle(barBrush, 0, 0, _header.Width, 38);
            }
            using (var splitPen = new Pen(Color.FromArgb(30, 48, 40), 1f))
            {
                g.DrawLine(splitPen, 0, 37, _header.Width, 37);
            }
            using (var titleFont = new Font("Segoe UI", 9f))
            using (var titleBrush = new SolidBrush(Color.FromArgb(164, 184, 172)))
            {
                g.DrawString("Ga1ahad and Scientific Witchery 安装程序 · " + Program.Version, titleFont, titleBrush, 16, 11);
            }
            var closeRect = new Rectangle(_header.Width - 46, 0, 46, 37);
            using (var closePen = new Pen(Color.FromArgb(190, 204, 196), 1.4f))
            {
                g.DrawLine(closePen, closeRect.X + 18, 14, closeRect.X + 28, 24);
                g.DrawLine(closePen, closeRect.X + 28, 14, closeRect.X + 18, 24);
            }
            using (var pen = new Pen(Color.FromArgb(90, 231, 194, 122), 1f))
            {
                g.DrawLine(pen, 0, _header.Height - 1, _header.Width, _header.Height - 1);
            }

            var rect = new Rectangle(28, 58, 56, 56);
            if (_mark != null)
            {
                using (var path = Rounded(rect, 14))
                using (var clip = new Region(path))
                {
                    var old = g.Clip;
                    g.Clip = clip;
                    g.DrawImage(_mark, rect);
                    g.Clip = old;
                }
            }
            else
            {
                using (var path = Rounded(rect, 14))
                using (var fill = new SolidBrush(Color.FromArgb(11, 21, 18)))
                    g.FillPath(fill, path);
                using (var font = new Font("Georgia", 26f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var brush = new SolidBrush(Color.FromArgb(245, 230, 200)))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("G", font, brush, new RectangleF(rect.X, rect.Y - 1, rect.Width, rect.Height), format);
            }
        }

        static GraphicsPath Rounded(RectangleF rect, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttributeInt(IntPtr hwnd, int attribute, ref int value, int size);

        void ApplyRoundedCorners()
        {
            try
            {
                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttributeInt(Handle, 33, ref round, sizeof(int));
            }
            catch { }
        }

        void ApplyDarkTitleBar()
        {
            try
            {
                int dark = 1;
                if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
            }
            catch { }
        }

        static void OpenUrl(string url)
        {
            try { System.Diagnostics.Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { }
        }

        void StartInstall()
        {
            Installer.Log("install clicked");
            if (_busy || _done) { Close(); return; }
            string dir = _path.Text.Trim();
            if (dir.Length == 0) { MessageBox.Show("请选择安装位置。", Program.ProductName); return; }
            try { Directory.CreateDirectory(dir); }
            catch (Exception ex) { MessageBox.Show("无法写入该目录：" + ex.Message, Program.ProductName); return; }

            _busy = true;
            _install.Enabled = false;
            _cancel.Enabled = false;
            _path.Enabled = false;
            _browse.Enabled = false;

            bool desktop = _desktop.Checked, autoStart = _autoStart.Checked, run = _run.Checked;
            bool asService = _service.Checked && Installer.IsElevated();
            var thread = new Thread(() =>
            {
                // 语言选择（安装前）写入 config.json
            string[] langCodes = { "zh-CN", "zh-TW", "zh-HK", "en", "ja" };
            try { Installer.WriteLanguage(dir, langCodes[Math.Max(0, Math.Min(4, _langBox.SelectedIndex))]); }
            catch (Exception ex) { Installer.Log("lang failed: " + ex.Message); }

            long freeMb;
            if (!Installer.HasEnoughSpace(dir, out freeMb))
            {
                MessageBox.Show(
                    "目标磁盘剩余空间不足 200 MB（当前 " + freeMb + " MB）。\n\n请清理空间或换一个安装位置。",
                    Program.ProductName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _busy = false; _install.Enabled = true; _cancel.Enabled = true;
                return;
            }
            int code = Installer.Run(dir, desktop, autoStart, true, run, false, (pct, message) =>
                {
                    try
                    {
                        BeginInvoke((Action)(() =>
                        {
                            _barPaint.Value = Math.Max(0, Math.Min(100, pct));
                            _status.Text = message;
                        }));
                    }
                    catch { }
                });
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        _busy = false;
                        if (code == 0)
                        {
                            _done = true;
                            _barPaint.Value = 100;
                            _status.Text = "安装完成 · 已安装到 " + dir;
                            _install.Text = "完成";
                            _install.Enabled = true;
                            _cancel.Enabled = true;
                            _cancel.Text = "关闭";
                        }
                        else
                        {
                            _install.Enabled = true;
                            _cancel.Enabled = true;
                            _status.Text = "安装失败";
                        }
                    }));
                }
                catch { }
            });
            thread.IsBackground = true;
            thread.Start();
        }
    }
}


namespace GASW.Setup
{
    internal sealed class ProgressBarPaint : Control
    {
        int _value;

        public ProgressBarPaint()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
                     ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.FromArgb(8, 17, 13);
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int next = Math.Max(0, Math.Min(100, value));
                if (next == _value) return;
                _value = next;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = Rounded(rect, Height / 2f))
            using (var track = new SolidBrush(Color.FromArgb(26, 38, 32)))
            {
                g.FillPath(track, path);
            }
            int fillWidth = (int)Math.Round((Width - 1) * (_value / 100.0));
            if (fillWidth <= 1) return;
            var fillRect = new Rectangle(0, 0, Math.Max(Height, fillWidth), Height - 1);
            using (var path = Rounded(fillRect, (Height - 1) / 2f))
            using (var brush = new LinearGradientBrush(new Rectangle(0, 0, Math.Max(2, Width), Height),
                       Color.FromArgb(231, 194, 122), Color.FromArgb(94, 234, 212), 0f))
            {
                g.FillPath(brush, path);
            }
        }

        static GraphicsPath Rounded(Rectangle rect, float radius)
        {
            float d = Math.Max(1, radius * 2);
            var path = new GraphicsPath();
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
