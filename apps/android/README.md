# Excαlibur · Android viewer

The phone companion for **Excαlibur**, a cross-platform hardware monitor. It speaks
**Excαlibur Protocol v1** (`packages/protocol/PROTOCOL.md`) to a Windows agent — either
directly over the LAN with the agent's 4-digit PIN, or through the relay with a
Microsoft-account device-code sign-in — and renders it with the **Aether Glass** design
language (`packages/design/DESIGN.md`).

* package / applicationId: `cn.excalibur.monitor`
* label: `Excαlibur` (alpha in the wordmark, ASCII everywhere else)
* minSdk 26 · target/compileSdk 34 · single activity · 100 % Compose · no navigation library

---

## 1. Build

Everything needed is already provisioned in the repo; nothing is downloaded at build time
except Maven artifacts on the first run.

| Tool | Location / version |
| --- | --- |
| JDK | `C:\Program Files\Java\jdk-21.0.12.1` |
| Android SDK | `<repo>\.tools\android-sdk` (platform-tools, platforms;android-34, build-tools;34.0.0) |
| Gradle | `<repo>\.tools\gradle-8.9\bin\gradle.bat` (no wrapper download) |
| AGP / Kotlin / Compose | 8.7.2 / 2.0.21 / BOM 2024.10.01 |

### One command (recommended)

```powershell
cd apps\android
powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
```

`build.ps1` locates the JDK/SDK/Gradle, writes `local.properties`, runs Gradle and copies
the APK to `build-output\`. Options:

| Switch | Effect |
| --- | --- |
| `-Test` | also runs the JVM unit tests (`:app:testDebugUnitTest`) |
| `-Clean` | runs `clean` first |
| `-Release` | builds the unsigned release variant instead |
| `-Mirror [-MirrorPath <dir>]` | mirrors sources to an ASCII path before building |

> Execution policy: if `.\build.ps1` is blocked, use the `powershell -ExecutionPolicy Bypass -File ...`
> form above. The script itself is pure ASCII so Windows PowerShell 5.1 can always parse it.

### Direct Gradle

```powershell
$env:JAVA_HOME    = 'C:\Program Files\Java\jdk-21.0.12.1'
$env:ANDROID_HOME = 'G:\Users\liuzi\Documents\deepseek-harness\default-workspace\Excalibur\.tools\android-sdk'
& 'G:\Users\liuzi\Documents\deepseek-harness\default-workspace\Excalibur\.tools\gradle-8.9\bin\gradle.bat' :app:assembleDebug
```

### Artifact

```
apps\android\build-output\Excalibur-debug.apk      (~16.6 MB, debug-signed)
```

`build-output/` is ignored by git. The file name is intentionally ASCII
(`Excalibur-debug.apk`) so packaging scripts can copy it on any codepage; the in-app
label keeps the brand alpha.

---

## 2. Install

```powershell
$adb = 'G:\Users\liuzi\Documents\deepseek-harness\default-workspace\Excalibur\.tools\android-sdk\platform-tools\adb.exe'

& $adb install -r 'G:\Users\liuzi\Documents\deepseek-harness\default-workspace\Excalibur\apps\android\build-output\Excalibur-debug.apk'
& $adb shell am start -n cn.excalibur.monitor/.MainActivity
```

The APK is signed with the standard Android debug certificate (`CN=Android Debug`, generated
by AGP at `%USERPROFILE%\.android\debug.keystore`), so `adb install` works on a normal
device without any extra setup. Uninstall first if a build from a different machine with a
different debug key is already installed: `adb uninstall cn.excalibur.monitor`.

### First run

1. **局域网直连** — enter the agent host/IP, port (default `8899`) and the 4-digit PIN from
   the agent's tray menu.
2. **Excαlibur Cloud** — set the relay URL, tap *使用微软账户登录*, then open the shown
   `verificationUri` in a browser and enter the big device code. The app polls
   `/auth/poll` until approved, lists the account's devices and connects to the one you pick.
3. **演示模式** — only when the relay runs `AUTH=demo`: a display name + PIN `1337`
   calls `/auth/demo` and signs in locally.

---

## 3. Tests

```powershell
cd apps\android
powershell -NoLogo -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

or directly:

```powershell
& <repo>\.tools\gradle-8.9\bin\gradle.bat :app:testDebugUnitTest
```

26 JVM tests, all green:

| Suite | Covers |
| --- | --- |
| `ProtocolTest` (9) | full `tick` from the spec, missing optional objects, numeric-as-string sensors, unknown/malformed frames, `hello`, `snapshot`, `history`, `alert`, `error` |
| `RingMathTest` (10) | ratio clamping, percent mapping, warn/crit severity, °C→°F display, byte/rate/clock formatting, uptime splitting, sensor grouping, ring-buffer statistics |
| `EndpointsTest` (7) | LAN host/port/PIN parsing, `ws://` URL building, relay root canonicalisation, REST base, verification-URI shaping |

`app/src/test` uses JUnit 4 plus a real `org.json` implementation (test-only dependency),
because `android.jar`'s `org.json` is a stub on the JVM.

HTML report: `app\build\reports\tests\testDebugUnitTest\index.html`.

---

## 4. Wire protocol / exact URLs

| Purpose | URL |
| --- | --- |
| LAN agent WebSocket | `ws://<host>:8899/ws?pin=NNNN` — OkHttp dials `http://<host>:8899/ws?pin=NNNN` and upgrades (ws:// is not an `HttpUrl` scheme) |
| Relay viewer WebSocket | `wss://<relay>/ws?role=viewer`, then the first frame `{"type":"auth","role":"viewer","token":"<JWT>","deviceId":"dev_…"}` |
| Relay REST base | `https://<relay>/api/v1` |
| Device-code start | `POST /api/v1/auth/device-code` → `{deviceCode,userCode,verificationUri,interval,expiresIn,clientId}` |
| Device-code poll | `POST /api/v1/auth/poll` `{deviceCode}` → `{status:"pending"}` or `{status:"ok",token,account,devices}` |
| Demo sign-in | `POST /api/v1/auth/demo` `{name,pin:"1337"}` |
| Account | `GET /api/v1/me`, `GET /api/v1/devices`, `DELETE /api/v1/devices/:id` |

* Default relay: `https://relay.excalibur.app` (`Store.DEFAULT_RELAY`) — a placeholder that
  is editable in the onboarding and settings screens; it is stored in SharedPreferences.
* After `hello` the client sends `subscribe {topics:["tick","alert"],intervalMs:1000}` and
  sends a JSON `ping` every 20 s.
* History comes from `request{what:"history", seconds:3600|86400, step:5|30}`.
* Reconnect backoff: 1 s → 2 → 4 → 8 → 16 → 30 s (jittered), reset to 1 s after a session
  that reached `hello`; `error{code:"unauthorized"}` is terminal and opens the PIN sheet.
* A 15 s watchdog cancels sockets that never deliver `hello`.

---

## 5. Architecture

```
apps/android
├── build.gradle.kts / settings.gradle.kts / gradle.properties
├── build.ps1                       one-command build → build-output/Excalibur-debug.apk
├── README.md
└── app
    ├── build.gradle.kts            AGP 8.7.2, Kotlin 2.0.21, Compose BOM 2024.10.01
    └── src
        ├── main
        │   ├── AndroidManifest.xml
        │   ├── java/cn/excalibur/monitor
        │   │   ├── MainActivity.kt          single activity, edge-to-edge, lifecycle hooks
        │   │   ├── AppViewModel.kt          all app state: nav, connection, history, settings
        │   │   ├── data
        │   │   │   ├── Models.kt            protocol data classes
        │   │   │   ├── Protocol.kt          tolerant JSON → models, frame envelope
        │   │   │   ├── ExcaliburClient.kt   WebSocket: reconnect, heartbeat, watchdog
        │   │   │   ├── RelayApi.kt          device-code / poll / demo / me / devices REST
        │   │   │   ├── Endpoints.kt         LAN + relay URL shaping (pure)
        │   │   │   ├── Store.kt             SharedPreferences, offline tick/snapshot cache
        │   │   │   ├── SeriesBuffer.kt      ring buffer + min/avg/max
        │   │   │   └── Units.kt             ring/percent/fault/format maths (pure)
        │   │   └── ui
        │   │       ├── App.kt               root composable, BackHandler, banners overlay
        │   │       ├── State.kt             Screen/ConnUi/Live/SensorState/… UI models
        │   │       ├── theme                Color.kt / Type.kt / Theme.kt (DESIGN.md tokens)
        │   │       ├── components           RingGauge, MiniRing, Sparkline/AreaChart/
        │   │       │                        StackedAreaChart, MetricCard, InsetList,
        │   │       │                        StatusPill, Segmented, ExcSheet, ExcTopBar,
        │   │       │                        BottomTabBar, ExcTextField, Banners, Format
        │   │       └── screens              RootScreen (devices + settings pane),
        │   │                                SettingsScreen, AddDeviceScreen,
        │   │                                DetailScreen, DetailSheets
        │   └── res                          strings (zh + values-en), adaptive icon, splash theme
        └── test/java/cn/excalibur/monitor/data   ProtocolTest, RingMathTest, EndpointsTest
```

### State flow

`ExcaliburClient` (OkHttp WebSocket) emits parsed `Protocol.Frame`s; `AppViewModel` folds
them into `Live` (one immutable snapshot of the hero metrics + sparkline arrays),
`SensorState` (raw values + per-sensor min/avg/max), `processes`, `alerts` and `history`.
Screens collect only the flows they need via `collectAsStateWithLifecycle`, and charts
memoise their paths on `(data, canvas size)` so animation frames never recompute geometry.

### Persistence

SharedPreferences only (no Room): server list (kind/host/port/PIN/relay/deviceId/JWT),
active device, theme, temperature unit, relay URL, account, and the last `tick` +
`snapshot` JSON per device for offline viewing. Sensor history lives in memory: a
300-sample ring buffer per sensor, sparklines prefer the agent's own `tick.hist` window.

### Lifecycle

`onStart` reconnects, `onStop` schedules a disconnect 30 s later (cancelled if the app
returns first), matching the "background beyond 30 s" rule.

---

## 6. Design implementation

* **Tokens** — `ExcColors` (dark + light) mirrors DESIGN.md §1 exactly, including the
  semantic series colours; `ExcType` is the §2 scale with `tnum` on every numeric style;
  radii 10/14/20/28, gutter 16, card padding 16, hairlines are 1 physical pixel
  (`1/density` dp).
* **Hero rings** — 270° arcs, 10 pt round caps, 12 % track, accent-gradient stroke, 450 ms
  interpolation; the centre numeral follows in integer steps so the layout never jitters.
* **Sparkline / charts** — hand-drawn `Canvas`, monotone-cubic (Fritsch–Carlson) so lines
  never overshoot, 18 % vertical fill, 600 ms left-to-right reveal, pulsing end dot.
* **Inset lists, sheets, segmented control, status pills** follow §5/§6 (52 pt rows,
  60-from-left separators, 28 pt sheet corners with grabber, spring thumb).
* **Type** — the iOS font stack is unavailable on Android, so the app uses the platform
  sans (Roboto / Noto Sans SC) with tabular figures; sizes/tracking/weights are the
  DESIGN.md values.
* **Motion** — `cubic-bezier(.32,.72,0,1)` 280 ms for transitions, `response .35 /
  dampingFraction .82` springs for interactive elements. There is no
  `prefers-reduced-motion` equivalent read yet (Android animator scale is respected by
  Compose automatically).

### Deliberate compromises

1. **App mark clipping.** DESIGN.md asks for the alpha to be clipped by the ring. The
   adaptive-icon safe zone (72 dp of 108) would crop it, so the letter stays fully inside
   the ring; the ring + gradient stroke still reads as the blade mark.
2. **No backdrop blur.** Translucency/blur of the nav bar and tab bar is approximated with
   a high-alpha fill and a hairline. Compose cannot blur content *behind* a composable
   (and `RenderEffect` blur is API 31+), so a solid/translucent bar is the faithful
   fallback instead of a fake blur.
3. **Root tab bar has two items** (设备 / 设置) because the detail screen uses the
   specified segmented control for 概览 / 传感器 / 进程 / 历史 instead of duplicating the
   four sections in the tab bar.
4. **One live connection.** A single WebSocket is dialled for the selected device; other
   cards show their cached last tick plus "last seen" instead of opening parallel sockets.
5. **Pull-to-refresh** uses Material3 `PullToRefreshBox` (M3 1.3), the only stock pull
   gesture in the allowed dependency set.
6. **Sensor history** is in-memory only (last 300 samples/sensor, ~5 min of ticks), which
   is what the sensor sheet charts and the "min/avg/max" row use; longer ranges come from
   `request{what:"history"}`.
7. The release variant is unsigned (no signing config was provisioned); the deliverable is
   the debug-signed APK above.

---

## 7. Troubleshooting

| Symptom | Fix |
| --- | --- |
| `无法加载文件 … build.ps1，因为在此系统上禁止运行脚本` | use `powershell -ExecutionPolicy Bypass -File .\build.ps1` |
| `SDK location not found` | `local.properties` is regenerated by `build.ps1`; or set `ANDROID_HOME` |
| `platforms;android-34` missing | re-run `<repo>\.tools\setup-android-sdk.ps1` |
| Slow first build | Maven Central is the bottleneck; Google Maven (AGP/AndroidX/Compose) is fast. Subsequent builds are incremental (~30 s). |
| `PIN 已失效` sheet | the agent rotates its PIN every 10 minutes — read the new one from the tray |
