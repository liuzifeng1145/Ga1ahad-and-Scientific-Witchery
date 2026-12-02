using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using GASW.Core;
using Microsoft.Win32;

namespace GASW.Sensors
{
    /// <summary>
    /// Built-in fallback engine: WMI + PDH + NVML + registry. Always available on Windows,
    /// no third-party sensor application required.
    /// </summary>
    public sealed class NativeProvider : ISensorProvider
    {
        public string Id { get { return "native"; } }
        public string Label { get { return "GASW Native"; } }

        readonly object _gate = new object();
        List<Sensor> _sensors = new List<Sensor>();
        Thread _worker;
        volatile bool _stop;

        // CPU
        PerformanceCounter _cpuPerf;
        string _cpuName;
        int _cpuCores, _cpuThreads;
        uint _maxClockMhz;
        double _cpuLoad, _cpuClock;
        double[] _coreLoads = new double[0];
        static readonly List<double> EmptyDoubles = new List<double>();

        // memory
        long _memTotal, _memUsed, _memCached;
        double _memSpeed;
        readonly List<Dictionary<string, object>> _memModules = new List<Dictionary<string, object>>();

        // gpu
        GpuSnapshot _gpu;
        bool _nvmlReady, _nvmlBroken;
        DateTime _nvmlRetry = DateTime.MinValue;

        // disk
        readonly List<Dictionary<string, object>> _disks = new List<Dictionary<string, object>>();
        readonly List<Dictionary<string, object>> _storageEvents = new List<Dictionary<string, object>>();
        readonly List<Dictionary<string, object>> _deviceEvents = new List<Dictionary<string, object>>();
        readonly HashSet<string> _usbIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> _usbNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        bool _usbPrimed;
        DateTime _usbAt = DateTime.MinValue;
        readonly Dictionary<string, string> _diskLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> _diskIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool _diskPrimed;
        readonly Dictionary<string, long> _diskReadPrev = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, long> _diskWritePrev = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        DateTime _diskPrevAt = DateTime.UtcNow;

        // network
        readonly Dictionary<string, long> _netRxPrev = new Dictionary<string, long>();
        readonly Dictionary<string, long> _netTxPrev = new Dictionary<string, long>();
        DateTime _netPrevAt = DateTime.UtcNow;
        double _netDown, _netUp;
        string _netIfaceName = "", _netIfaceType = "", _netIfaceIp = "", _netIfaceReason = "";
        bool _networkPrimed;
        string _preferredNetId = "";
        readonly HashSet<string> _networkUpIds = new HashSet<string>(StringComparer.Ordinal);
        readonly Dictionary<string, string> _networkNames = new Dictionary<string, string>(StringComparer.Ordinal);
        readonly List<Dictionary<string, object>> _ifaces = new List<Dictionary<string, object>>();

        // battery / fans / processes
        double _batteryPercent = double.NaN;
        bool _plugged = true;
        double _batteryWatts = double.NaN;
        readonly List<Dictionary<string, object>> _fans = new List<Dictionary<string, object>>();
        readonly List<Dictionary<string, object>> _processes = new List<Dictionary<string, object>>();
        DateTime _procAt = DateTime.MinValue;
        Dictionary<int, TimeSpan> _procCpuPrev = new Dictionary<int, TimeSpan>();
        DateTime _procCpuAt = DateTime.MinValue;

        // identity
        public string CpuName { get { return _cpuName ?? "Unknown CPU"; } }
        public int CpuCores { get { return _cpuCores; } }
        public int CpuThreads { get { return _cpuThreads; } }
        public long MemTotal { get { return _memTotal; } }
        public string Board { get; private set; } = "";
        public string Bios { get; private set; } = "";
        public string GpuName { get { return _gpu?.Name ?? ""; } }
        public bool IsLaptop { get; private set; }
        public List<Dictionary<string, object>> MemoryModules { get { lock (_gate) return new List<Dictionary<string, object>>(_memModules); } }

        public double CpuLoad { get { return _cpuLoad; } }
        public double CpuClock { get { return _cpuClock; } }
        public List<double> CoreLoads { get { lock (_gate) return new List<double>(_coreLoads); } }
        public GpuSnapshot Gpu { get { return _gpu; } }
        public long MemUsed { get { return _memUsed; } }
        public long MemCached { get { return _memCached; } }
        public double MemSpeed { get { return _memSpeed; } }
        public double NetDown { get { return _netDown; } }
        public double NetUp { get { return _netUp; } }
        public string NetIfaceName { get { return _netIfaceName; } }
        public string NetIfaceType { get { return _netIfaceType; } }
        public string NetIfaceIp { get { return _netIfaceIp; } }
        public string NetIfaceReason { get { return _netIfaceReason; } }
        public bool NetIfaceHotplug { get { return _netIfaceReason == "hotplug"; } }
        public double BatteryPercent { get { return _batteryPercent; } }
        public bool Plugged { get { return _plugged; } }
        public double BatteryWatts { get { return _batteryWatts; } }

        public List<Dictionary<string, object>> Disks { get { lock (_gate) return new List<Dictionary<string, object>>(_disks); } }
        public List<Dictionary<string, object>> StorageEvents { get { lock (_gate) return new List<Dictionary<string, object>>(_storageEvents); } }
        public List<Dictionary<string, object>> DeviceEvents { get { lock (_gate) return new List<Dictionary<string, object>>(_deviceEvents); } }
        public List<Dictionary<string, object>> Interfaces { get { lock (_gate) return new List<Dictionary<string, object>>(_ifaces); } }
        public List<Dictionary<string, object>> Fans { get { lock (_gate) return new List<Dictionary<string, object>>(_fans); } }
        public List<Dictionary<string, object>> Processes { get { lock (_gate) return new List<Dictionary<string, object>>(_processes); } }

        sealed class NetPick
        {
            public string Id, Name, Type, Ip, Description, Mac;
            public bool Gateway, Virtual;
            public long Speed;
            public double Down, Up;
            public Dictionary<string, object> Entry;
        }

        public sealed class GpuSnapshot
        {            public string Name = "";
            public double Load = double.NaN;
            public double Temp = double.NaN;
            public double Hotspot = double.NaN;
            public double MemUsed = double.NaN;
            public double MemTotal = double.NaN;
            public double Power = double.NaN;
            public double Clock = double.NaN;
            public double FanRpm = double.NaN;
            public double FanPercent = double.NaN;
        }

        public void Start()
        {
            ReadIdentity();
            _worker = new Thread(Loop) { IsBackground = true, Name = "native-sensors" };
            _worker.Start();
        }

        public void Stop() { _stop = true; }

        void Loop()
        {
            while (!_stop)
            {
                var sw = Stopwatch.StartNew();
                try { Refresh(); }
                catch (Exception ex) { Log.Debug("native refresh: " + ex.Message); }
                int wait = 1000 - (int)sw.ElapsedMilliseconds;
                Thread.Sleep(Math.Max(200, wait));
            }
        }

        public ProviderStatus Probe()
        {
            try
            {
                var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
                bool ok = key != null;
                key?.Dispose();
                return new ProviderStatus
                {
                    Id = Id,
                    Label = Label,
                    State = ok ? ProviderState.Live : ProviderState.Error,
                    Detail = "WMI · PDH · NVML",
                };
            }
            catch (Exception ex)
            {
                return new ProviderStatus { Id = Id, Label = Label, State = ProviderState.Error, Detail = ex.Message };
            }
        }

        public List<Sensor> Read()
        {
            lock (_gate) return new List<Sensor>(_sensors);
        }

        // ---------------------------------------------------------------- identity

        void ReadIdentity()
        {
            try
            {
                _cpuName = Util.GetRegistryString(Registry.LocalMachine,
                    @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString");
                object mhz = Util.GetRegistryValue(Registry.LocalMachine,
                    @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "~MHz");
                if (mhz != null) _maxClockMhz = Convert.ToUInt32(mhz, CultureInfo.InvariantCulture);
            }
            catch { }
            if (string.IsNullOrWhiteSpace(_cpuName)) _cpuName = "Unknown CPU";

            _cpuThreads = Environment.ProcessorCount;

            TryWmi("Win32_Processor", "SELECT Name,NumberOfCores,NumberOfLogicalProcessors,MaxClockSpeed FROM Win32_Processor",
                mo =>
                {
                    string n = Convert.ToString(mo["Name"], CultureInfo.InvariantCulture);
                    if (!string.IsNullOrWhiteSpace(n)) _cpuName = n.Trim();
                    _cpuCores = Convert.ToInt32(mo["NumberOfCores"], CultureInfo.InvariantCulture);
                    int threads = Convert.ToInt32(mo["NumberOfLogicalProcessors"], CultureInfo.InvariantCulture);
                    if (threads > 0) _cpuThreads = threads;
                    int maxClock = Convert.ToInt32(mo["MaxClockSpeed"], CultureInfo.InvariantCulture);
                    if (maxClock > 0) _maxClockMhz = (uint)maxClock;
                });
            if (_cpuCores <= 0) _cpuCores = Math.Max(1, _cpuThreads / 2);

            TryWmi("Win32_BaseBoard", "SELECT Product,Manufacturer FROM Win32_BaseBoard", mo =>
            {
                string manufacturer = (Convert.ToString(mo["Manufacturer"], CultureInfo.InvariantCulture) ?? "").Trim();
                string product = (Convert.ToString(mo["Product"], CultureInfo.InvariantCulture) ?? "").Trim();
                Board = product.IndexOf(manufacturer, StringComparison.OrdinalIgnoreCase) >= 0 || manufacturer.Length == 0
                    ? product
                    : (manufacturer + " " + product).Trim();
            });
            TryWmi("Win32_BIOS", "SELECT SMBIOSBIOSVersion FROM Win32_BIOS",
                mo => Bios = Convert.ToString(mo["SMBIOSBIOSVersion"], CultureInfo.InvariantCulture) ?? "");

            try
            {
                var searcher = new ManagementObjectSearcher(
                    "SELECT ChassisTypes FROM Win32_SystemEnclosure");
                foreach (ManagementObject mo in searcher.Get())
                {
                    var types = mo["ChassisTypes"] as ushort[];
                    if (types != null)
                    {
                        foreach (ushort t in types)
                        {
                            if (t == 8 || t == 9 || t == 10 || t == 14) { IsLaptop = true; break; }
                        }
                    }
                    mo.Dispose();
                }
            }
            catch { }

            TryWmi("Win32_PhysicalMemory", "SELECT Capacity,Speed,Manufacturer,PartNumber,DeviceLocator,SMBIOSMemoryType FROM Win32_PhysicalMemory", mo =>
            {
                long cap = 0;
                try { cap = Convert.ToInt64(mo["Capacity"], CultureInfo.InvariantCulture); } catch { }
                double speed = 0;
                try { speed = Convert.ToDouble(mo["Speed"], CultureInfo.InvariantCulture); } catch { }
                lock (_gate)
                {
                    _memModules.Add(Json.O(
                        "name", Convert.ToString(mo["DeviceLocator"], CultureInfo.InvariantCulture) ?? "DIMM",
                        "size", cap,
                        "speed", speed,
                        "type", MemoryTypeName(mo),
                        "vendor", (Convert.ToString(mo["Manufacturer"], CultureInfo.InvariantCulture) ?? "").Trim()));
                    if (speed > _memSpeed) _memSpeed = speed;
                }
            });

            // GPU name (prefer NVML, else WMI, skip virtual display adapters)
            try
            {
                if (Nvml.EnsureReady()) { _gpu = ReadNvml(); }
            }
            catch { }
            if (_gpu == null || string.IsNullOrEmpty(_gpu.Name))
            {
                var best = "";
                TryWmi("Win32_VideoController", "SELECT Name FROM Win32_VideoController", mo =>
                {
                    string n = Convert.ToString(mo["Name"], CultureInfo.InvariantCulture) ?? "";
                    if (string.IsNullOrWhiteSpace(n)) return;
                    string lower = n.ToLowerInvariant();
                    if (lower.Contains("parsec") || lower.Contains("gameviewer") || lower.Contains("basic display") ||
                        lower.Contains("virtual")) return;
                    if (best.Length == 0) best = n;
                });
                _gpu = _gpu ?? new GpuSnapshot();
                if (!string.IsNullOrEmpty(best)) _gpu.Name = best;
            }
        }

        static string MemoryTypeName(ManagementObject mo)
        {
            try
            {
                object t = mo["SMBIOSMemoryType"];
                if (t != null)
                {
                    switch (Convert.ToInt32(t, CultureInfo.InvariantCulture))
                    {
                        case 24: return "DDR3";
                        case 26: return "DDR4";
                        case 34: return "DDR5";
                        case 20: return "DDR";
                        case 21: return "DDR2";
                        case 22: return "DDR2 FB-DIMM";
                    }
                }
            }
            catch { }
            return "";
        }

        // ---------------------------------------------------------------- refresh

        void Refresh()
        {
            Section("cpu", RefreshCpu);
            Section("memory", RefreshMemory);
            Section("gpu", RefreshGpu);
            Section("disk", RefreshDisks);
            Section("network", RefreshNetwork);
            Section("battery", RefreshBattery);
            Section("fans", RefreshFans);
            if (DateTime.UtcNow - _procAt > TimeSpan.FromSeconds(2)) Section("processes", RefreshProcesses);
            if (DateTime.UtcNow - _usbAt > TimeSpan.FromSeconds(2)) Section("usb", RefreshUsbDevices);
            Section("catalogue", RebuildSensors);
        }

        static void Section(string name, Action action)
        {
            try { action(); }
            catch (Exception ex) { Log.Error("native." + name, ex); }
        }

        void RefreshCpu()
        {
            double total = double.NaN;
            var coreLoads = new List<double>();
            try
            {
                var searcher = new ManagementObjectSearcher(
                    "SELECT Name,PercentProcessorTime FROM Win32_PerfFormattedData_PerfOS_Processor");
                foreach (ManagementObject mo in searcher.Get())
                {
                    string name = Convert.ToString(mo["Name"], CultureInfo.InvariantCulture);
                    double value = SafeDouble(mo["PercentProcessorTime"]);
                    if (name == "_Total") total = value;
                    else if (name != null && name.All(char.IsDigit)) coreLoads.Add(value);
                    mo.Dispose();
                }
            }
            catch { }

            if (double.IsNaN(total))
            {
                if (_cpuPerf == null)
                {
                    try
                    {
                        _cpuPerf = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total", true);
                        _cpuPerf.NextValue();
                    }
                    catch { _cpuPerf = null; }
                }
                try { if (_cpuPerf != null) total = _cpuPerf.NextValue(); } catch { }
            }
            _cpuLoad = double.IsNaN(total) ? 0 : Math.Max(0, Math.Min(100, total));

            // clock: % of max frequency
            double clock = double.NaN;
            try
            {
                using (var pc = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total", true))
                {
                    pc.NextValue();
                    Thread.Sleep(40);
                    double perf = pc.NextValue();
                    if (_maxClockMhz > 0 && perf > 0) clock = _maxClockMhz * perf / 100.0;
                }
            }
            catch { }
            if (double.IsNaN(clock) || clock <= 0)
            {
                try
                {
                    using (var pc = new PerformanceCounter("Processor Information", "Processor Frequency", "_Total", true))
                    {
                        double mhz = pc.NextValue();
                        if (mhz > 0) clock = mhz;
                    }
                }
                catch { }
            }
            _cpuClock = double.IsNaN(clock) ? _maxClockMhz : clock;

            lock (_gate)
            {
                _coreLoads = coreLoads.ToArray();
                if (_coreLoads.Length == 0 && _cpuThreads > 0) _coreLoads = Enumerable.Repeat(_cpuLoad, _cpuThreads).ToArray();
            }
        }

        void RefreshMemory()
        {
            TryWmi("Win32_OperatingSystem", null, mo =>
            {
                long totalKb = Convert.ToInt64(mo["TotalVisibleMemorySize"], CultureInfo.InvariantCulture);
                long freeKb = Convert.ToInt64(mo["FreePhysicalMemory"], CultureInfo.InvariantCulture);
                _memTotal = totalKb * 1024;
                _memUsed = (totalKb - freeKb) * 1024;
            });
            TryWmi("Win32_PerfFormattedData_PerfOS_Memory", "SELECT CacheBytes FROM Win32_PerfFormattedData_PerfOS_Memory",
                mo => _memCached = Convert.ToInt64(mo["CacheBytes"], CultureInfo.InvariantCulture));
        }

        void RefreshGpu()
        {
            if (!Nvml.EnsureReady())
            {
                if (DateTime.UtcNow > _nvmlRetry)
                {
                    _nvmlRetry = DateTime.UtcNow.AddSeconds(60);
                    _nvmlBroken = true;
                }
                return;
            }
            try
            {
                var snap = ReadNvml();
                if (snap != null) { _gpu = snap; _nvmlBroken = false; }
            }
            catch { }
        }

        GpuSnapshot ReadNvml()
        {
            IntPtr h;
            if (!Nvml.GetHandle(0, out h)) return null;
            var snap = new GpuSnapshot
            {
                Name = Nvml.GetName(h),
                Load = Nvml.GetUtilization(h),
                Temp = Nvml.GetTemperature(h),
                MemUsed = Nvml.GetMemoryUsed(h),
                MemTotal = Nvml.GetMemoryTotal(h),
                Power = Nvml.GetPowerWatts(h),
                Clock = Nvml.GetClockMhz(h),
                FanPercent = Nvml.GetFanPercent(h),
            };
            if (_gpu != null && !double.IsNaN(_gpu.Hotspot)) snap.Hotspot = _gpu.Hotspot;
            return snap;
        }

        void RefreshDisks()
        {
            var list = new List<Dictionary<string, object>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                double now = Util.Now();
                foreach (var drive in DriveInfo.GetDrives())
                {
                    if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable) continue;
                    try
                    {
                        if (!drive.IsReady) continue;
                        long total = drive.TotalSize;
                        long used = total - drive.TotalFreeSpace;
                        string name = drive.Name.TrimEnd('\\');
                        bool removable = drive.DriveType == DriveType.Removable;
                        string label = string.IsNullOrWhiteSpace(drive.VolumeLabel)
                            ? (removable ? "可移动磁盘" : name)
                            : drive.VolumeLabel;
                        list.Add(Json.O(
                            "id", name,
                            "label", label,
                            "used", used,
                            "free", drive.TotalFreeSpace,
                            "total", total,
                            "fs", drive.DriveFormat,
                            "type", drive.DriveType.ToString(),
                            "removable", removable));
                        seen.Add(name);
                        labels[name] = label;
                    }
                    catch { }
                }
            }
            catch { }

            try
            {
                var searcher = new ManagementObjectSearcher(
                    "SELECT Name,DiskReadBytesPerSec,DiskWriteBytesPerSec,PercentDiskTime FROM Win32_PerfFormattedData_PerfDisk_LogicalDisk");
                var byName = new Dictionary<string, Tuple<double, double, double>>(StringComparer.OrdinalIgnoreCase);
                foreach (ManagementObject mo in searcher.Get())
                {
                    string name = Convert.ToString(mo["Name"], CultureInfo.InvariantCulture);
                    byName[name] = Tuple.Create(SafeDouble(mo["DiskReadBytesPerSec"]), SafeDouble(mo["DiskWriteBytesPerSec"]), SafeDouble(mo["PercentDiskTime"]));
                    mo.Dispose();
                }
                foreach (var d in list)
                {
                    string id = Convert.ToString(d["id"], CultureInfo.InvariantCulture);
                    Tuple<double, double, double> vals;
                    if (byName.TryGetValue(id, out vals) || byName.TryGetValue(id + ":", out vals))
                    {
                        d["readBps"] = double.IsNaN(vals.Item1) ? 0 : vals.Item1;
                        d["writeBps"] = double.IsNaN(vals.Item2) ? 0 : vals.Item2;
                        d["busy"] = double.IsNaN(vals.Item3) ? 0 : Math.Round(Math.Min(100, vals.Item3), 0);
                    }
                }
            }
            catch { }

            lock (_gate)
            {
                // Storage hotplug: first poll primes the set; later polls emit
                // added/removed events for fixed or removable volumes.
                if (_diskPrimed)
                {
                    double now = Util.Now();
                    foreach (var id in seen)
                    {
                        if (_diskIds.Contains(id)) continue;
                        bool removable = false;
                        foreach (var d in list)
                        {
                            if (string.Equals(Convert.ToString(d["id"]), id, StringComparison.OrdinalIgnoreCase))
                            {
                                removable = Convert.ToBoolean(d["removable"]);
                                break;
                            }
                        }
                        _storageEvents.Insert(0, Json.O(
                            "at", now, "action", "added", "id", id,
                            "label", labels.ContainsKey(id) ? labels[id] : id,
                            "type", "volume", "removable", removable));
                        PushDeviceEvent("storage", "added", id, labels.ContainsKey(id) ? labels[id] : id, removable);
                    }
                    foreach (var id in _diskIds)
                    {
                        if (seen.Contains(id)) continue;
                        string oldLabel;
                        _diskLabels.TryGetValue(id, out oldLabel);
                        _storageEvents.Insert(0, Json.O(
                            "at", now, "action", "removed", "id", id,
                            "label", oldLabel ?? id, "type", "volume"));
                        PushDeviceEvent("storage", "removed", id, oldLabel ?? id, false);
                    }
                    if (_storageEvents.Count > 20) _storageEvents.RemoveRange(20, _storageEvents.Count - 20);
                }
                _diskPrimed = true;
                _diskIds.Clear();
                foreach (var id in seen) _diskIds.Add(id);
                _diskLabels.Clear();
                foreach (var kv in labels) _diskLabels[kv.Key] = kv.Value;
                _disks.Clear();
                _disks.AddRange(list);
            }
        }

        void RefreshUsbDevices()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using (var searcher = new ManagementObjectSearcher(
                    "SELECT DeviceID,Name,Status FROM Win32_PnPEntity WHERE PNPDeviceID LIKE 'USB%'"))
                {
                    foreach (ManagementObject mo in searcher.Get())
                    {
                        try
                        {
                            string id = Convert.ToString(mo["DeviceID"], CultureInfo.InvariantCulture);
                            if (string.IsNullOrWhiteSpace(id)) continue;
                            string name = Convert.ToString(mo["Name"], CultureInfo.InvariantCulture);
                            seen.Add(id);
                            names[id] = string.IsNullOrWhiteSpace(name) ? id : name;
                        }
                        finally { mo.Dispose(); }
                    }
                }
            }
            catch { }

            lock (_gate)
            {
                if (_usbPrimed)
                {
                    foreach (var id in seen)
                    {
                        if (_usbIds.Contains(id)) continue;
                        PushDeviceEvent("usb", "added", names.ContainsKey(id) ? names[id] : id, "USB", true);
                    }
                    foreach (var id in _usbIds)
                    {
                        if (seen.Contains(id)) continue;
                        string oldName;
                        _usbNames.TryGetValue(id, out oldName);
                        PushDeviceEvent("usb", "removed", oldName ?? id, "USB", true);
                    }
                }
                _usbPrimed = true;
                _usbIds.Clear();
                foreach (var id in seen) _usbIds.Add(id);
                _usbNames.Clear();
                foreach (var kv in names) _usbNames[kv.Key] = kv.Value;
                _usbAt = DateTime.UtcNow;
            }
        }

        void PushDeviceEvent(string kind, string action, string id, string label, bool removable)        {
            lock (_gate)
            {
                _deviceEvents.Insert(0, Json.O(
                    "at", Util.Now(),
                    "kind", kind,
                    "action", action,
                    "id", id,
                    "label", label,
                    "removable", removable));
                if (_deviceEvents.Count > 30) _deviceEvents.RemoveRange(30, _deviceEvents.Count - 30);
            }
        }

        void RefreshNetwork()
        {
            var picks = new List<NetPick>();
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    var stats = ni.GetIPv4Statistics();
                    long curRx = stats.BytesReceived, curTx = stats.BytesSent;
                    long prevRx, prevTx;
                    double dt = Math.Max(0.2, (DateTime.UtcNow - _netPrevAt).TotalSeconds);
                    double down = 0, up = 0;
                    if (_netRxPrev.TryGetValue(ni.Id, out prevRx) && _netTxPrev.TryGetValue(ni.Id, out prevTx))
                    {
                        down = Math.Max(0, curRx - prevRx) / dt;
                        up = Math.Max(0, curTx - prevTx) / dt;
                    }
                    _netRxPrev[ni.Id] = curRx;
                    _netTxPrev[ni.Id] = curTx;

                    string ip = "", mac = "";
                    bool hasGateway = false;
                    try
                    {
                        foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                        {
                            if (addr.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
                            {
                                ip = addr.Address.ToString();
                                break;
                            }
                        }
                        foreach (var gw in ni.GetIPProperties().GatewayAddresses)
                        {
                            if (gw != null && gw.Address != null && !gw.Address.Equals(System.Net.IPAddress.Any))
                            {
                                hasGateway = true;
                                break;
                            }
                        }
                        mac = ni.GetPhysicalAddress() != null ? ni.GetPhysicalAddress().ToString() : "";
                    }
                    catch { }

                    string description = ni.Description ?? "";
                    string probe = description.ToLowerInvariant();
                    bool virtualAdapter = ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel
                        || probe.Contains("virtual") || probe.Contains("hyper-v") || probe.Contains("vmware")
                        || probe.Contains("vpn") || probe.Contains("tap-") || probe.Contains("tap ");

                    var entry = Json.O(
                        "name", ni.Name,
                        "description", description,
                        "type", ni.NetworkInterfaceType.ToString(),
                        "ip", ip,
                        "mac", mac,
                        "virtual", virtualAdapter,
                        "linkMbps", ni.Speed > 0 ? (double)(ni.Speed / 1_000_000) : 0,
                        "downBps", Math.Round(down, 0),
                        "upBps", Math.Round(up, 0),
                        "active", false,
                        "hotplug", false,
                        "gateway", hasGateway,
                        "totalDown", curRx,
                        "totalUp", curTx);

                    picks.Add(new NetPick
                    {
                        Id = ni.Id,
                        Name = ni.Name,
                        Type = ni.NetworkInterfaceType.ToString(),
                        Ip = ip,
                        Description = description,
                        Mac = mac,
                        Gateway = hasGateway,
                        Virtual = virtualAdapter,
                        Speed = ni.Speed,
                        Down = down,
                        Up = up,
                        Entry = entry,
                    });
                }
            }
            catch { }

            // Hardware detection: if a physical adapter is inserted and gets an
            // IPv4 connection, promote it over the interface selected at startup.
            if (_networkPrimed)
            {
                foreach (var p in picks)
                {
                    if (p.Virtual || string.IsNullOrEmpty(p.Ip)) continue;
                    if (_networkUpIds.Contains(p.Id)) continue;
                    _preferredNetId = p.Id;
                    break;
                }
                foreach (var p in picks)
                {
                    if (string.IsNullOrEmpty(p.Ip) || _networkUpIds.Contains(p.Id)) continue;
                    PushDeviceEvent("network", "added", p.Name, p.Description, false);
                }
                foreach (var oldId in _networkUpIds)
                {
                    bool present = false;
                    foreach (var p in picks)
                    {
                        if (p.Id == oldId && !string.IsNullOrEmpty(p.Ip)) { present = true; break; }
                    }
                    if (present) continue;
                    string oldName;
                    _networkNames.TryGetValue(oldId, out oldName);
                    PushDeviceEvent("network", "removed", oldName ?? oldId, "network", false);
                }
            }
            _networkNames.Clear();
            foreach (var p in picks) _networkNames[p.Id] = p.Name;
            _networkUpIds.Clear();
            foreach (var p in picks)
            {
                // Treat “connected” as having an IPv4 address. An adapter can be
                // Up for a moment before DHCP/APIPA finishes; it should promote
                // only once the network is actually connected.
                if (!string.IsNullOrEmpty(p.Ip)) _networkUpIds.Add(p.Id);
            }
            _networkPrimed = true;

            NetPick chosen = null;
            string reason = "";
            if (!string.IsNullOrEmpty(_preferredNetId))
            {
                foreach (var p in picks)
                {
                    if (p.Id == _preferredNetId) { chosen = p; reason = "hotplug"; break; }
                }
                if (chosen == null) _preferredNetId = "";
            }

            if (chosen == null)
            {
                double bestScore = -1;
                long bestSpeed = 0;
                bool bestGateway = false;
                foreach (var p in picks)
                {
                    double score = p.Down + p.Up;
                    bool better = score > bestScore + 0.5;
                    if (!better && score <= 0.5 && bestScore <= 0.5)
                    {
                        if (p.Gateway && !bestGateway) better = true;
                        else if (p.Gateway == bestGateway && p.Speed > bestSpeed) better = true;
                    }
                    if (!better) continue;
                    chosen = p;
                    bestScore = score;
                    bestSpeed = p.Speed;
                    bestGateway = p.Gateway;
                    reason = score > 0.5 ? "traffic" : p.Gateway ? "gateway" : "link";
                }
            }

            foreach (var p in picks)
            {
                bool active = chosen != null && p.Id == chosen.Id;
                p.Entry["active"] = active;
                p.Entry["hotplug"] = active && reason == "hotplug";
            }

            _netPrevAt = DateTime.UtcNow;
            _netDown = chosen != null ? chosen.Down : 0;
            _netUp = chosen != null ? chosen.Up : 0;
            _netIfaceName = chosen != null ? chosen.Name : "";
            _netIfaceType = chosen != null ? chosen.Type : "";
            _netIfaceIp = chosen != null ? chosen.Ip : "";
            _netIfaceReason = reason;
            lock (_gate) { _ifaces.Clear(); _ifaces.AddRange(picks.ConvertAll(p => p.Entry)); }
        }

        void RefreshBattery()
        {
            _batteryPercent = double.NaN;
            _plugged = true;
            TryWmi("Win32_Battery", "SELECT EstimatedChargeRemaining,BatteryStatus FROM Win32_Battery", mo =>
            {
                _batteryPercent = SafeDouble(mo["EstimatedChargeRemaining"]);
                int status = 0;
                try { status = Convert.ToInt32(mo["BatteryStatus"], CultureInfo.InvariantCulture); } catch { }
                _plugged = status == 2 || status == 6 || status == 7 || status == 8 || status == 9;
            });
            try
            {
                var power = SystemInformation_PowerStatus();
                if (power.HasValue)
                {
                    _batteryPercent = Math.Round(power.Value * 100, 0);
                    _plugged = SystemInformation_PowerLineStatus();
                }
            }
            catch { }
        }

        static double? SystemInformation_PowerStatus()
        {
            try
            {
                var ps = System.Windows.Forms.SystemInformation.PowerStatus;
                if (ps.BatteryChargeStatus == System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) return null;
                float life = ps.BatteryLifePercent;
                if (life < 0 || life > 1) return null;
                return life;
            }
            catch { return null; }
        }

        static bool SystemInformation_PowerLineStatus()
        {
            try { return System.Windows.Forms.SystemInformation.PowerStatus.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online; }
            catch { return true; }
        }

        void RefreshFans()
        {
            var fans = new List<Dictionary<string, object>>();
            TryWmi("Win32_Fan", "SELECT Name,DesiredSpeed,ActiveCooling FROM Win32_Fan", mo =>
            {
                double rpm = SafeDouble(mo["DesiredSpeed"]);
                if (double.IsNaN(rpm) || rpm <= 0) return;
                fans.Add(Json.O("name", Convert.ToString(mo["Name"], CultureInfo.InvariantCulture) ?? "Fan", "rpm", rpm));
            });
            lock (_gate) { _fans.Clear(); _fans.AddRange(fans); }
        }

        void RefreshProcesses()
        {
            var result = new List<Dictionary<string, object>>();
            var current = new Dictionary<int, TimeSpan>();
            DateTime now = DateTime.UtcNow;
            double dt = Math.Max(0.5, (now - _procCpuAt).TotalSeconds);
            try
            {
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        TimeSpan cpu;
                        try { cpu = p.TotalProcessorTime; } catch { continue; }
                        current[p.Id] = cpu;
                        TimeSpan prev;
                        double pct = 0;
                        if (_procCpuPrev.TryGetValue(p.Id, out prev))
                            pct = (cpu - prev).TotalMilliseconds / (dt * 1000.0) / Math.Max(1, _cpuThreads) * 100.0;
                        result.Add(Json.O(
                            "pid", p.Id,
                            "name", p.ProcessName + ".exe",
                            "cpu", Math.Round(Math.Max(0, Math.Min(100 * _cpuThreads, pct)), 1),
                            "mem", p.WorkingSet64));
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
            }
            catch { }
            _procCpuPrev = current;
            _procCpuAt = now;

            var top = result.OrderByDescending(d => Convert.ToDouble(d["cpu"], CultureInfo.InvariantCulture)).Take(10).ToList();
            lock (_gate) { _processes.Clear(); _processes.AddRange(top); }
        }

        // ---------------------------------------------------------------- sensor output

        void RebuildSensors()
        {
            var list = new List<Sensor>();
            double cpuTemp = ReadCpuTemperature();

            list.Add(Make("native:cpu.load", "cpu.load", "CPU", "CPU 总占用", SensorType.Usage, "%", _cpuLoad));
            list.Add(Make("native:cpu.clock", "cpu.clock", "CPU", "CPU 频率", SensorType.Clock, "MHz", _cpuClock));
            var loads = CoreLoads;
            for (int i = 0; i < loads.Count; i++)
            {
                list.Add(Make("native:cpu.core" + (i + 1) + ".load", "cpu.core" + (i + 1) + ".load",
                    "CPU", "Core #" + (i + 1), SensorType.Usage, "%", loads[i]));
            }
            if (cpuTemp > -100) list.Add(Make("native:cpu.temp", "cpu.temp", "CPU", "CPU 温度", SensorType.Temperature, "°C", cpuTemp));
            if (_memTotal > 0)
            {
                list.Add(Make("native:mem.used", "mem.used", "Memory", "内存占用", SensorType.Other, "B", _memUsed));
                list.Add(Make("native:mem.load", "mem.load", "Memory", "内存使用率", SensorType.Usage, "%", _memUsed * 100.0 / _memTotal));
            }

            var gpu = _gpu;
            if (gpu != null)
            {
                if (!double.IsNaN(gpu.Load)) list.Add(Make("native:gpu.load", "gpu.load", "GPU", "GPU 占用", SensorType.Usage, "%", gpu.Load));
                if (!double.IsNaN(gpu.Temp)) list.Add(Make("native:gpu.temp", "gpu.temp", "GPU", "GPU 温度", SensorType.Temperature, "°C", gpu.Temp));
                if (!double.IsNaN(gpu.Power)) list.Add(Make("native:gpu.power", "gpu.power", "GPU", "GPU 功耗", SensorType.Power, "W", gpu.Power));
                if (!double.IsNaN(gpu.Clock)) list.Add(Make("native:gpu.clock", "gpu.clock", "GPU", "GPU 频率", SensorType.Clock, "MHz", gpu.Clock));
                if (!double.IsNaN(gpu.MemUsed)) list.Add(Make("native:gpu.mem.used", "gpu.mem.used", "GPU", "显存占用", SensorType.Other, "B", gpu.MemUsed));
                if (!double.IsNaN(gpu.FanPercent)) list.Add(Make("native:gpu.fan.pct", "gpu.fan.pct", "GPU", "GPU 风扇", SensorType.Usage, "%", gpu.FanPercent));
            }

            foreach (var d in Disks)
            {
                string id = Convert.ToString(d["id"], CultureInfo.InvariantCulture);
                list.Add(Make("native:disk." + id + ".used", "disk.used", "Storage", id + " 已用", SensorType.Other, "B", Convert.ToDouble(d["used"], CultureInfo.InvariantCulture)));
                double readBps = d.ContainsKey("readBps") ? Convert.ToDouble(d["readBps"], CultureInfo.InvariantCulture) : 0;
                double writeBps = d.ContainsKey("writeBps") ? Convert.ToDouble(d["writeBps"], CultureInfo.InvariantCulture) : 0;
                list.Add(Make("native:disk." + id + ".read", "disk.read", "Storage", id + " 读取", SensorType.Other, "B/s", readBps));
                list.Add(Make("native:disk." + id + ".write", "disk.write", "Storage", id + " 写入", SensorType.Other, "B/s", writeBps));
            }

            list.Add(Make("native:net.down", "net.down", "Network", "下行", SensorType.Other, "B/s", _netDown));
            list.Add(Make("native:net.up", "net.up", "Network", "上行", SensorType.Other, "B/s", _netUp));

            if (!double.IsNaN(_batteryPercent))
                list.Add(Make("native:battery.level", "battery.level", "Battery", "电池电量", SensorType.Usage, "%", _batteryPercent));

            foreach (var f in _fans)
            {
                string name = Convert.ToString(f["name"], CultureInfo.InvariantCulture);
                list.Add(Make("native:fan." + Util.Slug(name), null, "Cooling", name, SensorType.Fan, "RPM", Convert.ToDouble(f["rpm"], CultureInfo.InvariantCulture)));
            }

            lock (_gate) { _sensors = list; }
        }

        double ReadCpuTemperature()
        {
            double temp = double.NaN;
            try
            {
                var searcher = new ManagementObjectSearcher(
                    "SELECT Temperature,InstanceName FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation");
                double best = double.NaN;
                foreach (ManagementObject mo in searcher.Get())
                {
                    double kelvin = SafeDouble(mo["Temperature"]);
                    mo.Dispose();
                    if (double.IsNaN(kelvin) || kelvin <= 0) continue;
                    double celsius = kelvin - 273.15;
                    if (celsius < -20 || celsius > 150) continue;
                    if (double.IsNaN(best) || celsius > best) best = celsius;
                }
                temp = best;
            }
            catch { }
            if (double.IsNaN(temp))
            {
                TryWmi("MSAcpi_ThermalZoneTemperature", "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature", mo =>
                {
                    double kelvin10 = SafeDouble(mo["CurrentTemperature"]);
                    if (double.IsNaN(kelvin10)) return;
                    double c = kelvin10 / 10.0 - 273.15;
                    if (c > -20 && c < 150) temp = c;
                });
            }
            return temp;
        }

        static Sensor Make(string id, string key, string group, string name, SensorType type, string unit, double value)
        {
            return new Sensor
            {
                Id = id,
                Key = key,
                Provider = "native",
                Group = group,
                Name = name,
                Type = type,
                Unit = unit,
                Value = value,
            };
        }

        static double SafeDouble(object v)
        {
            if (v == null) return double.NaN;
            try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); }
            catch { return double.NaN; }
        }

        static void TryWmi(string label, string query, Action<ManagementObject> action)
        {
            try
            {
                string q = query ?? "SELECT * FROM " + label;
                using (var searcher = new ManagementObjectSearcher(q))
                {
                    searcher.Options.Timeout = TimeSpan.FromSeconds(4);
                    using (var results = searcher.Get())
                    {
                        foreach (ManagementObject mo in results)
                        {
                            using (mo) { action(mo); }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Debug("wmi " + label + ": " + ex.Message);
            }
        }
    }

    /// <summary>Thin NVML binding with lazy init; no hard dependency on the driver.</summary>
    internal static class Nvml
    {
        const string Dll = "nvml.dll";

        [StructLayout(LayoutKind.Sequential)]
        struct Utilization { public uint Gpu; public uint Memory; }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryInfo { public ulong Total; public ulong Free; public ulong Used; }

        [DllImport(Dll)] static extern int nvmlInit_v2();
        [DllImport(Dll)] static extern int nvmlDeviceGetCount_v2(out uint count);
        [DllImport(Dll)] static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport(Dll)] static extern int nvmlDeviceGetName(IntPtr device, byte[] name, uint length);
        [DllImport(Dll)] static extern int nvmlDeviceGetUtilizationRates(IntPtr device, ref Utilization utilization);
        [DllImport(Dll)] static extern int nvmlDeviceGetTemperature(IntPtr device, uint sensorType, out uint temp);
        [DllImport(Dll)] static extern int nvmlDeviceGetClockInfo(IntPtr device, uint type, out uint clock);
        [DllImport(Dll)] static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliwatts);
        [DllImport(Dll)] static extern int nvmlDeviceGetFanSpeed(IntPtr device, out uint percent);
        [DllImport(Dll)] static extern int nvmlDeviceSetFanSpeed_v2(IntPtr device, uint fan, uint speed);
        [DllImport(Dll)] static extern int nvmlDeviceSetDefaultFanSpeed_v2(IntPtr device, uint fan);
        [DllImport(Dll)] static extern int nvmlDeviceGetMemoryInfo(IntPtr device, ref MemoryInfo memory);

        static readonly object Gate = new object();
        static bool _ready, _failed, _initDone;

        public static bool EnsureReady()
        {
            lock (Gate)
            {
                if (_initDone) return _ready;
                _initDone = true;
                try
                {
                    if (nvmlInit_v2() == 0) _ready = true;
                    else _failed = true;
                }
                catch (Exception ex)
                {
                    _failed = true;
                    Log.Debug("nvml unavailable: " + ex.Message);
                }
                return _ready;
            }
        }

        public static bool GetHandle(uint index, out IntPtr handle)
        {
            handle = IntPtr.Zero;
            if (!EnsureReady()) return false;
            try
            {
                uint count;
                if (nvmlDeviceGetCount_v2(out count) != 0 || count == 0) return false;
                if (index >= count) index = 0;
                return nvmlDeviceGetHandleByIndex_v2(index, out handle) == 0;
            }
            catch { return false; }
        }

        public static string GetName(IntPtr h)
        {
            try
            {
                var buf = new byte[96];
                if (nvmlDeviceGetName(h, buf, (uint)buf.Length) != 0) return "";
                int end = Array.IndexOf(buf, (byte)0);
                if (end < 0) end = buf.Length;
                return Encoding.ASCII.GetString(buf, 0, end).Trim();
            }
            catch { return ""; }
        }

        public static double GetUtilization(IntPtr h)
        {
            try
            {
                var u = new Utilization();
                if (nvmlDeviceGetUtilizationRates(h, ref u) != 0) return double.NaN;
                return u.Gpu;
            }
            catch { return double.NaN; }
        }

        public static double GetTemperature(IntPtr h)
        {
            try
            {
                uint t;
                if (nvmlDeviceGetTemperature(h, 0, out t) != 0) return double.NaN;
                return t;
            }
            catch { return double.NaN; }
        }

        public static double GetClockMhz(IntPtr h)
        {
            try
            {
                uint c;
                if (nvmlDeviceGetClockInfo(h, 0, out c) != 0) return double.NaN;
                return c;
            }
            catch { return double.NaN; }
        }

        public static double GetPowerWatts(IntPtr h)
        {
            try
            {
                uint mw;
                if (nvmlDeviceGetPowerUsage(h, out mw) != 0) return double.NaN;
                return mw / 1000.0;
            }
            catch { return double.NaN; }
        }

        public static double GetFanPercent(IntPtr h)
        {
            try
            {
                uint p;
                if (nvmlDeviceGetFanSpeed(h, out p) != 0) return double.NaN;
                return p;
            }
            catch { return double.NaN; }
        }

        /// <summary>设置 GPU 风扇转速（百分比）。返回 0 表示成功。</summary>
        public static int SetFanPercent(IntPtr h, int percent)
        {
            try
            {
                if (percent < 0) percent = 0;
                if (percent > 100) percent = 100;
                return nvmlDeviceSetFanSpeed_v2(h, 0, (uint)percent);
            }
            catch { return -1; }
        }

        /// <summary>恢复由显卡固件自动控制风扇。</summary>
        public static int RestoreFanAuto(IntPtr h)
        {
            try { return nvmlDeviceSetDefaultFanSpeed_v2(h, 0); }
            catch { return -1; }
        }

        public static double GetMemoryUsed(IntPtr h)
        {
            try
            {
                var m = new MemoryInfo();
                if (nvmlDeviceGetMemoryInfo(h, ref m) != 0) return double.NaN;
                return m.Used;
            }
            catch { return double.NaN; }
        }

        public static double GetMemoryTotal(IntPtr h)
        {
            try
            {
                var m = new MemoryInfo();
                if (nvmlDeviceGetMemoryInfo(h, ref m) != 0) return double.NaN;
                return m.Total;
            }
            catch { return double.NaN; }
        }
    }
}
