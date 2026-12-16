using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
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
        public const string EditionName = "WinUI 3";
        public const string Version = "0.5";
        public const string AgentExe = "GASW.Agent.exe";
        public const string WinUI3Exe = "GASW.WinUI.exe";
        public const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GASW-WinUI3";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string SharedRunValue = "Ga1ahad and Scientific Witchery";

        public static string AgentDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "GASW"); } }
        public static string WinDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "GASW-WinUI3"); } }
        public static string LogPath { get { return Path.Combine(Path.GetTempPath(), "gasw-winui3-setup.log"); } }

        public static void Log(string message)
        {
            try { File.AppendAllText(LogPath, DateTime.Now.ToString("HH:mm:ss") + " " + message + "\r\n"); } catch { }
        }

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = false, noRun = false, noDesktop = false, noAutoStart = false;
            foreach (var raw in args)
            {
                var a = raw.ToLowerInvariant();
                if (a == "/s" || a == "/silent" || a == "--silent") silent = true;
                else if (a == "/no-run" || a == "--no-run" || a == "/norestart") noRun = true;
                else if (a == "/nodesktop" || a == "--no-desktop") noDesktop = true;
                else if (a == "/noautostart" || a == "--no-autostart") noAutoStart = true;
            }
            Log("args: " + string.Join(" | ", args) + " -> silent=" + silent + " noRun=" + noRun);
            bool uninstall = false;
            try { uninstall = (Path.GetFileNameWithoutExtension(Environment.GetCommandLineArgs()[0]) ?? "").StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase); } catch { }
            foreach (var raw in args) { var a = raw.ToLowerInvariant(); if (a == "--uninstall" || a == "/uninstall") uninstall = true; }
            if (uninstall)
            {
                try { return Uninstall(silent) ? 0 : 1; } catch (Exception ex) { Log("uninstall failed: " + ex); return 1; }
            }
            if (silent)
            {
                try { return Install(null, !noRun, !noDesktop, !noAutoStart) ? 0 : 1; } catch (Exception ex) { Log("FAILED: " + ex); return 1; }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm(noRun, noDesktop, noAutoStart));
            return 0;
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

        static void ExtractZipFile(string zipPath, string destDir)
        {
            Directory.CreateDirectory(destDir);
            using (var archive = ZipFile.OpenRead(zipPath))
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

        static void KillByName(string name, string onlyUnderDir = null)
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(name))
                {
                    try
                    {
                        if (onlyUnderDir != null)
                        {
                            var path = p.MainModule != null ? p.MainModule.FileName : "";
                            if (path == null || !path.StartsWith(onlyUnderDir, StringComparison.OrdinalIgnoreCase)) continue;
                        }
                        p.Kill();
                        p.WaitForExit(3000);
                    }
                    catch { }
                }
            }
            catch { }
        }

        public static bool Install(Action<int, string> progress, bool launch, bool desktopShortcut, bool autoStart)
        {
            void Report(int pct, string msg)
            {
                Log(pct + "% " + msg);
                if (progress != null) progress(pct, msg);
            }
            try
            {
                var winDir = WinDir;
                var agentDir = AgentDir;
                var uiExe = Path.Combine(winDir, WinUI3Exe);
                var agentExe = Path.Combine(agentDir, AgentExe);

                Report(4, "正在准备安装…");
                Directory.CreateDirectory(winDir);
                Directory.CreateDirectory(agentDir);

                bool agentReady = File.Exists(agentExe) && File.Exists(Path.Combine(agentDir, "runtime", "node.exe"));
                if (!agentReady)
                {
#if OFFLINE
                    Report(10, "正在释放内置 Agent 运行组件（离线）…");
                    KillByName("GASW.Agent");
                    Thread.Sleep(400);
                    ExtractZipResource("agent.zip", agentDir);
                    if (!File.Exists(agentExe)) throw new InvalidOperationException("Agent 运行组件释放失败");
                    Report(34, "Agent 运行组件已就绪（离线内置）");
#else
                    Report(10, "正在下载 Agent 运行组件（约 55 MB）…");
                    var agentZip = Path.Combine(Path.GetTempPath(), "GASW-AgentRuntime-0.5-" + Guid.NewGuid().ToString("N") + ".zip");
                    try
                    {
                        using (var wc = new WebClient())
                        {
                            wc.Headers.Add("User-Agent", "GASW-WinUI3-Setup/0.5");
                            wc.DownloadFile("https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-AgentRuntime-0.5.zip", agentZip);
                        }
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException("无法下载 Agent 运行组件，请检查网络后重试。\n\n" + ex.Message);
                    }
                    Report(34, "正在释放 Agent 运行组件…");
                    KillByName("GASW.Agent");
                    Thread.Sleep(400);
                    ExtractZipFile(agentZip, agentDir);
                    try { File.Delete(agentZip); } catch { }
                    if (!File.Exists(agentExe)) throw new InvalidOperationException("Agent 运行组件释放失败");
#endif
                }
                else
                {
                    Report(34, "已检测到共享 Agent 运行组件，跳过下载（不安装 WebView2 版）");
                }

                Report(48, "正在释放 WinUI 3 原生界面…");
                KillByName("GASW.WinUI", winDir);
                Thread.Sleep(400);
                ExtractZipResource("winui3.zip", winDir);
                if (!File.Exists(uiExe)) throw new InvalidOperationException("WinUI 3 界面文件缺失");

                Report(78, "正在创建快捷方式与卸载器…");
                var self = Process.GetCurrentProcess().MainModule.FileName;
                var uninstaller = Path.Combine(winDir, "Uninstall.exe");
                if (!string.Equals(self, uninstaller, StringComparison.OrdinalIgnoreCase)) File.Copy(self, uninstaller, true);
                var startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ProductName + " (WinUI 3)");
                if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);
                // Shortcuts must point at the packaged app icon file; the exe icon alone is not
                // enough when the shell caches an older/blank icon for a fresh install.
                var appIcon = Path.Combine(winDir, "Assets", "AppIcon.ico");
                var shortcutIcon = File.Exists(appIcon) ? appIcon : uiExe;
                CreateShortcut(Path.Combine(startMenuDir, ProductName + " (WinUI 3).lnk"), uiExe, winDir,
                    ProductName + " · WinUI 3 原生版", shortcutIcon);
                CreateShortcut(Path.Combine(startMenuDir, "卸载 " + ProductName + " (WinUI 3).lnk"), uninstaller, winDir,
                    "卸载 " + ProductName + " (WinUI 3)", File.Exists(appIcon) ? appIcon : uninstaller, "--uninstall");
                var desktopLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ProductName + " (WinUI 3).lnk");
                if (desktopShortcut) CreateShortcut(desktopLink, uiExe, winDir, ProductName + " · WinUI 3 原生版", shortcutIcon);
                else if (File.Exists(desktopLink)) try { File.Delete(desktopLink); } catch { }

                Report(86, "正在写入自动启动与卸载信息…");
                var startupLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), ProductName + " (WinUI 3).lnk");
                if (autoStart)
                {
                    try
                    {
                        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
                        {
                            run?.SetValue(SharedRunValue, "\"" + agentExe + "\" --minimized");
                            var rt = Path.Combine(agentDir, "runtime");
                            var boot = Path.Combine(rt, "relay-boot.ps1");
                            var watch = Path.Combine(rt, "relay-watchdog.ps1");
                            if (File.Exists(boot)) run?.SetValue("GASW Relay Boot", "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + boot + "\"");
                            if (File.Exists(watch)) run?.SetValue("GASW Relay Watchdog", "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + watch + "\"");
                        }
                    }
                    catch (Exception ex) { Log("autostart: " + ex.Message); }
                }
                // Background-only auto-start: Agent + relay/tunnel start hidden at logon (no window).
                // The WinUI 3 app itself is intentionally NOT launched at logon; app background
                // auto-start / tray residency is planned for 1.0. Remove legacy logon shortcuts.
                try { if (File.Exists(startupLink)) File.Delete(startupLink); } catch { }
                try
                {
                    using (var key = Registry.CurrentUser.CreateSubKey(UninstallKey))
                    {
                        key.SetValue("DisplayName", ProductName + " (WinUI 3)");
                        key.SetValue("DisplayVersion", Version);
                        key.SetValue("Publisher", ProductName);
                        key.SetValue("DisplayIcon", uiExe + ",0");
                        key.SetValue("InstallLocation", winDir);
                        key.SetValue("UninstallString", "\"" + uninstaller + "\" --uninstall");
                        key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" --uninstall /s");
                        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                        long size = 0;
                        try { foreach (var f in Directory.GetFiles(winDir, "*", SearchOption.AllDirectories)) size += new FileInfo(f).Length; } catch { }
                        key.SetValue("EstimatedSize", (int)(size / 1024), RegistryValueKind.DWord);
                    }
                }
                catch (Exception ex) { Log("uninstall key: " + ex.Message); }

                Report(92, "正在启动共享 Agent…");
                try
                {
                    if (Process.GetProcessesByName("GASW.Agent").Length == 0)
                    {
                        Process.Start(new ProcessStartInfo(agentExe, "--minimized") { WorkingDirectory = agentDir, UseShellExecute = true });
                        Thread.Sleep(1200);
                    }
                }
                catch (Exception ex) { Log("start agent: " + ex.Message); }

                try
                {
                    // Bring the self-hosted relay + named tunnel up immediately; the watchdog keeps it alive.
                    var bootScript = Path.Combine(agentDir, "runtime", "relay-boot.ps1");
                    if (autoStart && File.Exists(bootScript))
                        Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + bootScript + "\"") { UseShellExecute = false, CreateNoWindow = true });
                }
                catch (Exception ex) { Log("start relay: " + ex.Message); }

                Report(97, "完成");
                if (launch)
                {
                    try { Process.Start(new ProcessStartInfo(uiExe) { WorkingDirectory = winDir, UseShellExecute = true }); }
                    catch (Exception ex) { Log("start winui3: " + ex.Message); }
                }
                Report(100, "安装完成");
                return true;
            }
            catch (Exception ex)
            {
                Log("FAILED: " + ex);
                if (progress == null) throw;
                MessageBox.Show("安装失败：\n\n" + ex.Message + "\n\n日志：" + LogPath, ProductName + " · WinUI 3",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        public static bool Uninstall(bool silent)
        {
            var winDir = WinDir;
            if (!silent)
            {
                var ans = MessageBox.Show(
                    "确定要卸载 " + ProductName + " (WinUI 3) 吗？\n\n将删除：WinUI 3 客户端与快捷方式。\n将保留：Agent 运行组件、%LOCALAPPDATA%\\GASW 数据（配置 / 历史 / 中继绑定）以及 WebView2 标准版。",
                    "卸载 " + ProductName + " (WinUI 3)", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                if (ans != DialogResult.Yes) return true;
            }
            Log("uninstall winui3: " + winDir);
            KillByName("GASW.WinUI", winDir);
            try { using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey, true)) k?.DeleteSubKeyTree("", false); } catch { }
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false); } catch { }
            try
            {
                var sm = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), ProductName + " (WinUI 3)");
                if (Directory.Exists(sm)) Directory.Delete(sm, true);
            }
            catch { }
            try
            {
                var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ProductName + " (WinUI 3).lnk");
                if (File.Exists(d)) File.Delete(d);
            }
            catch { }
            try
            {
                // Keep Agent/relay auto-start and data; only remove the WinUI 3 app's logon shortcut.
                var s = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), ProductName + " (WinUI 3).lnk");
                if (File.Exists(s)) File.Delete(s);
            }
            catch { }
            try
            {
                Process.Start(new ProcessStartInfo("cmd.exe", "/c timeout /t 2 /nobreak >nul & rd /s /q \"" + winDir + "\"")
                {
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    WorkingDirectory = Path.GetTempPath(),
                });
            }
            catch (Exception ex) { Log("self-delete: " + ex.Message); }
            if (!silent) MessageBox.Show(ProductName + " (WinUI 3) 已卸载。\nAgent、数据与 WebView2 标准版均已保留。", ProductName + " · WinUI 3", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return true;
        }
    }

    internal sealed class SetupForm : Form
    {
        readonly bool _noRun, _noDesktop, _noAutoStart;
        readonly Color _bg1 = Color.FromArgb(11, 21, 18), _bg2 = Color.FromArgb(17, 34, 30);
        readonly Color _accent = Color.FromArgb(96, 205, 255), _text = Color.FromArgb(232, 238, 234), _dim = Color.FromArgb(155, 172, 164);
        readonly Panel _content;
        readonly FluentButton _install, _close, _x;
        readonly FluentCheck _desktop, _autostart, _launch;
        readonly FluentProgress _bar;
        readonly Label _status, _step;
        bool _installing;

        public SetupForm(bool noRun, bool noDesktop, bool noAutoStart)
        {
            _noRun = noRun; _noDesktop = noDesktop; _noAutoStart = noAutoStart;
            Text = Program.ProductName + " (" + Program.EditionName + ") 安装程序";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(700, 500);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            MinimizeBox = false;
            DoubleBuffered = true;
            BackColor = _bg1;
            Font = new Font("Microsoft YaHei UI", 9F);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _content = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            Controls.Add(_content);
            _content.Paint += PaintBackdrop;
            HookDrag(_content);

            var logo = new Panel { Location = new Point(34, 30), Size = new Size(50, 50), BackColor = Color.Transparent };
            logo.Paint += PaintLogo;
            HookDrag(logo);

            var brand = TextLabel("Ga1ahad and Scientific Witchery", new Font("Microsoft YaHei UI", 16.5F, FontStyle.Bold), Color.FromArgb(232, 198, 132), new Point(98, 28), new Size(430, 34));
            var sub = TextLabel("WinUI 3 原生版 · 安装程序", new Font("Microsoft YaHei UI", 10.5F), _accent, new Point(100, 66), new Size(360, 22));
            var badge = new Label
            {
                Text = "WinUI 3", Font = new Font("Microsoft YaHei UI", 8.5F, FontStyle.Bold), ForeColor = Color.FromArgb(8, 16, 13),
                BackColor = _accent, AutoSize = true, Padding = new Padding(9, 3, 9, 3), Location = new Point(548, 34),
            };
            _step = TextLabel("1 / 2 · 安装选项", new Font("Microsoft YaHei UI", 8.5F), _dim, new Point(100, 102), new Size(300, 18));

            string descText;
#if OFFLINE
            descText = "独立的 WinUI 3 原生版完整离线包：内置 Agent 运行组件，断网也能安装；不安装 WebView2 标准版。\n两个版本共用 Agent 与 %LOCALAPPDATA%\\GASW 数据（配置 / 历史 / 中继绑定）。\n卸载只移除 WinUI 3 客户端与快捷方式，保留 Agent、数据与 WebView2 版。";
#else
            descText = "独立的 WinUI 3 原生版安装包：不安装 WebView2 标准版；未检测到 Agent 时自动下载运行组件（约 55 MB）。\n两个版本共用 Agent 与 %LOCALAPPDATA%\\GASW 数据（配置 / 历史 / 中继绑定）。\n卸载只移除 WinUI 3 客户端与快捷方式，保留 Agent、数据与 WebView2 版。";
#endif
            var desc = new Label
            {
                Text = descText, ForeColor = Color.FromArgb(196, 208, 200), Location = new Point(100, 134), Size = new Size(556, 76),
                BackColor = Color.Transparent, AutoSize = false,
            };
            HookDrag(desc);

            var target = TextLabel("安装位置：" + Program.WinDir, new Font("Microsoft YaHei UI", 8.5F), _dim, new Point(100, 218), new Size(556, 18));
            target.AutoEllipsis = true;

            _desktop = new FluentCheck("创建桌面快捷方式", 246, !_noDesktop);
            _autostart = new FluentCheck("开机后台自启（Agent / 中继，无窗口）", 282, !_noAutoStart);
            _launch = new FluentCheck("安装完成后启动 WinUI 3 原生版", 318, !_noRun);

            _bar = new FluentProgress { Location = new Point(100, 370), Size = new Size(500, 6), Value = 0 };
            _status = TextLabel("准备就绪 · 默认以管理员身份运行", new Font("Microsoft YaHei UI", 8.5F), _dim, new Point(100, 384), new Size(500, 18));

            _close = new FluentButton { Text = "取消", Location = new Point(332, 438), Size = new Size(100, 40) };
            _close.Click += (s, e) => Close();
            _install = new FluentButton { Text = "安装 WinUI 3", Location = new Point(444, 438), Size = new Size(168, 40), Accent = true };
            _install.Click += (s, e) => StartInstall();
            _x = new FluentButton { Text = "✕", Location = new Point(650, 16), Size = new Size(34, 32), Flat = true };
            _x.Click += (s, e) => Close();

            _content.Controls.AddRange(new Control[] { logo, brand, sub, badge, _step, desc, target, _desktop, _autostart, _launch, _bar, _status, _close, _install, _x });
        }

        Label TextLabel(string text, Font font, Color color, Point location, Size size)
        {
            var l = new Label { Text = text, Font = font, ForeColor = color, Location = location, Size = size, BackColor = Color.Transparent, AutoSize = false };
            HookDrag(l);
            return l;
        }

        void HookDrag(Control c)
        {
            c.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, 0x2, 0); } };
        }

        void PaintBackdrop(object s, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), _bg1, _bg2, 35f)) g.FillRectangle(b, ClientRectangle);
            using (var b = new SolidBrush(Color.FromArgb(24, 96, 205, 255))) g.FillEllipse(b, 470, -130, 360, 360);
            using (var b = new SolidBrush(Color.FromArgb(16, 232, 198, 132))) g.FillEllipse(b, -130, 330, 320, 320);
            using (var p = new Pen(Color.FromArgb(40, 96, 205, 255), 1f)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            using (var p = new Pen(Color.FromArgb(42, 160, 200, 185), 1f))
            {
                g.DrawLine(p, 34, 92, Width - 34, 92);
                g.DrawLine(p, 34, 354, Width - 34, 354);
            }
        }

        void PaintLogo(object s, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new SolidBrush(Color.FromArgb(9, 18, 15))) FillRound(g, b, new Rectangle(0, 0, 50, 50), 12);
            using (var p = new Pen(Color.FromArgb(232, 198, 132), 2.2f))
            {
                var pts = new[] { new PointF(25, 6), new PointF(42, 16), new PointF(42, 34), new PointF(25, 44), new PointF(8, 34), new PointF(8, 16) };
                g.DrawPolygon(p, pts);
            }
            using (var f = new Font("Georgia", 19F, FontStyle.Bold)) using (var b = new SolidBrush(Color.FromArgb(240, 226, 190)))
                g.DrawString("G", f, b, 13, 11);
            using (var b = new SolidBrush(_accent)) g.FillEllipse(b, 35, 23, 7, 7);
        }

        static void FillRound(Graphics g, Brush b, Rectangle r, int radius)
        {
            using (var path = new GraphicsPath())
            {
                var d = radius * 2;
                path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure(); g.FillPath(b, path);
            }
        }

        void SetOptionsEnabled(bool enabled)
        {
            _desktop.Enabled = enabled; _autostart.Enabled = enabled; _launch.Enabled = enabled;
            _close.Enabled = enabled;
            _desktop.Invalidate(); _autostart.Invalidate(); _launch.Invalidate();
        }

        void StartInstall()
        {
            if (_installing) return;
            _installing = true;
            _install.Enabled = false;
            SetOptionsEnabled(false);
            _step.Text = "2 / 2 · 正在安装";
            _status.Text = "开始安装…";
            var t = new Thread(() =>
            {
                bool ok = Program.Install((pct, msg) => Invoke((Action)(() =>
                {
                    _bar.Value = Math.Max(0, Math.Min(100, pct));
                    _status.Text = msg;
                })), _launch.Checked, _desktop.Checked, _autostart.Checked);
                Invoke((Action)(() =>
                {
                    _installing = false;
                    if (ok)
                    {
                        _bar.Value = 100;
                        _step.Text = "完成";
                        _status.Text = "安装完成 · Agent 与数据已共享保留";
                        _install.Text = "完成";
                        _install.Enabled = true;
                        _install.Click -= InstallClickGuard;
                        _install.Click += (s, e) => Close();
                        _close.Visible = false;
                    }
                    else
                    {
                        _step.Text = "1 / 2 · 安装选项";
                        _status.Text = "安装失败 · 日志：" + Program.LogPath;
                        _install.Enabled = true;
                        _close.Enabled = true;
                        _desktop.Enabled = true; _autostart.Enabled = true; _launch.Enabled = true;
                        _desktop.Invalidate(); _autostart.Invalidate(); _launch.Invalidate();
                    }
                }));
            });
            t.IsBackground = true;
            t.Start();
        }

        void InstallClickGuard(object s, EventArgs e) { }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (_installing) e.Cancel = true;
            base.OnFormClosing(e);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ReleaseCapture();
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);
    }

    internal sealed class FluentCheck : Control
    {
        public bool Checked { get; private set; }
        bool _hover;
        public FluentCheck(string text, int y, bool value)
        {
            Text = text; Checked = value;
            Location = new Point(100, y); Size = new Size(500, 28);
            Font = new Font("Microsoft YaHei UI", 9.5F);
            Cursor = Cursors.Hand;
            TabStop = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
            Click += (s, e) => { if (Enabled) { Checked = !Checked; Invalidate(); } };
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) { if (Enabled) { Checked = !Checked; Invalidate(); } e.Handled = true; } };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var alpha = Enabled ? 255 : 90;
            var box = new Rectangle(0, 4, 18, 18);
            using (var path = Round(new Rectangle(0, 4, 18, 18), 4))
            {
                using (var fill = new SolidBrush(Checked ? Color.FromArgb(alpha, 96, 205, 255) : Color.FromArgb(alpha, 22, 44, 38))) g.FillPath(fill, path);
                using (var pen = new Pen(Checked ? Color.FromArgb(alpha, 96, 205, 255) : Color.FromArgb(alpha, 122, 147, 138), 1.4f)) g.DrawPath(pen, path);
            }
            if (Checked)
            {
                using (var pen = new Pen(Color.FromArgb(alpha, 8, 20, 16), 2.2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new PointF(4.5f, 13.2f), new PointF(8.0f, 16.6f), new PointF(13.6f, 9.6f) });
            }
            var fore = Enabled ? (Checked ? Color.FromArgb(228, 236, 231) : Color.FromArgb(200, 212, 205)) : Color.FromArgb(120, 140, 133);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(28, 0, Width - 28, Height), fore, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
            {
                using (var pen = new Pen(Color.FromArgb(70, 96, 205, 255), 1f)) g.DrawRectangle(pen, 26, 4, Width - 30, Height - 8);
            }
        }
        static GraphicsPath Round(Rectangle r, int radius)
        {
            var path = new GraphicsPath(); var d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure(); return path;
        }
    }

    internal sealed class FluentProgress : Control
    {
        int _value;
        public int Value { get => _value; set { _value = Math.Max(0, Math.Min(100, value)); Invalidate(); } }
        public FluentProgress()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var track = new SolidBrush(Color.FromArgb(46, 74, 67))) Fill(g, track, new Rectangle(0, 0, Width, Height), Height);
            if (_value > 0)
            {
                var w = Math.Max(Height, (int)Math.Round(Width * (_value / 100.0)));
                using (var fill = new SolidBrush(Color.FromArgb(96, 205, 255))) Fill(g, fill, new Rectangle(0, 0, Math.Min(Width, w), Height), Height);
            }
        }
        static void Fill(Graphics g, Brush b, Rectangle r, int radius)
        {
            using (var path = new GraphicsPath())
            {
                var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height) * 2);
                if (d <= 0) { g.FillRectangle(b, r); return; }
                path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
                path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
                path.CloseFigure(); g.FillPath(b, path);
            }
        }
    }

    internal sealed class FluentButton : Button
    {
        public bool Accent;
        public bool Flat;
        bool _hover;
        public FluentButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color back, fore;
            if (Flat) { back = _hover ? Color.FromArgb(38, 255, 255, 255) : Color.Transparent; fore = Enabled ? Color.FromArgb(214, 226, 220) : Color.FromArgb(120, 140, 133); }
            else if (Accent) { back = !Enabled ? Color.FromArgb(80, 120, 130, 126) : (_hover ? Color.FromArgb(130, 220, 255) : Color.FromArgb(96, 205, 255)); fore = Color.FromArgb(8, 16, 13); }
            else { back = !Enabled ? Color.FromArgb(28, 46, 50, 47) : (_hover ? Color.FromArgb(44, 70, 80, 76) : Color.FromArgb(24, 46, 54, 51)); fore = Enabled ? Color.FromArgb(222, 232, 226) : Color.FromArgb(120, 140, 133); }
            if (back != Color.Transparent)
            {
                using (var path = Round(rect, 8)) using (var b = new SolidBrush(back)) g.FillPath(b, path);
                if (!Accent && !Flat) using (var path = Round(rect, 8)) using (var p = new Pen(Color.FromArgb(70, 120, 150, 140), 1f)) g.DrawPath(p, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
            {
                using (var path = Round(new Rectangle(3, 3, Width - 7, Height - 7), 6)) using (var p = new Pen(Color.FromArgb(110, 96, 205, 255), 1f)) g.DrawPath(p, path);
            }
        }
        static GraphicsPath Round(Rectangle r, int radius)
        {
            var path = new GraphicsPath(); var d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
            path.AddArc(r.X, r.Y, d, d, 180, 90); path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure(); return path;
        }
    }
}
