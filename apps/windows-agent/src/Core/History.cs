using System;
using System.Collections.Generic;

namespace Excalibur.Core
{
    public struct HistorySample
    {
        public double T;
        public float Cpu, Gpu, MemUsed, Temp, Down, Up;
    }

    /// <summary>
    /// 24 h of history in a fixed ring, sampled at a fixed 1 Hz regardless of the
    /// telemetry interval. Downsampled on demand for charts.
    /// </summary>
    public sealed class History
    {
        public const int Capacity = 86400;       // 24 h @ 1 Hz
        public const double SampleSeconds = 1.0; // 历史采样标准：每 1 秒一个点

        readonly HistorySample[] _buf = new HistorySample[Capacity];
        readonly object _gate = new object();
        int _head, _count;
        double _lastT = double.MinValue;

        public int Count { get { lock (_gate) return _count; } }

        public void Add(double t, double cpu, double gpu, double memUsed, double temp, double down, double up)
        {
            var s = new HistorySample
            {
                T = t,
                Cpu = (float)Clean(cpu),
                Gpu = (float)Clean(gpu),
                MemUsed = (float)Clean(memUsed),
                Temp = (float)Clean(temp),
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

        /// <summary>Downsample into fixed buckets of <paramref name="stepSec"/>, averaging each bucket.</summary>
        public Dictionary<string, List<object>> Series(int seconds, int stepSec)
        {
            if (stepSec < 1) stepSec = 1;
            var cpu = new List<object>();
            var gpu = new List<object>();
            var mem = new List<object>();
            var temp = new List<object>();
            var down = new List<object>();
            var up = new List<object>();

            List<HistorySample> samples;
            lock (_gate) samples = TailLocked(seconds);

            if (samples.Count > 0)
            {
                double bucketStart = Math.Floor(samples[0].T / stepSec) * stepSec;
                int n = 0;
                double sc = 0, sg = 0, sm = 0, st = 0, sd = 0, su = 0;
                foreach (var s in samples)
                {
                    while (s.T >= bucketStart + stepSec)
                    {
                        Emit(cpu, gpu, mem, temp, down, up, n, sc, sg, sm, st, sd, su);
                        n = 0; sc = sg = sm = st = sd = su = 0;
                        bucketStart += stepSec;
                    }
                    n++;
                    sc += s.Cpu; sg += s.Gpu; sm += s.MemUsed; st += s.Temp; sd += s.Down; su += s.Up;
                }
                if (n > 0) Emit(cpu, gpu, mem, temp, down, up, n, sc, sg, sm, st, sd, su);
            }

            return new Dictionary<string, List<object>>
            {
                { "cpu", cpu }, { "gpu", gpu }, { "mem", mem },
                { "temp", temp }, { "netDown", down }, { "netUp", up },
            };
        }

        static void Emit(List<object> cpu, List<object> gpu, List<object> mem, List<object> temp,
                         List<object> down, List<object> up, int n, double sc, double sg, double sm,
                         double st, double sd, double su)
        {
            if (n == 0) return;
            cpu.Add(Math.Round(sc / n, 1));
            gpu.Add(Math.Round(sg / n, 1));
            mem.Add(Math.Round(sm / n, 1));
            temp.Add(Math.Round(st / n, 1));
            down.Add(Math.Round(sd / n, 0));
            up.Add(Math.Round(su / n, 0));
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
                "temp", series["temp"],
                "netDown", series["netDown"],
                "netUp", series["netUp"]);
        }
    }
}
