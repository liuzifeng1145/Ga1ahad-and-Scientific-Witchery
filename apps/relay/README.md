# GASW relay

Zero-dependency relay server for GASW. It authenticates accounts, keeps the Windows
agent reachable from the internet and caches enough telemetry that a phone which just
woke up renders a full dashboard immediately. In the 0.1 rework it is still a
telemetry bus; the capability/scene control plane will reuse the same transport.

* **No runtime npm dependencies** — Node >= 20 builtins only, including a
  hand-written RFC 6455 WebSocket server (`src/ws.mjs`).
* ESM, no build step, no TypeScript.
* Wire format is exactly [`packages/protocol/PROTOCOL.md`](../../packages/protocol/PROTOCOL.md).

```
src/server.mjs   bootstrap, HTTP(S) + upgrade routing, CLI, signals
src/http.mjs     REST API (PROTOCOL §6), CORS, JSON body handling
src/auth.mjs     Microsoft device-code flow, demo accounts, session JWTs
src/hub.mjs      device/viewer registry, caches, history, alerts, routing
src/store.mjs    atomic state.json + history/<deviceId>.json persistence
src/ws.mjs       RFC 6455 server (handshake, masking, control frames, caps)
src/history.mjs  5 s / 24 h rolling series ring
src/ratelimit.mjs sliding-window limiter
src/config.mjs   env parsing/validation
src/log.mjs      single-line structured logger
```

## Run it locally

```bash
cd apps/relay
node src/server.mjs                       # listens on 0.0.0.0:8787
```

There is nothing to install. `npm start` maps to the same command. To load a
`.env` file use Node's built-in flag (Node >= 20.6):

```bash
cp .env.example .env
node --env-file=.env src/server.mjs
```

Demo mode is the fastest way to try it (no Microsoft tenant needed):

```bash
AUTH=demo DEMO_PIN=1337 RELAY_SECRET=dev-secret node src/server.mjs
```

Logs are single-line records on stdout:

```
2026-10-24T16:04:12.190Z info server.listen host=0.0.0.0 port=8787 tls=false auth=demo version=1.0.0
2026-10-24T16:04:13.462Z info auth.login_ok provider=demo account=demo_2a97516c354b
```

## REST API

Canonical base is `/api/v1` (PROTOCOL §6). Every route is also served without
the prefix (`/health`) so a bare `curl http://host:8787/health` works.

| Method | Path | Auth | Purpose |
| --- | --- | --- | --- |
| GET | `/api/v1/health` | – | `{ok, version, uptimeSec, devicesOnline, accounts}` |
| POST | `/api/v1/auth/device-code` | – | start Microsoft device-code sign-in |
| POST | `/api/v1/auth/poll` | – | `{deviceCode}` → `pending` or `{status:"ok", token, account, devices}` |
| POST | `/api/v1/auth/demo` | – | `{name, pin}` → relay token (AUTH=demo/both) |
| GET | `/api/v1/me` | Bearer | `{account, devices}` |
| POST | `/api/v1/devices/claim` | Bearer | `{name, model}` → `{deviceId, deviceToken}` |
| GET | `/api/v1/devices` | Bearer | `[{deviceId, name, online, lastSeen, latestTick}]` (`lastSeen` is unix seconds) |
| GET | `/api/v1/devices/:id` | Bearer | cached `snapshot` + `tick` |
| DELETE | `/api/v1/devices/:id` | Bearer | unbind device |
| GET | `/api/v1/ws?role=agent\|viewer` | first frame | WebSocket upgrade |

REST failures use `{"error":"<code>","message":"<detail>"}` with codes
`bad_request`, `unauthorized`, `not_found`, `method_not_allowed`,
`payload_too_large`, `rate_limited`, `auth_mode_disabled`,
`auth_not_configured`, `invalid_device_code`, `expired_token`, `bad_pin`,
`ms_unavailable`, `graph_unavailable`, `upgrade_required`, `internal`.

## WebSocket behaviour

Agents connect to `/ws?role=agent` and start with
`{type:"auth", role:"agent", token:<deviceToken>, deviceId, agentVersion}`.
Viewers connect to `/ws?role=viewer` and start with
`{type:"auth", role:"viewer", token:<userJwt>, deviceId}` (`deviceId` may be
given in the query string instead; a single-device account may omit it).
Bad tokens get `error{code:"unauthorized"}` and close **1008**; a second agent
for the same device takes over while the old socket gets
`error{code:"replaced"}` and close **4001**.

On connect a viewer receives `hello` → cached `snapshot` (if any) → cached
`tick` (if any) → replayed `alert` frames → live ticks. Live ticks are throttled
to the viewer's `subscribe.intervalMs` (default 1000, clamped to 100–60000) with
at most one pending tick, so a slow phone never builds a backlog.

`request{what:"history"}` is answered from the relay's own 5 s / 24 h ring
(the agent is not involved); `request{what:"snapshot"|"processes"}` and
`command` are forwarded to the agent with the original `id`. The agent's
`ack`/`error`/`snapshot`/`history` reply is routed back by `reply`, with a 15 s
budget ending in `error{code:"timeout"}`.

Alerts broadcast to every viewer of the account and the last 100 are replayed on
connect. The relay pings every socket every 25 s and terminates sockets idle for
45 s.

Limits: 1 MiB per WebSocket message (close **1009** when exceeded), 200 frames
per minute per connection (`error{code:"rate_limited"}` then close **1008**),
30 `/auth/*` requests per minute per IP (HTTP 429 + `Retry-After`).

## Environment

| Variable | Default | Meaning |
| --- | --- | --- |
| `PORT` | `8787` | TCP port |
| `HOST` | `0.0.0.0` | bind address (use `127.0.0.1` behind a proxy) |
| `AUTH` | `both` | `both` \| `ms` \| `demo` |
| `RELAY_SECRET` | *(ephemeral)* | HS256 key for relay session JWTs; **required in production** (sessions die on restart without it) |
| `DEMO_PIN` | `1337` | PIN for `POST /auth/demo` |
| `MS_CLIENT_ID` | – | Microsoft Entra public client (application) id |
| `MS_AUTHORITY` | `https://login.microsoftonline.com/common/oauth2/v2.0` | device-code authority (override for tests/sovereign clouds) |
| `MS_GRAPH` | `https://graph.microsoft.com` | Graph base URL |
| `ALLOW_ORIGIN` | `*` | CORS: `*` or a comma separated allow list |
| `LOG_LEVEL` | `info` | `debug` \| `info` \| `warn` \| `error` |
| `DATA_DIR` | `<apps/relay>/data` | `state.json` + `history/`; relative paths resolve from the cwd |
| `TLS_CERT`, `TLS_KEY` | – | PEM paths; when both are set the relay serves HTTPS/WSS directly |
| `TRUST_PROXY` | `0` | trust the first `X-Forwarded-For` hop for rate limiting |
| `AUTH_RATE_PER_MIN` | `30` | `/auth/*` budget per client IP |
| `WS_FRAME_LIMIT_PER_MIN` | `200` | WebSocket frames per connection per minute |

## Microsoft Entra app registration

The relay uses the OAuth 2.0 **device code flow** as a public client, so no
client secret and no redirect URI are involved.

1. Entra admin center → *Applications* → *App registrations* → **New registration**.
2. Name it e.g. `GASW Relay`.
3. Supported account types: **Accounts in any organizational directory and personal
   Microsoft accounts** — this is what the `/common` authority expects.
4. Leave **Redirect URI** empty (device code flow does not use one) and register.
5. Copy the **Application (client) ID** into `MS_CLIENT_ID`.
6. *Authentication* → **Allow public client flows** → **Yes** → *Save*.
7. *API permissions* → Microsoft Graph → Delegated → **User.Read** (added by
   default; no admin consent needed).

The relay requests `openid profile email User.Read offline_access`. The Microsoft
access token is only used once, to call Graph `/me`; the phone receives our own
HS256 session JWT (30 days, claims `sub`/`name`/`email`/`iat`/`exp`/`jti`).

## TLS and reverse proxies

**Recommended:** terminate TLS in Caddy/nginx and proxy to the relay on
loopback. WebSocket needs the upgrade headers; run with `HOST=127.0.0.1` and
`TRUST_PROXY=1` so rate limits see real client IPs.

Caddy:

```
relay.example.com {
    reverse_proxy 127.0.0.1:8787
}
```

nginx:

```nginx
location / {
    proxy_pass http://127.0.0.1:8787;
    proxy_http_version 1.1;
    proxy_set_header Upgrade $http_upgrade;
    proxy_set_header Connection "upgrade";
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
    proxy_set_header X-Forwarded-Proto $scheme;
    proxy_read_timeout 3600s;
}
```

**Direct TLS** (no proxy): point `TLS_CERT`/`TLS_KEY` at PEM files and start with
`--tls`; the relay then serves `https://` and `wss://` itself:

```bash
TLS_CERT=/etc/letsencrypt/live/relay.example.com/fullchain.pem \
TLS_KEY=/etc/letsencrypt/live/relay.example.com/privkey.pem \
node src/server.mjs --tls
```

`--tls` is fatal if the certificate pair is missing. `--port` and `--host`
override the env values; `--help` prints usage.

## Smoke test

```bash
BASE=http://127.0.0.1:8787/api/v1

curl -s "$BASE/health"
# {"ok":true,"version":"1.0.0","uptimeSec":1,"devicesOnline":0,"accounts":0}

TOKEN=$(curl -s -X POST "$BASE/auth/demo" -H 'content-type: application/json' \
  -d '{"name":"demo","pin":"1337"}' | sed -E 's/.*"token":"([^"]+)".*/\1/')

curl -s "$BASE/me" -H "authorization: Bearer $TOKEN"
# {"account":{"id":"demo_2a97516c354b","name":"demo","email":"demo@demo.local"},"devices":[]}

curl -s -X POST "$BASE/devices/claim" -H "authorization: Bearer $TOKEN" \
  -H 'content-type: application/json' -d '{"name":"X79 WORKSTATION","model":"custom"}'
# {"deviceId":"dev_ce2ea8e2","deviceToken":"<64 random hex chars>"}

curl -s "$BASE/devices" -H "authorization: Bearer $TOKEN"
# [{"deviceId":"dev_ce2ea8e2","name":"X79 WORKSTATION","online":false,"lastSeen":0,"latestTick":null}]
```

Device ids and tokens above are examples — both are random per claim.

In PowerShell the same requests are easiest with `Invoke-RestMethod`:

```powershell
$login = Invoke-RestMethod -Method Post -Uri http://127.0.0.1:8787/api/v1/auth/demo `
  -ContentType 'application/json' -Body (@{ name = 'demo'; pin = '1337' } | ConvertTo-Json)
Invoke-RestMethod http://127.0.0.1:8787/api/v1/devices -Headers @{ authorization = "Bearer $($login.token)" }
```

## Persistence

```
data/state.json            accounts, devices, names, sha256(deviceToken), lastSeen
data/history/<deviceId>.json  24 h of 5 s samples for cpu,gpu,mem,memPct,temp,tempCpu,tempGpu,netDown,netUp
```

`state.json` is written atomically (tmp + fsync + rename) on change and every
30 s; history rings are flushed on a 60 s debounce and on shutdown. History data
is kept when the relay restarts; a corrupt `state.json` is moved aside to
`state.json.corrupt-<ts>` instead of being overwritten.

## Tests

```bash
cd apps/relay
node --test test/
```

`test/index.js` is the directory entry point (Node resolves a directory argument
through it) and imports every `*.test.mjs`. A single suite can be run directly,
e.g. `node --test test/hub.test.mjs`.

Coverage: RFC 6455 handshake/frames (masking, ping/pong, close, fragmentation,
UTF-8 and size errors, backpressure), session JWT signing/verification, demo
login, the full Microsoft device-code flow against a local Graph/authority mock,
device claim/list/get/unbind, CORS, auth rate limiting, WebSocket frame budget,
cached snapshot/tick replay, tick throttling/coalescing, relay-side history,
request/command forwarding and reply routing, 15 s timeouts, agent replacement
(4001), alert broadcast/replay, heartbeat drops, history flush/restore across a
restart, state persistence, and structured log formatting.

## Notes on the protocol

The wire format follows `packages/protocol/PROTOCOL.md`. Additive details worth
knowing:

* REST paths are served both at `/api/v1/...` (documented base) and bare.
* `GET /health` adds an `accounts` counter next to the documented fields.
* `error.code` includes `timeout` for an unanswered forwarded request (the
  documented code set lists `bad_request|unauthorized|unsupported|rate_limited|internal`;
  `timeout` is required behaviour for the relay and is additive).
* Close code **4001** means "another agent connected for this device"; 1008 is
  used for every authentication/policy rejection.
* A viewer that omits `deviceId` may connect when its account owns exactly one
  device; otherwise it receives `error{code:"bad_request", message:"device_required"}`.
* `request{what:"snapshot"|"processes"}` and `command` fail with
  `error{code:"internal", message:"agent_offline"}` when the agent is not
  connected (there is no silent fallback to the cache).
* A `snapshot` whose `device.name` differs updates the relay's device record, so
  a rename command is reflected in `GET /devices`.
* The `mem` history series stores used **bytes** (PROTOCOL §7); the example
  numbers in the protocol document are ambiguous.
* No WebSocket subprotocol or extension (permessage-deflate) is negotiated.
