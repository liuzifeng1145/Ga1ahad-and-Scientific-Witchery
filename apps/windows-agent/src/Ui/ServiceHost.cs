using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using Excalibur.Core;
using Excalibur.Net;
using Excalibur.Sensors;

namespace Excalibur.Ui
{
    /// <summary>
    /// Windows service host: sampling + HTTP console + relay link without any UI.
    /// The tray app talks to it over 127.0.0.1, so only one process owns the sensors.
    /// </summary>
    public sealed class ExcaliburService : ServiceBase
    {
        Config _cfg;
        SensorHub _hub;
        HttpServer _server;
        RelayClient _relay;

        public ExcaliburService()
        {
            ServiceName = "Excαlibur";
            CanStop = true;
            CanShutdown = true;
            AutoLog = true;
        }

        protected override void OnStart(string[] args)
        {
            _cfg = Config.Load();
            Log.Init(Config.DataDir, LogLevel.Info, false);
            Log.Info("service starting · data dir " + Config.DataDir);

            _hub = new SensorHub(_cfg);
            _hub.Start();
            Thread.Sleep(400);

            _relay = new RelayClient(_cfg, _hub);
            _server = new HttpServer(_cfg, _hub) { Relay = _relay };
            _server.Start();
            _relay.Start();
            Log.Info("service listening on " + _cfg.HttpPort);
        }

        protected override void OnStop()
        {
            Log.Info("service stopping");
            try { _relay?.Dispose(); } catch { }
            try { _server?.Dispose(); } catch { }
            try { _hub?.Stop(); } catch { }
        }

        protected override void OnShutdown() => OnStop();

        /// <summary>Runs the SCM entry point; called from Program when `--service` is present.</summary>
        public static void RunAsService()
        {
            ServiceBase.Run(new ExcaliburService());
        }
    }

    /// <summary>Thin wrapper around sc.exe for install/uninstall from the app or the installer.</summary>
    public static class ServiceInstaller
    {
        public const string Name = "Excαlibur";

        public static bool IsInstalled()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + Name))
                    return key != null;
            }
            catch { return false; }
        }

        public static bool IsRunning()
        {
            try
            {
                using (var sc = new ServiceController(Name))
                    return sc.Status == ServiceControllerStatus.Running;
            }
            catch { return false; }
        }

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

        /// <summary>net48 has no ProcessStartInfo.ArgumentList, so build the command line by hand.</summary>
        static string Sc(string arguments)
        {
            var psi = new ProcessStartInfo("sc.exe", arguments)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using (var proc = Process.Start(psi))
            {
                if (proc == null) return "sc.exe did not start";
                string output = proc.StandardOutput.ReadToEnd() + proc.StandardError.ReadToEnd();
                proc.WaitForExit(15000);
                return output.Trim();
            }
        }

        static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

        /// <summary>Registers the agent as an auto-start service. Needs administrator rights.</summary>
        public static string Install()
        {
            string exe = ExePath;
            string binPath = Quote(Quote(exe) + " --service");
            var output = Sc("create " + Quote(Name) + " binPath= " + binPath + " start= auto DisplayName= " + Quote("Excαlibur 硬件监控"));
            Sc("description " + Quote(Name) + " " + Quote("Excαlibur 遥测服务：采集传感器并通过本机控制台与中继提供数据"));
            Sc("start " + Quote(Name));
            return output;
        }

        public static string Uninstall()
        {
            Sc("stop " + Quote(Name));
            Thread.Sleep(600);
            return Sc("delete " + Quote(Name));
        }
    }
}
