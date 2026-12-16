# GASW Protocol v1

Single source of truth for the Windows agent, the relay server, the web console and the Android app.
Everything is UTF-8 JSON. Numbers are SI units unless a `unit` string is present.

## 1. Transports

| Link | Scheme | Notes |
| --- | --- | --- |
| Web console ⇄ agent | `ws://127.0.0.1:8899/ws` | local only, no auth |
| Android ⇄ agent (LAN) | `ws://<lan-ip>:8899/ws?pin=XXXX` | 4-digit PIN shown by tray/dashboard |
| Agent ⇄ relay | `wss://<relay>/ws?role=agent` | first frame `auth` |
| Android ⇄ relay | `wss://<relay>/ws?role=viewer&deviceId=<id>` | first frame `auth`; `deviceId` may be omitted when the account owns exactly one device |

REST endpoints are listed in §6. Every WS message is a JSON object with `type`.

## 2. Common envelope

```json
{ "type": "tick", "id": "req-7", "reply": "req-3", "ts": 1729806123.412 }
```

* `id` — optional client request id; the responder copies it into `reply`.
* `ts` — unix seconds (float) on the producer clock.
* Unknown fields MUST be ignored; unknown `type` MUST be answered with `error{code:"unsupported"}`.

## 3. Server → client

### 3.1 `hello`
Sent once per connection, before any other server frame.

```json
{
  "type": "hello",
  "v": 1,
  "agentVersion": "1.0.0",
  "platform": "windows",
  "mode": "direct",              // "direct" | "relay"
  "auth": "none",                // "none" | "pin" | "account"
  "device": { "id": "dev_7f3a", "name": "X79 WORKSTATION" },
  "capabilities": ["tick", "history", "processes", "sensors", "commands"],
  "retention": { "liveSec": 300, "historySec": 86400, "historyStepSec": 5 }
}
```

### 3.2 `snapshot`
Static-ish data: identity, sensor catalogue (names/types/units, **no values**), thresholds.
Sent after `hello` and whenever the catalogue changes (new provider, sensors appeared).

```json
{
  "type": "snapshot",
  "device": {
    "id": "dev_7f3a",
    "name": "X79 WORKSTATION",
    "host": "DESKTOP-X79",
    "platform": "windows",
    "os": "Windows 11 Pro for Workstations",
    "osBuild": "10.0.29648",
    "agentVersion": "1.0.0",
    "bootTime": 1729778534,
    "uptimeSec": 27349,
    "board": "HUANANZHI X79-16D",
    "bios": "4.6.5",
    "cpuModel": "Intel(R) Xeon(R) CPU E5-2696 v2 @ 2.50GHz",
    "cpuCores": 12,
    "cpuThreads": 24,
    "gpuModel": "NVIDIA GeForce RTX 2080",
    "memTotal": 34282795008,
    "isLaptop": false,
    "tags": ["workstation"]
  },
  "sources": {
    "primary": "aida64",
    "confidence": 0.98,
    "items": [
      { "id": "aida64", "label": "AIDA64 Extreme", "state": "live",   "detail": "shared memory · 5 ms",       "sensors": 84 },
      { "id": "hwinfo", "label": "HWiNFO64",      "state": "absent", "detail": "not running" },
      { "id": "native", "label": "GASW Native", "state": "live", "detail": "WMI · PDH · NVML",           "sensors": 46 }
    ]
  },
  "sensors": [
    { "id": "TCC-1-1", "name": "CPU Core #1", "sensor": "CPU", "type": "temperature",
      "unit": "°C", "source": "aida64", "key": "cpu.core1.temp" },
    { "id": "FCPU", "name": "CPU Fan", "sensor": "Cooling", "type": "fan", "unit": "RPM",
      "source": "aida64", "key": null }
  ],
  "thresholds": [
    { "key": "cpu.temp", "warn": 85, "crit": 95 },
    { "key": "gpu.temp", "warn": 83, "crit": 90 }
  ]
}
```

`type` ∈ `temperature | voltage | fan | current | power | clock | usage | other`.

### 3.3 `tick`
Live values, 1 s cadence while at least one viewer is connected (2 s otherwise).
`metrics` carries the normalised "hero" numbers used by the dashboard; `sensors`
carries the raw provider map keyed by sensor id so a viewer can show everything
without a second round trip.

```json
{
  "type": "tick",
  "seq": 9182,
  "ts": 1729806123.4,
  "uptimeSec": 27349,
  "metrics": {
    "cpu": { "load": 12.4, "temp": 57.0, "clock": 3086, "power": 95.2, "voltage": 1.048,
             "cores": [ { "i": 1, "load": 10.2, "clock": 3086, "temp": 56.0 } ] },
    "gpu": { "load": 3.0, "temp": 41.0, "hotspot": 48.0, "memUsed": 1234567890,
             "memTotal": 8589934592, "power": 22.4, "clock": 1515, "fanRpm": 0, "fanPercent": 30 },
    "memory": { "used": 12884901888, "total": 34282795008, "cached": 2147483648 },
    "storage": [ { "id": "C:", "label": "C:", "used": 224900000000, "total": 254000000000,
                   "temp": 38.0, "readBps": 0, "writeBps": 0 } ],
    "network": { "downBps": 234000, "upBps": 12000,
                 "totalDown": 123456789012, "totalUp": 2345678901,
                 "ifaces": [ { "name": "Ethernet", "ip": "192.168.1.5", "ssid": null,
                               "rssi": null, "linkMbps": 1000, "downBps": 234000, "upBps": 12000 } ] },
    "power": { "batteryPercent": null, "plugged": true, "watts": null }
  },
  "sensors": { "TCC-1-1": 56.0, "TCC-1-2": 55.0, "FCPU": 1520, "VCPU": 1.048, "PCPUPKG": 95.2 },
  "processes": [
    { "pid": 4242, "name": "chrome.exe", "cpu": 12.3, "mem": 1234567890 }
  ],
  "hist": { "step": 2, "cpu": [8.1, 9.4], "gpu": [1.0, 2.2], "mem": [131072, 131500],
            "netDown": [1200, 900], "netUp": [300, 400], "temp": [54, 55] }
}
```

* Windows: `1h` (3600) step 5s, `6h` (21600) step 20s, `24h` (86400) step 60s; coarser requested steps are honored, step is capped to window; `seconds > 86400` clamps to 24h. Relay ring resolution is the floor.
* `hist` — trailing window (≤ `retention.liveSec`) at `step` seconds; arrays share one time base ending at `ts`.
* `hist.tempCpu` / `hist.tempGpu` — CPU and GPU temperature, independent series; never merged/averaged together. Legacy `hist.temp` = CPU temperature. `0` (Agent) / `null` (relay) means unavailable.
* `hist.memPct` — memory occupancy 0–100 (`memory.used / memory.total * 100`); `hist.mem` stays raw bytes for compatibility.
* `metrics.externalDevices` — currently connected external devices only: `{kind: storage|usb|bluetooth|gamepad, name, detail, id}`. Absent/unplugged devices are omitted. Present in every tick and forwarded by the relay; not stored in history.
* `processes` — top ≤ 10 by CPU, `cpu` in percent of total machine, `mem` in bytes.

### 3.4 `history`
Answer to `request{what:"history"}`.

```json
{ "type": "history", "reply": "req-9", "step": 5, "from": 1729720000, "to": 1729806123,
  "series": { "cpu": [ ... ], "gpu": [ ... ], "mem": [ ... ], "temp": [ ... ],
              "netDown": [ ... ], "netUp": [ ... ] } }
```

### 3.5 `alert`
```json
{ "type": "alert", "level": "warn", "key": "cpu.temp", "title": "CPU 88 °C", "body": "sustained 30 s" }
```

### 3.6 `error`
```json
{ "type": "error", "reply": "req-9", "code": "bad_request", "message": "unknown what" }
```
Codes: `bad_request | unauthorized | unsupported | rate_limited | internal`.

## 4. Client → server

### 4.1 `auth`
First frame on relay connections (direct mode with PIN skips it).

```json
{ "type": "auth", "role": "agent", "token": "<device token>",
  "deviceId": "dev_7f3a", "agentVersion": "1.0.0" }

{ "type": "auth", "role": "viewer", "token": "<user JWT>", "deviceId": "dev_7f3a" }
```

Server answers `hello` on success or `error{code:"unauthorized"}` then closes.

### 4.2 `subscribe`
```json
{ "type": "subscribe", "topics": ["tick", "alert"], "intervalMs": 1000 }
```

### 4.3 `request`
```json
{ "type": "request", "id": "req-9", "what": "history", "seconds": 3600, "step": 5 }
{ "type": "request", "id": "req-10", "what": "snapshot" }
{ "type": "request", "id": "req-11", "what": "processes" }
```

### 4.4 `command`
```json
{ "type": "command", "id": "c-1", "action": "rename", "value": "工作室主机" }
{ "type": "command", "id": "c-2", "action": "setThreshold", "key": "cpu.temp", "warn": 80, "crit": 92 }
{ "type": "command", "id": "c-3", "action": "refreshSensors" }
```
Server replies `ack{reply}` or `error`.

### 4.5 `ping` / `pong`
`{ "type": "ping", "ts": 1 }` → `{ "type": "pong", "ts": 1, "serverTs": 2 }`. Idle timeout 45 s.

## 5. Direct (LAN) handshake

1. Phone opens `ws://<ip>:8899/ws`.
2. Agent answers `error{code:"unauthorized", message:"pin_required"}` and closes, or accepts when `?pin=NNNN` matches.
3. Agent answers `hello{mode:"direct", auth:"pin"}` → `snapshot` → `tick`s.
4. PIN rotates every 10 min and is displayed in the tray menu and web console.

## 6. Relay REST

Base `https://<relay>/api/v1`. All JSON. Auth header `Authorization: Bearer <jwt>`.

| Method | Path | Body / notes |
| --- | --- | --- |
| GET | `/health` | `{ok:true, version, uptimeSec, devicesOnline}` |
| POST | `/auth/device-code` | → `{deviceCode, userCode, verificationUri, interval, expiresIn, clientId}` |
| POST | `/auth/poll` | `{deviceCode}` → `{status:"pending"}` or `{status:"ok", token, account:{id,name,email}, devices:[…]}` |
| POST | `/auth/demo` | `{name, pin}` → local account token (only when relay runs `AUTH=demo`) |
| GET | `/me` | `{account, devices}` |
| POST | `/devices/claim` | `{name, model}` (agent, first run) → `{deviceId, deviceToken}` |
| GET | `/devices` | `[{deviceId, name, online, lastSeen, latestTick}]` |
| GET | `/devices/:id` | latest `snapshot` + `tick` cached by relay |
| DELETE | `/devices/:id` | unbind device from account |
| GET | `/ws?role=agent` | WebSocket upgrade, then `auth` with the device token |
| GET | `/ws?role=viewer&deviceId=<id>` | WebSocket upgrade, then `auth` with the user JWT |

Relay caches `snapshot` + last `tick` + 24 h of 5 s history per device so a phone
that wakes up shows a populated screen immediately.

## 7. Compatibility rules

* `v` starts at 1 and only increases on breaking changes; additive optional fields are non-breaking.
* Clients must tolerate missing optional objects (`gpu`, `power.batteryPercent`, `sensors`).
* Byte sizes are bytes, bitrates bits/s, temps °C, clocks MHz, power W, voltage V, fans RPM.
