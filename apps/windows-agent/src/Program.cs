using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using GASW.Core;
using GASW.Net;
using GASW.Sensors;
using GASW.Ui;
using GASW.Capabilities;

namespace GASW
{
    internal static class ConsoleBoot
    {
        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool AttachConsole(int processId);

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern IntPtr GetConsoleWindow();

        /// <summary>winexe has no console; borrow the caller's one for --dump/--selftest.</summary>
        public static void Attach()
        {
            try
            {
                if (GetConsoleWindow() != IntPtr.Zero) return;
                if (!AttachConsole(-1)) return;
                var stdout = new System.IO.StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
                Console.SetOut(stdout);
                var stderr = new System.IO.StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
                Console.SetError(stderr);
            }
            catch { }
        }
    }

    internal static class Program
    {
        static Config _cfg;
        static SensorHub _hub;
        static DesktopShell _shell;

        [DllImport("kernel32.dll")]
        static extern IntPtr GetConsoleWindow();

        [DllImport("user32.dll")]
        static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        const int SwHide = 0;


        /// <summary>把未处理异常写进 %LOCALAPPDATA%\GASW\crash.log，便于用户回传。</summary>
        static void InstallCrashHandlers()
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                WriteCrash("AppDomain", e.ExceptionObject as Exception);
            };
            Application.ThreadException += (s, e) => WriteCrash("UI", e.Exception);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        }

        static void WriteCrash(string source, Exception ex)
        {
            try
            {
                var dir = System.IO.Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GASW");
                System.IO.Directory.CreateDirectory(dir);
                var file = System.IO.Path.Combine(dir, "crash.log");
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("==== " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  [" + source + "] ====");
                sb.AppendLine("OS: " + Environment.OSVersion);
                sb.AppendLine("CLR: " + Environment.Version);
                sb.AppendLine("Exe: " + System.Reflection.Assembly.GetExecutingAssembly().Location);
                sb.AppendLine(ex == null ? "(no exception object)" : ex.ToString());
                sb.AppendLine();
                System.IO.File.AppendAllText(file, sb.ToString(), System.Text.Encoding.UTF8);
            }
            catch { }
        }

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                return RunMain(args);
            }
            catch (Exception ex)
            {
                try
                {
                    string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash.txt");
                    File.WriteAllText(path, ex.ToString(), new UTF8Encoding(false));
                    Console.Error.WriteLine("fatal: " + ex.GetType().Name + " (details in " + path + ")");
                }
                catch { }
                return 1;
            }
        }

        static int RunMain(string[] args)
        {
            try { Console.OutputEncoding = Encoding.UTF8; } catch { }
            try { System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12; } catch { }

            string mode = "gui";
            bool console = false;
            bool startHidden = false;
            foreach (string a in args)
            {
                string arg = a.ToLowerInvariant();
                if (arg == "--dump" || arg == "-d") mode = "dump";
                else if (arg == "--selftest") mode = "selftest";
                else if (arg == "--capabilities") mode = "capabilities";
                else if (arg == "--quiet-check") mode = "quiet-check";
                else if (arg == "--console" || arg == "-c") console = true;
                else if (arg == "--headless") mode = "headless";
                else if (arg == "--service") mode = "service";
                else if (arg == "--install-service") mode = "install-service";
                else if (arg == "--uninstall-service") mode = "uninstall-service";
                else if (arg == "--gui") mode = "gui";
                else if (arg == "--minimized" || arg == "--tray" || arg == "--background") startHidden = true;
                else if (arg == "--help" || arg == "-h") mode = "help";
            }

            bool interactive = mode == "gui" || mode == "headless";
            Log.Init(Config.DataDir, interactive ? LogLevel.Info : LogLevel.Debug, console || !interactive);
            _cfg = Config.Load();
            QuickLaunch.Attach(_cfg);
            _hub = new SensorHub(_cfg);

            switch (mode)
            {
                case "help": ConsoleBoot.Attach(); return ShowHelp();
                case "dump": ConsoleBoot.Attach(); return Dump();
                case "selftest": ConsoleBoot.Attach(); return SelfTest();
                case "capabilities": ConsoleBoot.Attach(); return DumpCapabilities();
                case "quiet-check": QuietHoursService.ApplyOnce(_cfg); return 0;
                case "install-service": ConsoleBoot.Attach(); return InstallService();
                case "uninstall-service": ConsoleBoot.Attach(); return UninstallService();
                case "service": return RunService();
            }

            return Run(mode == "gui", startHidden, console);
        }

        static int RunService()
        {
            try
            {
                GASWService.RunAsService();
                return 0;
            }
            catch (Exception ex)
            {
                try
                {
                    File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "service-crash.txt"),
                        ex.ToString(), new UTF8Encoding(false));
                }
                catch { }
                return 1;
            }
        }

        static int InstallService()
        {
            string output = ServiceInstaller.Install();
            Console.WriteLine(output);
            Console.WriteLine(ServiceInstaller.IsInstalled() ? "service installed" : "service install FAILED (run as administrator)");
            return ServiceInstaller.IsInstalled() ? 0 : 1;
        }

        static int UninstallService()
        {
            Console.WriteLine(ServiceInstaller.Uninstall());
            return 0;
        }

        static int ShowHelp()
        {
            Console.WriteLine("Ga1ahad and Scientific Witchery Agent " + SensorHub.AgentVersion);
            Console.WriteLine("  (no args)     桌面应用：控制台窗口 + 托盘");
            Console.WriteLine("  --minimized   启动后只留托盘（--background 同义）");
            Console.WriteLine("  --headless    不开窗口，仅后台服务（调试）");
            Console.WriteLine("  --service     Windows 服务模式（由 SCM 启动，无界面）");
            Console.WriteLine("  --install-service / --uninstall-service   注册/卸载 Windows 服务（需管理员）");
            Console.WriteLine("  --console, -c 同时保留控制台输出");
            Console.WriteLine("  --dump        输出一份 snapshot + tick JSON 后退出");
            Console.WriteLine("  --capabilities 输出能力注册表 JSON 后退出");
            Console.WriteLine("  --selftest    打印数据源与传感器清单");
            return 0;
        }

        static int DumpCapabilities()
        {
            var reg = new CapabilityRegistry(_hub);
            Console.WriteLine(Json.Write(Json.O("ok", true, "capabilities", reg.List())));
            return 0;
        }

        static int Run(bool gui, bool startHidden, bool console)
        {
            if (!console && GetConsoleWindow() != IntPtr.Zero) ShowWindow(GetConsoleWindow(), SwHide);

            // Single instance. A named mutex is not used on purpose: the WebView2 crashpad
            // helper inherits handles and would keep the mutex alive after the app exits,
            // making every later launch think an instance is still running. Probing the
            // local console is both simpler and self-healing.
            if (ExistingInstanceRunning(_cfg.HttpPort))
            {
                try
                {
                    using (var show = EventWaitHandle.OpenExisting(@"Local\GASW.ShowWindow"))
                        show.Set();
                }
                catch { }
                                try
                {
                    System.Windows.Forms.MessageBox.Show(
                        "Ga1ahad and Scientific Witchery 已经在运行，已为你打开控制台窗口。\n\n如果没看到窗口，请点任务栏右下角的托盘图标。",
                        "GASW", System.Windows.Forms.MessageBoxButtons.OK,
                        System.Windows.Forms.MessageBoxIcon.Information);
                }
                catch { }
return 0;
            }

            {

                Log.Info("GASW agent starting · data dir " + Config.DataDir);
                _hub.Start();
                SmtcBridge.EnsureStarted();
                QuietHoursService.Start(_cfg);
                Thread.Sleep(600);

                var relay = new RelayClient(_cfg, _hub);
                var server = new HttpServer(_cfg, _hub) { Relay = relay };
                server.Start();
                relay.Start();
                Log.Info("primary source: " + _hub.PrimarySource + " · console http://127.0.0.1:" + _cfg.HttpPort + "/");

                using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\GASW.ShowWindow"))
                {
                    var waiter = new Thread(() =>
                    {
                        while (true)
                        {
                            try
                            {
                                showEvent.WaitOne();
                                var shell = _shell;
                                if (shell != null) shell.OpenWindow();
                            }
                            catch { break; }
                        }
                    }) { IsBackground = true, Name = "show-window" };
                    waiter.Start();

                    _shell = new DesktopShell(_cfg, _hub, server, relay);
                    if (gui && !startHidden) _shell.OpenWindow();
                    Log.Info("message loop starting");
                    Application.Run(_shell);
                    Log.Info("message loop returned");
                }

                relay.Dispose();
                server.Dispose();
                _hub.Stop();
                return 0;
            }
        }

        /// <summary>True when an GASW console already answers on this port.</summary>
        static bool ExistingInstanceRunning(int port)
        {
            try
            {
                using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMilliseconds(900) })
                {
                    var response = http.GetAsync("http://127.0.0.1:" + port + "/api/ping").GetAwaiter().GetResult();
                    return response.IsSuccessStatusCode;
                }
            }
            catch { return false; }
        }

        static int Dump()
        {
            _hub.Start();
            Dictionary<string, object> snapshot = null;
            Dictionary<string, object> tick = null;
            _hub.Tick += (s, e) => { if (snapshot == null) snapshot = e.Snapshot; tick = e.Tick; };
            var deadline = DateTime.UtcNow.AddSeconds(20);
            while (tick == null && DateTime.UtcNow < deadline) Thread.Sleep(200);
            if (snapshot != null) Console.WriteLine(Json.Write(snapshot));
            if (tick != null) Console.WriteLine(Json.Write(tick));
            _hub.Stop();
            return tick == null ? 2 : 0;
        }

        static int SelfTest()
        {
            _hub.Start();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            int sensorsSeen = 0;
            while (sw.Elapsed < TimeSpan.FromSeconds(25))
            {
                var probe = _hub.BuildSnapshot(null);
                sensorsSeen = (Json.Arr(probe, "sensors") ?? new List<object>()).Count;
                if (sensorsSeen > 0 && _hub.Status.Count > 0) break;
                Thread.Sleep(300);
            }
            Thread.Sleep(400);
            Console.WriteLine("ready   = " + (int)sw.Elapsed.TotalSeconds + "s");
            Console.WriteLine("device  = " + Json.Write(_hub.DeviceJson()));
            Console.WriteLine("primary = " + _hub.PrimarySource);
            foreach (var st in _hub.Status)
                Console.WriteLine(string.Format(CultureInfo.InvariantCulture, "source {0,-8} {1,-7} {2}", st.Id, st.State, st.Detail));

            var snap = _hub.BuildSnapshot(null);
            var list = Json.Arr(snap, "sensors") ?? new List<object>();
            Console.WriteLine("sensors = " + list.Count);
            Console.WriteLine("webview = " + (MainWindow.RuntimeVersion() ?? "missing"));

            var tick = _hub.BuildTick(null, new Dictionary<string, double>(), new List<Sensor>());
            Console.WriteLine("tickBytes = " + Json.Write(tick).Length);
            Console.WriteLine("snapshotBytes = " + Json.Write(snap).Length);
            _hub.Stop();
            return 0;
        }
    }
}
