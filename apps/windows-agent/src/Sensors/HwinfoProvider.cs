using System;
using System.Collections.Generic;
using System.IO.MemoryMappedFiles;
using System.Text;
using Excalibur.Core;

namespace Excalibur.Sensors
{
    /// <summary>
    /// Native reader for the HWiNFO64 "Shared Memory Support" block (HWiNFO_SENS_SM2).
    /// Layout is header-driven: element sizes and offsets come from the header, so this keeps
    /// working across HWiNFO minor versions. Verified against the 8.x layout
    /// (https://gist.github.com/namazso/0c37be5a53863954c8c8279f66cfb1cc).
    /// </summary>
    public sealed class HwinfoProvider : ISensorProvider
    {
        public string Id { get { return "hwinfo"; } }
        public string Label { get { return "HWiNFO64"; } }

        const uint Magic = 0x53695748; // "HWiS"
        const int HeaderSize = 48;
        const int MaxSensorCount = 4096;
        const int MaxEntryCount = 65536;

        static readonly string[] SmNames = { @"Global\HWiNFO_SENS_SM2", "HWiNFO_SENS_SM2" };

        DateTime _lastProbe = DateTime.MinValue;
        ProviderStatus _lastStatus;

        public ProviderStatus Probe()
        {
            if (DateTime.UtcNow - _lastProbe < TimeSpan.FromSeconds(3) && _lastStatus != null) return _lastStatus;
            _lastProbe = DateTime.UtcNow;

            var sensors = new List<Sensor>();
            try
            {
                sensors = ReadInternal();
            }
            catch (Exception ex)
            {
                Log.Warn("hwinfo read failed: " + ex.Message);
            }

            _lastStatus = sensors.Count > 0
                ? new ProviderStatus { Id = Id, Label = Label, State = ProviderState.Live, Detail = "shared memory · " + sensors.Count + " 项" }
                : new ProviderStatus
                {
                    Id = Id,
                    Label = Label,
                    State = ProviderState.Absent,
                    Detail = "未运行，或未开启 Sensors → Shared Memory Support",
                };
            return _lastStatus;
        }

        public List<Sensor> Read()
        {
            try { return ReadInternal(); }
            catch (Exception ex)
            {
                Log.Debug("hwinfo read: " + ex.Message);
                return new List<Sensor>();
            }
        }

        List<Sensor> ReadInternal()
        {
            foreach (string name in SmNames)
            {
                try
                {
                    using (var mmf = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read))
                    using (var view = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                    {
                        long capacity = view.Capacity;
                        if (capacity < HeaderSize) continue;
                        var header = new byte[HeaderSize];
                        view.ReadArray(0, header, 0, HeaderSize);
                        if (BitConverter.ToUInt32(header, 0) != Magic) continue;

                        uint sensorOff = BitConverter.ToUInt32(header, 0x14);
                        uint sensorSize = BitConverter.ToUInt32(header, 0x18);
                        uint sensorCount = BitConverter.ToUInt32(header, 0x1C);
                        uint entryOff = BitConverter.ToUInt32(header, 0x20);
                        uint entrySize = BitConverter.ToUInt32(header, 0x24);
                        uint entryCount = BitConverter.ToUInt32(header, 0x28);

                        if (sensorSize < 264 || entrySize < 316) continue;
                        if (sensorCount > MaxSensorCount || entryCount > MaxEntryCount) continue;
                        if (sensorOff < HeaderSize || entryOff < HeaderSize) continue;
                        long sensorEnd = (long)sensorOff + (long)sensorCount * sensorSize;
                        long entryEnd = (long)entryOff + (long)entryCount * entrySize;
                        if (sensorEnd > capacity || entryEnd > capacity) continue;

                        var names = new string[sensorCount];
                        var sensorNames = new byte[sensorCount * sensorSize];
                        if (sensorNames.Length > 0) view.ReadArray((long)sensorOff, sensorNames, 0, sensorNames.Length);
                        for (int i = 0; i < sensorCount; i++)
                        {
                            int b = (int)(i * sensorSize);
                            string user = ReadCString(sensorNames, b + 136, 128);
                            string orig = ReadCString(sensorNames, b + 8, 128);
                            names[i] = string.IsNullOrWhiteSpace(user) ? orig : user;
                        }

                        var entries = new byte[entryCount * entrySize];
                        if (entries.Length > 0) view.ReadArray((long)entryOff, entries, 0, entries.Length);
                        var result = new List<Sensor>((int)entryCount);
                        for (int i = 0; i < entryCount; i++)
                        {
                            int b = (int)(i * entrySize);
                            uint type = BitConverter.ToUInt32(entries, b);
                            uint sensorIdx = BitConverter.ToUInt32(entries, b + 4);
                            string readingOrig = ReadCString(entries, b + 12, 128);
                            string readingUser = ReadCString(entries, b + 140, 128);
                            string unit = ReadCString(entries, b + 268, 16);
                            double value = BitConverter.ToDouble(entries, b + 284);
                            double min = BitConverter.ToDouble(entries, b + 292);
                            double max = BitConverter.ToDouble(entries, b + 300);
                            double avg = BitConverter.ToDouble(entries, b + 308);

                            string sensorName = sensorIdx < sensorCount ? names[sensorIdx] : "sensor_" + sensorIdx;
                            string reading = string.IsNullOrWhiteSpace(readingUser) ? readingOrig : readingUser;
                            var st = MapType(type);
                            var s = new Sensor
                            {
                                Id = "hw:" + sensorName + "/" + reading,
                                Provider = "hwinfo",
                                Key = InferKey(sensorName, reading, st),
                                Group = InferGroup(sensorName),
                                Name = reading + (string.IsNullOrEmpty(sensorName) ? "" : " · " + sensorName),
                                Type = st,
                                Unit = unit,
                                Value = value,
                                Min = min,
                                Max = max,
                                Avg = avg,
                            };
                            result.Add(s);
                        }
                        return result;
                    }
                }
                catch (Exception) { }
            }
            return new List<Sensor>();
        }

        /// <summary>
        /// HWiNFO 的标签编码随语言版本变化（英文版 ANSI/UTF-8、中文版 UTF-16LE）。
        /// 两种都解一遍，按「中日文字符数 - 乱码数」打分，取高分的那种。
        /// </summary>
        static string ReadCString(byte[] buf, int offset, int length)
        {
            if (offset >= buf.Length) return "";
            int limit = Math.Min(buf.Length, offset + length);
            if (limit - offset < 2) return "";

            // UTF-8 / ANSI：到第一个 0 结束
            int a = offset;
            while (a < limit && buf[a] != 0) a++;
            int blen = a - offset;
            string utf8;
            try { utf8 = new UTF8Encoding(false, true).GetString(buf, offset, blen); }
            catch { utf8 = null; }

            // 中文版 HWiNFO 的标签是系统 ANSI 代码页（简中 = GBK/936）编码
            string ansi;
            try { ansi = Encoding.GetEncoding(936).GetString(buf, offset, blen); }
            catch { ansi = Encoding.GetEncoding(1252).GetString(buf, offset, blen); }
            if (utf8 != null && Score(utf8) > Score(ansi)) ansi = utf8;

            // UTF-16LE：到双 0 结束
            int w = offset;
            while (w + 1 < limit && !(buf[w] == 0 && buf[w + 1] == 0)) w += 2;
            string wide;
            try { wide = Encoding.Unicode.GetString(buf, offset, Math.Max(0, w - offset)); }
            catch { wide = ansi; }

            string best = Score(wide) > Score(ansi) ? wide : ansi;
            return Util.CleanName(best.Replace("\0", "").Trim());
        }

        static int Score(string s)
        {
            if (string.IsNullOrEmpty(s)) return -1000;
            int score = 0;
            foreach (char c in s)
            {
                if (c >= 0x4E00 && c <= 0x9FFF) score += 3;          // CJK
                else if (c >= 0x3040 && c <= 0x30FF) score += 3;      // kana
                else if (c >= 0x20 && c <= 0x7E) score += 1;          // ASCII printable
                else if (c == 0xFFFD) score -= 8;                     // replacement char
                else if (c < 0x20) score -= 4;                        // control
            }
            return score;
        }

        static SensorType MapType(uint t)
        {
            switch (t)
            {
                case 1: return SensorType.Temperature;
                case 2: return SensorType.Voltage;
                case 3: return SensorType.Fan;
                case 4: return SensorType.Current;
                case 5: return SensorType.Power;
                case 6: return SensorType.Clock;
                case 7: return SensorType.Usage;
                default: return SensorType.Other;
            }
        }

        static string InferGroup(string sensor)
        {
            string s = sensor.ToLowerInvariant();
            if (s.Contains("cpu")) return "CPU";
            if (s.Contains("gpu")) return "GPU";
            if (s.Contains("memory") || s.Contains("dimm")) return "Memory";
            if (s.Contains("drive") || s.Contains("ssd") || s.Contains("hdd")) return "Storage";
            if (s.Contains("motherboard") || s.Contains("chipset") || s.Contains("vrm")) return "Mainboard";
            if (s.Contains("network") || s.Contains("nic")) return "Network";
            return "System";
        }

        static string InferKey(string sensor, string reading, SensorType type)
        {
            string s = sensor.ToLowerInvariant();
            string r = reading.ToLowerInvariant();

            if (s.Contains("cpu"))
            {
                if (type == SensorType.Temperature)
                {
                    if (r.Contains("package") || r == "cpu") return "cpu.temp";
                    if (r.StartsWith("core ") && r.Contains("temp")) return null; // covered by catalogue
                    if (r.Contains("core max") || r.Contains("core average")) return null;
                }
                if (type == SensorType.Usage && (r.Contains("total cpu usage") || r.Contains("cpu total"))) return "cpu.load";
                if (type == SensorType.Clock && (r.Contains("core clocks") || r.Contains("cpu clock"))) return "cpu.clock";
                if (type == SensorType.Power && r.Contains("package")) return "cpu.power";
                if (type == SensorType.Voltage && (r.Contains("vcore") || r.Contains("cpu core"))) return "cpu.voltage";
            }
            if (s.Contains("gpu"))
            {
                if (type == SensorType.Temperature)
                {
                    if (r.Contains("hot spot") || r.Contains("hotspot")) return "gpu.temp.hotspot";
                    if (r.Contains("memory junction") || r.Contains("vram")) return "gpu.temp.mem";
                    if (r.Contains("gpu") || r.Contains("core")) return "gpu.temp";
                }
                if (type == SensorType.Usage && (r.Contains("core load") || r.Contains("utilization") || r.Contains("gpu load"))) return "gpu.load";
                if (type == SensorType.Clock && (r.Contains("core clock") || r.Contains("gpu clock"))) return "gpu.clock";
                if (type == SensorType.Power && r.Contains("gpu power")) return "gpu.power";
                if (type == SensorType.Fan && r.Contains("fan")) return "gpu.fan";
            }
            if (s.Contains("memory"))
            {
                if (r.Contains("used") && type == SensorType.Other) return "mem.used";
                if (r.Contains("clock") && type == SensorType.Clock) return "mem.speed";
            }
            if ((s.Contains("drive") || s.Contains("ssd")) && type == SensorType.Temperature) return "disk.temp";
            if ((r.Contains("framerate") || r.Contains("fps")) && type == SensorType.Other) return "game.fps";

            // HWiNFO 中文版（以中文版为准）：按中文标签匹配，覆盖常见的温度/风扇/功耗/频率/帧率
            string both = (sensor + " " + reading).ToLowerInvariant();
            if (type == SensorType.Temperature)
            {
                if (both.Contains("热点") || both.Contains("hotspot")) return "gpu.hotspot";
                if (both.Contains("显存") || both.Contains("vram")) return "gpu.memtemp";
                if (both.Contains("硬盘") || both.Contains("固态") || both.Contains("磁盘")) return "disk.temp";
                if (both.Contains("主板") || both.Contains("芯片组")) return "mb.temp";
                if (both.Contains("cpu") || both.Contains("处理器")) return "cpu.temp";
                if (both.Contains("gpu") || both.Contains("显卡")) return "gpu.temp";
            }
            if (type == SensorType.Fan)
            {
                if (both.Contains("gpu") || both.Contains("显卡")) return "gpu.fan";
                return "cpu.fan";
            }
            if (type == SensorType.Power)
            {
                if (both.Contains("封装") || both.Contains("package") || both.Contains("cpu") || both.Contains("处理器")) return "cpu.power";
                if (both.Contains("gpu") || both.Contains("显卡") || both.Contains("board power")) return "gpu.power";
            }
            if (type == SensorType.Clock)
            {
                if (both.Contains("gpu") || both.Contains("显卡")) return "gpu.clock";
                return "cpu.clock";
            }
            if (both.Contains("电压") && (both.Contains("cpu") || both.Contains("处理器"))) return "cpu.voltage";
            if ((both.Contains("帧率") || both.Contains("每秒帧")) && type == SensorType.Other) return "game.fps";
            if (both.Contains("内存") && both.Contains("可用")) return "memory.available";
            return null;
        }
    }
}
