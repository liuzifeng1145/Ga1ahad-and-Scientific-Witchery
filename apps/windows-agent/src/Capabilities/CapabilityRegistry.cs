using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using GASW.Core;
using GASW.Sensors;

namespace GASW.Capabilities
{
    /// <summary>
    /// GASW capability registry. A capability is a named, describable, permissioned action
    /// that a scene or automation can invoke later. Only capabilities that actually work in
    /// this build are marked ready; the rest are explicit roadmap entries.
    /// </summary>
    public sealed class CapabilityRegistry
    {
        sealed class Invocation
        {
            public double At;
            public string Id;
            public bool Ok;
            public string Error;
            public Dictionary<string, object> Params;
        }

        readonly SensorHub _hub;
        readonly List<Dictionary<string, object>> _defs = new List<Dictionary<string, object>>();
        readonly List<Invocation> _log = new List<Invocation>();
        readonly object _logLock = new object();
        readonly string _auditPath;
        const int AuditPersistLimit = 200;

        public CapabilityRegistry(SensorHub hub)
        {
            _hub = hub;
            _auditPath = Path.Combine(Config.DataDir, "capability-audit.json");
            Build();
            LoadAudit();
        }

        static Dictionary<string, object> Param(string name, string type, bool required, string desc,
            double? min = null, double? max = null, string[] options = null)
        {
            var d = Json.O(
                "name", name,
                "type", type,
                "required", required,
                "description", desc);
            if (min.HasValue) d["min"] = min.Value;
            if (max.HasValue) d["max"] = max.Value;
            if (options != null) d["options"] = options;
            return d;
        }

        void Add(string id, string name, string group, string description, string state,
            string risk, List<Dictionary<string, object>> parameters, string target = "0.2")
        {
            _defs.Add(Json.O(
                "id", id,
                "name", name,
                "group", group,
                "description", description,
                "state", state,
                "risk", risk,
                "target", target,
                "params", parameters));
        }

        void Build()
        {
            Add("media.transport", "媒体播放控制", "媒体",
                "控制 Windows 当前媒体会话：播放 / 暂停、上一首、下一首。场景可调用它切歌或静音前暂停。",
                "ready", "low", new List<Dictionary<string, object>>
                {
                    Param("action", "enum", true, "playpause | next | prev", null, null,
                        new[] { "playpause", "next", "prev" })
                });

            Add("fan.manual", "风扇手动转速", "散热",
                "设置 GPU 风扇百分比（30–100）。低于 30% 会被拒绝；无 NVIDIA GPU 或 NVML 不可用时调用失败。",
                "ready", "medium", new List<Dictionary<string, object>>
                {
                    Param("percent", "number", true, "30–100 的百分比", 30, 100)
                });

            Add("fan.auto", "风扇恢复自动", "散热",
                "结束手动/曲线控制，把风扇交还给驱动或厂商工具。",
                "ready", "low", new List<Dictionary<string, object>>());

            Add("device.rename", "设备重命名", "设备",
                "修改当前电脑在手机与中继上的显示名称。",
                "ready", "low", new List<Dictionary<string, object>>
                {
                    Param("name", "string", true, "1–64 个字符", 1, 64)
                });

            Add("volume.set", "主音量", "媒体",
                "设置 Windows 主音量（0–100），与任务栏音量滑杆同一套 Core Audio 接口。",
                "ready", "low", new List<Dictionary<string, object>>
                {
                    Param("percent", "number", true, "0–100", 0, 100)
                }, "0.2");

            Add("display.brightness", "屏幕亮度", "显示",
                "设置屏幕亮度。台式机通常不支持；计划先检测 WMI 亮度接口再暴露。",
                "planned", "low", new List<Dictionary<string, object>>
                {
                    Param("percent", "number", true, "0–100", 0, 100)
                }, "后续");

            Add("focus.dnd", "免打扰", "专注",
                "开启/关闭 Windows 通知免打扰。计划在 1.0 正式版接入专注助手/通知状态。",
                "planned", "low", new List<Dictionary<string, object>>
                {
                    Param("enabled", "boolean", true, "true 开启，false 关闭")
                }, "1.0");

            Add("quiet.hours", "静默音量", "音量",
                "可选的夜间静默音量：在设定时段把主音量限制在指定百分比。支持内置后台或 Windows 计划任务两种通道。",
                "ready", "low", new List<Dictionary<string, object>>
                {
                    Param("enabled", "boolean", true, "true 开启，false 关闭"),
                    Param("channel", "enum", false, "agent | task", null, null, new[] { "agent", "task" }),
                    Param("maxPercent", "number", false, "静默音量上限，默认 50", 1, 100)
                }, "0.3.1");

            Add("process.launch", "快捷启动", "进程",
                "启动已检测到的本地应用（QQ、微信、Steam、Chrome、Edge、资源管理器）。不是任意命令执行，只接受已登记别名。",
                "ready", "high", new List<Dictionary<string, object>>
                {
                    Param("target", "string", true, "电脑端已配置的快捷启动项 ID 或名称")
                }, "0.3");
        }

        public List<object> List()
        {
            // Make the phone-visible quick launch options reflect the PC's current
            // user-defined shortcuts instead of a frozen enum.
            var launch = _defs.FirstOrDefault(d => Convert.ToString(d["id"]) == "process.launch");
            if (launch != null)
            {
                var ps = launch.ContainsKey("params") ? launch["params"] as List<Dictionary<string, object>> : null;
                var target = ps != null ? ps.FirstOrDefault(x => Convert.ToString(x["name"]) == "target") : null;
                if (target != null)
                {
                    var options = new List<object>();
                    foreach (var item in QuickLaunch.List())
                        options.Add(Convert.ToString(item["name"]));
                    target["options"] = options;
                }
            }
            return _defs.Cast<object>().ToList();
        }

        public List<object> Audit()
        {
            return Audit(20);
        }

        public List<object> Audit(int limit)
        {
            if (limit < 1) limit = 1;
            if (limit > AuditPersistLimit) limit = AuditPersistLimit;
            lock (_logLock)
            {
                return _log.Take(limit).Select(x => (object)Json.O(
                    "at", Math.Round(x.At, 3),
                    "id", x.Id,
                    "ok", x.Ok,
                    "error", x.Error,
                    "params", x.Params ?? new Dictionary<string, object>())).ToList();
            }
        }

        public int AuditTotal()
        {
            lock (_logLock) return _log.Count;
        }

        public Dictionary<string, object> Invoke(string id, Dictionary<string, object> p)
        {
            if (string.IsNullOrWhiteSpace(id)) return FailAudited("", "missing_id", "缺少能力 id", p);
            var def = _defs.FirstOrDefault(d => Convert.ToString(d["id"]) == id);
            if (def == null) return FailAudited(id, "unknown_capability", "未知能力：" + id, p);
            if (Convert.ToString(def["state"]) != "ready")
                return FailAudited(id, "not_available", "该能力仍在路线图中，当前版本不可调用", p);

            bool ok;
            string error = null;
            object result = null;
            switch (id)
            {
                case "media.transport":
                {
                    string action = p != null && p.ContainsKey("action")
                        ? Convert.ToString(p["action"], CultureInfo.InvariantCulture).Trim().ToLowerInvariant()
                        : "";
                    if (action != "playpause" && action != "next" && action != "prev")
                    {
                        error = "action 必须是 playpause / next / prev";
                        ok = false;
                        break;
                    }
                    ok = _hub.HandleCommand(Json.O("action", "media", "op", action));
                    if (!ok) error = "媒体桥接不可用或命令写入失败";
                    result = Json.O("action", action);
                    break;
                }
                case "fan.manual":
                {
                    double pct = p != null && p.ContainsKey("percent")
                        ? Json.Num(p, "percent", double.NaN)
                        : double.NaN;
                    if (double.IsNaN(pct) || pct < 30 || pct > 100)
                    {
                        error = "percent 必须在 30–100 之间";
                        ok = false;
                        break;
                    }
                    ok = _hub.HandleCommand(Json.O("action", "fan", "percent", (int)Math.Round(pct)));
                    if (!ok) error = _hub.FanError ?? "风扇设置失败";
                    result = Json.O("percent", (int)Math.Round(pct));
                    break;
                }
                case "fan.auto":
                {
                    ok = _hub.HandleCommand(Json.O("action", "fan", "auto", true));
                    if (!ok) error = _hub.FanError ?? "恢复自动风扇失败";
                    result = Json.O("mode", "auto");
                    break;
                }
                case "volume.set":
                {
                    double pct = p != null && p.ContainsKey("percent")
                        ? Json.Num(p, "percent", double.NaN)
                        : double.NaN;
                    if (double.IsNaN(pct) || pct < 0 || pct > 100)
                    {
                        error = "percent 必须在 0–100 之间";
                        ok = false;
                        break;
                    }
                    try
                    {
                        VolumeControl.SetPercent((int)Math.Round(pct));
                        ok = true;
                        result = Json.O("percent", (int)Math.Round(pct));
                    }
                    catch (Exception ex)
                    {
                        ok = false;
                        error = ex.Message;
                    }
                    break;
                }
                case "device.rename":
                {
                    string name = p != null && p.ContainsKey("name")
                        ? Convert.ToString(p["name"], CultureInfo.InvariantCulture).Trim()
                        : "";
                    if (name.Length < 1 || name.Length > 64)
                    {
                        error = "name 长度必须在 1–64 之间";
                        ok = false;
                        break;
                    }
                    ok = _hub.HandleCommand(Json.O("action", "rename", "value", name));
                    if (!ok) error = "重命名失败";
                    result = Json.O("name", name);
                    break;
                }
                case "quiet.hours":
                {
                    bool enabled = p != null && Json.Bool(p, "enabled", false);
                    string channel = p != null ? Json.Str(p, "channel", "agent") : "agent";
                    int max = p != null ? (int)Json.Num(p, "maxPercent", 50) : 50;
                    string quietError;
                    ok = _hub.SetQuietHours(enabled, channel, max, out quietError);
                    if (!ok) error = quietError;
                    result = Json.O("enabled", enabled, "channel", channel, "maxPercent", max);
                    break;
                }
                case "process.launch":
                {
                    string target = p != null && p.ContainsKey("target")
                        ? Convert.ToString(p["target"], CultureInfo.InvariantCulture).Trim().ToLowerInvariant()
                        : "";
                    string launchError = QuickLaunch.Launch(target);
                    if (launchError != null)
                    {
                        error = launchError == "unknown_target" ? "不支持的应用别名"
                            : launchError == "not_installed" ? "未检测到该应用" : launchError;
                        ok = false;
                        break;
                    }
                    ok = true;
                    result = Json.O("target", target);
                    break;
                }
                default:
                    return FailAudited(id, "not_implemented", "能力未实现", p);
            }

            Record(id, ok, error, p);

            return ok
                ? Json.O("ok", true, "id", id, "result", result)
                : Json.O("ok", false, "id", id, "error", error ?? "调用失败");
        }

        Dictionary<string, object> FailAudited(string id, string code, string message, Dictionary<string, object> p)
        {
            Record(id, false, message, p);
            return Fail(code, message);
        }

        void Record(string id, bool ok, string error, Dictionary<string, object> p)
        {
            lock (_logLock)
            {
                _log.Insert(0, new Invocation
                {
                    At = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0,
                    Id = id,
                    Ok = ok,
                    Error = error,
                    Params = p ?? new Dictionary<string, object>()
                });
                if (_log.Count > AuditPersistLimit) _log.RemoveRange(AuditPersistLimit, _log.Count - AuditPersistLimit);
                SaveAuditLocked();
            }
        }

        void LoadAudit()
        {
            try
            {
                if (!File.Exists(_auditPath)) return;
                var root = Json.ParseObject(File.ReadAllText(_auditPath));
                var entries = root != null && root.ContainsKey("entries") ? root["entries"] as List<object> : null;
                if (entries == null) return;
                foreach (var item in entries)
                {
                    var d = item as Dictionary<string, object>;
                    if (d == null) continue;
                    double at = Json.Num(d, "at", 0);
                    if (at <= 0) continue;
                    _log.Add(new Invocation
                    {
                        At = at,
                        Id = Json.Str(d, "id", ""),
                        Ok = Json.Bool(d, "ok", false),
                        Error = Json.Str(d, "error", null),
                        Params = d.ContainsKey("params") ? d["params"] as Dictionary<string, object> : null
                    });
                }
                if (_log.Count > AuditPersistLimit) _log.RemoveRange(AuditPersistLimit, _log.Count - AuditPersistLimit);
            }
            catch (Exception ex)
            {
                Log.Warn("capability audit load failed: " + ex.Message);
            }
        }

        void SaveAuditLocked()
        {
            try
            {
                var entries = _log.Select(x => (object)Json.O(
                    "at", Math.Round(x.At, 3),
                    "id", x.Id,
                    "ok", x.Ok,
                    "error", x.Error,
                    "params", x.Params ?? new Dictionary<string, object>())).ToList();
                Directory.CreateDirectory(Path.GetDirectoryName(_auditPath));
                File.WriteAllText(_auditPath, Json.Write(Json.O("version", 1, "entries", entries)));
            }
            catch (Exception ex)
            {
                Log.Debug("capability audit save failed: " + ex.Message);
            }
        }

        static Dictionary<string, object> Fail(string code, string message)
        {
            return Json.O("ok", false, "error", message, "code", code);
        }
    }
}
