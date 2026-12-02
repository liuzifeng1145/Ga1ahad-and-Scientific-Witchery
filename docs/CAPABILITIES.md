# GASW · 能力注册表（0.2）

> 状态：进行中 · 2026-12-01 第一版
> 代码：`apps/windows-agent/src/Capabilities/CapabilityRegistry.cs`
> 控制台：侧栏「能力」

能力（Capability）是 GASW 里**可被场景 / 自动化 / 手机端调用的最小动作**。
每个能力都有固定 id、参数 schema、状态和风险级别；调用统一进审计。

## 审计持久化（0.2）

每次调用（包括参数校验失败、未知能力）都会写入：

```text
%LOCALAPPDATA%\GASW\capability-audit.json
```

- 内存与磁盘各保留最近 **200** 条
- 发现接口默认返回最近 **20** 条
- `GET /api/capabilities/audit` 返回最近 **50** 条与总数
- 重启后审计记录继续保留，供场景 / 自动化追溯

```http
GET /api/capabilities/audit
```

```json
{ "ok": true, "total": 42, "audit": [ { "at": 1764600000.123, "id": "fan.manual", "ok": true } ] }
```

## 当前能力

| id | 状态 | 目标 | 说明 |
| --- | --- | --- | --- |
| `media.transport` | 可用 | 0.2 | 当前媒体会话的播放 / 暂停、上一首、下一首 |
| `fan.manual` | 可用 | 0.2 | GPU 风扇百分比，30–100，低于 30 拒绝 |
| `fan.auto` | 可用 | 0.2 | 结束手动/曲线控制，交还驱动或厂商工具 |
| `volume.set` | 可用 | 0.2 | Windows 主音量，Core Audio 接口，0–100 |
| `device.rename` | 可用 | 0.2 | 修改设备在手机 / 中继上的显示名 |
| `display.brightness` | 规划中 | 后续 | 屏幕亮度，待接 WMI 亮度接口 |
| `focus.dnd` | 规划中 | **1.0** | 通知免打扰，待接专注助手状态 |
| `process.launch` | 规划中 | **1.0** | 启动进程，需先做白名单与参数校验 |

`planned` 的能力会出现在发现列表里，但调用返回 `not_available`，不会静默执行。
主音量已接入 Core Audio，0.2 可用；免打扰、启动进程仍按 1.0 规划。

## API

### 发现

```http
GET /api/capabilities
```

```json
{
  "ok": true,
  "capabilities": [
    {
      "id": "media.transport",
      "name": "媒体播放控制",
      "group": "媒体",
      "state": "ready",
      "risk": "low",
      "target": "0.2",
      "description": "控制 Windows 当前媒体会话……",
      "params": [
        { "name": "action", "type": "enum", "required": true,
          "options": ["playpause", "next", "prev"] }
      ]
    }
  ],
  "audit": [
    { "at": 1764600000.123, "id": "media.transport",
      "ok": true, "error": null, "params": { "action": "playpause" } }
  ]
}
```

### 调用

```http
POST /api/capabilities/invoke
Content-Type: application/json

{ "id": "fan.manual", "params": { "percent": 55 } }
```

成功：

```json
{ "ok": true, "id": "fan.manual", "result": { "percent": 55 } }
```

失败：HTTP 400，返回 `{ "ok": false, "error": "...", "code": "..." }`。
常见 code：`missing_id`、`unknown_capability`、`not_available`、参数校验失败。

### CLI

```powershell
GASW.Agent.exe --capabilities
```

输出注册表 JSON，用于构建校验与不启动 GUI 的外部探测。

## 设计约束

- **只登记真实可用的能力为 ready**；没做的不伪装，统一 `planned`。
- 参数在注册表里声明，调用时**再次校验**（注册表描述不是安全边界）。
- 每次调用都写审计（当前为进程内 20 条，持久化在 0.2 后续批次）。
- 场景 / 自动化后续只依赖 id 与参数，不直接调具体实现。
- 同一个能力未来可被本地 HTTP、WebSocket、中继转发三种入口调用，语义一致。

## 下一步

1. 1.0 能力：主音量（Core Audio）、免打扰、启动进程（白名单 + 参数校验）。
2. 屏幕亮度按 WMI 能力检测决定是否暴露，不支持时明确不可用。
3. 审计持久化到本地 JSON，并按天轮转。
4. Android 已接 `capabilities` / `invoke` WebSocket 帧，下一步补快捷设置磁贴（1.0）。
5. 场景层开始消费能力：进入时快照，退出时回滚。

## 手机端

Android 详情页新增「能力」tab，走 WebSocket：

```json
{ "type": "capabilities", "reply": "..." }
{ "type": "invoke", "reply": "...", "id": "media.transport",
  "params": { "action": "playpause" } }
```

Agent 回复 `type: "capabilities"` / `"invoke"`，手机端按注册表动态渲染，不硬编码能力列表。
