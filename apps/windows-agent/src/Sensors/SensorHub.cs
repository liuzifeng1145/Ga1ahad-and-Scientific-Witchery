using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using GASW.Core;
using Microsoft.Win32;

namespace GASW.Sensors
{
    public sealed class TickEventArgs : EventArgs
    {
        public Dictionary<string, object> Tick;
        public Dictionary<string, object> Snapshot;
        public bool CatalogueChanged;
    }

    internal static class NativeMethods
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
    }

    /// <summary>Owns the provider chain, resolves canonical metric values, keeps history and threshold alerts.</summary>
    public sealed class SensorHub
    {
        public const string AgentVersion = "0.5";

        readonly Config _cfg;
        int _fanProfile;
        string _fanError = "";
        string _curveError = "";
        bool _fanManual;
        int _fanPercent;
        readonly List<ISensorProvider> _providers = new List<ISensorProvider>();
        readonly NativeProvider _native = new NativeProvider();
        readonly History _history = new History();
        bool _historyPersistAttached;
        readonly object _gate = new object();

        List<Sensor> _catalogue = new List<Sensor>();
        Dictionary<string, double> _values = new Dictionary<string, double>(StringComparer.Ordinal);
        Dictionary<string, string> _valueSource = new Dictionary<string, string>(StringComparer.Ordinal);
        List<ProviderStatus> _status = new List<ProviderStatus>();
        string _primary = "native";
        string _catalogueHash = "";
        long _seq;
        DateTime _bootTimeUtc = DateTime.UtcNow;
        string _deviceId;
        string _deviceName;
        DateTime _lastAlertAt = DateTime.MinValue;

        // --- game sessions (RTSS / AIDA64 FPS driven) ---
        readonly List<Dictionary<string, object>> _games = new List<Dictionary<string, object>>();
        readonly object _gameGate = new object();
        Dictionary<string, object> _activeGame;
        DateTime _gameLastSeen = DateTime.MinValue;
        double _gameFpsSum;
        int _gameFpsCount;
        double _gameFpsMin = double.MaxValue;
        double _gameFpsMax;
        string _gamesPath;
        double _lastFps = double.NaN;
        double _lastPowerEstimate = double.NaN;
        string _lastAlertKey = "";
        Thread _loop;
        volatile bool _stop;


        /// <summary>读取 smtc-bridge.ps1 写出的媒体会话快照（可能不存在，失败即空）。</summary>
        static Dictionary<string, object> ReadMedia()
        {
            try
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                string file = System.IO.Path.Combine(baseDir, "runtime", "smtc.json");
                if (!System.IO.File.Exists(file)) file = System.IO.Path.Combine(baseDir, "smtc.json");
                if (!System.IO.File.Exists(file)) return null;
                string json = System.IO.File.ReadAllText(file, System.Text.Encoding.UTF8);
                if (string.IsNullOrWhiteSpace(json)) return null;
                var parsed = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
                if (parsed == null) return null;
                object title = parsed.ContainsKey("title") ? parsed["title"] : null;
                if (title == null || title.ToString().Trim().Length == 0) return null;
                return Json.O(
                    "title", title.ToString(),
                    "artist", parsed.ContainsKey("artist") ? parsed["artist"] : "",
                    "album", parsed.ContainsKey("album") ? parsed["album"] : "",
                    "app", parsed.ContainsKey("app") ? parsed["app"] : "",
                    "status", parsed.ContainsKey("status") ? parsed["status"] : "");
            }
            catch { return null; }
        }


        /// <summary>把 MSI Afterburner 切到第 N 个预设（1–5）。不做 NVML 直写，永远留退路。</summary>
        /// <summary>手动设置 GPU 风扇百分比（30–100），安全下限 30%，温度 ≥83°C 拒绝。</summary>
        public bool SetFanManual(int percent)
        {
            try
            {
                if (percent < 30) percent = 30;
                if (percent > 100) percent = 100;
                IntPtr h;
                if (!Nvml.GetHandle(0, out h) || h == IntPtr.Zero) { _fanError = "未找到 GPU"; return false; }
                double temp;
                if (TryGpuTemp(out temp) && temp >= 83) { _fanError = "GPU 温度过高，已拒绝手动设置"; RestoreFanAuto(); return false; }
                int rc = Nvml.SetFanPercent(h, percent);
                if (rc != 0) { _fanError = "NVML 拒绝写入 (" + rc + ")"; return false; }
                _fanPercent = percent;
                _fanManual = true;
                Log.Info("fan manual -> " + percent + "%");
                return true;
            }
            catch (Exception ex) { _fanError = ex.Message; return false; }
        }

        /// <summary>交回显卡固件控制。</summary>
        public bool RestoreFanAuto()
        {
            try
            {
                IntPtr h;
                if (!Nvml.GetHandle(0, out h) || h == IntPtr.Zero) return false;
                Nvml.RestoreFanAuto(h);
                _fanManual = false;
                _fanPercent = 0;
                Log.Info("fan -> auto");
                return true;
            }
            catch { return false; }
        }

        bool TryGpuTemp(out double temp)
        {
            temp = 0;
            try
            {
                IntPtr h;
                if (!Nvml.GetHandle(0, out h)) return false;
                temp = Nvml.GetTemperature(h);
                return !double.IsNaN(temp) && temp > 0;
            }
            catch { return false; }
        }

        public bool FanManual { get { return _fanManual; } }
        public int FanPercent { get { return _fanPercent; } }


        // ---- 风扇曲线模式 -------------------------------------------------
        static readonly double[,] DefaultCurve = {
            { 30, 30 }, { 35, 40 }, { 40, 45 }, { 45, 55 },
            { 50, 65 }, { 55, 75 }, { 60, 90 }, { 65, 100 },
        };
        double[,] _fanCurve = DefaultCurve;

        /// <summary>从 "t:p,t:p..." 解析曲线，非法则保留原值。</summary>
        public bool LoadCurve(string spec)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(spec)) return false;
                var parts = spec.Split(',');
                var pts = new System.Collections.Generic.List<double[]>();
                foreach (var p in parts)
                {
                    var kv = p.Split(':');
                    if (kv.Length != 2) continue;
                    double t, v;
                    if (!double.TryParse(kv[0], out t) || !double.TryParse(kv[1], out v)) continue;
                    if (t < 20 || t > 100) continue;
                    if (v <= 0) { _curveError = "转速不能为 0（最低 30%）"; return false; }
                    if (v < 30) v = 30;
                    if (v > 100) v = 100;
                    pts.Add(new[] { t, v });
                }
                if (pts.Count < 2) return false;
                pts.Sort((a, b) => a[0].CompareTo(b[0]));
                var arr = new double[pts.Count, 2];
                for (int i = 0; i < pts.Count; i++) { arr[i, 0] = pts[i][0]; arr[i, 1] = pts[i][1]; }
                // 冲突检测：温度必须严格递增，转速必须非递减；0 视为非法
                for (int i = 0; i < arr.GetLength(0); i++)
                {
                    if (arr[i, 1] <= 0) { _curveError = "转速不能为 0（最低 30%）"; return false; }
                    if (i > 0)
                    {
                        if (arr[i, 0] <= arr[i - 1, 0]) { _curveError = "温度必须严格递增"; return false; }
                        if (arr[i, 1] < arr[i - 1, 1]) { _curveError = "转速不能随温度下降（" + arr[i - 1, 0] + "°C→" + arr[i - 1, 1] + "% 之后是 " + arr[i, 0] + "°C→" + arr[i, 1] + "%）"; return false; }
                    }
                }
                _fanCurve = arr;
                _curveError = "";
                return true;
            }
            catch { return false; }
        }

        public string CurveSpec
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < _fanCurve.GetLength(0); i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(_fanCurve[i, 0].ToString("0")).Append(':').Append(_fanCurve[i, 1].ToString("0"));
                }
                return sb.ToString();
            }
        }
        bool _fanCurveOn;
        System.Threading.Thread _fanThread;

        public bool FanCurveOn { get { return _fanCurveOn; } }

        /// <summary>启用/关闭按温度自动调速。</summary>

        /// <summary>把 [[t,v],...] 解析成 "t:v,..."。</summary>
        public string ParsePoints(System.Collections.IEnumerable points)
        {
            var sb = new System.Text.StringBuilder();
            try
            {
                foreach (var item in points)
                {
                    var arr = item as System.Collections.IEnumerable;
                    if (arr == null) continue;
                    var vals = new System.Collections.Generic.List<double>();
                    foreach (var v in arr) { double d; if (double.TryParse(v.ToString(), out d)) vals.Add(d); }
                    if (vals.Count < 2) continue;
                    if (sb.Length > 0) sb.Append(',');
                    sb.Append(vals[0].ToString("0")).Append(':').Append(vals[1].ToString("0"));
                }
            }
            catch { }
            return sb.ToString();
        }

        public bool SetFanCurve(bool on)
        {
            if (on && !string.IsNullOrEmpty(_curveError))
            {
                Log.Info("refuse curve: " + _curveError);
                return false;
            }
            _fanCurveOn = on;
            if (on)
            {
                StartFanLoop();
                ApplyFanCurve();
                Log.Info("fan curve -> on");
            }
            else
            {
                Log.Info("fan curve -> off");
                RestoreFanAuto();
            }
            return true;
        }

        void StartFanLoop()
        {
            if (_fanThread != null) return;
            _fanThread = new System.Threading.Thread(() =>
            {
                while (true)
                {
                    System.Threading.Thread.Sleep(5000);
                    try { if (_fanCurveOn) ApplyFanCurve(); } catch { }
                }
            });
            _fanThread.IsBackground = true;
            _fanThread.Start();
        }

        /// <summary>按当前温度在曲线上插值，落到 30–100%。</summary>
        public int ApplyFanCurve()
        {
            double temp;
            if (!TryGpuTemp(out temp)) return 0;
            int pct = CurvePercent(temp);
            SetFanManual(pct);
            return pct;
        }

        int CurvePercent(double t)
        {
            var c = _fanCurve;
            int n = c.GetLength(0);
            if (t <= c[0, 0]) return (int)c[0, 1];
            if (t >= c[n - 1, 0]) return (int)c[n - 1, 1];
            for (int i = 1; i < n; i++)
            {
                if (t <= c[i, 0])
                {
                    double t0 = c[i - 1, 0], p0 = c[i - 1, 1];
                    double t1 = c[i, 0], p1 = c[i, 1];
                    return (int)System.Math.Round(p0 + (p1 - p0) * (t - t0) / (t1 - t0));
                }
            }
            return (int)c[n - 1, 1];
        }

        public bool SetFanProfile(int profile)
        {
            if (profile < 1 || profile > 5) return false;
            string exe = null;
            foreach (var c in new[] {
                @"C:\Program Files (x86)\MSI Afterburner\MSIAfterburner.exe",
                @"C:\Program Files\MSI Afterburner\MSIAfterburner.exe" })
            {
                if (System.IO.File.Exists(c)) { exe = c; break; }
            }
            if (exe == null) return false;
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo(exe, "/profile" + profile)
                {
                    UseShellExecute = true,
                };
                System.Diagnostics.Process.Start(psi);
                _fanProfile = profile;
                Log.Info("fan profile -> " + profile + "  (" + exe + ")");
                return true;
            }
            catch (Exception ex)
            {
                _fanError = ex.Message;
                Log.Info("fan profile failed: " + ex.Message);
                return false;
            }
        }

        public int FanProfile { get { return _fanProfile; } }
        public string FanError { get { return _fanError; } }
        public string CurveError { get { return _curveError; } }

        public SensorHub(Config cfg)
        {
            _cfg = cfg;
            bool curveOk = LoadCurve(cfg.FanCurve);
            if (!curveOk)
            {
                // 存盘的曲线非法 → 默认禁用曲线，交回固件控制
                _fanCurveOn = false;
                Log.Info("stored fan curve invalid -> disabled: " + _curveError);
            }
            _deviceId = ComputeDeviceId();
            _deviceName = string.IsNullOrWhiteSpace(cfg.DeviceName) ? DefaultName() : cfg.DeviceName;
            var aida = new Aida64Provider();
            var hwinfo = new HwinfoProvider();
            _providers.Add(aida);
            _providers.Add(hwinfo);
            _providers.Add(_native);

            // 数据源优先级：把被选中的 provider 提到最前（其余保持原顺序作兜底）
            string pref = (cfg.SourcePreference ?? "auto").Trim().ToLowerInvariant();
            if (pref == "native")
            {
                _providers.Remove(_native);
                _providers.Insert(0, _native);
            }
            else if (pref == "hwinfo")
            {
                _providers.Remove(hwinfo);
                _providers.Insert(0, hwinfo);
            }
            else if (pref == "aida64")
            {
                _providers.Remove(aida);
                _providers.Insert(0, aida);
            }
        }

        public string DeviceId { get { return _deviceId; } }
        public string DeviceName { get { return _deviceName; } set { _deviceName = value; _cfg.DeviceName = value; _cfg.Save(); } }
        public string PrimarySource { get { return _primary; } }
        public History History { get { return _history; } }
        public NativeProvider Native { get { return _native; } }
        public List<ProviderStatus> Status { get { lock (_gate) return _status.ToList(); } }

        public event EventHandler<TickEventArgs> Tick;
        public event EventHandler<Dictionary<string, object>> Alert;

        static string DefaultName()
        {
            try
            {
                string model = Util.GetRegistryString(Registry.LocalMachine,
                    @"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct") ?? "";
                if (!string.IsNullOrWhiteSpace(model) && model.Length < 32) return model.Trim().ToUpperInvariant() + " HOST";
            }
            catch { }
            return Environment.MachineName;
        }

        static string ComputeDeviceId()
        {
            try
            {
                string guid = Util.GetRegistryString(Registry.LocalMachine,
                    @"SOFTWARE\Microsoft\Cryptography", "MachineGuid");
                if (!string.IsNullOrWhiteSpace(guid))
                {
                    using (var sha = SHA1.Create())
                    {
                        byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(guid));
                        var sb = new StringBuilder("dev_");
                        for (int i = 0; i < 4; i++) sb.Append(hash[i].ToString("x2"));
                        return sb.ToString();
                    }
                }
            }
            catch { }
            return "dev_" + Util.RandomHex(4);
        }

        public void Start()
        {
            _gamesPath = Path.Combine(Config.DataDir, "games.json");
            LoadGames();
            _native.Start();
            _bootTimeUtc = GetBootTime();
            _loop = new Thread(Loop) { IsBackground = true, Name = "sensor-hub" };
            _loop.Start();
        }

        public void Stop()
        {
            _stop = true;
            _native.Stop();
        }

        static DateTime GetBootTime()
        {
            try { return DateTime.UtcNow - Util.Uptime; }
            catch { return DateTime.UtcNow; }
        }

        void Loop()
        {
            var lastCatalogueProbe = DateTime.MinValue;
            while (!_stop)
            {
                var sw = Stopwatch.StartNew();
                try
                {
                    bool probe = DateTime.UtcNow - lastCatalogueProbe > TimeSpan.FromSeconds(5);
                    if (probe) lastCatalogueProbe = DateTime.UtcNow;
                    Refresh(probe);
                }
                catch (Exception ex)
                {
                    Log.Error("sensor loop", ex);
                }
                int wait = _cfg.SampleMs - (int)sw.ElapsedMilliseconds;
                Thread.Sleep(Math.Max(200, wait));
            }
        }

        void Refresh(bool probeProviders)
        {
            var all = new List<Sensor>();
            var statuses = new List<ProviderStatus>();
            foreach (var p in _providers)
            {
                ProviderStatus st = null;
                try
                {
                    if (probeProviders || _status.Count == 0) st = p.Probe();
                    else st = _status.Find(x => x.Id == p.Id);
                }
                catch (Exception ex)
                {
                    Log.Debug("probe " + p.Id + ": " + ex.Message);
                }
                if (st != null) statuses.Add(st);

                // never mix stale or absent data into live metrics
                if (st != null && st.State != ProviderState.Live) continue;
                try { all.AddRange(p.Read()); }
                catch (Exception ex) { Log.Debug("provider " + p.Id + ": " + ex.Message); }
            }

            var effective = statuses.Count > 0 ? statuses : Status;
            var liveIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var st in effective)
                if (st.State == ProviderState.Live) liveIds.Add(st.Id);
            string primary = PickPrimary(all, liveIds);
            var values = new Dictionary<string, double>(StringComparer.Ordinal);
            var source = new Dictionary<string, string>(StringComparer.Ordinal);
            var merged = MergeCatalogue(all, primary, values, source);
            string hash = string.Join("|", merged.Select(s => s.Id)) + "#" + primary;

            bool changed;
            lock (_gate)
            {
                changed = hash != _catalogueHash;
                _catalogueHash = hash;
                _catalogue = merged;
                _values = values;
                _valueSource = source;
                if (statuses.Count > 0) _status = statuses;
                _primary = primary;
            }

            var metrics = BuildMetrics(merged, values);
            double cpu = MetricNum(metrics, "cpu", "load");
            double gpu = MetricNum(metrics, "gpu", "load");
            double memUsedBytes = 0, memPct = 0;
            var mem = metrics["memory"] as Dictionary<string, object>;
            if (mem != null)
            {
                // metrics.memory.total is a long and used may be a long (AIDA) or double
                // (native), so convert explicitly instead of Json.Num (which only reads double).
                object rawUsed, rawTotal;
                double memTotalBytes = 0;
                if (mem.TryGetValue("used", out rawUsed) && rawUsed != null)
                {
                    try { memUsedBytes = Convert.ToDouble(rawUsed, CultureInfo.InvariantCulture); } catch { }
                }
                if (mem.TryGetValue("total", out rawTotal) && rawTotal != null)
                {
                    try { memTotalBytes = Convert.ToDouble(rawTotal, CultureInfo.InvariantCulture); } catch { }
                }
                if (memTotalBytes > 0)
                    memPct = Math.Max(0, Math.Min(100, memUsedBytes * 100.0 / memTotalBytes));
            }
            double cpuTemp = MetricNum(metrics, "cpu", "temp");
            double gpuTemp = MetricNum(metrics, "gpu", "temp");
            double down = MetricNum(metrics, "network", "downBps");
            double up = MetricNum(metrics, "network", "upBps");
            if (!_historyPersistAttached) { _historyPersistAttached = true; _history.AttachPersistence(System.IO.Path.Combine(Config.DataDir, "history.bin")); }
        // Skip the first samples while memory totals are not ready, otherwise memPct=0 creates a fake ramp.
        if (memPct > 0 && memUsedBytes > 0) _history.Add(Util.Now(), cpu, gpu, memUsedBytes, memPct, cpuTemp, gpuTemp, down, up);
            _seq++;

            CheckAlerts(metrics, values);

            if (Tick != null)
            {
                var args = new TickEventArgs
                {
                    Tick = BuildTick(metrics, values, merged),
                    Snapshot = changed ? BuildSnapshot(merged) : null,
                    CatalogueChanged = changed,
                };
                try { Tick(this, args); } catch (Exception ex) { Log.Debug("tick handler: " + ex.Message); }
            }
        }

        static string PickPrimary(List<Sensor> all, HashSet<string> liveIds)
        {
            if (liveIds.Contains("aida64") && all.Any(s => s.Provider == "aida64" && s.Key != null)) return "aida64";
            if (liveIds.Contains("hwinfo") && all.Any(s => s.Provider == "hwinfo" && s.Key != null)) return "hwinfo";
            return "native";
        }

        static List<Sensor> MergeCatalogue(List<Sensor> all, string primary, Dictionary<string, double> values, Dictionary<string, string> source)
        {
            // stable id: provider prefix keeps every reading addressable; duplicate keys resolved by provider rank
            var rank = new Dictionary<string, int>(StringComparer.Ordinal);
            rank["aida64"] = 1;
            rank["hwinfo"] = 2;
            rank["native"] = 3;
            rank[primary] = 0;
            var list = new List<Sensor>(all.Count);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var bestKey = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var s in all)
            {
                if (!seen.Add(s.Id)) continue;
                list.Add(s);
                if (s.Key == null) continue;
                int r = rank.ContainsKey(s.Provider) ? rank[s.Provider] : 9;
                int existing;
                if (!bestKey.TryGetValue(s.Key, out existing) || r < existing)
                {
                    bestKey[s.Key] = r;
                    values[s.Key] = s.Value;
                    source[s.Key] = s.Provider;
                }
            }
            return list;
        }

        double Val(Dictionary<string, double> values, params string[] keys)
        {
            foreach (var k in keys)
            {
                double v;
                if (values.TryGetValue(k, out v) && !double.IsNaN(v)) return v;
            }
            return double.NaN;
        }

        string Src(Dictionary<string, double> values, params string[] keys)
        {
            foreach (var k in keys)
            {
                double v;
                if (values.TryGetValue(k, out v) && !double.IsNaN(v))
                {
                    string s;
                    return _valueSource.TryGetValue(k, out s) ? s : "";
                }
            }
            return "";
        }

        Dictionary<string, object> BuildMetrics(List<Sensor> catalogue, Dictionary<string, double> values)
        {
            var metrics = new Dictionary<string, object>(StringComparer.Ordinal);

            double cpuLoad = Val(values, "cpu.load");
            if (double.IsNaN(cpuLoad)) cpuLoad = _native.CpuLoad;
            double cpuTemp = Val(values, "cpu.temp");
            double cpuClock = Val(values, "cpu.clock");
            if (double.IsNaN(cpuClock)) cpuClock = _native.CpuClock;
            double cpuPower = Val(values, "cpu.power");
            double cpuVoltage = Val(values, "cpu.voltage");

            var cores = new List<object>();
            int coreCount = Math.Max(_native.CoreLoads.Count, 0);
            if (coreCount == 0) coreCount = _native.CpuThreads;
            for (int i = 1; i <= coreCount; i++)
            {
                double load = Val(values, "cpu.core" + i + ".load");
                if (double.IsNaN(load) && i <= _native.CoreLoads.Count) load = _native.CoreLoads[i - 1];
                double temp = Val(values, "cpu.core" + i + ".temp");
                double clock = Val(values, "cpu.core" + i + ".clock");
                var core = new Dictionary<string, object>(StringComparer.Ordinal) { { "i", i } };
                if (!double.IsNaN(load)) core["load"] = Math.Round(load, 1);
                if (!double.IsNaN(temp)) core["temp"] = Math.Round(temp, 1);
                if (!double.IsNaN(clock)) core["clock"] = Math.Round(clock, 0);
                if (core.Count > 1) cores.Add(core);
            }

            var cpu = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!double.IsNaN(cpuLoad)) cpu["load"] = Math.Round(cpuLoad, 1);
            if (!double.IsNaN(cpuTemp)) cpu["temp"] = Math.Round(cpuTemp, 1);
            if (!double.IsNaN(cpuClock)) cpu["clock"] = Math.Round(cpuClock, 0);
            if (!double.IsNaN(cpuPower)) cpu["power"] = Math.Round(cpuPower, 1);
            if (!double.IsNaN(cpuVoltage)) cpu["voltage"] = Math.Round(cpuVoltage, 3);
            if (cores.Count > 0) cpu["cores"] = cores;
            metrics["cpu"] = cpu;

            var gpuSnap = _native.Gpu;
            var gpu = new Dictionary<string, object>(StringComparer.Ordinal);
            double gLoad = Val(values, "gpu.load");
            if (double.IsNaN(gLoad) && gpuSnap != null) gLoad = gpuSnap.Load;
            double gTemp = Val(values, "gpu.temp");
            if (double.IsNaN(gTemp) && gpuSnap != null) gTemp = gpuSnap.Temp;
            double gHot = Val(values, "gpu.temp.hotspot");
            double gMemUsed = Val(values, "gpu.mem.used");
            if (double.IsNaN(gMemUsed) && gpuSnap != null) gMemUsed = gpuSnap.MemUsed;
            double gMemTotal = gpuSnap != null ? gpuSnap.MemTotal : double.NaN;
            double gPower = Val(values, "gpu.power");
            if (double.IsNaN(gPower) && gpuSnap != null) gPower = gpuSnap.Power;
            double gClock = Val(values, "gpu.clock");
            if (double.IsNaN(gClock) && gpuSnap != null) gClock = gpuSnap.Clock;
            double gFan = Val(values, "gpu.fan");
            double gFanPct = Val(values, "gpu.fan.pct");
            if (double.IsNaN(gFanPct) && gpuSnap != null) gFanPct = gpuSnap.FanPercent;

            if (!double.IsNaN(gLoad)) gpu["load"] = Math.Round(gLoad, 1);
            if (!double.IsNaN(gTemp)) gpu["temp"] = Math.Round(gTemp, 1);
            if (!double.IsNaN(gHot)) gpu["hotspot"] = Math.Round(gHot, 1);
            if (!double.IsNaN(gMemUsed)) gpu["memUsed"] = (long)gMemUsed;
            if (!double.IsNaN(gMemTotal)) gpu["memTotal"] = (long)gMemTotal;
            if (!double.IsNaN(gPower)) gpu["power"] = Math.Round(gPower, 1);
            if (!double.IsNaN(gClock)) gpu["clock"] = Math.Round(gClock, 0);
            if (!double.IsNaN(gFan)) gpu["fanRpm"] = Math.Round(gFan, 0);
            if (!double.IsNaN(gFanPct)) gpu["fanPercent"] = Math.Round(gFanPct, 0);
            if (gpu.Count > 0 && gpuSnap != null && !string.IsNullOrEmpty(gpuSnap.Name)) gpu["name"] = gpuSnap.Name;
            metrics["gpu"] = gpu;

            long memTotal = _native.MemTotal;
            var memory = new Dictionary<string, object>(StringComparer.Ordinal);
            double memUsedSensor = Val(values, "mem.used");
            double usedBytes = !double.IsNaN(memUsedSensor) ? NormalizeMem(memUsedSensor) : _native.MemUsed;
            if (memTotal > 0)
            {
                memory["total"] = memTotal;
                memory["used"] = usedBytes;
                memory["cached"] = _native.MemCached;
                double speed = Val(values, "mem.speed");
                if (double.IsNaN(speed)) speed = _native.MemSpeed;
                if (!double.IsNaN(speed) && speed > 0) memory["speed"] = Math.Round(speed, 0);
            }
            var modules = _native.MemoryModules;
            if (modules.Count > 0) memory["slots"] = modules.Cast<object>().ToList();
            if (memory.Count > 0) metrics["memory"] = memory;

            var storage = new List<object>();
            double diskUsedAida = Val(values, "disk.used");
            foreach (var d in _native.Disks)
            {
                var entry = new Dictionary<string, object>(d, StringComparer.Ordinal);
                if (!entry.ContainsKey("readBps")) entry["readBps"] = Val(values, "disk.read");
                if (!entry.ContainsKey("writeBps")) entry["writeBps"] = Val(values, "disk.write");
                storage.Add(entry);
            }
            if (storage.Count == 0 && !double.IsNaN(diskUsedAida))
                storage.Add(Json.O("id", "disk", "label", "磁盘", "used", diskUsedAida, "total", 0));
            double diskTemp = Val(values, "disk.temp");
            if (storage.Count > 0 && !double.IsNaN(diskTemp))
            {
                foreach (var s in storage)
                {
                    var dict = s as Dictionary<string, object>;
                    if (dict != null) dict["temp"] = Math.Round(diskTemp, 1);
                }
            }
            metrics["storage"] = storage;
            metrics["storageEvents"] = _native.StorageEvents.Cast<object>().ToList();
            metrics["deviceEvents"] = _native.DeviceEvents.Cast<object>().ToList();
            // Hotplug state: only devices connected right now (rebuilt on the 2 s PnP poll).
            metrics["externalDevices"] = _native.ExternalDevices.Cast<object>().ToList();

            // Network throughput must be per-interface: on multi-NIC machines the
            // aggregate picks up the wrong adapter (or an idle one). NativeProvider
            // auto-selects the interface carrying traffic and exposes its name.
            double down = _native.NetDown;
            double up = _native.NetUp;
            if (double.IsNaN(down)) down = 0;
            if (double.IsNaN(up)) up = 0;
            var net = Json.O("downBps", Math.Round(down, 0), "upBps", Math.Round(up, 0),
                             "ifaceName", _native.NetIfaceName,
                             "ifaceType", _native.NetIfaceType,
                             "ifaceIp", _native.NetIfaceIp,
                             "ifaceReason", _native.NetIfaceReason,
                             "ifaceHotplug", _native.NetIfaceHotplug,
                             "ifaces", _native.Interfaces.Cast<object>().ToList());
            double totalDown = Val(values, "net.total.down");
            double totalUp = Val(values, "net.total.up");
            if (!double.IsNaN(totalDown)) net["totalDown"] = (long)totalDown;
            if (!double.IsNaN(totalUp)) net["totalUp"] = (long)totalUp;
            metrics["network"] = net;

            var media = ReadMedia();
            if (media != null) metrics["media"] = media;

            double fps = Val(values, "game.fps");
            _lastFps = fps;
            if (!double.IsNaN(fps) && fps >= 0)
            {
                metrics["game"] = Json.O(
                    "fps", Math.Round(fps, 1),
                    "name", ForegroundProcess(),
                    "source", Src(values, "game.fps"));
                TrackGame(fps, ForegroundProcess());
            }
            else
            {
                TrackGame(0, null);
            }

            double cpuW = !double.IsNaN(cpuPower) ? cpuPower : 0;
            double gpuW = !double.IsNaN(gPower) ? gPower : 0;
            double psuW = Val(values, "psu.power");
            var powerTotals = Json.O(
                "cpu", double.IsNaN(cpuPower) ? null : (object)Math.Round(cpuPower, 1),
                "gpu", double.IsNaN(gPower) ? null : (object)Math.Round(gPower, 1),
                "psu", double.IsNaN(psuW) ? null : (object)Math.Round(psuW, 1),
                "estimate", Math.Round(cpuW + gpuW + 45, 0));
            metrics["powerTotals"] = powerTotals;
            _lastPowerEstimate = Math.Round(cpuW + gpuW + 45, 0);

            double battery = Val(values, "battery.level");
            if (double.IsNaN(battery)) battery = _native.BatteryPercent;
            var power = Json.O(
                "plugged", _native.Plugged,
                "batteryPercent", double.IsNaN(battery) ? null : (object)Math.Round(battery, 0));
            metrics["power"] = power;

            var fans = new List<object>();
            double cpuFan = Val(values, "cpu.fan");
            if (!double.IsNaN(cpuFan)) fans.Add(Json.O("name", "CPU Fan", "rpm", Math.Round(cpuFan, 0)));
            double gpuFan = Val(values, "gpu.fan");
            if (!double.IsNaN(gpuFan)) fans.Add(Json.O("name", "GPU Fan", "rpm", Math.Round(gpuFan, 0)));
            foreach (var f in _native.Fans) fans.Add(f);
            if (fans.Count > 0) metrics["fans"] = fans;

            metrics["sources"] = Json.O(
                "primary", _primary,
                "cpu.temp", Src(values, "cpu.temp"),
                "gpu.temp", Src(values, "gpu.temp"),
                "cpu.load", Src(values, "cpu.load"));
            return metrics;
        }

        // ------------------------------------------------------------ game sessions

        string ForegroundProcess()
        {
            try
            {
                IntPtr hwnd = NativeMethods.GetForegroundWindow();
                if (hwnd == IntPtr.Zero) return "";
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == 0) return "";
                using (var proc = Process.GetProcessById((int)pid))
                {
                    string name = proc.ProcessName;
                    if (name.StartsWith("GASW", StringComparison.OrdinalIgnoreCase)) return "";
                    return name + ".exe";
                }
            }
            catch { return ""; }
        }

        void TrackGame(double fps, string process)
        {
            bool active = fps >= 5 && !string.IsNullOrEmpty(process);
            lock (_gameGate)
            {
                if (active)
                {
                    if (_activeGame == null)
                    {
                        _activeGame = Json.O(
                            "name", process,
                            "start", Math.Round(Util.Now(), 0),
                            "fpsSum", 0.0,
                            "fpsCount", 0,
                            "fpsMin", fps,
                            "fpsMax", fps);
                    }
                    _activeGame["fpsSum"] = Json.Num(_activeGame, "fpsSum") + fps;
                    _activeGame["fpsCount"] = Json.Num(_activeGame, "fpsCount") + 1;
                    _activeGame["fpsMin"] = Math.Min(Json.Num(_activeGame, "fpsMin", fps), fps);
                    _activeGame["fpsMax"] = Math.Max(Json.Num(_activeGame, "fpsMax", fps), fps);
                    _activeGame["last"] = Math.Round(Util.Now(), 0);
                    _gameLastSeen = DateTime.UtcNow;
                    return;
                }

                if (_activeGame != null && (DateTime.UtcNow - _gameLastSeen).TotalSeconds >= 15)
                {
                    int count = (int)Json.Num(_activeGame, "fpsCount");
                    if (count >= 10)
                    {
                        var session = Json.O(
                            "name", Json.Str(_activeGame, "name", "game"),
                            "start", Json.Num(_activeGame, "start"),
                            "end", Json.Num(_activeGame, "last", Json.Num(_activeGame, "start")),
                            "fpsAvg", Math.Round(Json.Num(_activeGame, "fpsSum") / Math.Max(1, count), 1),
                            "fpsMin", Math.Round(Json.Num(_activeGame, "fpsMin"), 1),
                            "fpsMax", Math.Round(Json.Num(_activeGame, "fpsMax"), 1));
                        _games.Insert(0, session);
                        while (_games.Count > 100) _games.RemoveAt(_games.Count - 1);
                        SaveGames();
                    }
                    _activeGame = null;
                }
            }
        }

        public List<Dictionary<string, object>> Games
        {
            get
            {
                lock (_gameGate)
                {
                    var list = new List<Dictionary<string, object>>(_games);
                    if (_activeGame != null)
                    {
                        int count = (int)Json.Num(_activeGame, "fpsCount");
                        list.Insert(0, Json.O(
                            "name", Json.Str(_activeGame, "name", "game"),
                            "start", Json.Num(_activeGame, "start"),
                            "end", Math.Round(Util.Now(), 0),
                            "fpsAvg", Math.Round(Json.Num(_activeGame, "fpsSum") / Math.Max(1, count), 1),
                            "fpsMin", Math.Round(Json.Num(_activeGame, "fpsMin"), 1),
                            "fpsMax", Math.Round(Json.Num(_activeGame, "fpsMax"), 1),
                            "live", true));
                    }
                    return list;
                }
            }
        }

        void LoadGames()
        {
            try
            {
                string text = Util.ReadOrNull(_gamesPath);
                if (string.IsNullOrEmpty(text)) return;
                var list = Json.Parse(text) as List<object>;
                if (list == null) return;
                lock (_gameGate)
                {
                    foreach (var item in list)
                    {
                        var dict = item as Dictionary<string, object>;
                        if (dict != null) _games.Add(dict);
                    }
                }
            }
            catch (Exception ex) { Log.Debug("games load: " + ex.Message); }
        }

        void SaveGames()
        {
            try
            {
                lock (_gameGate)
                {
                    var list = new List<object>();
                    foreach (var game in _games.Take(100)) list.Add(game);
                    Util.AtomicWrite(_gamesPath, Json.Write(list));
                }
            }
            catch (Exception ex) { Log.Debug("games save: " + ex.Message); }
        }

        static double NormalizeMem(double value)
        {
            // AIDA64 reports MB for SUSEDMEM
            if (value > 0 && value < 1024 * 1024) return value * 1024 * 1024;
            return value;
        }

        static double MetricNum(Dictionary<string, object> metrics, string section, string field)
        {
            var dict = metrics != null && metrics.ContainsKey(section) ? metrics[section] as Dictionary<string, object> : null;
            return dict != null ? Json.Num(dict, field, double.NaN) : double.NaN;
        }

        void CheckAlerts(Dictionary<string, object> metrics, Dictionary<string, double> values)
        {
            if (Alert == null) return;
            CheckOne(metrics, "cpu.temp", "CPU", _cfg.ThresholdWarn("cpu.temp"), _cfg.ThresholdCrit("cpu.temp"));
            CheckOne(metrics, "gpu.temp", "GPU", _cfg.ThresholdWarn("gpu.temp"), _cfg.ThresholdCrit("gpu.temp"));
        }

        void CheckOne(Dictionary<string, object> metrics, string key, string label, double warn, double crit)
        {
            string section = key.StartsWith("gpu") ? "gpu" : "cpu";
            double v = MetricNum(metrics, section, "temp");
            if (double.IsNaN(v)) return;
            string level = v >= crit ? "crit" : v >= warn ? "warn" : null;
            if (level == null) return;
            if (key == _lastAlertKey && (DateTime.UtcNow - _lastAlertAt).TotalSeconds < 60) return;
            _lastAlertKey = key;
            _lastAlertAt = DateTime.UtcNow;
            Alert(this, Json.O(
                "type", "alert",
                "level", level,
                "key", key,
                "title", label + " " + Math.Round(v) + " °C",
                "body", v >= crit ? "已超过危险阈值 " + Math.Round(crit) + " °C" : "已超过预警阈值 " + Math.Round(warn) + " °C",
                "ts", Util.Now()));
        }

        // ---------------------------------------------------------------- json

        public Dictionary<string, object> BuildSnapshot(List<Sensor> catalogue)
        {
            if (catalogue == null) lock (_gate) catalogue = _catalogue.ToList();
            var statuses = Status;
            int primaryCount = catalogue.Count(s => s.Provider == _primary);
            var items = new List<object>();
            foreach (var st in statuses)
            {
                var copy = new ProviderStatus { Id = st.Id, Label = st.Label, State = st.State, Detail = st.Detail, SensorCount = catalogue.Count(s => s.Provider == st.Id) };
                items.Add(copy.ToJson());
            }

            var list = new List<object>();
            foreach (var s in catalogue) list.Add(s.CatalogueJson());

            // Synthetic readings so every client (including the phone) shows FPS and
            // total power without extra UI work: they ride the normal sensor list.
            list.Add(Json.O("id", "gasw:game.fps", "name", "游戏帧率", "sensor", "Game", "type", "usage",
                "unit", "FPS", "source", "rtss"));
            list.Add(Json.O("id", "gasw:power.total", "name", "整机功耗（估算）", "sensor", "Power", "type", "power",
                "unit", "W", "source", "estimate"));

            var thresholds = new List<object>();
            foreach (var t in _cfg.Thresholds) thresholds.Add(t.ToJson());

            return Json.O(
                "type", "snapshot",
                "device", DeviceJson(),
                "sources", Json.O(
                    "primary", _primary,
                    "confidence", ComputeConfidence(primaryCount, catalogue.Count),
                    "items", items),
                "sensors", list,
                "thresholds", thresholds,
                "games", Games.Cast<object>().ToList());
        }

        static double ComputeConfidence(int scored, int total)
        {
            if (total == 0) return 0.4;
            double ratio = Math.Min(1.0, scored / 90.0);
            return Math.Round(0.55 + 0.42 * ratio, 2);
        }

        public Dictionary<string, object> DeviceJson()
        {
            long uptime = (long)(DateTime.UtcNow - _bootTimeUtc).TotalSeconds;
            string os = "";
            string build = "";
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key != null)
                    {
                        os = (key.GetValue("ProductName") as string) ?? "Windows";
                        int buildNo = 0;
                        int.TryParse(Convert.ToString(key.GetValue("CurrentBuildNumber") ?? key.GetValue("CurrentBuild")), out buildNo);
                        if (buildNo >= 22000) os = os.Replace("Windows 10", "Windows 11");
                        build = (key.GetValue("CurrentBuild") as string) ?? "";
                        string ubr = key.GetValue("UBR")?.ToString();
                        if (!string.IsNullOrEmpty(ubr)) build += "." + ubr;
                    }
                }
            }
            catch { }

            return Json.O(
                "id", _deviceId,
                "name", _deviceName,
                "host", Environment.MachineName,
                "platform", "windows",
                "os", os,
                "osBuild", build,
                "agentVersion", AgentVersion,
                "bootTime", (long)(_bootTimeUtc - Util.Epoch).TotalSeconds,
                "uptimeSec", uptime,
                "board", _native.Board,
                "bios", _native.Bios,
                "cpuModel", _native.CpuName,
                "cpuCores", _native.CpuCores,
                "cpuThreads", _native.CpuThreads,
                "gpuModel", _native.GpuName,
                "memTotal", _native.MemTotal,
                "isLaptop", _native.IsLaptop);
        }

        public Dictionary<string, object> BuildTick(Dictionary<string, object> metrics, Dictionary<string, double> values, List<Sensor> catalogue)
        {
            var sensors = new Dictionary<string, object>(StringComparer.Ordinal);
            if (!double.IsNaN(_lastFps) && _lastFps >= 0) sensors["gasw:game.fps"] = Math.Round(_lastFps, 1);
            if (!double.IsNaN(_lastPowerEstimate)) sensors["gasw:power.total"] = _lastPowerEstimate;
            foreach (var s in catalogue)
            {
                if (double.IsNaN(s.Value) || double.IsInfinity(s.Value)) continue;
                sensors[s.Id] = Math.Round(s.Value, 3);
            }

            var processes = new List<object>();
            foreach (var p in _native.Processes) processes.Add(p);

            long uptime = (long)(DateTime.UtcNow - _bootTimeUtc).TotalSeconds;
            return Json.O(
                "type", "tick",
                "seq", _seq,
                "ts", Math.Round(Util.Now(), 3),
                "uptimeSec", uptime,
                "metrics", metrics,
                "sensors", sensors,
                "processes", processes,
                "hist", _history.Tail(600, 2));
        }

        public Dictionary<string, object> BuildHistory(int seconds, int step)
        {
            // 时间轴标准：1 h / 6 h / 24 h。步长按点数上限自动抬升：
            // 1 h → 5 s（约 720 点）、6 h → 20 s（约 1080 点）、24 h → 60 s（约 1440 点）；更粗的步长按请求保留。
            seconds = History.NormalizeWindow(seconds);
            // Resolution follows the data actually available: a fresh boot / recent restart must not ask for 1h at 60s just because 24h was requested.
            double span = _history.SpanSeconds();
            int effective = span > 0 ? Math.Min(seconds, Math.Max(5, (int)Math.Ceiling(span))) : seconds;
            step = History.NormalizeStep(effective, step);
            var series = _history.Series(seconds, step);
            double now = Util.Now();
            return Json.O(
                "type", "history",
                "step", step,
                "to", Math.Round(now, 0),
                "from", Math.Round(now - seconds, 0),
                "series", series);
        }

        public Dictionary<string, object> BuildHello(string mode, string auth)
        {
            return Json.O(
                "type", "hello",
                "v", 1,
                "agentVersion", AgentVersion,
                "platform", "windows",
                "mode", mode,
                "auth", auth,
                "device", Json.O("id", _deviceId, "name", _deviceName),
                "capabilities", new List<object> { "tick", "history", "processes", "sensors", "commands" },
                "retention", Json.O("liveSec", 600, "historySec", 86400, "historyStepSec", 5));
        }

        public bool SetQuietHours(bool enabled, string channel, int maxPercent, out string error)
        {
            error = null;
            string ch = (channel ?? "").Trim().ToLowerInvariant();
            if (ch != "agent" && ch != "task") ch = "agent";
            _cfg.QuietEnabled = enabled;
            _cfg.QuietChannel = ch;
            if (maxPercent >= 1 && maxPercent <= 100) _cfg.QuietMax = maxPercent;
            _cfg.Save();
            if (ch == "task")
            {
                if (!QuietHoursScheduler.Apply(enabled))
                {
                    error = "计划任务创建失败，已切回内置后台";
                    _cfg.QuietChannel = "agent";
                    _cfg.Save();
                    return false;
                }
            }
            else { QuietHoursScheduler.Apply(false); }
            return true;
        }

        public bool HandleCommand(Dictionary<string, object> msg)
        {
            string action = Json.Str(msg, "action");
            switch (action)
            {
                case "fan":
                    {
                        if (msg.ContainsKey("points"))
        {
            object raw;
            if (msg.TryGetValue("points", out raw) && raw is System.Collections.IEnumerable)
            {
                string spec = ParsePoints((System.Collections.IEnumerable)raw);
                if (LoadCurve(spec)) { _cfg.FanCurve = CurveSpec; _cfg.Save(); }
            }
            return SetFanCurve(true);
        }
        if (msg.ContainsKey("curve")) return SetFanCurve(Json.Bool(msg, "curve", false));
                        if (msg.ContainsKey("percent")) return SetFanManual((int)Json.Num(msg, "percent", 50));
                        if (Json.Bool(msg, "auto", false)) return RestoreFanAuto();
                        return SetFanProfile((int)Json.Num(msg, "profile", 0));
                    }
                case "media":
                    {
                        string op = Json.Str(msg, "op", "").Trim().ToLowerInvariant();
                        if (op != "playpause" && op != "next" && op != "prev") return false;
                        try
                        {
                            string mdir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime");
                            if (!System.IO.Directory.Exists(mdir)) mdir = AppDomain.CurrentDomain.BaseDirectory;
                            System.IO.File.WriteAllText(System.IO.Path.Combine(mdir, "smtc-cmd.txt"), op);
                            return true;
                        }
                        catch { return false; }
                    }
                case "rename":
                    DeviceName = Util.CleanName(Json.Str(msg, "value", _deviceName));
                    return true;
                case "setThreshold":
                    string key = Json.Str(msg, "key");
                    if (key != null)
                    {
                        var t = _cfg.Thresholds.FirstOrDefault(x => x.Key == key);
                        if (t == null)
                        {
                            t = new ThresholdSetting { Key = key };
                            _cfg.Thresholds.Add(t);
                        }
                        t.Warn = Json.Num(msg, "warn", t.Warn);
                        t.Crit = Json.Num(msg, "crit", t.Crit);
                        _cfg.Save();
                    }
                    return true;
                case "refreshSensors":
                    return true;
                default:
                    return false;
            }
        }
    }
}
