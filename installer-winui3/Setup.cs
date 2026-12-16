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
                CreateShortcut(Path.Combine(startMenuDir, ProductName + " (WinUI 3).lnk"), uiExe, winDir,
                    ProductName + " · WinUI 3 原生版", uiExe);
                CreateShortcut(Path.Combine(startMenuDir, "卸载 " + ProductName + " (WinUI 3).lnk"), uninstaller, winDir,
                    "卸载 " + ProductName + " (WinUI 3)", uninstaller, "--uninstall");
                var desktopLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), ProductName + " (WinUI 3).lnk");
                if (desktopShortcut) CreateShortcut(desktopLink, uiExe, winDir, ProductName + " · WinUI 3 原生版", uiExe);
                else if (File.Exists(desktopLink)) try { File.Delete(desktopLink); } catch { }

                Report(86, "正在写入自动启动与卸载信息…");
                if (autoStart)
                {
                    try
                    {
                        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
                            run?.SetValue(SharedRunValue, "\"" + agentExe + "\" --minimized");
                    }
                    catch (Exception ex) { Log("runkey: " + ex.Message); }
                }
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
        readonly bool _dark = true;
        readonly Color _bg1 = Color.FromArgb(11, 21, 18), _bg2 = Color.FromArgb(17, 34, 30);
        readonly Color _accent = Color.FromArgb(96, 205, 255), _text = Color.FromArgb(232, 238, 234), _dim = Color.FromArgb(155, 172, 164);
        readonly Panel _content;
        readonly Button _install, _close;
        readonly CheckBox _desktop, _autostart, _launch;
        readonly ProgressBar _bar;
        readonly Label _status, _step;
        bool _installing, _done;

        public SetupForm(bool noRun, bool noDesktop, bool noAutoStart)
        {
            _noRun = noRun; _noDesktop = noDesktop; _noAutoStart = noAutoStart;
            Text = ProductName + " (" + Program.EditionName + ") 安装程序";
            ClientSize = new Size(660, 470);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.None;
            MaximizeBox = false;
            DoubleBuffered = true;
            BackColor = _bg1;
            Font = new Font("Microsoft YaHei UI", 9F);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            _content = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            Controls.Add(_content);
            _content.Paint += PaintBackdrop;
            _content.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { ReleaseCapture(); SendMessage(Handle, 0xA1, 0x2, 0); } };

            var brand = new Label { Text = "Ga1ahad and Scientific Witchery", Font = new Font("Microsoft YaHei UI", 17F, FontStyle.Bold), ForeColor = Color.FromArgb(232, 198, 132), AutoSize = true, Location = new Point(96, 34), BackColor = Color.Transparent };
            var sub = new Label { Text = "WinUI 3 原生版 · 安装程序", Font = new Font("Microsoft YaHei UI", 11F), ForeColor = _accent, AutoSize = true, Location = new Point(98, 72), BackColor = Color.Transparent };
            var badge = new Label { Text = "WinUI 3", Font = new Font("Microsoft YaHei UI", 9F, FontStyle.Bold), ForeColor = Color.FromArgb(8, 16, 13), BackColor = _accent, AutoSize = true, Padding = new Padding(8, 3, 8, 3), Location = new Point(514, 38) };
            _step = new Label { Text = "1 / 2 · 安装选项", ForeColor = _dim, AutoSize = true, Location = new Point(98, 108), BackColor = Color.Transparent };
            var desc = new Label
            {
                Text = "独立的 WinUI 3 原生版安装包：不安装 WebView2 标准版；未检测到 Agent 时自动下载运行组件（约 55 MB）。\n两个版本共用 Agent 与 %LOCALAPPDATA%\\GASW 数据（配置 / 历史 / 中继绑定）；\n卸载 WinUI 3 只移除 WinUI 3 客户端与快捷方式，保留 Agent、数据与 WebView2 版。",
                ForeColor = Color.FromArgb(196, 208, 200), Location = new Point(98, 136), Size = new Size(512, 72), BackColor = Color.Transparent,
            };
            var target = new Label
            {
                Text = "安装位置：" + Program.WinDir,
                ForeColor = _dim, Location = new Point(98, 214), Size = new Size(512, 20), BackColor = Color.Transparent,
            };

            _desktop = Check("创建桌面快捷方式", 244, !_noDesktop);
            _autostart = Check("开机自启动共享 Agent", 280, !_noAutoStart);
            _launch = Check("安装完成后启动 WinUI 3 原生版", 316, !_noRun);

            _bar = new ProgressBar { Location = new Point(98, 356), Size = new Size(430, 6), Style = ProgressBarStyle.Continuous, Maximum = 100, Value = 0, ForeColor = _accent };
            _status = new Label { Text = "准备就绪", ForeColor = _dim, AutoSize = true, Location = new Point(98, 370), BackColor = Color.Transparent };
            _install = new FluentButton { Text = "安装 WinUI 3", Location = new Point(404, 402), Size = new Size(154, 38), Accent = true };
            _install.Click += (s, e) => StartInstall();
            _close = new FluentButton { Text = "取消", Location = new Point(298, 402), Size = new Size(94, 38) };
            _close.Click += (s, e) => Close();
            var x = new FluentButton { Text = "✕", Location = new Point(612, 14), Size = new Size(32, 30), Flat = true };
            x.Click += (s, e) => Close();

            _content.Controls.AddRange(new Control[] { brand, sub, badge, _step, desc, target, _desktop, _autostart, _launch, _bar, _status, _install, _close, x });
            // custom-drawn logo tile
            var logo = new Panel { Location = new Point(32, 30), Size = new Size(52, 52), BackColor = Color.Transparent };
            logo.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var b = new SolidBrush(Color.FromArgb(9, 18, 15))) FillRound(g, b, new Rectangle(0, 0, 52, 52), 12);
                using (var p = new Pen(Color.FromArgb(232, 198, 132), 2.2f))
                {
                    var pts = new[] { new PointF(26, 7), new PointF(44, 17), new PointF(44, 35), new PointF(26, 45), new PointF(8, 35), new PointF(8, 17) };
                    g.DrawPolygon(p, pts);
                }
                using (var f = new Font("Georgia", 20F, FontStyle.Bold)) using (var b = new SolidBrush(Color.FromArgb(240, 226, 190)))
                    g.DrawString("G", f, b, 14, 12);
                using (var b = new SolidBrush(_accent)) g.FillEllipse(b, 37, 24, 7, 7);
            };
            _content.Controls.Add(logo);
            _launch.Visible = true;
        }

        CheckBox Check(string text, int y, bool value)
        {
            var c = new CheckBox
            {
                Text = text, Checked = value, AutoSize = true, Location = new Point(98, y),
                ForeColor = Color.FromArgb(214, 224, 218), BackColor = Color.Transparent, FlatStyle = FlatStyle.Flat,
            };
            return c;
        }

        void PaintBackdrop(object s, PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var b = new LinearGradientBrush(new Rectangle(0, 0, Width, Height), _bg1, _bg2, 35f)) g.FillRectangle(b, ClientRectangle);
            using (var b = new SolidBrush(Color.FromArgb(26, 96, 205, 255))) g.FillEllipse(b, 430, -120, 340, 340);
            using (var b = new SolidBrush(Color.FromArgb(16, 232, 198, 132))) g.FillEllipse(b, -120, 300, 300, 300);
            using (var p = new Pen(Color.FromArgb(40, 96, 205, 255), 1f)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            using (var p = new Pen(Color.FromArgb(45, 160, 200, 185), 1f)) g.DrawLine(p, 32, 96, Width - 32, 96);
            using (var p = new Pen(Color.FromArgb(38, 160, 200, 185), 1f)) g.DrawLine(p, 32, 342, Width - 32, 342);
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

        void StartInstall()
        {
            _installing = true;
            _install.Enabled = false; _close.Enabled = false; _desktop.Enabled = false; _autostart.Enabled = false; _launch.Enabled = false;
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
                        _done = true;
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
                        _status.Text = "安装失败，详见日志 " + Program.LogPath;
                        _install.Enabled = true; _close.Enabled = true; _desktop.Enabled = true; _autostart.Enabled = true; _launch.Enabled = true;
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

    internal sealed class FluentButton : Button
    {
        public bool Accent;
        public bool Flat;
        bool _hover;
        public FluentButton()
        {
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Font = new Font("Microsoft YaHei UI", 10F, FontStyle.Bold);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            MouseEnter += (s, e) => { _hover = true; Invalidate(); };
            MouseLeave += (s, e) => { _hover = false; Invalidate(); };
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color back, fore;
            if (Flat) { back = _hover ? Color.FromArgb(40, 255, 255, 255) : Color.Transparent; fore = Color.FromArgb(220, 230, 224); }
            else if (Accent) { back = _hover ? Color.FromArgb(130, 220, 255) : Color.FromArgb(96, 205, 255); fore = Color.FromArgb(8, 16, 13); }
            else { back = _hover ? Color.FromArgb(40, 70, 80, 76) : Color.FromArgb(24, 46, 54, 51); fore = Color.FromArgb(222, 232, 226); }
            using (var path = new GraphicsPath())
            {
                int r = 6, d = r * 2;
                path.AddArc(rect.X, rect.Y, d, d, 180, 90); path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90); path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                if (back != Color.Transparent) using (var b = new SolidBrush(back)) g.FillPath(b, path);
                if (!Accent && !Flat) using (var p = new Pen(Color.FromArgb(70, 120, 150, 140), 1f)) g.DrawPath(p, path);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, fore, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
