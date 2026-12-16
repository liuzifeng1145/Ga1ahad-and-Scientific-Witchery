using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using GASW.Core;

namespace GASW.Ui
{
    /// <summary>
    /// The actual desktop window: a dark WinForms shell that hosts the GASW console in
    /// WebView2 (the same HTML the phone/browser gets, so the design stays in one place).
    /// Closing hides to the tray; the app keeps sampling and serving.
    /// </summary>
    public sealed class MainWindow : Form
    {
        readonly Config _cfg;
        readonly string _url;
        WebView2 _web;
        Label _splash;
        bool _reallyExit;

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        public MainWindow(Config cfg)
        {
            _cfg = cfg;
            _url = "http://127.0.0.1:" + cfg.HttpPort + "/?desktop=1";

            Text = "Ga1ahad and Scientific Witchery";
            BackColor = Color.FromArgb(8, 9, 12);
            ForeColor = Color.FromArgb(244, 245, 247);
            MinimumSize = new Size(1024, 700);
            ClientSize = new Size(cfg.WindowWidth > 0 ? cfg.WindowWidth : 1320, cfg.WindowHeight > 0 ? cfg.WindowHeight : 860);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            DoubleBuffered = true;
            KeyPreview = true;

            _splash = new Label
            {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Text = "正在启动控制台…",
                ForeColor = Color.FromArgb(120, 128, 142),
                BackColor = Color.FromArgb(8, 9, 12),
                Font = new Font("Microsoft YaHei UI", 10f),
            };
            _web = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = Color.FromArgb(8, 9, 12),
                Visible = false,
            };
            Controls.Add(_web);
            Controls.Add(_splash);
        }

        public bool WebReady { get; private set; }

        /// <summary>True when the Evergreen WebView2 runtime is installed.</summary>
        public static string RuntimeVersion()
        {
            try
            {
                string version = CoreWebView2Environment.GetAvailableBrowserVersionString();
                return string.IsNullOrWhiteSpace(version) ? null : version;
            }
            catch { return null; }
        }

        /// <summary>Raised when WebView2 cannot start (runtime missing, sandbox, ...).</summary>
        public event Action<string> WebViewFailed;

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            ApplyDarkTitleBar();
            Log.Info("window shown · webview runtime " + (RuntimeVersion() ?? "missing"));
            InitializeWebView();
        }

        async void InitializeWebView()
        {
            try
            {
                string userData = Path.Combine(Config.DataDir, "WebView2");
                var environment = await CoreWebView2Environment.CreateAsync(null, userData, null);
                Log.Info("webview: environment ready");
                await _web.EnsureCoreWebView2Async(environment);
                Log.Info("webview: controller ready");

                var core = _web.CoreWebView2;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = true;
                core.Settings.AreBrowserAcceleratorKeysEnabled = false;
                core.Settings.IsSwipeNavigationEnabled = false;
                core.NavigationStarting += (s, args) =>
                {
                    if (!args.Uri.StartsWith("http://127.0.0.1", StringComparison.OrdinalIgnoreCase)) args.Cancel = true;
                };
                core.NavigationCompleted += (s, args) =>
                {
                    WebReady = true;
                    Log.Info("webview: navigation " + (args.IsSuccess ? "ok" : "failed " + args.WebErrorStatus));
                    ShowConsole();
                };
                core.NewWindowRequested += (s, args) =>
                {
                    args.Handled = true;
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(args.Uri) { UseShellExecute = true }); }
                    catch { }
                };

                _web.Source = new Uri(_url);
            }
            catch (Exception ex)
            {
                Log.Error("webview init failed", ex);
                if (_splash != null && !_splash.IsDisposed)
                {
                    _splash.Text = "内嵌控制台启动失败，可通过托盘菜单使用浏览器打开。";
                }
                Try(() => WebViewFailed?.Invoke(ex.Message));
            }
        }

        void ShowConsole()
        {
            try
            {
                if (_splash != null) { _splash.Visible = false; _splash.Dispose(); _splash = null; }
                _web.Visible = true;
                _web.BringToFront();
            }
            catch { }
        }

        static void Try(Action action)
        {
            try { action(); } catch { }
        }

        void ApplyDarkTitleBar()
        {
            try
            {
                int dark = 1;
                int hwnd = Handle.ToInt32();
                if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
                    DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
                GC.KeepAlive(hwnd);
            }
            catch { }
        }

        public void ReloadConsole()
        {
            try { if (_web.CoreWebView2 != null) _web.CoreWebView2.Reload(); } catch { }
        }

        public void ExitRequested()
        {
            _reallyExit = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_reallyExit && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            _cfg.WindowWidth = Width;
            _cfg.WindowHeight = Height;
            _cfg.Save();
            base.OnFormClosing(e);
        }
    }
}
