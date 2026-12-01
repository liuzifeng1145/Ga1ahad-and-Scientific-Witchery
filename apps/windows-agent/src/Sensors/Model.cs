using System;
using System.Collections.Generic;
using Excalibur.Core;

namespace Excalibur.Sensors
{
    public enum SensorType { Temperature, Voltage, Fan, Current, Power, Clock, Usage, Other }

    public static class SensorTypes
    {
        public static string Name(SensorType t)
        {
            switch (t)
            {
                case SensorType.Temperature: return "temperature";
                case SensorType.Voltage: return "voltage";
                case SensorType.Fan: return "fan";
                case SensorType.Current: return "current";
                case SensorType.Power: return "power";
                case SensorType.Clock: return "clock";
                case SensorType.Usage: return "usage";
                default: return "other";
            }
        }
    }

    /// <summary>A single reading, normalised across AIDA64 / HWiNFO / native providers.</summary>
    public sealed class Sensor
    {
        public string Id;          // provider-unique, e.g. "aida:TCC-1-1"
        public string Key;         // canonical metric key, e.g. "cpu.core1.temp" (may be null)
        public string Provider;    // "aida64" | "hwinfo" | "native"
        public string Group;       // "CPU" | "GPU" | "Cooling" ...
        public string Name;        // display name
        public SensorType Type;
        public string Unit = "";
        public double Value = double.NaN;
        public double Min = double.NaN;
        public double Max = double.NaN;
        public double Avg = double.NaN;
        public double Warn = double.NaN;
        public double Crit = double.NaN;

        public Dictionary<string, object> CatalogueJson()
        {
            var o = Json.O(
                "id", Id,
                "name", Name,
                "sensor", Group,
                "type", SensorTypes.Name(Type),
                "unit", Unit,
                "source", Provider);
            if (Key != null) o["key"] = Key;
            if (!double.IsNaN(Warn)) o["warn"] = Warn;
            if (!double.IsNaN(Crit)) o["crit"] = Crit;
            return o;
        }
    }

    public enum ProviderState { Live, Stale, Absent, Error }

    public sealed class ProviderStatus
    {
        public string Id;
        public string Label;
        public ProviderState State;
        public string Detail = "";
        public int SensorCount;

        public Dictionary<string, object> ToJson()
        {
            string state = State == ProviderState.Live ? "live"
                : State == ProviderState.Stale ? "stale"
                : State == ProviderState.Absent ? "absent" : "error";
            var o = Json.O("id", Id, "label", Label, "state", state, "detail", Detail);
            if (SensorCount > 0) o["sensors"] = SensorCount;
            return o;
        }
    }

    public interface ISensorProvider
    {
        string Id { get; }
        string Label { get; }
        ProviderStatus Probe();
        List<Sensor> Read();
    }

    /// <summary>Maps provider-specific names to canonical metric keys so the hub can pick a value chain.</summary>
    public static class KeyMap
    {
        public static string Aida(string id, string tag)
        {
            // 帧率兜底：AIDA64 各版本对 FPS 的内部 id 不一致（SRTSSFPS / SFRAPS / AIDA FPS…），
            // 只要 id 里带 FPS 就归到 game.fps。
            if (!string.IsNullOrEmpty(id) && id.IndexOf("FPS", System.StringComparison.OrdinalIgnoreCase) >= 0)
                return "game.fps";
            switch (tag)
            {
                case "temp":
                    if (id == "TCPU" || id == "TCPUPKG") return "cpu.temp";
                    if (id == "TCPU1" || id == "TCPU2" || id == "TCPU3" || id == "TCPU4") return "cpu.temp";
                    if (id == "TMOBO") return "mobo.temp";
                    if (id == "TGPU1") return "gpu.temp";
                    if (id == "TGPU1HOT") return "gpu.temp.hotspot";
                    if (id == "TGPU1MEM") return "gpu.temp.mem";
                    if (id == "TGPU1VRM") return "gpu.temp.vrm";
                    if (id == "TBATT") return "battery.temp";
                    if (id.StartsWith("TDIMM")) return "mem.temp";
                    if (id.StartsWith("THDD")) return "disk.temp";
                    if (id == "TPSU" || id.StartsWith("TPSU")) return "psu.temp";
                    if (id.StartsWith("TVRM")) return "vrm.temp";
                    if (id.StartsWith("TWATER")) return "water.temp";
                    break;
                case "fan":
                    if (id == "FCPU") return "cpu.fan";
                    if (id == "FGPU1") return "gpu.fan";
                    if (id == "FSYS") return "sys.fan";
                    break;
                case "volt":
                    if (id == "VCPU") return "cpu.voltage";
                    if (id == "VGPU1") return "gpu.voltage";
                    if (id == "VBAT") return "battery.voltage";
                    break;
                case "cur":
                    if (id == "CCPU") return "cpu.current";
                    if (id == "CGPU1MEM") return "gpu.current";
                    break;
                case "pwr":
                    if (id == "PPSU" || id == "PPSU1") return "psu.power";
                    if (id == "PCPU" || id == "PCPUPKG") return "cpu.power";
                    if (id == "PGPU1") return "gpu.power";
                    break;
                case "sys":
                    switch (id)
                    {
                        case "SCPUUTI": return "cpu.load";
                        case "SCPUCLK": return "cpu.clock";
                        case "SMEMUTI": return "mem.load";
                        case "SUSEDMEM": return "mem.used";
                        case "SMEMSPEED": return "mem.speed";
                        case "SGPU1UTI": return "gpu.load";
                        case "SGPU1CLK": return "gpu.clock";
                        case "SGPU1USEDDEMEM": return "gpu.mem.used";
                        case "SGPU1USEDDYMEM": return null;
                        case "SBATTLVL": return "battery.level";
                        case "SRTSSFPS": return "game.fps";
                        case "SFRAPS": return "game.fps";
                        case "SNIC1DLRATE": return "net.down";
                        case "SNIC1ULRATE": return "net.up";
                        case "SNIC1TOTDL": return "net.total.down";
                        case "SNIC1TOTUL": return "net.total.up";
                    }
                    if (id.StartsWith("SCPU") && id.EndsWith("UTI"))
                    {
                        string mid = id.Substring(4, id.Length - 7);
                        return "cpu.core" + mid + ".load";
                    }
                    if (id.StartsWith("SCC-1-"))
                    {
                        return "cpu.core" + id.Substring(6) + ".clock";
                    }
                    if (id.StartsWith("SDRV") && id.EndsWith("USEDSPC")) return "disk.used";
                    if (id.StartsWith("SDSK") && id.EndsWith("READSPD")) return "disk.read";
                    if (id.StartsWith("SDSK") && id.EndsWith("WRITESPD")) return "disk.write";
                    break;
            }
            if (id.StartsWith("TCC-1-"))
            {
                // TCC-1-N : per core temperature, 1-based
                return "cpu.core" + id.Substring(6) + ".temp";
            }
            if (id.StartsWith("V") && tag == "volt" && id.Length > 1) return "volt." + id.Substring(1).ToLowerInvariant();
            return null;
        }

        public static SensorType AidaType(string tag)
        {
            switch (tag)
            {
                case "temp": return SensorType.Temperature;
                case "fan": return SensorType.Fan;
                case "volt": return SensorType.Voltage;
                case "cur": return SensorType.Current;
                case "pwr": return SensorType.Power;
                default: return SensorType.Other;
            }
        }

        public static string AidaUnit(string tag, string id)
        {
            switch (tag)
            {
                case "temp": return "°C";
                case "fan": return "RPM";
                case "volt": return "V";
                case "cur": return "A";
                case "pwr": return "W";
            }
            if (id.StartsWith("SCPUCLK") || id.StartsWith("SMEMSPEED") || id.StartsWith("SGPU1CLK")) return "MHz";
            if (id.EndsWith("UTI") || id == "SBATTLVL") return "%";
            if (id.StartsWith("SUSEDMEM") || id.StartsWith("SFREEMEM")) return "MB";
            if (id.EndsWith("DLRATE") || id.EndsWith("ULRATE")) return "KB/s";
            if (id.EndsWith("READSPD") || id.EndsWith("WRITESPD")) return "KB/s";
            return "";
        }
    }
}
