using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Threading;
using GASW.Core;
using GASW.Capabilities;
using GASW.Sensors;

namespace GASW.Net
{
    public enum RelayState { Offline, Connecting, AwaitingLogin, Live, Error }

    /// <summary>
    /// Keeps the agent linked to an GASW relay so phones can reach it from outside the LAN.
    /// Sign-in uses the OAuth device-code flow, so no browser callback or client secret is needed.
    /// </summary>
    public sealed class RelayClient : IDisposable
    {
        readonly Config _cfg;
        readonly SensorHub _hub;
        readonly CapabilityRegistry _capabilities;
        readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        readonly object _gate = new object();
        Thread _loop;
        volatile bool _stop;
        WsConnection _conn;
        RelayState _state = RelayState.Offline;
        string _detail = "未连接中继";

        string _pendingDeviceCode;
        string _pendingUserCode;
        string _pendingVerificationUri;
        int _pendingInterval = 5;
        DateTime _pendingExpires = DateTime.MinValue;
        string _userToken;
        long _lastPingTicks;

        public RelayClient(Config cfg, SensorHub hub)
        {
            _cfg = cfg;
            _hub = hub;
            _capabilities = new CapabilityRegistry(hub);
            _hub.Tick += OnTick;
            _hub.Alert += OnAlert;
        }

        public RelayState State { get { return _state; } }
        public string Detail { get { return _detail; } }
        public bool Connected { get { var c = _conn; return c != null && c.IsOpen; } }

        public Dictionary<string, object> StatusJson()
        {
            return Json.O(
                "state", _state.ToString().ToLowerInvariant(),
                "detail", _detail,
                "relayUrl", _cfg.RelayUrl,
                "deviceId", _cfg.RelayDeviceId,
                "account", Json.O("name", _cfg.RelayAccountName, "email", _cfg.RelayAccountEmail),
                "linked", !string.IsNullOrEmpty(_cfg.RelayDeviceToken),
                "connected", Connected,
                "pendingCode", _pendingUserCode,
                "pendingUri", _pendingVerificationUri,
                "pendingExpiresIn", _pendingExpires == DateTime.MinValue ? 0 : Math.Max(0, (int)(_pendingExpires - DateTime.UtcNow).TotalSeconds));
        }

        static readonly HttpClient SharedHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };

        /// <summary>
        /// 重启后进行自愈：把上次登录的账户令牌恢复回来，并在缺少设备绑定时补一次 claim。
        /// 之前令牌只存在内存里，重启后 state 永远是 offline（表现为「未连接」）。
        /// </summary>
        void EnsureSession()
        {
            try
            {
                if (string.IsNullOrEmpty(_userToken) && !string.IsNullOrEmpty(_cfg.RelayAccountToken))
                    _userToken = _cfg.RelayAccountToken;
                if (string.IsNullOrEmpty(_userToken)) return;
                if (string.IsNullOrEmpty(_cfg.RelayUrl)) return;
                if (!string.IsNullOrEmpty(_cfg.RelayDeviceToken) && !string.IsNullOrEmpty(_cfg.RelayDeviceId)) return;

                ClaimDevice();
                if (!string.IsNullOrEmpty(_cfg.RelayDeviceToken))
                {
                    _state = RelayState.Live;
                    _detail = "已登录 " + _cfg.RelayAccountName;
                    if (_loop == null || !_loop.IsAlive) Start();
                }
            }
            catch (Exception ex) { Log.Debug("ensure session: " + ex.Message); }
        }

        /// <summary>Relay-local owner account status (the "米家式" zero-registration login).</summary>
        public Dictionary<string, object> LocalStatus()
        {
            EnsureSession();
            try
            {
                if (string.IsNullOrEmpty(_cfg.RelayUrl)) return Json.O("enabled", false, "initialized", false);
                var res = GetJson(_cfg.RelayUrl.TrimEnd('/') + "/api/v1/auth/local/status");
                return Json.O(
                    "enabled", Json.Bool(res, "enabled", true),
                    "initialized", Json.Bool(res, "initialized", false),
                    "name", Json.Str(res, "name", ""));
            }
            catch (Exception ex)
            {
                return Json.O("enabled", false, "initialized", false, "error", ex.Message);
            }
        }

        /// <summary>Create the relay-local owner account (first run only).</summary>
        public Dictionary<string, object> LocalSetup(string name, string passphrase)
        {
            var res = PostJson(_cfg.RelayUrl.TrimEnd('/') + "/api/v1/auth/local/setup",
                Json.O("name", name, "passphrase", passphrase));
            return FinishUserLogin(res);
        }

        /// <summary>Sign in to the existing relay-local account.</summary>
        public Dictionary<string, object> LocalLogin(string name, string passphrase)
        {
            var res = PostJson(_cfg.RelayUrl.TrimEnd('/') + "/api/v1/auth/local/login",
                Json.O("name", name, "passphrase", passphrase));
            return FinishUserLogin(res);
        }

        /// <summary>Persistent remote access: 9-digit device code + user-set (or random) pin.</summary>
        public Dictionary<string, object> RemoteCredentials(string pin)
        {
            if (string.IsNullOrEmpty(_cfg.RelayAccountToken))
                return Json.O("error", "需要先登录账户");
            try
            {
                var res = PostJson(_cfg.RelayUrl.TrimEnd('/') + "/api/v1/remote/credentials",
                    Json.O("pin", pin ?? "", "deviceId", _cfg.RelayDeviceId), _cfg.RelayAccountToken);
                string code = Json.Str(res, "deviceCode", "");
                string access = Json.Str(res, "accessPin", "");
                if (!string.IsNullOrEmpty(code)) { _cfg.RemoteDeviceCode = code; _cfg.RemoteAccessPin = access; _cfg.Save(); }
                return Json.O("deviceCode", code, "accessPin", access,
                    "deviceId", Json.Str(res, "deviceId", ""),
                    "deviceName", Json.Str(res, "deviceName", _cfg.DeviceName));
            }
            catch (Exception ex) { Log.Warn("relay remote credentials failed: " + ex); return Json.O("error", ex.Message); }
        }

        /// <summary>What the UI shows: stored credentials (the relay never returns the pin twice).</summary>
        public Dictionary<string, object> RemoteInfo() => Json.O(
            "deviceCode", _cfg.RemoteDeviceCode,
            "accessPin", _cfg.RemoteAccessPin,
            "deviceId", "",
            "deviceName", _cfg.DeviceName);

        /// <summary>Mint a 6-digit pairing code a phone can use to join this account.</summary>
        public Dictionary<string, object> CreatePairCode()
        {
            if (string.IsNullOrEmpty(_cfg.RelayAccountToken))
                return Json.O("error", "需要先登录本地账户");
            var res = PostJson(_cfg.RelayUrl.TrimEnd('/') + "/api/v1/pair/code", Json.O(), _cfg.RelayAccountToken);
            return Json.O("code", Json.Str(res, "code", ""), "expiresIn", Json.Num(res, "expiresIn", 300));
        }

        Dictionary<string, object> FinishUserLogin(Dictionary<string, object> res)
        {
            _userToken = Json.Str(res, "token");
            var account = Json.Obj(res, "account");
            _cfg.RelayAccountToken = _userToken ?? "";
            _cfg.RelayDeviceToken = _userToken ?? "";  // 兼容旧字段
            _cfg.RelayAccountName = Json.Str(account, "name", "");
            _cfg.RelayAccountEmail = Json.Str(account, "email", "");
            _cfg.Save();
            ClaimDevice();
            _state = RelayState.Live;
            _detail = "已登录 " + _cfg.RelayAccountName;
            if (_loop == null || !_loop.IsAlive) Start();
            return Json.O("status", "ok", "account", Json.O("name", _cfg.RelayAccountName, "email", _cfg.RelayAccountEmail));
        }

        /// <summary>Providers the relay currently offers (Microsoft / QQ / WeChat / demo).</summary>
        public List<object> ListProviders()
        {
            try
            {
                if (string.IsNullOrEmpty(_cfg.RelayUrl)) return new List<object>();
                var res = GetJson(_cfg.RelayUrl.TrimEnd('/') + "/api/v1/providers");
                var list = Json.Arr(res, "providers");
                return list ?? new List<object>();
            }
            catch (Exception ex)
            {
                Log.Debug("relay providers: " + ex.Message);
                return new List<object>();
            }
        }

        /// <summary>Start a browser-based sign-in (QQ / WeChat): returns the URL to open plus a state to poll.</summary>
        public Dictionary<string, object> StartProviderLogin(string provider)
        {
            if (string.IsNullOrEmpty(_cfg.RelayUrl)) throw new InvalidOperationException("请先填写中继地址");
            var res = PostJson(_cfg.RelayUrl.TrimEnd('/') + "/api/v1/auth/start", Json.O("provider", provider));
            return Json.O(
                "state", Json.Str(res, "state", ""),
                "url", Json.Str(res, "url", ""),
                "provider", provider,
                "expiresIn", Json.Num(res, "expiresIn", 600));
        }

        /// <summary>Poll a browser sign-in; on success the device is claimed and the relay link starts.</summary>
        public Dictionary<string, object> PollProviderLogin(string state)
        {
            if (string.IsNullOrEmpty(state)) return Json.O("status", "pending");
            var res = PostJson(_cfg.RelayUrl.TrimEnd('/') + "/api/v1/auth/session", Json.O("state", state));
            string status = Json.Str(res, "status", "pending");
            if (status != "ok") return Json.O("status", status, "message", Json.Str(res, "message", ""));

            _userToken = Json.Str(res, "token");
            var account = Json.Obj(res, "account");
            _cfg.RelayAccountName = Json.Str(account, "name", "");
            _cfg.RelayAccountEmail = Json.Str(account, "email", "");
            _cfg.Save();
            ClaimDevice();
            _state = RelayState.Live;
            _detail = "已登录 " + _cfg.RelayAccountName;
            if (_loop == null || !_loop.IsAlive) Start();
            return Json.O("status", "ok", "account", Json.O("name", _cfg.RelayAccountName, "email", _cfg.RelayAccountEmail));
        }

        Dictionary<string, object> GetJson(string url)
        {
            using (var response = SharedHttp.GetAsync(url).GetAwaiter().GetResult())
            {
                string text = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException("relay HTTP " + (int)response.StatusCode);
                return Json.ParseObject(text) ?? new Dictionary<string, object>();
            }
        }

        public void SetRelayUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            url = Config.NormalizeRelayUrl(url);
            if (string.Equals(url, _cfg.RelayUrl, StringComparison.OrdinalIgnoreCase)) return;

            _cfg.RelayUrl = url;
            // A device token and account session belong to one relay; never carry
            // them across an address change.
            _userToken = "";
            _cfg.RelayAccountToken = "";
            _cfg.RelayAccountName = "";
            _cfg.RelayAccountEmail = "";
            _cfg.RelayDeviceToken = "";
            _cfg.RelayDeviceId = "";
            _cfg.RemoteDeviceCode = "";
            _cfg.RemoteAccessPin = "";
            _cfg.Save();

            var old = _conn;
            _conn = null;
            if (old != null) { try { old.Close(1000, "relay changed"); } catch { } }
            _state = RelayState.AwaitingLogin;
            _detail = "中继地址已更新，请重新登录";
        }

        public void Start()
        {
            if (string.IsNullOrEmpty(_cfg.RelayUrl)) return;
            _loop = new Thread(Loop) { IsBackground = true, Name = "relay-link" };
            _loop.Start();
        }

        public void Dispose()
        {
            _stop = true;
            var c = _conn;
            if (c != null) { try { c.Close(1000, "agent shutdown"); } catch { } }
            _http.Dispose();
        }

        // ---------------------------------------------------------------- login

        public Dictionary<string, object> BeginLogin()
        {
            if (string.IsNullOrEmpty(_cfg.RelayUrl)) throw new InvalidOperationException("请先填写中继地址");
            string url = _cfg.RelayUrl.TrimEnd('/') + "/api/v1/auth/device-code";
            var res = PostJson(url, Json.O());
            string deviceCode = Json.Str(res, "deviceCode");
            if (string.IsNullOrEmpty(deviceCode)) throw new InvalidOperationException("中继未返回 deviceCode");

            _pendingDeviceCode = deviceCode;
            _pendingUserCode = Json.Str(res, "userCode", "");
            _pendingVerificationUri = Json.Str(res, "verificationUri", "");
            _pendingInterval = Math.Max(2, (int)Json.Num(res, "interval", 5));
            _pendingExpires = DateTime.UtcNow.AddSeconds(Json.Num(res, "expiresIn", 900));
            _state = RelayState.AwaitingLogin;
            _detail = "等待 Microsoft 账户授权";

            return Json.O(
                "userCode", _pendingUserCode,
                "verificationUri", _pendingVerificationUri,
                "interval", _pendingInterval,
                "expiresIn", (int)(_pendingExpires - DateTime.UtcNow).TotalSeconds);
        }

        public Dictionary<string, object> PollLogin()
        {
            if (string.IsNullOrEmpty(_pendingDeviceCode)) return Json.O("status", "expired");
            if (DateTime.UtcNow > _pendingExpires) { _pendingDeviceCode = null; _state = RelayState.Offline; _detail = "登录已过期"; return Json.O("status", "expired"); }

            string url = _cfg.RelayUrl.TrimEnd('/') + "/api/v1/auth/poll";
            var res = PostJson(url, Json.O("deviceCode", _pendingDeviceCode));
            string status = Json.Str(res, "status", "pending");
            if (status != "ok") return Json.O("status", status);

            _userToken = Json.Str(res, "token");
            var account = Json.Obj(res, "account");
            _cfg.RelayAccountName = Json.Str(account, "name", "");
            _cfg.RelayAccountEmail = Json.Str(account, "email", "");
            _cfg.Save();
            _detail = "已登录 " + _cfg.RelayAccountName;

            ClaimDevice();
            _pendingDeviceCode = null;
            _pendingUserCode = null;
            Start();
            return Json.O("status", "ok", "account", Json.O("name", _cfg.RelayAccountName, "email", _cfg.RelayAccountEmail));
        }

        void ClaimDevice()
        {
            try
            {
                if (string.IsNullOrEmpty(_userToken)) return;
                string url = _cfg.RelayUrl.TrimEnd('/') + "/api/v1/devices/claim";
                var res = PostJson(url, Json.O("name", _hub.DeviceName, "model", _hub.Native.CpuName), _userToken);
                _cfg.RelayDeviceId = Json.Str(res, "deviceId", _cfg.RelayDeviceId);
                _cfg.RelayDeviceToken = Json.Str(res, "deviceToken", _cfg.RelayDeviceToken);
                _cfg.Save();
                _detail = "设备已绑定";
                Log.Info("relay: device claimed " + _cfg.RelayDeviceId);
            }
            catch (Exception ex)
            {
                string message = ex.Message ?? "";
                if (message.Contains("401") || message.Contains("bad_signature") || message.Contains("unauthorized"))
                {
                    // 旧会话已失效：清掉内存与磁盘上的令牌，回到「需要登录」状态，
                    // 否则界面会一直挂着过期令牌的 401。
                    _userToken = "";
                    _cfg.RelayAccountToken = "";
                    _cfg.RelayDeviceToken = "";
                    _cfg.RelayDeviceId = "";
                    _cfg.RelayAccountName = "";
                    _cfg.RelayAccountEmail = "";
                    _cfg.Save();
                    _state = RelayState.AwaitingLogin;
                    _detail = "登录已失效，请重新登录本地账户";
                    Log.Warn("relay claim: session expired, reset");
                    return;
                }
                _state = RelayState.Error;
                _detail = "设备绑定失败：" + message;
                Log.Error("relay claim", ex);
            }
        }

        public void Disconnect()
        {
            var c = _conn;
            if (c != null) { try { c.Close(1000, "logout"); } catch { } }
            _conn = null;
            _cfg.RelayDeviceToken = "";
            _cfg.RelayDeviceId = "";
            _cfg.Save();
            _state = RelayState.Offline;
            _detail = "已断开中继";
        }

        // ---------------------------------------------------------------- socket

        void Loop()
        {
            int backoff = 2000;
            while (!_stop)
            {
                if (string.IsNullOrEmpty(_cfg.RelayDeviceToken))
                {
                    if (_state != RelayState.AwaitingLogin) _state = RelayState.Offline;
                    Thread.Sleep(2000);
                    continue;
                }
                try
                {
                    _state = RelayState.Connecting;
                    _detail = "正在连接中继…";
                    string wsUrl = ToWs(_cfg.RelayUrl) + "/ws?role=agent";
                    var conn = WsClient.Connect(wsUrl, null, 10000);
                    conn.TextReceived += OnText;
                    conn.Closed += () => { if (ReferenceEquals(_conn, conn)) _state = RelayState.Connecting; };
                    lock (_gate) _conn = conn;
                    conn.Send(Json.Write(Json.O(
                        "type", "auth", "role", "agent", "token", _cfg.RelayDeviceToken,
                        "deviceId", _cfg.RelayDeviceId, "agentVersion", SensorHub.AgentVersion)));
                    _state = RelayState.Live;
                    _detail = "已通过中继在线";
                    backoff = 2000;
                    Log.Info("relay: linked to " + _cfg.RelayUrl);

                    while (!_stop && conn.IsOpen)
                    {
                        if (Environment.TickCount - _lastPingTicks > 20000)
                        {
                            _lastPingTicks = Environment.TickCount;
                            conn.Send(Json.Write(Json.O("type", "ping", "ts", Util.Now())));
                        }
                        Thread.Sleep(1000);
                    }
                }
                catch (Exception ex)
                {
                    _state = RelayState.Error;
                    _detail = "中继连接失败：" + ex.Message;
                    Log.Debug("relay loop: " + ex.Message);
                }

                if (_stop) return;
                _state = RelayState.Connecting;
                _detail = "中继断开，正在重连…";
                Thread.Sleep(backoff);
                backoff = Math.Min(30000, backoff * 2);
            }
        }

        static string ToWs(string httpUrl)
        {
            if (httpUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                return "wss://" + httpUrl.Substring(8);
            if (httpUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                return "ws://" + httpUrl.Substring(7);
            return "wss://" + httpUrl;
        }

        void Send(Dictionary<string, object> payload)
        {
            var conn = _conn;
            if (conn == null || !conn.IsOpen) return;
            try { conn.Send(Json.Write(payload)); }
            catch (Exception ex) { Log.Debug("relay send: " + ex.Message); }
        }

        double _lastRelayTick;

        void OnTick(object sender, TickEventArgs e)
        {
            // Relay links cross the network; keep the control channel responsive by
            // sending telemetry at most once per second (local viewers still get 500 ms ticks).
            double now = Util.Now();
            if (now - _lastRelayTick < 1.0) return;
            _lastRelayTick = now;
            Send(e.Tick);
        }

        void OnAlert(object sender, Dictionary<string, object> alert)
        {
            Send(alert);
        }

        void OnText(string text)
        {
            Dictionary<string, object> msg;
            try { msg = Json.ParseObject(text); }
            catch { return; }
            if (msg == null) return;
            string type = Json.Str(msg, "type");
            string id = Json.Str(msg, "id");

            switch (type)
            {
                case "hello":
                    _state = RelayState.Live;
                    Send(_hub.BuildSnapshot(null));
                    // Push the capability registry as soon as the relay link is live;
                    // the relay caches it so the phone never depends on a slow round trip.
                    try
                    {
                        Send(Json.O(
                            "type", "capabilities",
                            "ok", true,
                            "capabilities", _capabilities.List(),
                            "audit", _capabilities.Audit()));
                    }
                    catch (Exception ex) { Log.Warn("relay capabilities push failed: " + ex.Message); }
                    break;
                case "ping":
                    Send(Json.O("type", "pong", "ts", Json.Num(msg, "ts")));
                    break;
                case "request":
                    string what = Json.Str(msg, "what");
                    if (what == "history")
                    {
                        var payload = _hub.BuildHistory((int)Json.Num(msg, "seconds", 3600), (int)Json.Num(msg, "step", 5));
                        payload["reply"] = id;
                        Send(payload);
                    }
                    else if (what == "snapshot")
                    {
                        var snap = _hub.BuildSnapshot(null);
                        snap["reply"] = id;
                        Send(snap);
                    }
                    else if (what == "processes")
                    {
                        var tick = _hub.BuildTick(null, new Dictionary<string, double>(), new List<Sensor>());
                        Send(Json.O("type", "tick", "reply", id, "processes", tick["processes"], "ts", tick["ts"]));
                    }
                    break;
                case "error":
                    {
                        string code = Json.Str(msg, "code", "?");
                        Log.Warn("relay error: " + code + " " + Json.Str(msg, "message", ""));
                        if (code == "unauthorized")
                        {
                            // The relay rejected the device token (expired, rotated,
                            // or this URL points at a different relay). Stop the
                            // reconnect storm and ask for a clean sign-in.
                            _cfg.RelayDeviceToken = "";
                            _cfg.RelayDeviceId = "";
                            _cfg.RemoteDeviceCode = "";
                            _cfg.RemoteAccessPin = "";
                            _cfg.Save();
                            _state = RelayState.AwaitingLogin;
                            _detail = "设备令牌已失效，请重新登录";
                            var c = _conn;
                            _conn = null;
                            if (c != null) { try { c.Close(1008, "unauthorized"); } catch { } }
                        }
                        break;
                    }
                case "capabilities":
                    try
                    {
                        var capList = _capabilities.List();
                        var capAudit = _capabilities.Audit();
                        Send(Json.O(
                            "type", "capabilities",
                            "reply", id,
                            "ok", true,
                            "capabilities", capList,
                            "audit", capAudit));
                    }
                    catch (Exception ex)
                    {
                        Log.Error("relay capabilities failed: " + ex);
                        Send(Json.O("type", "error", "reply", id, "code", "internal", "message", "capabilities failed"));
                    }
                    break;
                case "invoke":
                    {
                        Dictionary<string, object> capParams = null;
                        if (msg.ContainsKey("params")) capParams = msg["params"] as Dictionary<string, object>;
                        Dictionary<string, object> result = _capabilities.Invoke(Json.Str(msg, "capability", ""), capParams);
                        result["type"] = "invoke";
                        result["reply"] = id;
                        Send(result);
                        break;
                    }
                case "command":
                    bool ok = _hub.HandleCommand(msg);
                    Send(ok
                        ? Json.O("type", "ack", "reply", id, "ok", true)
                        : Json.O("type", "error", "reply", id, "code", "unsupported", "message", "unknown action"));
                    break;
            }
        }

        // ---------------------------------------------------------------- http helpers

        Dictionary<string, object> PostJson(string url, Dictionary<string, object> body, string bearer = null)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Content = new StringContent(Json.Write(body), Encoding.UTF8, "application/json");
            if (!string.IsNullOrEmpty(bearer)) request.Headers.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
            using (var response = _http.SendAsync(request).GetAwaiter().GetResult())
            {
                string text = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException("relay HTTP " + (int)response.StatusCode + ": " + Trim(text));
                return Json.ParseObject(text) ?? new Dictionary<string, object>();
            }
        }

        static string Trim(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return text.Length > 300 ? text.Substring(0, 300) : text;
        }
    }
}
