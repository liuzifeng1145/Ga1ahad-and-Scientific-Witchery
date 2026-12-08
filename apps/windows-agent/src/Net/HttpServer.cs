using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using GASW.Core;
using GASW.Sensors;
using GASW.Ui;
using GASW.Capabilities;

namespace GASW.Net
{
    /// <summary>
    /// Tiny HTTP/1.1 + WebSocket endpoint: serves the dashboard, exposes a small JSON API and
    /// pushes ticks to every connected viewer. No HttpListener (no URL ACL pain), no dependencies.
    /// </summary>
    public sealed class HttpServer : IDisposable
    {
        sealed class Viewer
        {
            public WsConnection Conn;
            public int IntervalMs = 1000;
            public DateTime LastTick = DateTime.MinValue;
            public bool Alerts = true;
        }

        readonly Config _cfg;
        readonly SensorHub _hub;
        readonly CapabilityRegistry _capabilities;
        readonly List<Viewer> _viewers = new List<Viewer>();
        readonly object _viewersLock = new object();
        TcpListener _listener;
        Thread _acceptThread;
        volatile bool _running;
        string _pin;
        DateTime _pinRotated = DateTime.MinValue;
        string _webRoot;

        public RelayClient Relay;

        public string Pin
        {
            get
            {
                lock (_viewersLock)
                {
                    if (_pin == null || (DateTime.UtcNow - _pinRotated).TotalMinutes >= 10)
                    {
                        _pin = Util.RandomDigits(4);
                        _pinRotated = DateTime.UtcNow;
                    }
                    return _pin;
                }
            }
        }

        public HttpServer(Config cfg, SensorHub hub)
        {
            _cfg = cfg;
            _hub = hub;
            _capabilities = new CapabilityRegistry(hub);
            _hub.Tick += OnTick;
            _hub.Alert += OnAlert;
        }

        public void Start()
        {
            _webRoot = ResolveWebRoot();
            Exception last = null;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                int port = _cfg.HttpPort + attempt;
                if (port > 65535) break;
                try
                {
                    _listener = new TcpListener(IPAddress.Any, port);
                    _listener.Start(64);
                    if (attempt > 0)
                    {
                        Log.Warn("port " + _cfg.HttpPort + " busy, using " + port);
                        _cfg.HttpPort = port;
                        _cfg.Save();
                    }
                    break;
                }
                catch (Exception ex)
                {
                    last = ex;
                    _listener = null;
                }
            }
            if (_listener == null) throw new InvalidOperationException("cannot bind any port near " + _cfg.HttpPort, last);
            _running = true;
            _acceptThread = new Thread(AcceptLoop) { IsBackground = true, Name = "http-accept" };
            _acceptThread.Start();
            Log.Info("http listening on 0.0.0.0:" + _cfg.HttpPort + " (web root " + _webRoot + ")");
        }

        public void Dispose()
        {
            Log.Info("http server disposing");
            _running = false;
            try { _listener?.Stop(); } catch { }
            lock (_viewersLock)
            {
                foreach (var v in _viewers) { try { v.Conn.Close(1001, "shutdown"); } catch { } }
                _viewers.Clear();
            }
        }

        static string ResolveWebRoot()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string candidate = Path.Combine(baseDir, "web");
            if (Directory.Exists(candidate)) return candidate;
            string dev = Path.GetFullPath(Path.Combine(baseDir, "..", "web"));
            if (Directory.Exists(dev)) return dev;
            return candidate;
        }

        void AcceptLoop()
        {
            Log.Info("accept loop started");
            int accepted = 0;
            while (_running)
            {
                TcpClient client = null;
                try
                {
                    client = _listener.AcceptTcpClient();
                    accepted++;
                    if (accepted <= 5) Log.Info("accepted connection #" + accepted);
                }
                catch (Exception ex)
                {
                    if (!_running) return;
                    Log.Warn("accept failed: " + ex.Message);
                    Thread.Sleep(50);
                    continue;
                }
                var state = client;
                bool queued = ThreadPool.QueueUserWorkItem(_ => HandleClient(state));
                if (!queued)
                {
                    Log.Warn("thread pool rejected the connection");
                    try { state.Close(); } catch { }
                }
            }
        }

        void HandleClient(TcpClient client)
        {
            string remote = "?";
            try
            {
                client.NoDelay = true;
                remote = client.Client.RemoteEndPoint?.ToString() ?? "?";
                var stream = client.GetStream();
                stream.ReadTimeout = 15000;

                var request = ReadRequest(stream);
                Log.Info("request " + (request == null ? "(none)" : request.Method + " " + request.Path));
                if (request == null) { client.Close(); return; }

                bool loopback = IsLoopback(client);

                if (request.Path == "/ws")
                {
                    HandleUpgrade(stream, request, loopback, remote);
                    return; // socket ownership moved to the WsConnection
                }

                if (!loopback && !PinMatches(request))
                {
                    WriteJson(stream, 401, Json.O("error", "pin_required", "message", "输入托盘/控制台显示的 4 位 PIN"));
                    client.Close();
                    return;
                }

                Route(stream, request, loopback);
                client.Close();
            }
            catch (Exception ex)
            {
                Log.Debug("http " + remote + ": " + ex.Message);
                try { client.Close(); } catch { }
            }
        }

        static bool IsLoopback(TcpClient client)
        {
            try
            {
                var ep = client.Client.RemoteEndPoint as IPEndPoint;
                return ep != null && IPAddress.IsLoopback(ep.Address);
            }
            catch { return false; }
        }

        bool PinMatches(HttpRequest request)
        {
            string pin = request.Query("pin") ?? request.Header("x-gasw-pin");
            return !string.IsNullOrEmpty(pin) && string.Equals(pin, Pin, StringComparison.Ordinal);
        }

        sealed class HttpRequest
        {
            public string Method = "GET";
            public string Path = "/";
            public string RawQuery = "";
            public string Version = "HTTP/1.1";
            public readonly Dictionary<string, string> Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public string Body = "";
            public string UrlPathPrefix = "";

            public string Query(string key)
            {
                if (string.IsNullOrEmpty(RawQuery)) return null;
                foreach (string part in RawQuery.Split('&'))
                {
                    int eq = part.IndexOf('=');
                    string k = eq < 0 ? part : part.Substring(0, eq);
                    if (!string.Equals(Uri.UnescapeDataString(k), key, StringComparison.OrdinalIgnoreCase)) continue;
                    return eq < 0 ? "" : Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' '));
                }
                return null;
            }

            public string Header(string name)
            {
                string v;
                return Headers.TryGetValue(name, out v) ? v : null;
            }
        }

        static HttpRequest ReadRequest(Stream stream)
        {
            var sb = new StringBuilder();
            var one = new byte[1];
            while (true)
            {
                int n = stream.Read(one, 0, 1);
                if (n <= 0) return null;
                sb.Append((char)one[0]);
                if (sb.Length >= 2 && sb[sb.Length - 1] == '\n' && sb[sb.Length - 2] == '\r') break;
                if (sb.Length > 8192) return null;
            }

            string requestLine = sb.ToString().Trim();
            string[] parts = requestLine.Split(' ');
            if (parts.Length < 2) return null;
            var req = new HttpRequest { Method = parts[0].ToUpperInvariant(), Version = parts.Length > 2 ? parts[2] : "HTTP/1.1" };
            string target = parts[1];
            int q = target.IndexOf('?');
            req.Path = q >= 0 ? target.Substring(0, q) : target;
            req.RawQuery = q >= 0 ? target.Substring(q + 1) : "";
            req.Path = Uri.UnescapeDataString(req.Path);

            while (true)
            {
                string line = ReadLine(stream);
                if (string.IsNullOrEmpty(line)) break;
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                req.Headers[line.Substring(0, colon).Trim()] = line.Substring(colon + 1).Trim();
            }

            int contentLength = 0;
            string cl = req.Header("content-length");
            if (!string.IsNullOrEmpty(cl)) int.TryParse(cl, out contentLength);
            if (contentLength > 0 && contentLength < 1024 * 1024)
            {
                var body = new byte[contentLength];
                int read = 0;
                while (read < contentLength)
                {
                    int n = stream.Read(body, read, contentLength - read);
                    if (n <= 0) break;
                    read += n;
                }
                req.Body = Encoding.UTF8.GetString(body, 0, read);
            }
            return req;
        }

        static string ReadLine(Stream stream)
        {
            var sb = new StringBuilder();
            while (true)
            {
                int b = stream.ReadByte();
                if (b < 0) return sb.Length > 0 ? sb.ToString() : null;
                if (b == '\n') break;
                if (b != '\r') sb.Append((char)b);
            }
            return sb.ToString();
        }

        void HandleUpgrade(Stream stream, HttpRequest request, bool loopback, string remote)
        {
            string key = request.Header("sec-websocket-key");
            if (string.IsNullOrEmpty(key))
            {
                WriteJson(stream, 400, Json.O("error", "bad_request"));
                return;
            }
            if (!loopback && !PinMatches(request))
            {
                WriteJson(stream, 401, Json.O("error", "pin_required", "message", "PIN 错误或已过期"));
                return;
            }

            byte[] response = WsConnection.HandshakeResponse(key);
            stream.Write(response, 0, response.Length);
            stream.Flush();

            var conn = new WsConnection(stream) { Name = "viewer" };
            AddViewer(conn, loopback);
            conn.StartReadLoop();
        }

        void AddViewer(WsConnection conn, bool loopback)
        {
            var viewer = new Viewer { Conn = conn };
            lock (_viewersLock) _viewers.Add(viewer);

            conn.TextReceived += text => OnViewerText(viewer, text);
            conn.Closed += () =>
            {
                lock (_viewersLock) _viewers.Remove(viewer);
                Log.Debug("viewer disconnected (" + _viewers.Count + " left)");
            };

            conn.Send(Json.Write(_hub.BuildHello("direct", loopback ? "none" : "pin")));
            conn.Send(Json.Write(_hub.BuildSnapshot(null)));
            conn.Send(Json.Write(_lastTick ?? Json.O("type", "tick", "seq", 0)));
            Log.Info("viewer connected (" + _viewers.Count + " total)");
        }

        Dictionary<string, object> _lastTick;

        void OnViewerText(Viewer viewer, string text)
        {
            Dictionary<string, object> msg;
            try { msg = Json.ParseObject(text); }
            catch { return; }
            if (msg == null) return;
            string type = Json.Str(msg, "type");
            string id = Json.Str(msg, "id");

            switch (type)
            {
                case "ping":
                    viewer.Conn.Send(Json.Write(Json.O("type", "pong", "reply", id, "ts", Json.Num(msg, "ts"), "serverTs", Util.Now())));
                    break;
                case "subscribe":
                    viewer.IntervalMs = Math.Max(250, (int)Json.Num(msg, "intervalMs", 1000));
                    break;
                case "request":
                    string what = Json.Str(msg, "what");
                    if (what == "history")
                    {
                        int seconds = (int)Json.Num(msg, "seconds", 3600);
                        int step = (int)Json.Num(msg, "step", 5);
                        var payload = _hub.BuildHistory(seconds, step);
                        payload["reply"] = id;
                        viewer.Conn.Send(Json.Write(payload));
                    }
                    else if (what == "snapshot")
                    {
                        var snap = _hub.BuildSnapshot(null);
                        snap["reply"] = id;
                        viewer.Conn.Send(Json.Write(snap));
                    }
                    else if (what == "processes")
                    {
                        var tick = _lastTick;
                        if (tick != null)
                        {
                            var reply = Json.O("type", "tick", "reply", id, "processes", tick["processes"], "ts", tick["ts"]);
                            viewer.Conn.Send(Json.Write(reply));
                        }
                    }
                    else
                    {
                        viewer.Conn.Send(Json.Write(Json.O("type", "error", "reply", id, "code", "bad_request", "message", "unknown what")));
                    }
                    break;
                case "command":
                    {
                        // Old Android builds sent capability requests as command actions.
                        // Keep that working, then fall back to the regular device commands.
                        string commandAction = Json.Str(msg, "action", "");
                        if (commandAction == "capabilities")
                        {
                            viewer.Conn.Send(Json.Write(Json.O(
                                "type", "capabilities",
                                "reply", id,
                                "ok", true,
                                "capabilities", _capabilities.List(),
                                "audit", _capabilities.Audit())));
                            break;
                        }
                        if (commandAction == "invoke")
                        {
                            Dictionary<string, object> legacyParams = null;
                            if (msg.ContainsKey("params")) legacyParams = msg["params"] as Dictionary<string, object>;
                            var legacyResult = _capabilities.Invoke(Json.Str(msg, "id", ""), legacyParams);
                            legacyResult["type"] = "invoke";
                            legacyResult["reply"] = id;
                            viewer.Conn.Send(Json.Write(legacyResult));
                            break;
                        }
                        bool ok = _hub.HandleCommand(msg);
                        viewer.Conn.Send(Json.Write(ok
                            ? Json.O("type", "ack", "reply", id, "ok", true)
                            : Json.O("type", "error", "reply", id, "code", "unsupported", "message", "unknown action")));
                        break;
                    }
                case "capabilities":
                    viewer.Conn.Send(Json.Write(Json.O(
                        "type", "capabilities",
                        "reply", id,
                        "ok", true,
                        "capabilities", _capabilities.List(),
                        "audit", _capabilities.Audit())));
                    break;
                case "invoke":
                    Dictionary<string, object> capParams = null;
                    if (msg.ContainsKey("params")) capParams = msg["params"] as Dictionary<string, object>;
                    string capabilityId = Json.Str(msg, "capability", Json.Str(msg, "id", ""));
                    var invokeResult = _capabilities.Invoke(capabilityId, capParams);
                    invokeResult["type"] = "invoke";
                    invokeResult["id"] = capabilityId;
                    invokeResult["reply"] = id;
                    viewer.Conn.Send(Json.Write(invokeResult));
                    break;
                default:
                    viewer.Conn.Send(Json.Write(Json.O("type", "error", "reply", id, "code", "unsupported", "message", "unknown type")));
                    break;
            }
        }

        void OnTick(object sender, TickEventArgs e)
        {
            _lastTick = e.Tick;
            string snapshotJson = null;
            string tickJson = null;
            lock (_viewersLock)
            {
                if (_viewers.Count == 0) return;
                var now = DateTime.UtcNow;
                foreach (var v in _viewers)
                {
                    if (!v.Conn.IsOpen) continue;
                    if ((now - v.LastTick).TotalMilliseconds < v.IntervalMs) continue;
                    v.LastTick = now;
                    if (e.Snapshot != null)
                    {
                        if (snapshotJson == null) snapshotJson = Json.Write(e.Snapshot);
                        v.Conn.Send(snapshotJson);
                    }
                    if (tickJson == null) tickJson = Json.Write(e.Tick);
                    v.Conn.Send(tickJson);
                }
            }
        }

        void OnAlert(object sender, Dictionary<string, object> alert)
        {
            string json = Json.Write(alert);
            lock (_viewersLock)
            {
                foreach (var v in _viewers) if (v.Alerts) v.Conn.Send(json);
            }
        }

        void Route(Stream stream, HttpRequest req, bool loopback)
        {
            string path = req.Path;
            if (path == "/" || path == "/index.html")
            {
                ServeFile(stream, Path.Combine(_webRoot, "index.html"), "text/html; charset=utf-8");
                return;
            }
            if (path == "/api/update" && req.Method == "GET")
            {
                WriteJson(stream, 200, UpdateService.Check());
                return;
            }

            if (path == "/api/update/install" && req.Method == "POST")
            {
                WriteJson(stream, 200, UpdateService.Install());
                return;
            }

            if (path == "/api/settings" && req.Method == "GET")
            {
                WriteJson(stream, 200, Json.O(
                    "sampleMs", _cfg.SampleMs,
                    "sourcePreference", _cfg.SourcePreference,
                    "lang", _cfg.Language,
                    "autoStart", Autostart.IsEnabled(),
                    "serviceInstalled", ServiceInstaller.IsInstalled(),
                    "serviceRunning", ServiceInstaller.IsRunning(),
                    "httpPort", _cfg.HttpPort,
                    "deviceName", _hub.DeviceName,
                    "fanProfile", _hub.FanProfile,
                    "fanPercent", _hub.FanPercent,
                    "fanManual", _hub.FanManual,
                    "fanCurve", _cfg.FanCurve,
                    "relayUrl", _cfg.RelayUrl,
                    "relayPublic", ReadRelayPublic(),
                    "remoteDeviceCode", _cfg.RemoteDeviceCode,
                    "remoteAccessPin", _cfg.RemoteAccessPin,
                    "afterburnerInstalled", AfterburnerPath() != null,
                    "afterburnerRunning", System.Diagnostics.Process.GetProcessesByName("MSIAfterburner").Length > 0,
                    "customFont", _cfg.CustomFont,
                    "quietEnabled", _cfg.QuietEnabled,
                    "quietStart", _cfg.QuietStart,
                    "quietEnd", _cfg.QuietEnd,
                    "quietMax", _cfg.QuietMax,
                    "background", !string.IsNullOrEmpty(_cfg.BackgroundImage) && System.IO.File.Exists(BackgroundFile())));
                return;
            }
            if (path == "/api/settings" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                double sampleMs = Json.Num(msg, "sampleMs", _cfg.SampleMs);
                if (sampleMs >= 200 && sampleMs <= 10000)
                {
                    _cfg.SampleMs = (int)Math.Round(sampleMs);
                }
                if (msg != null && msg.ContainsKey("quietEnabled")) _cfg.QuietEnabled = Json.Bool(msg, "quietEnabled", _cfg.QuietEnabled);
                if (msg != null && msg.ContainsKey("quietMax")) _cfg.QuietMax = Math.Max(1, Math.Min(100, (int)Json.Num(msg, "quietMax", _cfg.QuietMax)));
                if (msg != null && msg.ContainsKey("autoStart"))
                {
                    bool wanted = Json.Bool(msg, "autoStart", Autostart.IsEnabled());
                    if (wanted != Autostart.IsEnabled()) Autostart.Set(wanted);
                    _cfg.AutoStart = wanted;
                }
                if (msg != null && msg.ContainsKey("lang"))
                {
                    string lang = Json.Str(msg, "lang", _cfg.Language);
                    if (lang == "zh-CN" || lang == "zh-TW" || lang == "zh-HK" || lang == "en" || lang == "ja") _cfg.Language = lang;
                }
                if (msg != null && msg.ContainsKey("sourcePreference"))
                {
                    string pref = Json.Str(msg, "sourcePreference", _cfg.SourcePreference).Trim().ToLowerInvariant();
                    if (pref != "auto" && pref != "aida64" && pref != "hwinfo" && pref != "native") pref = "auto";
                    _cfg.SourcePreference = pref;
                }
                if (msg != null && msg.ContainsKey("deviceName"))
                {
                    string name = Json.Str(msg, "deviceName", "");
                    if (!string.IsNullOrWhiteSpace(name)) _hub.DeviceName = name.Trim();
                }
                _cfg.Save();
                WriteJson(stream, 200, Json.O(
                    "ok", true,
                    "sampleMs", _cfg.SampleMs,
                    "autoStart", Autostart.IsEnabled(),
                    "serviceInstalled", ServiceInstaller.IsInstalled()));
                return;
            }
            // 媒体控制：写 smtc-cmd.txt，由 smtc-bridge.ps1 消费
            // 自定义背景图：GET 读取，POST(base64) 上传，POST(clear) 清除
            if (path == "/api/font" && req.Method == "GET")
            {
                string fontName = _cfg.CustomFont;
                string fontPath = string.IsNullOrWhiteSpace(fontName) ? "" : Path.Combine(Config.DataDir, fontName);
                if (string.IsNullOrWhiteSpace(fontPath) || !File.Exists(fontPath)) { WriteJson(stream, 404, Json.O("error", "none")); return; }
                string ext = Path.GetExtension(fontPath).ToLowerInvariant();
                string type = ext == ".otf" ? "font/otf" : ext == ".woff2" ? "font/woff2" : ext == ".woff" ? "font/woff" : "font/ttf";
                WriteRaw(stream, 200, type, File.ReadAllBytes(fontPath));
                return;
            }
            if (path == "/api/font" && req.Method == "POST")
            {
                var body = SafeParse(req.Body);
                if (body != null && Json.Bool(body, "clear", false))
                {
                    try { if (!string.IsNullOrWhiteSpace(_cfg.CustomFont)) File.Delete(Path.Combine(Config.DataDir, _cfg.CustomFont)); } catch { }
                    _cfg.CustomFont = ""; _cfg.Save();
                    WriteJson(stream, 200, Json.O("ok", true, "has", false));
                    return;
                }
                string dataUrl = body == null ? "" : Json.Str(body, "data", "");
                int comma = dataUrl.IndexOf(",");
                if (comma < 0) { WriteJson(stream, 400, Json.O("ok", false, "error", "bad_data")); return; }
                string header = dataUrl.Substring(0, comma);
                string ext = header.Contains("woff2") ? ".woff2" : header.Contains("woff") ? ".woff" : header.Contains("otf") ? ".otf" : ".ttf";
                byte[] raw;
                try { raw = Convert.FromBase64String(dataUrl.Substring(comma + 1)); } catch { WriteJson(stream, 400, Json.O("ok", false, "error", "bad_font")); return; }
                if (raw.Length > 12 * 1024 * 1024) { WriteJson(stream, 400, Json.O("ok", false, "error", "too_large")); return; }
                string name = "custom-font" + ext;
                File.WriteAllBytes(Path.Combine(Config.DataDir, name), raw);
                _cfg.CustomFont = name; _cfg.Save();
                WriteJson(stream, 200, Json.O("ok", true, "has", true, "file", name));
                return;
            }
            if (path == "/api/background" && req.Method == "GET")
            {
                string bgPath = BackgroundFile();
                if (string.IsNullOrEmpty(bgPath) || !System.IO.File.Exists(bgPath))
                {
                    WriteJson(stream, 404, Json.O("error", "none"));
                    return;
                }
                var bytes = System.IO.File.ReadAllBytes(bgPath);
                string ct = bgPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg";
                WriteRaw(stream, 200, ct, bytes);
                return;
            }
            if (path == "/api/background" && req.Method == "POST")
            {
                var body = SafeParse(req.Body);
                if (body != null && Json.Bool(body, "clear", false))
                {
                    string old = BackgroundFile();
                    try { if (!string.IsNullOrEmpty(old) && System.IO.File.Exists(old)) System.IO.File.Delete(old); } catch { }
                    _cfg.BackgroundImage = "";
                    _cfg.Save();
                    WriteJson(stream, 200, Json.O("ok", true, "has", false));
                    return;
                }
                string dataUrl = body == null ? "" : Json.Str(body, "data", "");
                int comma = dataUrl.IndexOf(',');
                if (comma < 0)
                {
                    WriteJson(stream, 400, Json.O("ok", false, "error", "bad_data"));
                    return;
                }
                string header = dataUrl.Substring(0, comma);
                bool png = header.Contains("image/png");
                byte[] raw = Convert.FromBase64String(dataUrl.Substring(comma + 1));
                if (raw.Length > 12 * 1024 * 1024)
                {
                    WriteJson(stream, 400, Json.O("ok", false, "error", "too_large"));
                    return;
                }
                string target = System.IO.Path.Combine(Config.DataDir, png ? "background.png" : "background.jpg");
                System.IO.File.WriteAllBytes(target, raw);
                _cfg.BackgroundImage = System.IO.Path.GetFileName(target);
                _cfg.Save();
                WriteJson(stream, 200, Json.O("ok", true, "has", true, "file", _cfg.BackgroundImage));
                return;
            }
            if (path == "/api/media/control" && req.Method == "POST")
            {
                var mmsg = SafeParse(req.Body);
                string action = mmsg != null ? Json.Str(mmsg, "action", "").Trim().ToLowerInvariant() : "";
                if (action != "playpause" && action != "next" && action != "prev")
                {
                    WriteJson(stream, 400, Json.O("ok", false, "error", "bad_action"));
                    return;
                }
                try
                {
                    string dir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime");
                    if (!System.IO.Directory.Exists(dir)) dir = AppDomain.CurrentDomain.BaseDirectory;
                    System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "smtc-cmd.txt"), action);
                    WriteJson(stream, 200, Json.O("ok", true, "action", action));
                }
                catch (Exception ex)
                {
                    WriteJson(stream, 500, Json.O("ok", false, "error", ex.Message));
                }
                return;
            }

            // 风扇档位：切换 MSI Afterburner 预设（1–5）
            if (path == "/api/fan" && req.Method == "POST")
            {
                var fmsg = SafeParse(req.Body);
                if (fmsg != null && fmsg.ContainsKey("curve"))
                {
                    bool on = Json.Bool(fmsg, "curve", false);
                    if (fmsg.ContainsKey("points"))
                    {
                        var list = fmsg["points"] as System.Collections.IEnumerable;
                        if (list != null)
                        {
                            var sb = new System.Text.StringBuilder();
                            foreach (var item in list)
                            {
                                var arr = item as System.Collections.IEnumerable;
                                if (arr == null) continue;
                                var vals = new System.Collections.Generic.List<double>();
                                foreach (var v in arr) { double d; if (double.TryParse(v.ToString(), out d)) vals.Add(d); }
                                if (vals.Count < 2) continue;
                                if (sb.Length > 0) sb.Append(',');
                                sb.Append(vals[0].ToString("0")).Append(':').Append(vals[1].ToString("0"));
                            }
                            bool okCurve = sb.Length > 0 && _hub.LoadCurve(sb.ToString());
                            if (okCurve)
                            {
                                _cfg.FanCurve = _hub.CurveSpec;
                                _cfg.Save();
                            }
                            else
                            {
                                WriteJson(stream, 400, Json.O("ok", false, "error", _hub.CurveError ?? "曲线无效"));
                                return;
                            }
                        }
                    }
                    bool onOk = _hub.SetFanCurve(on);
                    WriteJson(stream, onOk ? 200 : 400,
                        onOk ? Json.O("ok", true, "curve", on)
                             : Json.O("ok", false, "error", _hub.CurveError ?? "曲线配置无效"));
                    return;
                }
                if (Json.Bool(fmsg, "auto", false))
                {
                    bool okAuto = _hub.RestoreFanAuto();
                    WriteJson(stream, 200, Json.O("ok", okAuto, "mode", "auto"));
                    return;
                }
                int percent = (int)Json.Num(fmsg, "percent", -1);
                if (percent >= 0)
                {
                    bool okp = _hub.SetFanManual(percent);
                    WriteJson(stream, okp ? 200 : 400, Json.O("ok", okp, "percent", percent,
                        "error", okp ? "" : _hub.FanError));
                    return;
                }
                int profile = (int)Json.Num(fmsg, "profile", 0);
                if (profile < 1 || profile > 5)
                {
                    WriteJson(stream, 400, Json.O("ok", false, "error", "bad_profile"));
                    return;
                }
                bool ok = _hub.SetFanProfile(profile);
                WriteJson(stream, ok ? 200 : 500, Json.O("ok", ok, "profile", profile,
                    "hint", ok ? "已切换" : "未找到 MSI Afterburner 或调用失败"));
                return;
            }

            if (path == "/api/capabilities/audit" && req.Method == "GET")
            {
                WriteJson(stream, 200, Json.O(
                    "ok", true,
                    "audit", _capabilities.Audit(50),
                    "total", _capabilities.AuditTotal()));
                return;
            }

            if (path == "/api/capabilities" && req.Method == "GET")
            {
                WriteJson(stream, 200, Json.O(
                    "ok", true,
                    "capabilities", _capabilities.List(),
                    "audit", _capabilities.Audit()));
                return;
            }

            if (path == "/api/capabilities/invoke" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                string id = msg != null ? Json.Str(msg, "id", "").Trim() : "";
                Dictionary<string, object> p = null;
                if (msg != null && msg.ContainsKey("params"))
                    p = msg["params"] as Dictionary<string, object>;
                var result = _capabilities.Invoke(id, p);
                WriteJson(stream, Json.Bool(result, "ok", false) ? 200 : 400, result);
                return;
            }

            if (path == "/api/games")
            {
                WriteJson(stream, 200, Json.O("games", _hub.Games.Cast<object>().ToList()));
                return;
            }
            if (path == "/api/ping")
            {
                WriteJson(stream, 200, Json.O("ok", true, "device", _hub.DeviceId, "agentVersion", SensorHub.AgentVersion));
                return;
            }
            if (path == "/api/state")
            {
                var state = Json.O(
                    "hello", _hub.BuildHello("direct", loopback ? "none" : "pin"),
                    "snapshot", Json.Parse(Json.Write(_hub.BuildSnapshot(null))),
                    "tick", _lastTick != null ? Json.Parse(Json.Write(_lastTick)) : null,
                    "games", _hub.Games.Cast<object>().ToList());
                WriteJson(stream, 200, state);
                return;
            }
            if (path == "/api/history")
            {
                int seconds = ParseInt(req.Query("seconds"), 3600);
                int step = ParseInt(req.Query("step"), 5);
                WriteJson(stream, 200, _hub.BuildHistory(seconds, step));
                return;
            }
            if (path == "/api/pair")
            {
                var urls = new List<object>();
                try
                {
                    foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                    {
                        if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up) continue;
                        foreach (var addr in ni.GetIPProperties().UnicastAddresses)
                        {
                            if (addr.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                            string ip = addr.Address.ToString();
                            if (ip.StartsWith("127.")) continue;
                            urls.Add("ws://" + ip + ":" + _cfg.HttpPort + "/ws");
                        }
                    }
                }
                catch { }
                WriteJson(stream, 200, Json.O(
                    "pin", Pin,
                    "port", _cfg.HttpPort,
                    "endpoints", urls,
                    "ws", "ws://127.0.0.1:" + _cfg.HttpPort + "/ws",
                    "device", Json.O("id", _hub.DeviceId, "name", _hub.DeviceName)));
                return;
            }
            if (path == "/api/command" && req.Method == "POST")
            {
                Dictionary<string, object> msg = null;
                try { msg = Json.ParseObject(req.Body ?? ""); } catch { }
                bool ok = msg != null && _hub.HandleCommand(msg);
                WriteJson(stream, ok ? 200 : 400, Json.O("ok", ok));
                return;
            }
            if (path == "/api/relay/status")
            {
                WriteJson(stream, 200, Relay != null ? Relay.StatusJson() : Json.O("state", "offline"));
                return;
            }
            if (path == "/api/relay/config" && req.Method == "POST")
            {
                var cfgMsg = SafeParse(req.Body);
                string url = Json.Str(cfgMsg, "url");
                if (!string.IsNullOrEmpty(url) && Relay != null) Relay.SetRelayUrl(url);
                WriteJson(stream, 200, Json.O("ok", true, "relayUrl", _cfg.RelayUrl));
                return;
            }
            if (path == "/api/relay/local/status")
            {
                WriteJson(stream, 200, Relay != null ? Relay.LocalStatus() : Json.O("enabled", false));
                return;
            }
            if (path == "/api/relay/local/setup" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                try { WriteJson(stream, 200, Relay.LocalSetup(Json.Str(msg, "name", ""), Json.Str(msg, "passphrase", ""))); }
                catch (Exception ex) { WriteJson(stream, 400, Json.O("error", ex.Message)); }
                return;
            }
            if (path == "/api/relay/local/login" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                try { WriteJson(stream, 200, Relay.LocalLogin(Json.Str(msg, "name", ""), Json.Str(msg, "passphrase", ""))); }
                catch (Exception ex)
                {
                    string detail = ex.Message ?? "登录失败";
                    if (detail.Contains("401") || detail.Contains("bad_credentials") || detail.Contains("unauthorized"))
                        detail = "账号名或口令不正确（中继：" + _cfg.RelayUrl + "）";
                    WriteJson(stream, 400, Json.O("error", detail));
                }
                return;
            }
            if (path == "/api/relay/remote" && req.Method == "GET")
            {
                WriteJson(stream, 200, Relay != null ? Relay.RemoteInfo() : Json.O());
                return;
            }
            if (path == "/api/relay/remote" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                try { WriteJson(stream, 200, Relay.RemoteCredentials(Json.Str(msg, "pin", ""))); }
                catch (Exception ex)
                {
                    string detail = ex.Message ?? "保存失败";
                    if (detail.Contains("401") || detail.Contains("unauthorized"))
                        detail = "登录已失效，请重新登录本地账户";
                    WriteJson(stream, 400, Json.O("error", detail));
                }
                return;
            }
            if (path == "/api/relay/pair-code" && req.Method == "POST")
            {
                try { WriteJson(stream, 200, Relay.CreatePairCode()); }
                catch (Exception ex) { WriteJson(stream, 400, Json.O("error", ex.Message)); }
                return;
            }
            if (path == "/api/relay/providers")
            {
                var list = Relay != null ? Relay.ListProviders() : new List<object>();
                WriteJson(stream, 200, Json.O("providers", list));
                return;
            }
            if (path == "/api/relay/start" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                string provider = Json.Str(msg, "provider", "");
                try { WriteJson(stream, 200, Relay.StartProviderLogin(provider)); }
                catch (Exception ex) { WriteJson(stream, 400, Json.O("error", ex.Message)); }
                return;
            }
            if (path == "/api/relay/session" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                string state = Json.Str(msg, "state", "");
                try { WriteJson(stream, 200, Relay.PollProviderLogin(state)); }
                catch (Exception ex) { WriteJson(stream, 400, Json.O("error", ex.Message)); }
                return;
            }
            if (path == "/api/relay/login" && req.Method == "POST")
            {
                try { WriteJson(stream, 200, Relay.BeginLogin()); }
                catch (Exception ex) { WriteJson(stream, 400, Json.O("error", ex.Message)); }
                return;
            }
            if (path == "/api/relay/poll" && req.Method == "POST")
            {
                try { WriteJson(stream, 200, Relay.PollLogin()); }
                catch (Exception ex) { WriteJson(stream, 400, Json.O("error", ex.Message)); }
                return;
            }
            if (path == "/api/relay/disconnect" && req.Method == "POST")
            {
                Relay.Disconnect();
                WriteJson(stream, 200, Json.O("ok", true));
                return;
            }
            if (path == "/api/quicklaunch" && req.Method == "GET")
            {
                WriteJson(stream, 200, Json.O("ok", true, "apps", QuickLaunch.List()));
                return;
            }
            if (path == "/api/quicklaunch/add" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                string name = msg != null ? Json.Str(msg, "name", "") : "";
                string target = msg != null ? Json.Str(msg, "path", "") : "";
                string newId; string addError = QuickLaunch.Add(name, target, out newId);
                WriteJson(stream, addError == null ? 200 : 400, addError == null ? Json.O("ok", true, "id", newId) : Json.O("ok", false, "error", addError));
                return;
            }
            if (path == "/api/quicklaunch/remove" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                string id = msg != null ? Json.Str(msg, "id", "") : "";
                string rErr = QuickLaunch.Remove(id);
                WriteJson(stream, rErr == null ? 200 : 400, rErr == null ? Json.O("ok", true) : Json.O("ok", false, "error", rErr));
                return;
            }
            if (path == "/api/quicklaunch/launch" && req.Method == "POST")
            {
                var msg = SafeParse(req.Body);
                string quickId = msg != null ? Json.Str(msg, "id", "").Trim() : "";
                string quickError;
                try { quickError = QuickLaunch.Launch(quickId); }
                catch (Exception ex) { quickError = ex.Message; }
                WriteJson(stream, quickError == null ? 200 : 400,
                    quickError == null ? Json.O("ok", true, "id", quickId) : Json.O("ok", false, "error", quickError));
                return;
            }
            if (path == "/api/source/launch")
            {
                string which = req.Query("app");
                string result = SourceLauncher.Launch(which);
                WriteJson(stream, 200, Json.O("ok", result == null, "detail", result ?? "started"));
                return;
            }

            // static assets
            string relative = path.TrimStart('/');
            if (relative.Contains("..")) { WriteJson(stream, 400, Json.O("error", "bad_path")); return; }
            string file = Path.Combine(_webRoot, relative.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(file))
            {
                if (!Path.HasExtension(relative))
                {
                    ServeFile(stream, Path.Combine(_webRoot, "index.html"), "text/html; charset=utf-8");
                    return;
                }
                WriteJson(stream, 404, Json.O("error", "not_found"));
                return;
            }
            ServeFile(stream, file, ContentType(file));
        }

            static string AfterburnerPath()
            {
                foreach (var c in new[] {
                    @"C:\Program Files (x86)\MSI Afterburner\MSIAfterburner.exe",
                    @"C:\Program Files\MSI Afterburner\MSIAfterburner.exe" })
                {
                    if (System.IO.File.Exists(c)) return c;
                }
                return null;
            }

            static string ReadRelayPublic()
            {
                try
                {
                    string dir = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "runtime");
                    foreach (var d in new[] { dir, AppDomain.CurrentDomain.BaseDirectory })
                    {
                        var f = System.IO.Path.Combine(d, "relay-public.txt");
                        if (System.IO.File.Exists(f))
                        {
                            string v = System.IO.File.ReadAllText(f).Trim();
                            if (v.StartsWith("http")) return v;
                        }
                    }
                }
                catch { }
                return "";
            }

        static Dictionary<string, object> SafeParse(string body)
        {
            try { return Json.ParseObject(body ?? ""); }
            catch { return null; }
        }

        static int ParseInt(string text, int fallback)
        {
            int v;
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : fallback;
        }

        static string ContentType(string file)
        {
            switch (Path.GetExtension(file).ToLowerInvariant())
            {
                case ".html": return "text/html; charset=utf-8";
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "application/javascript; charset=utf-8";
                case ".json": return "application/json; charset=utf-8";
                case ".svg": return "image/svg+xml";
                case ".png": return "image/png";
                case ".jpg":
                case ".jpeg": return "image/jpeg";
                case ".woff2": return "font/woff2";
                case ".ico": return "image/x-icon";
                default: return "application/octet-stream";
            }
        }

        static void ServeFile(Stream stream, string path, string contentType)
        {
            if (!File.Exists(path))
            {
                WriteJson(stream, 404, Json.O("error", "not_found"));
                return;
            }
            byte[] data = File.ReadAllBytes(path);
            var head = new StringBuilder();
            head.Append("HTTP/1.1 200 OK\r\n");
            head.Append("Content-Type: ").Append(contentType).Append("\r\n");
            head.Append("Content-Length: ").Append(data.Length).Append("\r\n");
            head.Append("Cache-Control: no-cache\r\n");
            head.Append("Connection: close\r\n\r\n");
            byte[] header = Encoding.ASCII.GetBytes(head.ToString());
            stream.Write(header, 0, header.Length);
            stream.Write(data, 0, data.Length);
            stream.Flush();
        }

        /// <summary>当前背景图的完整路径（空表示未设置）。</summary>
        string BackgroundFile()
        {
            if (string.IsNullOrWhiteSpace(_cfg.BackgroundImage)) return "";
            return System.IO.Path.Combine(Config.DataDir, _cfg.BackgroundImage);
        }

        void WriteRaw(Stream stream, int code, string contentType, byte[] body)
        {
            var head = System.Text.Encoding.UTF8.GetBytes(
                "HTTP/1.1 " + code + " OK\r\nContent-Type: " + contentType +
                "\r\nContent-Length: " + body.Length + "\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
            stream.Write(head, 0, head.Length);
            stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        static void WriteJson(Stream stream, int status, object payload)
        {
            byte[] body = Encoding.UTF8.GetBytes(Json.Write(payload));
            var head = new StringBuilder();
            head.Append("HTTP/1.1 ").Append(status).Append(" ").Append(StatusText(status)).Append("\r\n");
            head.Append("Content-Type: application/json; charset=utf-8\r\n");
            head.Append("Content-Length: ").Append(body.Length).Append("\r\n");
            head.Append("Access-Control-Allow-Origin: *\r\n");
            head.Append("Connection: close\r\n\r\n");
            byte[] header = Encoding.ASCII.GetBytes(head.ToString());
            stream.Write(header, 0, header.Length);
            stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        static string StatusText(int status)
        {
            switch (status)
            {
                case 200: return "OK";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 404: return "Not Found";
                default: return "OK";
            }
        }
    }

    /// <summary>Opens AIDA64 / HWiNFO so the user can tick "enable shared memory" themselves.</summary>
    public static class SourceLauncher
    {
        public static string Launch(string which)
        {
            try
            {
                string path = null;
                if (which == "aida64")
                {
                    string[] candidates =
                    {
                        @"C:\Program Files\FinalWire\AIDA64 Extreme\aida64.exe",
                        @"C:\Program Files (x86)\FinalWire\AIDA64 Extreme\aida64.exe",
                    };
                    foreach (var c in candidates) if (File.Exists(c)) { path = c; break; }
                }
                else if (which == "hwinfo")
                {
                    string[] candidates =
                    {
                        @"C:\Program Files\HWiNFO64\HWiNFO64.exe",
                        @"C:\Program Files\HWiNFO\HWiNFO64.exe",
                        @"C:\Program Files (x86)\HWiNFO64\HWiNFO64.exe",
                        @"C:\Program Files (x86)\HWiNFO\HWiNFO64.exe",
                    };
                    foreach (var c in candidates) if (File.Exists(c)) { path = c; break; }
                }
                if (path == null) return "not_installed";
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true });
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }
}
