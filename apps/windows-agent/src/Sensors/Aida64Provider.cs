using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO.MemoryMappedFiles;
using System.Text;
using System.Text.RegularExpressions;
using Excalibur.Core;
using Microsoft.Win32;

namespace Excalibur.Sensors
{
    /// <summary>
    /// Reads AIDA64's "External Applications → Enable shared memory" channel (an XML fragment
    /// in a named shared memory block), with the Registry export as a fallback and WMI ignored
    /// because it needs a provider registration AIDA64 only creates on some builds.
    /// </summary>
    public sealed class Aida64Provider : ISensorProvider
    {
        public string Id { get { return "aida64"; } }
        public string Label { get { return "AIDA64 Extreme"; } }

        const string RegPath = @"Software\FinalWire\AIDA64\SensorValues";
        static readonly string[] SmNames = { "AIDA64_SensorValues", @"Global\AIDA64_SensorValues" };

        static readonly Regex TagRx = new Regex(
            @"<(?<tag>sys|temp|fan|volt|cur|pwr)>\s*<id>(?<id>.*?)</id>\s*<label>(?<label>.*?)</label>\s*<value>(?<value>.*?)</value>",
            RegexOptions.Compiled | RegexOptions.Singleline | RegexOptions.CultureInvariant);

        string _mode = null;
        DateTime _lastProbe = DateTime.MinValue;

        public bool AidaRunning()
        {
            try
            {
                foreach (var p in Process.GetProcessesByName("aida64"))
                {
                    p.Dispose();
                    return true;
                }
            }
            catch { }
            return false;
        }

        public ProviderStatus Probe()
        {
            if (DateTime.UtcNow - _lastProbe < TimeSpan.FromSeconds(3) && _mode != null)
                return new ProviderStatus { Id = Id, Label = Label, State = ProviderState.Live, Detail = _mode };
            _lastProbe = DateTime.UtcNow;

            string sm = TryReadSharedMemory();
            if (sm != null)
            {
                _mode = "shared memory";
                return new ProviderStatus { Id = Id, Label = Label, State = ProviderState.Live, Detail = "shared memory · 10 ms" };
            }
            if (RegistryHasValues())
            {
                _mode = "registry";
                bool running = AidaRunning();
                return new ProviderStatus
                {
                    Id = Id,
                    Label = Label,
                    State = running ? ProviderState.Live : ProviderState.Stale,
                    Detail = running ? "registry export" : "registry export · AIDA64 未运行",
                };
            }

            _mode = null;
            bool installed = DirectoryExistsAida();
            return new ProviderStatus
            {
                Id = Id,
                Label = Label,
                State = ProviderState.Absent,
                Detail = installed ? "已安装 · 需开启「外部应用程序 → 启用共享内存」" : "未安装",
            };
        }

        static bool DirectoryExistsAida()
        {
            try
            {
                return System.IO.Directory.Exists(@"C:\Program Files\FinalWire\AIDA64 Extreme") ||
                       System.IO.Directory.Exists(@"C:\Program Files (x86)\FinalWire\AIDA64 Extreme");
            }
            catch { return false; }
        }

        static string TryReadSharedMemory()
        {
            foreach (string name in SmNames)
            {
                try
                {
                    using (var mmf = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read))
                    using (var view = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                    {
                        long len = view.Capacity;
                        if (len <= 0) continue;
                        var buf = new byte[(int)Math.Min(len, 262144)];
                        int read = 0;
                        while (read < buf.Length)
                        {
                            int chunk = Math.Min(4096, buf.Length - read);
                            try { view.ReadArray(read, buf, read, chunk); }
                            catch (Exception) { break; }
                            read += chunk;
                            if (Array.IndexOf(buf, (byte)0, Math.Max(0, read - chunk), chunk) >= 0) break;
                        }
                        int end = Array.IndexOf(buf, (byte)0, 0, read);
                        if (end < 0) end = read;
                        if (end == 0) continue;
                        string text = Encoding.UTF8.GetString(buf, 0, end);
                        if (text.IndexOf("<temp>", StringComparison.Ordinal) >= 0 ||
                            text.IndexOf("<sys>", StringComparison.Ordinal) >= 0 ||
                            text.IndexOf("<fan>", StringComparison.Ordinal) >= 0)
                            return text;
                    }
                }
                catch { }
            }
            return null;
        }

        static bool RegistryHasValues()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegPath))
                {
                    return key != null && key.GetValueNames().Length > 0;
                }
            }
            catch { return false; }
        }

        public List<Sensor> Read()
        {
            var list = new List<Sensor>();
            string text = TryReadSharedMemory();
            if (text != null)
            {
                ParseFragment(text, list);
                return list;
            }
            ParseRegistry(list);
            return list;
        }

        void ParseFragment(string text, List<Sensor> list)
        {
            foreach (Match m in TagRx.Matches(text))
            {
                string tag = m.Groups["tag"].Value;
                string id = Util.CleanName(m.Groups["id"].Value);
                string label = Util.CleanName(m.Groups["label"].Value);
                string raw = m.Groups["value"].Value.Trim();
                double v;
                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                var sensor = Build(tag, id, label, v);
                if (sensor != null) list.Add(sensor);
            }
        }

        void ParseRegistry(List<Sensor> list)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RegPath))
                {
                    if (key == null) return;
                    foreach (string name in key.GetValueNames())
                    {
                        if (!name.StartsWith("Value.", StringComparison.Ordinal)) continue;
                        string id = name.Substring(6);
                        string raw = key.GetValue(name) as string;
                        if (raw == null) continue;
                        double v;
                        if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                        string label = key.GetValue("Label." + id) as string ?? id;
                        string tag = TagForId(id);
                        var sensor = Build(tag, id, label, v);
                        if (sensor != null) list.Add(sensor);
                    }
                }
            }
            catch { }
        }

        static string TagForId(string id)
        {
            if (id.Length == 0) return "sys";
            switch (id[0])
            {
                case 'T': return "temp";
                case 'F':
                case 'D': return id[0] == 'F' ? "fan" : "sys";
                case 'V': return "volt";
                case 'C': return "cur";
                case 'P': return "pwr";
                default: return "sys";
            }
        }

        static readonly HashSet<string> NoiseIds = new HashSet<string>(StringComparer.Ordinal)
        {
            "SDATE", "STIME", "STIMENS", "SYEAR", "SMONTH", "SMONTHNAME", "SDAYOFMONTH", "SDOW", "SDOWNAME",
            "SWEEKOFYEAR", "SHOUR12", "SHOUR24", "SMIN", "SSEC", "SUPTIME", "SUPTIMENS", "SPROCESSES", "SUSERS",
            "SMASTVOL", "SMEDTIT", "SMEDSTA", "SMEDPOS", "SFRAPS", "SRTSSFPS", "SDESKRES", "SVREFRATE",
            "SMEMTIM", "SDRAMFSB", "SMOBONAME", "SBIOSVER", "SSMASTA", "SBATT", "SESTBATTTIME", "SPWRSTATE",
            "SGPU1BUSTYP", "SGPU1PERFCAP", "SGPU2BUSTYP", "SREGVALS1", "SREGVALS2", "SREGVALS3",
        };

        static bool IsNoise(string id)
        {
            if (NoiseIds.Contains(id)) return true;
            if (id.StartsWith("SREGVAL", StringComparison.Ordinal)) return true;
            if (id.StartsWith("SJD", StringComparison.Ordinal)) return true;
            if (id.StartsWith("SMED", StringComparison.Ordinal)) return true;
            return false;
        }

        static Sensor Build(string tag, string id, string label, double value)
        {
            if (IsNoise(id)) return null;
            var s = new Sensor
            {
                Id = "aida:" + id,
                Provider = "aida64",
                Key = KeyMap.Aida(id, tag),
                Group = GroupFor(tag, id),
                Name = string.IsNullOrWhiteSpace(label) ? id : label,
                Type = KeyMap.AidaType(tag),
                Unit = KeyMap.AidaUnit(tag, id),
                Value = value,
            };
            if (s.Type == SensorType.Other)
            {
                // sys group: infer type from unit
                if (s.Unit == "°C") s.Type = SensorType.Temperature;
                else if (s.Unit == "MHz") s.Type = SensorType.Clock;
                else if (s.Unit == "%") s.Type = SensorType.Usage;
                else if (s.Unit == "RPM") s.Type = SensorType.Fan;
                else if (s.Unit == "W") s.Type = SensorType.Power;
            }
            return s;
        }

        static string GroupFor(string tag, string id)
        {
            if (id.StartsWith("TCC-1-") || id.StartsWith("SCC-1-") || id.StartsWith("SCPU") || id.StartsWith("TCPU") ||
                id == "VCPU" || id == "PCPU" || id == "PCPUPKG" || id.StartsWith("FCPU") || id.StartsWith("DCPU"))
                return "CPU";
            if (id.Contains("GPU")) return "GPU";
            if (id.StartsWith("TDIMM") || id.StartsWith("V") && id.Contains("DIMM") || id.StartsWith("SDRAM") || id.StartsWith("SMEM"))
                return "Memory";
            if (id.StartsWith("THDD") || id.StartsWith("SDSK") || id.StartsWith("SDRV") || id == "SSMASTA") return "Storage";
            if (id.StartsWith("TMOBO") || id.StartsWith("TMOS") || id.StartsWith("TVRM") || id.StartsWith("TPSU")) return "Mainboard";
            if (id.StartsWith("SNIC") || id.StartsWith("SPRI") || id.StartsWith("SEXT")) return "Network";
            if (id.StartsWith("TWATER") || id.StartsWith("FW") || id.StartsWith("FPUMP")) return "Cooling";
            if (id.StartsWith("SBATT") || id == "VBAT") return "Battery";
            return tag == "fan" || tag == "volt" ? "Misc" : "System";
        }
    }
}
