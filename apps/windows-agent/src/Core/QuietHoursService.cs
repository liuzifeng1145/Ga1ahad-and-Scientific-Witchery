using System;
using System.Threading;

namespace GASW.Core
{
    /// <summary>
    /// 0.3.1 small update: optional quiet-hours master-volume cap. At night the
    /// volume is limited to QuietMax; when the window ends the cap is released
    /// without raising the volume back up.
    /// </summary>
    internal static class QuietHoursService
    {
        static Thread _thread;
        static volatile bool _stop;

        public static void Start(Config cfg)
        {
            _stop = false;
            _thread = new Thread(() => Loop(cfg)) { IsBackground = true, Name = "quiet-hours" };
            _thread.Start();
        }

        public static void Stop() { _stop = true; }

        public static void ApplyOnce(Config cfg) { try { Apply(cfg); } catch { } }

        static bool Inside(DateTime now, int start, int end)
        {
            int h = now.Hour;
            if (start == end) return false;
            if (start < end) return h >= start && h < end;
            return h >= start || h < end;
        }

        static void Apply(Config cfg)
        {
            if (!cfg.QuietEnabled) return;
            if (!Inside(DateTime.Now, cfg.QuietStart, cfg.QuietEnd)) return;
            int cur = VolumeControl.GetPercent();
            if (cur > cfg.QuietMax) { VolumeControl.SetPercent(cfg.QuietMax); Log.Info("quiet-hours: " + cur + "% -> " + cfg.QuietMax + "%"); }
        }

        static void Loop(Config cfg)
        {
            bool capped = false;
            while (!_stop)
            {
                try
                {
                    if (cfg.QuietEnabled)
                    {
                        bool inside = Inside(DateTime.Now, cfg.QuietStart, cfg.QuietEnd);
                        if (inside)
                        {
                            int cur = VolumeControl.GetPercent();
                            if (cur > cfg.QuietMax)
                            {
                                VolumeControl.SetPercent(cfg.QuietMax);
                                Log.Info("quiet-hours: " + cur + "% -> " + cfg.QuietMax + "%");
                            }
                            capped = true;
                        }
                        else if (capped)
                        {
                            capped = false;
                            Log.Info("quiet-hours: release cap, keep " + VolumeControl.GetPercent() + "%");
                        }
                    }
                }
                catch { }
                for (int i = 0; i < 30 && !_stop; i++) Thread.Sleep(1000);
            }
        }
    }
}
