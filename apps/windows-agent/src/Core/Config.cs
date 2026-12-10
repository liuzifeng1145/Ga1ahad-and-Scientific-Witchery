using System.Linq;
using System;
using System.Collections.Generic;
using System.IO;

namespace GASW.Core
{
    public sealed class ThresholdSetting
    {
        public string Key = "cpu.temp";
        public double Warn = 85;
        public double Crit = 95;

        public Dictionary<string, object> ToJson() => Json.O("key", Key, "warn", Warn, "crit", Crit);

        public static ThresholdSetting FromJson(Dictionary<string, object> o) => new ThresholdSetting
        {
            Key = Json.Str(o, "key", "cpu.temp"),
            Warn = Json.Num(o, "warn", 85),
            Crit = Json.Num(o, "crit", 95),
        };
    }

    public sealed class QuickLaunchItem
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Name = "";
        public string Path = "";
        public Dictionary<string, object> ToJson() => Json.O("id", Id, "name", Name, "path", Path);
        public static QuickLaunchItem FromJson(Dictionary<string, object> o) => new QuickLaunchItem
        {
            Id = Json.Str(o, "id", Guid.NewGuid().ToString("N")),
            Name = Json.Str(o, "name", ""),
            Path = Json.Str(o, "path", ""),
        };
    }

    public sealed class Config
    {
        public const string DefaultRelay = "https://relay.liuzifeng.top";
        public string DeviceName = "";
        public int HttpPort = 8900;
        public string RelayUrl = DefaultRelay;
        public string RelayDeviceId = "";
        public string RelayDeviceToken = "";
        public string RelayAccountName = "";
        public string RelayAccountEmail = "";
        public string RelayAccountToken = "";
        public string RemoteDeviceCode = "";
        public string RemoteAccessPin = "";
        public bool AutoStart = true;
        public bool Notifications = true;
        public int SampleMs = 1000;
        /// <summary>auto | aida64 | hwinfo | native — 传感器数据源优先级</summary>
        public string SourcePreference = "auto";
        public string Language = "zh";
        public string BackgroundImage = "";  // 自定义背景图（相对 runtime 目录）
        public string CustomFont = "";       // 自定义控制台字体（DataDir 下的文件名）
        public bool QuietEnabled = false;   // 0.3.1 静默时段音量上限（默认关闭，能力页可开）
        public List<QuickLaunchItem> QuickLaunch = new List<QuickLaunchItem>();
        public string QuietChannel = "agent"; // agent | task
        public int QuietStart = 0;
        public int QuietEnd = 6;
        public int QuietMax = 50;
        public string FanCurve = "30:30,35:40,40:45,45:55,50:65,55:75,60:90,65:100";
        public int WindowWidth = 1320;
        public int WindowHeight = 860;
        public List<ThresholdSetting> Thresholds = new List<ThresholdSetting>();

        static string _dataDir;

        /// <summary>
        /// Writable data directory: GASW_DATA_DIR → %LOCALAPPDATA%\GASW → portable
        /// &lt;exe&gt;\data → %TEMP%\GASW. The fallbacks keep the agent usable in sandboxes,
        /// locked-down profiles and portable (USB) installs instead of crashing at startup.
        /// </summary>
        public static string DataDir
        {
            get
            {
                if (_dataDir != null) return _dataDir;
                string custom = Environment.GetEnvironmentVariable("GASW_DATA_DIR");
                var candidates = new List<string>();
                if (!string.IsNullOrWhiteSpace(custom)) candidates.Add(custom);
                candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GASW"));
                candidates.Add(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data"));
                candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GASW"));
                candidates.Add(Path.Combine(Path.GetTempPath(), "GASW"));

                foreach (string candidate in candidates)
                {
                    try
                    {
                        Directory.CreateDirectory(candidate);
                        string probe = Path.Combine(candidate, ".write-test");
                        File.WriteAllText(probe, "ok");
                        File.Delete(probe);
                        _dataDir = candidate;
                        return candidate;
                    }
                    catch { }
                }
                throw new IOException("no writable data directory (set GASW_DATA_DIR)");
            }
        }

        public static string ConfigPath => Path.Combine(DataDir, "config.json");

        /// <summary>只保留 scheme://host:port：去掉路径、查询、结尾斜杠，缺 scheme 自动补。</summary>
        public static string NormalizeRelayUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return "";
            string s = url.Trim();
            if (!s.StartsWith("http", StringComparison.OrdinalIgnoreCase)) s = "http://" + s;
            Uri uri;
            if (!Uri.TryCreate(s, UriKind.Absolute, out uri)) return s.TrimEnd('/');
            string host = uri.Host;
            bool local = host == "localhost" || host == "127.0.0.1" || System.Net.IPAddress.TryParse(host, out _);
            string scheme = local ? "http" : uri.Scheme;
            return uri.IsDefaultPort ? scheme + "://" + host : scheme + "://" + host + ":" + uri.Port;
        }

        public static Config Load()
        {
            var cfg = new Config();
            try
            {
                string text = Util.ReadOrNull(ConfigPath);
                if (!string.IsNullOrEmpty(text))
                {
                    var root = Json.ParseObject(text);
                    if (root != null)
                    {
                        cfg.DeviceName = Json.Str(root, "deviceName", cfg.DeviceName);
                        cfg.SourcePreference = Json.Str(root, "sourcePreference", cfg.SourcePreference);
                        cfg.HttpPort = (int)Json.Num(root, "httpPort", cfg.HttpPort);
                        cfg.RelayUrl = NormalizeRelayUrl(Json.Str(root, "relayUrl", cfg.RelayUrl));
                        cfg.RelayDeviceId = Json.Str(root, "relayDeviceId", cfg.RelayDeviceId);
                        cfg.RelayDeviceToken = Json.Str(root, "relayDeviceToken", cfg.RelayDeviceToken);
                        cfg.RelayAccountName = Json.Str(root, "relayAccountName", cfg.RelayAccountName);
                        cfg.RelayAccountEmail = Json.Str(root, "relayAccountEmail", cfg.RelayAccountEmail);
                        cfg.RelayAccountToken = Json.Str(root, "relayAccountToken", cfg.RelayAccountToken);
                        cfg.RemoteDeviceCode = Json.Str(root, "remoteDeviceCode", cfg.RemoteDeviceCode);
                        cfg.RemoteAccessPin = Json.Str(root, "remoteAccessPin", cfg.RemoteAccessPin);
                        cfg.AutoStart = Json.Bool(root, "autoStart", cfg.AutoStart);
                        cfg.Notifications = Json.Bool(root, "notifications", cfg.Notifications);
                        cfg.SampleMs = (int)Json.Num(root, "sampleMs", cfg.SampleMs);
                        cfg.Language = Json.Str(root, "language", cfg.Language);
                        cfg.FanCurve = Json.Str(root, "fanCurve", cfg.FanCurve);
            cfg.BackgroundImage = Json.Str(root, "backgroundImage", cfg.BackgroundImage);
            cfg.CustomFont = Json.Str(root, "customFont", cfg.CustomFont);
            cfg.QuietEnabled = Json.Bool(root, "quietEnabled", cfg.QuietEnabled);
            cfg.QuickLaunch = new List<QuickLaunchItem>();
            if (root.ContainsKey("quickLaunch") && root["quickLaunch"] is System.Collections.IEnumerable)
            {
                foreach (var raw in (System.Collections.IEnumerable)root["quickLaunch"])
                {
                    var item = raw as Dictionary<string, object>;
                    if (item != null) cfg.QuickLaunch.Add(QuickLaunchItem.FromJson(item));
                }
            }
            cfg.QuietChannel = Json.Str(root, "quietChannel", cfg.QuietChannel);
            cfg.QuietStart = (int)Json.Num(root, "quietStart", cfg.QuietStart);
            cfg.QuietEnd = (int)Json.Num(root, "quietEnd", cfg.QuietEnd);
            cfg.QuietMax = (int)Json.Num(root, "quietMax", cfg.QuietMax);
                        cfg.WindowWidth = (int)Json.Num(root, "windowWidth", cfg.WindowWidth);
                        cfg.WindowHeight = (int)Json.Num(root, "windowHeight", cfg.WindowHeight);
                        var th = Json.Arr(root, "thresholds");
                        if (th != null)
                        {
                            cfg.Thresholds.Clear();
                            foreach (var item in th)
                            {
                                var dict = item as Dictionary<string, object>;
                                if (dict != null) cfg.Thresholds.Add(ThresholdSetting.FromJson(dict));
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warn("config load failed, using defaults: " + ex.Message);
            }

            // Old 0.1-alpha builds persisted the local dev relay (127.0.0.1:8787)
            // and then reused it after the rebrand. That address only works on the
            // dev machine and its tokens do not match the public relay, so migrate
            // it once and force a clean sign-in.
            bool relayMigrated = false;
            try
            {
                if (string.IsNullOrEmpty(cfg.RelayUrl))
                {
                    cfg.RelayUrl = DefaultRelay;
                    relayMigrated = true;
                }
                else
                {
                    Uri relayUri;
                    if (Uri.TryCreate(cfg.RelayUrl, UriKind.Absolute, out relayUri))
                    {
                        bool loopback = relayUri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                            || relayUri.Host == "127.0.0.1"
                            || relayUri.Host == "::1";
                        if (loopback)
                        {
                            cfg.RelayUrl = DefaultRelay;
                            cfg.RelayDeviceId = "";
                            cfg.RelayDeviceToken = "";
                            cfg.RelayAccountName = "";
                            cfg.RelayAccountEmail = "";
                            cfg.RelayAccountToken = "";
                            cfg.RemoteDeviceCode = "";
                            cfg.RemoteAccessPin = "";
                            relayMigrated = true;
                            Log.Info("config: migrated legacy relay address to " + DefaultRelay);
                        }
                    }
                }
            }
            catch { }
            if (relayMigrated)
            {
                try { cfg.Save(); } catch { }
            }

            if (cfg.Thresholds.Count == 0)
            {
                cfg.Thresholds.Add(new ThresholdSetting { Key = "cpu.temp", Warn = 85, Crit = 95 });
                cfg.Thresholds.Add(new ThresholdSetting { Key = "gpu.temp", Warn = 90, Crit = 100 });
            }
            // GPU warnings use the core temperature (not hotspot) and only fire
            // above 90 °C. Migrate the old 83/90 defaults once.
            foreach (var t in cfg.Thresholds)
            {
                if (t.Key == "gpu.temp" && t.Warn <= 83 && t.Crit <= 90)
                {
                    t.Warn = 90;
                    t.Crit = 100;
                }
            }
            if (cfg.SampleMs < 200) cfg.SampleMs = 200;
            if (cfg.SampleMs > 10000) cfg.SampleMs = 10000;
            if (cfg.HttpPort < 1024 || cfg.HttpPort > 65535) cfg.HttpPort = 8900;
            return cfg;
        }

        public void Save()
        {
            var o = Json.O(
                "deviceName", DeviceName,
                "sourcePreference", SourcePreference,
                "httpPort", HttpPort,
                "relayUrl", RelayUrl,
                "relayDeviceId", RelayDeviceId,
                "relayDeviceToken", RelayDeviceToken,
                "relayAccountName", RelayAccountName,
                "relayAccountEmail", RelayAccountEmail,
                "relayAccountToken", RelayAccountToken,
                "remoteDeviceCode", RemoteDeviceCode,
                "remoteAccessPin", RemoteAccessPin,
                "autoStart", AutoStart,
                "notifications", Notifications,
                "sampleMs", SampleMs,
                "language", Language,
                "fanCurve", FanCurve,
                "windowWidth", WindowWidth,
                "windowHeight", WindowHeight,
                "backgroundImage", BackgroundImage,
                "customFont", CustomFont,
                "quietEnabled", QuietEnabled,
                "quietChannel", QuietChannel,
                "quietStart", QuietStart,
                "quietEnd", QuietEnd,
                "quietMax", QuietMax);
            var list = new List<object>();
            foreach (var t in Thresholds) list.Add(t.ToJson());
            o["thresholds"] = list;
            var shortcuts = new List<object>();
            foreach (var q in QuickLaunch) shortcuts.Add(q.ToJson());
            o["quickLaunch"] = shortcuts;
            try { Util.AtomicWrite(ConfigPath, Json.Write(o)); }
            catch (Exception ex) { Log.Error("config save failed", ex); }
        }

        public double ThresholdWarn(string key)
        {
            foreach (var t in Thresholds) if (t.Key == key) return t.Warn;
            return 100;
        }

        public double ThresholdCrit(string key)
        {
            foreach (var t in Thresholds) if (t.Key == key) return t.Crit;
            return 110;
        }
    }
}
