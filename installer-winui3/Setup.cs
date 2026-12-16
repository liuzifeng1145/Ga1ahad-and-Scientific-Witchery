using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GaswWinUI3Setup
{
    internal static class Program
    {
        public const string ProductName = "Ga1ahad and Scientific Witchery";
        public const string Version = "0.5";
        public const string AgentExe = "GASW.Agent.exe";
        public const string WinUI3Exe = @"winui3\GASW.WinUI.exe";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GASW";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static string TargetDir
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "GASW");
            }
        }

        public static string LogPath
        {
            get { return Path.Combine(Path.GetTempPath(), "gasw-winui3-setup.log"); }
        }

        public static void Log(string message)
        {
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss") + " " + message + "\r\n"); }
            catch { }
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = false, noRun = false, noDesktop = false;
            foreach (var raw in args)
            {
                var a = raw.ToLowerInvariant();
                if (a == "/s" || a == "/silent" || a == "--silent") silent = true;
                else if (a == "/no-run" || a == "--no-run" || a == "/norestart") noRun = true;
                else if (a == "/nodesktop" || a == "--no-desktop") noDesktop = true;
            }
            Log("args: " + string.Join(" | ", args) + " -> silent=" + silent + " noRun=" + noRun + " noDesktop=" + noDesktop);
            if (silent)
            {
                try { return Install(null, !noRun, !noDesktop) ? 0 : 1; }
                catch (Exception ex) { Log("FAILED: " + ex); return 1; }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(noRun, noDesktop));
            return 0;
        }

        static void ExtractResource(string resourceName, string destPath)
        {
            using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (res == null) throw new InvalidOperationException("安装包损坏：缺少 " + resourceName);
                using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                    res.CopyTo(fs);
            }
        }

        static void ExtractZipResource(string resourceName, string destDir)
        {
            Directory.CreateDirectory(destDir);
            using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
            {
                if (res == null) throw new InvalidOperationException("安装包损坏：缺少 " + resourceName);
                using (var archive = new ZipArchive(res, ZipArchiveMode.Read))
                {
                    var root = Path.GetFullPath(destDir);
                    foreach (var entry in archive.Entries)
                    {
                        var rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                        var dest = Path.GetFullPath(Path.Combine(destDir, rel));
                        if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.IsNullOrEmpty(entry.Name)) Directory.CreateDirectory(dest);
                        else
                        {
                            Directory.CreateDirectory(Path.GetDirectoryName(dest));
                            entry.ExtractToFile(dest, true);
                        }
                    }
                }
            }
        }

        static void CreateShortcut(string linkPath, string target, string workingDir, string description, string iconPath = null, string args = null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(linkPath));
            Type type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) throw new InvalidOperationException("WScript.Shell unavailable");
            dynamic shell = Activator.CreateInstance(type);
            dynamic link = shell.CreateShortcut(linkPath);
            link.TargetPath = target;
            link.WorkingDirectory = workingDir;
            link.Description = description;
            if (!string.IsNullOrEmpty(iconPath)) link.IconLocation = iconPath + ",0";
            if (!string.IsNullOrEmpty(args)) link.Arguments = args;
            link.Save();
        }

        public static bool Install(Action<int, string> progress, bool launch, bool desktopShortcut)
        {
            void Report(int pct, string msg)
            {
                Log(pct + "% " + msg);
                if (progress != null) progress(pct, msg);
            }
            string temp = Path.Combine(Path.GetTempPath(), "gasw-winui3-setup-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(temp);
                var target = TargetDir;
                var winuiDir = Path.Combine(target, "winui3");
                var uiExe = Path.Combine(target, WinUI3Exe);
                var agentExe = Path.Combine(target, AgentExe);
                var uninstaller = Path.Combine(target, "Uninstall.exe");

                bool agentReady = File.Exists(agentExe) && File.Exists(uninstaller);
                if (!agentReady)
                {
                    Report(6, "正在下载运行组件（Agent / 中继运行时）…");
                    var baseSetup = Path.Combine(temp, "GASW-Setup-0.5.exe");
                    try
                    {
                        using (var wc = new System.Net.WebClient())
                        {
                            wc.Headers.Add("User-Agent", "GASW-WinUI3-Setup/0.5");
                            wc.DownloadFile("https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/latest/GASW-Setup-0.5.exe", baseSetup);
                        }
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException("无法下载运行组件，请检查网络后重试；也可以先安装官网的 WebView2 标准版（GASW-Setup-0.5.exe）再运行本安装包。\n\n" + ex.Message);
                    }
                    var psi = new ProcessStartInfo(baseSetup, "/silent /no-run")
                    {
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        WorkingDirectory = temp,
                    };
                    using (var p = Process.Start(psi))
                    {
                        if (p == null) throw new InvalidOperationException("无法启动运行组件安装器");
                        p.WaitForExit();
                        Log("base setup exit=" + p.ExitCode);
                        if (p.ExitCode != 0) throw new InvalidOperationException("运行组件安装失败（退出码 " + p.ExitCode + "）");
                    }
                    if (!File.Exists(agentExe)) throw new InvalidOperationException("安装后未找到 GASW.Agent.exe");
                    if (!File.Exists(uninstaller)) throw new InvalidOperationException("安装后未找到 Uninstall.exe");
                }
                else
                {
                    Report(8, "已检测到本地 Agent 运行组件，跳过运行组件安装");
                }

                Report(38, "正在释放 WinUI 3 原生界面…");
                ExtractZipResource("winui3.zip", winuiDir);
                if (!File.Exists(uiExe)) throw new InvalidOperationException("WinUI 3 界面文件缺失");
                Report(76, "正在创建快捷方式…");

                var startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ProductName);
                CreateShortcut(Path.Combine(startMenuDir, ProductName + " (WinUI 3).lnk"), uiExe, winuiDir,
                    "Ga1ahad and Scientific Witchery · WinUI 3 原生版", uiExe);
                CreateShortcut(Path.Combine(startMenuDir, ProductName + " (WebView2 标准版).lnk"), agentExe, target,
                    "Ga1ahad and Scientific Witchery · WebView2 标准版", agentExe);
                CreateShortcut(Path.Combine(startMenuDir, "卸载 " + ProductName + ".lnk"), uninstaller, target,
                    "卸载 Ga1ahad and Scientific Witchery", uninstaller, "--uninstall");
                var desktopLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ProductName + ".lnk");
                if (desktopShortcut)
                    CreateShortcut(desktopLink, uiExe, winuiDir, "Ga1ahad and Scientific Witchery · WinUI 3 原生版", uiExe);
                else if (File.Exists(desktopLink))
                    try { File.Delete(desktopLink); } catch { }

                Report(84, "正在写入自动启动与卸载信息…");
                try
                {
                    using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
                        run?.SetValue(ProductName, "\"" + agentExe + "\" --minimized");
                }
                catch (Exception ex) { Log("runkey: " + ex.Message); }
                try
                {
                    using (var key = Registry.CurrentUser.OpenSubKey(UninstallKey, true))
                    {
                        if (key != null)
                        {
                            key.SetValue("DisplayName", ProductName);
                            key.SetValue("DisplayVersion", Version);
                            key.SetValue("DisplayIcon", uiExe + ",0");
                            key.SetValue("InstallLocation", target);
                            key.SetValue("UninstallString", "\"" + uninstaller + "\" --uninstall");
                            key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" --uninstall /s");
                        }
                    }
                }
                catch (Exception ex) { Log("uninstall key: " + ex.Message); }

                Report(90, "正在启动本地 Agent…");
                try
                {
                    if (Process.GetProcessesByName("GASW.Agent").Length == 0)
                    {
                        Process.Start(new ProcessStartInfo(agentExe, "--minimized")
                        {
                            WorkingDirectory = target,
                            UseShellExecute = true,
                        });
                        Thread.Sleep(1200);
                    }
                }
                catch (Exception ex) { Log("start agent: " + ex.Message); }

                Report(96, "完成");
                if (launch)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo(uiExe)
                        {
                            WorkingDirectory = winuiDir,
                            UseShellExecute = true,
                        });
                    }
                    catch (Exception ex) { Log("start winui3: " + ex.Message); }
                }
                Report(100, "安装完成");
                return true;
            }
            catch (Exception ex)
            {
                Log("FAILED: " + ex);
                if (progress == null) throw;
                MessageBox.Show("安装失败：\n\n" + ex.Message + "\n\n日志：" + LogPath, ProductName,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
            finally
            {
                try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            }
        }
    }

    internal sealed class SetupForm : Form
    {
        readonly bool _noRun, _noDesktop;
        readonly Button _install;
        readonly ProgressBar _bar;
        readonly Label _status;
        readonly CheckBox _desktop;

        public SetupForm(bool noRun, bool noDesktop)
        {
            _noRun = noRun;
            _noDesktop = noDesktop;
            Text = ProductName + " · WinUI 3 安装";
            ClientSize = new Size(560, 318);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = Color.FromArgb(16, 22, 19);
            ForeColor = Color.FromArgb(226, 234, 228);
            Font = new Font("Microsoft YaHei UI", 9F);

            var title = new Label
            {
                Text = ProductName,
                Font = new Font("Microsoft YaHei UI", 15F, FontStyle.Bold),
                ForeColor = Color.FromArgb(232, 198, 132),
                AutoSize = true,
                Location = new Point(28, 22),
            };
            var sub = new Label
            {
                Text = "WinUI 3 原生版 · 直装 EXE 安装包",
                ForeColor = Color.FromArgb(167, 217, 200),
                AutoSize = true,
                Location = new Point(31, 58),
            };
            var desc = new Label
            {
                Text = "将安装：WinUI 3 原生界面（约 88 MB）。\n若未检测到本地 Agent 运行组件，会自动下载并安装官网标准安装器（约 83 MB）；已安装则跳过。\n推荐 Windows 11；最低 Windows 10 1809 x64。",
                ForeColor = Color.FromArgb(196, 208, 200),
                Location = new Point(31, 90),
                Size = new Size(500, 74),
            };
            _desktop = new CheckBox
            {
                Text = "创建桌面快捷方式",
                Checked = !_noDesktop,
                AutoSize = true,
                Location = new Point(31, 172),
                ForeColor = ForeColor,
            };
            _bar = new ProgressBar
            {
                Location = new Point(31, 204),
                Size = new Size(498, 16),
                Style = ProgressBarStyle.Continuous,
                Maximum = 100,
                Value = 0,
            };
            _status = new Label
            {
                Text = "准备安装",
                ForeColor = Color.FromArgb(160, 176, 168),
                AutoSize = true,
                Location = new Point(31, 228),
            };
            _install = new Button
            {
                Text = "安装",
                Size = new Size(150, 42),
                Location = new Point(379, 256),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(96, 205, 255),
                ForeColor = Color.FromArgb(8, 16, 13),
                Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold),
                Cursor = Cursors.Hand,
            };
            _install.FlatAppearance.BorderSize = 0;
            _install.Click += (s, e) => StartInstall();
            AcceptButton = _install;

            Controls.AddRange(new Control[] { title, sub, desc, _desktop, _bar, _status, _install });
            FormClosing += (s, e) => { if (!_install.Enabled && _bar.Value < 100) e.Cancel = true; };
        }

        void StartInstall()
        {
            _install.Enabled = false;
            _desktop.Enabled = false;
            _status.Text = "开始安装…";
            var t = new Thread(() =>
            {
                bool ok = Program.Install((pct, msg) => Invoke((Action)(() =>
                {
                    _bar.Value = Math.Max(0, Math.Min(100, pct));
                    _status.Text = msg;
                })), !_noRun, _desktop.Checked);
                Invoke((Action)(() =>
                {
                    if (ok)
                    {
                        _status.Text = "安装完成";
                        _bar.Value = 100;
                        Thread.Sleep(650);
                        Close();
                    }
                    else
                    {
                        _status.Text = "安装失败，详见日志 " + Program.LogPath;
                        _install.Enabled = true;
                        _desktop.Enabled = true;
                    }
                }));
            });
            t.IsBackground = true;
            t.Start();
        }
    }
}
