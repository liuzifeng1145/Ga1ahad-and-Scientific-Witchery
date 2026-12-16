using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using GASW.Core;
using GASW.Net;
using GASW.Sensors;

namespace GASW.Ui
{
    /// <summary>Tray icon + desktop window lifecycle for the GUI build.</summary>
    public sealed class DesktopShell : ApplicationContext
    {
        readonly Config _cfg;
        readonly SensorHub _hub;
        readonly HttpServer _server;
        readonly RelayClient _relay;
        readonly NotifyIcon _icon;
        readonly ToolStripMenuItem _statusItem;
        readonly ToolStripMenuItem _pinItem;
        readonly ToolStripMenuItem _autoStartItem;
        MainWindow _window;
        DateTime _lastBalloon = DateTime.MinValue;

        public DesktopShell(Config cfg, SensorHub hub, HttpServer server, RelayClient relay)
        {
            _cfg = cfg;
            _hub = hub;
            _server = server;
            _relay = relay;

            _statusItem = new ToolStripMenuItem("正在采集…") { Enabled = false };
            _pinItem = new ToolStripMenuItem("配对的 PIN：----") { Enabled = false };
            _autoStartItem = new ToolStripMenuItem("开机自动启动", null, (s, e) => ToggleAutoStart())
            {
                Checked = Autostart.IsEnabled(),
            };

            var menu = new ContextMenuStrip();
            var open = new ToolStripMenuItem("打开控制台", null, (s, e) => OpenWindow()) { Font = new Font(menu.Font, FontStyle.Bold) };
            menu.Items.Add(open);
            menu.Items.Add(_statusItem);
            menu.Items.Add(_pinItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("复制配对 PIN", null, (s, e) => CopyPin()));
            menu.Items.Add(new ToolStripMenuItem("刷新数据源", null, (s, e) => { OpenWindow(); _window?.ReloadConsole(); }));
            menu.Items.Add(new ToolStripMenuItem("数据源设置说明", null, (s, e) => ShowSourceHelp()));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_autoStartItem);
            menu.Items.Add(new ToolStripMenuItem("退出 GASW", null, (s, e) => ExitApp()));

            _icon = new NotifyIcon
            {
                Icon = AppIcon.Build(),
                Text = "Ga1ahad and Scientific Witchery · 硬件监控",
                ContextMenuStrip = menu,
                Visible = true,
            };
            _icon.DoubleClick += (s, e) => OpenWindow();
            _icon.BalloonTipClicked += (s, e) => OpenWindow();

            _hub.Alert += (s, alert) =>
            {
                if (!_cfg.Notifications) return;
                if ((DateTime.UtcNow - _lastBalloon).TotalSeconds < 20) return;
                _lastBalloon = DateTime.UtcNow;
                string title = Json.Str(alert, "title", "温度告警");
                string body = Json.Str(alert, "body", "");
                Popup(title, body, Json.Str(alert, "level") == "crit" ? ToolTipIcon.Error : ToolTipIcon.Warning);
            };

            var timer = new Timer { Interval = 2000 };
            timer.Tick += (s, e) => RefreshMenu();
            timer.Start();

            OpenWindow();
        }

        void RefreshMenu()
        {
            string primary = _hub.PrimarySource;
            string label = primary == "aida64" ? "AIDA64 共享内存" : primary == "hwinfo" ? "HWiNFO 共享内存" : "内置原生引擎";
            var snap = _hub.BuildSnapshot(null);
            var sensors = Json.Arr(snap, "sensors");
            string relay = _relay != null && _relay.Connected ? " · 中继在线" : "";
            _statusItem.Text = string.Format("{0} · {1} 个读数{2}", label, sensors?.Count ?? 0, relay);
            _pinItem.Text = "配对的 PIN：" + _server.Pin;
            _icon.Text = Shorten("Ga1ahad and Scientific Witchery · " + label + " · " + _server.Pin, 62);
        }

        static string Shorten(string text, int max) => text.Length <= max ? text : text.Substring(0, max - 1) + "…";

        public void OpenWindow()
        {
            if (_window == null || _window.IsDisposed)
            {
                try
                {
                    _window = new MainWindow(_cfg);
                    _window.WebViewFailed += message =>
                    {
                        Log.Warn("webview unavailable: " + message);
                        Popup("内嵌控制台不可用", "请安装 WebView2 运行时，或从托盘菜单用浏览器打开。", ToolTipIcon.Warning);
                    };
                    _window.FormClosed += (s, e) =>
                    {
                        // real close: only when ExitRequested was used
                        if (_window != null && _window.IsDisposed) _window = null;
                    };
                    _window.Show();
                    _window.BringToFront();
                    _window.Activate();
                    return;
                }
                catch (Exception ex)
                {
                    Log.Error("window create failed", ex);
                    OpenBrowser();
                    return;
                }
            }
            if (!_window.Visible) _window.Show();
            if (_window.WindowState == FormWindowState.Minimized) _window.WindowState = FormWindowState.Normal;
            _window.BringToFront();
            _window.Activate();
        }

        void OpenBrowser()
        {
            try { Process.Start(new ProcessStartInfo("http://127.0.0.1:" + _cfg.HttpPort + "/") { UseShellExecute = true }); }
            catch (Exception ex) { Log.Warn("open browser: " + ex.Message); }
        }

        void CopyPin()
        {
            try
            {
                Clipboard.SetText(_server.Pin);
                Popup("已复制", "配对 PIN " + _server.Pin + " 已复制到剪贴板", ToolTipIcon.Info);
            }
            catch { }
        }

        void ShowSourceHelp()
        {
            MessageBox.Show(
                "在 AIDA64 中开启共享内存：\n\n" +
                "文件 → 设置 → 硬件监视 → 外部应用程序\n" +
                "勾选「启用共享内存」，并在列表里勾选需要的传感器（温度 / 风扇 / 电压 / 功耗 / 频率 / 占用）。\n\n" +
                "HWiNFO64 同理：打开 Sensors 窗口 → 设置 → 勾选「Shared Memory Support」。\n\n" +
                "两者都未开启时，GASW 会自动使用内置原生引擎（WMI · PDH · NVML）。",
                "Ga1ahad and Scientific Witchery · 数据源",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        void ToggleAutoStart()
        {
            bool enable = !Autostart.IsEnabled();
            Autostart.Set(enable);
            _autoStartItem.Checked = enable;
            _cfg.AutoStart = enable;
            _cfg.Save();
            Popup("开机启动", enable ? "已开启，登录后自动运行（最小化到托盘）。" : "已关闭。", ToolTipIcon.Info);
        }

        void Popup(string title, string body, ToolTipIcon icon)
        {
            try { _icon.ShowBalloonTip(4000, title, body, icon); } catch { }
        }

        void ExitApp()
        {
            Log.Info("shell exit requested");
            if (_window != null && !_window.IsDisposed) _window.ExitRequested();
            _icon.Visible = false;
            _icon.Dispose();
            _server.Dispose();
            _relay?.Dispose();
            _hub.Stop();
            ExitThread();
        }
    }

    /// <summary>Runtime-drawn app mark (kept in code so the build needs no binary assets).</summary>
    public static class AppIcon
    {
        public static Icon Build()
        {
            using (var bmp = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (var path = RoundedRect(new RectangleF(2, 2, 60, 60), 16))
                using (var fill = new LinearGradientBrush(new Rectangle(0, 0, 64, 64),
                           Color.FromArgb(26, 22, 44), Color.FromArgb(12, 16, 24), 45f))
                {
                    g.FillPath(fill, path);
                }
                using (var pen = new Pen(Color.FromArgb(90, 139, 92, 246), 2f))
                using (var path = RoundedRect(new RectangleF(2, 2, 60, 60), 16))
                {
                    g.DrawPath(pen, path);
                }
                using (var font = new Font("Georgia", 36f, FontStyle.Italic, GraphicsUnit.Pixel))
                using (var brush = new LinearGradientBrush(new Rectangle(0, 0, 64, 64),
                           Color.FromArgb(196, 181, 253), Color.FromArgb(34, 211, 238), 50f))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.DrawString("α", font, brush, new RectangleF(0, 2, 64, 62), format);
                }

                IntPtr h = bmp.GetHicon();
                return Icon.FromHandle(h);
            }
        }

        static GraphicsPath RoundedRect(RectangleF rect, float radius)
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
    }

    /// <summary>HKCU\...\Run entry so the agent survives a reboot.</summary>
    public static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Name = "GASW";

        public static string ExePath
        {
            get
            {
                try
                {
                    var main = Process.GetCurrentProcess().MainModule;
                    if (main != null && !string.IsNullOrEmpty(main.FileName)) return main.FileName;
                }
                catch { }
                return System.Reflection.Assembly.GetExecutingAssembly().Location;
            }
        }

        public static bool IsEnabled()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey))
                {
                    return key?.GetValue(Name) != null;
                }
            }
            catch { return false; }
        }

        public static void Set(bool enabled)
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null) return;
                    if (enabled) key.SetValue(Name, "\"" + ExePath + "\" --minimized");
                    else key.DeleteValue(Name, false);
                }
            }
            catch (Exception ex) { Log.Warn("autostart: " + ex.Message); }
        }
    }
}
