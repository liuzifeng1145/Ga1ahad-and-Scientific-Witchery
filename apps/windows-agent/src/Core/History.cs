using System;
using System.Collections.Generic;
using System.IO;

namespace GASW.Core
{
    public struct HistorySample
    {
        public double T;
        public float Cpu, Gpu, MemUsed, MemPct, Temp, TempCpu, TempGpu, Down, Up;
    }

    /// <summary>
    /// 24 h of history in a fixed ring, sampled at a fixed 1 Hz regardless of the
    /// telemetry interval. Downsampled on demand for charts.
    /// </summary>
    public sealed class History
    {
        public const int Capacity = 86400;       // 24 h @ 1 Hz
        public const double SampleSeconds = 1.0; // 历史采样标准：每 1 秒一个点
        public const int MaxWindowSeconds = 86400; // 历史时间轴上限：24 h
        public const int HistoryStepSec = 5;       // 基础步长；6 h / 24 h 窗口按点数上限自动抬升

        readonly HistorySample[] _buf = new HistorySample[Capacity];
        readonly object _gate = new object();
        int _head, _count;
        double _lastT = double.MinValue;
        string _persistPath;
        double _lastPersist;
        const int PersistVersion = 1;
        const double PersistEverySec = 10.0;

        /// <summary>Attach disk persistence and restore the last 24 h ring, so restarts/upgrades keep 1 h / 6 h / 24 h history.</summary>
        public void AttachPersistence(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            lock (_gate)
            {
                _persistPath = path;
                try { LoadLocked(); } catch { }
            }
        }

        void LoadLocked()
        {
            if (_persistPath == null || !File.Exists(_persistPath)) return;
            using (var fs = new FileStream(_persistPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var br = new BinaryReader(fs))
            {
                if (br.ReadInt32() != 0x47534C48 || br.ReadInt32() != PersistVersion) return; // "GSLH"
                int n = br.ReadInt32();
                if (n <= 0 || n > Capacity) return;
                var tmp = new List<HistorySample>(n);
                for (int i = 0; i < n; i++)
                {
                    tmp.Add(new HistorySample
                    {
                        T = br.ReadDouble(), Cpu = br.ReadSingle(), Gpu = br.ReadSingle(), MemUsed = br.ReadSingle(),
                        MemPct = br.ReadSingle(), Temp = br.ReadSingle(), TempCpu = br.ReadSingle(), TempGpu = br.ReadSingle(),
                        Down = br.ReadSingle(), Up = br.ReadSingle(),
                    });
                }
                double cutoff = Util.Now() - MaxWindowSeconds;
                _head = 0; _count = 0; _lastT = double.MinValue;
                foreach (var smp in tmp)
                {
                    if (smp.T < cutoff) continue;
                    if (_lastT != double.MinValue && smp.T - _lastT < SampleSeconds) continue;
                    _lastT = smp.T;
                    _buf[_head] = smp; _head = (_head + 1) % Capacity; if (_count < Capacity) _count++;
                }
                _lastPersist = _lastT;
            }
        }

        void MaybePersistLocked(double now)
        {
            if (_persistPath == null || now - _lastPersist < PersistEverySec) return;
            _lastPersist = now;
            try
            {
                var tmp = _persistPath + ".tmp";
                using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var bw = new BinaryWriter(fs))
                {
                    bw.Write(0x47534C48); bw.Write(PersistVersion); bw.Write(_count);
                    for (int i = 0; i < _count; i++)
                    {
                        var smp = _buf[(_head - _count + i + Capacity * 2) % Capacity];
                        bw.Write(smp.T); bw.Write(smp.Cpu); bw.Write(smp.Gpu); bw.Write(smp.MemUsed); bw.Write(smp.MemPct);
                        bw.Write(smp.Temp); bw.Write(smp.TempCpu); bw.Write(smp.TempGpu); bw.Write(smp.Down); bw.Write(smp.Up);
                    }
                }
                if (File.Exists(_persistPath)) File.Delete(_persistPath);
                File.Move(tmp, _persistPath);
            }
            catch { }
        }

        public int Count { get { lock (_gate) return _count; } }

        /// <summary>Seconds covered by the stored samples (last - first). Used to pick a resolution that matches the real data span.</summary>
        public double SpanSeconds()
        {
            lock (_gate)
            {
                if (_count < 2) return 0;
                var first = _buf[(_head - _count + Capacity * 2) % Capacity];
                var last = _buf[(_head - 1 + Capacity * 2) % Capacity];
                return Math.Max(0, last.T - first.T);
            }
        }

        public void Add(double t, double cpu, double gpu, double memUsed, double memPct,
                        double cpuTemp, double gpuTemp, double down, double up)
        {
            var s = new HistorySample
            {
                T = t,
                Cpu = (float)Clean(cpu),
                Gpu = (float)Clean(gpu),
                MemUsed = (float)Clean(memUsed),
                MemPct = (float)Clean(memPct),
                TempCpu = (float)Clean(cpuTemp),
                TempGpu = (float)Clean(gpuTemp),
                Temp = (float)Clean(cpuTemp), // 旧字段保持 = CPU 温度
                Down = (float)Clean(down),
                Up = (float)Clean(up),
            };
            lock (_gate)
            {
                // 固定 1 Hz：采样间隔设成 500 ms 时也不会写出双倍的点
                if (_lastT != double.MinValue && t - _lastT < SampleSeconds) return;
                _lastT = t;

                _buf[_head] = s;
                _head = (_head + 1) % Capacity;
                if (_count < Capacity) _count++;
                MaybePersistLocked(t);
            }
        }

        static double Clean(double v) => double.IsNaN(v) || double.IsInfinity(v) ? 0 : v;

        /// <summary>Trailing window of the ring, oldest first.</summary>
        List<HistorySample> TailLocked(double seconds)
        {
            var list = new List<HistorySample>(600);
            if (_count == 0) return list;
            double cutoff = double.MinValue;
            for (int i = 0; i < _count; i++)
            {
                int idx = (_head - 1 - i + Capacity * 2) % Capacity;
                var s = _buf[idx];
                if (cutoff == double.MinValue) cutoff = s.T - seconds;
                if (s.T < cutoff) break;
                list.Add(s);
            }
            list.Reverse();
            return list;
        }

        static readonly string[] SeriesKeys =
        {
            "cpu", "gpu", "mem", "memPct", "temp", "tempCpu", "tempGpu", "netDown", "netUp",
        };

        /// <summary>Supported history windows (1 h / 6 h / 24 h), clamped to the 24 h ring.</summary>
        public static int NormalizeWindow(int seconds)
        {
            if (seconds <= 0) return 3600;
            return seconds > MaxWindowSeconds ? MaxWindowSeconds : seconds;
        }

        /// <summary>
        /// Keep history payloads bounded while preserving the fixed 1 Hz ring:
        /// 1 h → 5 s (~720 pts), 6 h → 20 s (~1080 pts), 24 h → 60 s (1440 pts).
        /// A coarser requested step is honoured; a finer one is raised to the window minimum.
        /// The newest sample is included, so a window can yield one extra leading bucket.
        /// </summary>
        public static int NormalizeStep(int seconds, int step)
        {
            if (seconds <= 0) seconds = 3600;
            int min = seconds <= 3600 ? HistoryStepSec : seconds <= 21600 ? 20 : 60;
            if (step < min) step = min;
            if (step > seconds) step = seconds;
            return step < 1 ? 1 : step;
        }

        /// <summary>Downsample into fixed buckets of <paramref name="stepSec"/>, averaging each bucket.</summary>
        public Dictionary<string, List<object>> Series(int seconds, int stepSec)
        {
            if (stepSec < 1) stepSec = 1;
            var series = new Dictionary<string, List<object>>(StringComparer.Ordinal);
            foreach (var key in SeriesKeys) series[key] = new List<object>();

            List<HistorySample> samples;
            lock (_gate) samples = TailLocked(seconds);

            if (samples.Count > 0)
            {
                double bucketStart = Math.Floor(samples[0].T / stepSec) * stepSec;
                int n = 0;
                var sums = new double[SeriesKeys.Length];
                foreach (var s in samples)
                {
                    while (s.T >= bucketStart + stepSec)
                    {
                        Emit(series, n, sums);
                        n = 0;
                        Array.Clear(sums, 0, sums.Length);
                        bucketStart += stepSec;
                    }
                    n++;
                    sums[0] += s.Cpu;
                    sums[1] += s.Gpu;
                    sums[2] += s.MemUsed;
                    sums[3] += s.MemPct;
                    sums[4] += s.Temp;    // 旧 temp 键 = CPU 温度
                    sums[5] += s.TempCpu;
                    sums[6] += s.TempGpu;
                    sums[7] += s.Down;
                    sums[8] += s.Up;
                }
                if (n > 0) Emit(series, n, sums);
            }

            return series;
        }

        static void Emit(Dictionary<string, List<object>> series, int n, double[] sums)
        {
            if (n == 0) return;
            series["cpu"].Add(Math.Round(sums[0] / n, 1));
            series["gpu"].Add(Math.Round(sums[1] / n, 1));
            series["mem"].Add(Math.Round(sums[2] / n, 1));
            series["memPct"].Add(Math.Round(sums[3] / n, 1));
            series["temp"].Add(Math.Round(sums[4] / n, 1));
            series["tempCpu"].Add(Math.Round(sums[5] / n, 1));
            series["tempGpu"].Add(Math.Round(sums[6] / n, 1));
            series["netDown"].Add(Math.Round(sums[7] / n, 0));
            series["netUp"].Add(Math.Round(sums[8] / n, 0));
        }

        /// <summary>Compact trailing window used inside every tick frame.</summary>
        public Dictionary<string, object> Tail(int seconds, int stepSec)
        {
            var series = Series(seconds, stepSec);
            return Json.O(
                "step", stepSec,
                "cpu", series["cpu"],
                "gpu", series["gpu"],
                "mem", series["mem"],
                "memPct", series["memPct"],
                "temp", series["temp"],
                "tempCpu", series["tempCpu"],
                "tempGpu", series["tempGpu"],
                "netDown", series["netDown"],
                "netUp", series["netUp"]);
        }
    }
}
