# Ga1ahad and Scientific Witchery

[简体中文](README.md) | **English** | [日本語](README.ja.md)

> A desktop orchestrator: treat your Windows PC like a room in a smart home — capabilities are devices, scenes are buttons, automations are rules. The PC is still the computer, the phone is the remote, and the relay is the bus.

<div align="center">
  <img src="docs/assets/banner.en.png" alt="Ga1ahad and Scientific Witchery" width="100%">
</div>

- Official site (English):[www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/en](https://www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/en/)
- Official site (Chinese):[www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery](https://www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/)
- Official site (Japanese):[www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/ja](https://www.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/ja/)
- Changelog: [English](https://www.liuzifeng.top/en/changelog/) · [Chinese](https://www.liuzifeng.top/changelog/) · [Japanese](https://www.liuzifeng.top/ja/changelog/)
- Primary repository (Gitee): [liuzifeng114514/Ga1ahad-and-Scientific-Witchery](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery)
- Mirror (GitHub): [liuzifeng1145/Ga1ahad-and-Scientific-Witchery](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery)
- Release archive: Gitee `v0.1`–`v0.5`; mirrored to GitHub `v0.1`–`v0.5`

> **Naming**: since 0.5 the user-facing name is the full name **Ga1ahad and Scientific Witchery** (the abbreviation GASW is kept only for technical identifiers/paths/repositories). The **`1` in `Ga1ahad` is the digit one**, not a lowercase `l`.



## Screenshots

<p align="center"><img src="docs/assets/screenshots/en/overview.png" alt="Main UI · Overview" width="100%"></p>
<p align="center"><sub>Main UI · Overview (English UI)</sub></p>

<table align="center">
<tr>
<td align="center" width="50%"><img src="docs/assets/screenshots/en/history.png" alt="History · 30 minutes / since boot" width="100%"><br><sub>History · 30 minutes / since boot</sub></td>
<td align="center" width="50%"><img src="docs/assets/screenshots/en/sensors.png" alt="Sensors" width="100%"><br><sub>Sensors</sub></td>
</tr>
<tr>
<td align="center" width="50%"><img src="docs/assets/screenshots/en/settings.png" alt="Settings · appearance / language" width="100%"><br><sub>Settings · appearance / language</sub></td>
<td align="center" width="50%"><img src="docs/assets/screenshots/en/capabilities.png" alt="Capability registry" width="100%"><br><sub>Capability registry</sub></td>
</tr>
</table>

---

## Download 0.5

| Platform | File | Size | Gitee (primary) | GitHub (mirror) |
| --- | --- | --- | --- | --- |
| Windows 10 recommended · WebView2 standard | `GASW-Setup-0.5.exe` | 83.15 MB | [Download](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-Setup-0.5.exe) | [Download](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-Setup-0.5.exe) |
| **Windows 11 recommended · WinUI 3 native (GitHub full offline package, primary download)** | `GASW-WinUI3-Setup-0.5-Offline.exe` | 143.1 MB | — | [Download](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-WinUI3-Setup-0.5-Offline.exe) |
| Windows 11 · WinUI 3 lite package (Gitee mainland fallback, downloads Agent on demand) | `GASW-WinUI3-Setup-0.5.exe` | 88.2 MB | [Download](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-WinUI3-Setup-0.5.exe) | [Download](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-WinUI3-Setup-0.5.exe) |
| On-demand Agent runtime for WinUI 3 | `GASW-AgentRuntime-0.5.zip` | 54.9 MB | [Download](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-AgentRuntime-0.5.zip) | [Download](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-AgentRuntime-0.5.zip) |
| Android 8.0+ | `GASW-android-0.5.apk` | 29.73 MB | [Download](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-android-0.5.apk) | [Download](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW-android.apk) |
| Windows · WinUI 3 (Microsoft Store) | MSIX **full edition** (Agent included) | 114.59 MB | [Microsoft Store](https://apps.microsoft.com/detail/9P1T2NSWT59S) | [Microsoft Store](https://apps.microsoft.com/detail/9P1T2NSWT59S) · [Store upload package](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/download/v0.5/GASW.WinUI-0.5.0.0-x64-store-unsigned.msix) |

- Both Windows installers **run as administrator by default** (UAC elevation); they are unsigned, so SmartScreen may warn.
- **WinUI 3 installer**: its own Fluent-style installer UI, separate directory `%LOCALAPPDATA%\Programs\GASW-WinUI3` and its own uninstaller; it does not install the WebView2 edition; if no Agent is present it downloads and extracts `GASW-AgentRuntime-0.5.zip`; uninstalling removes only WinUI 3 and keeps the Agent, data and the WebView2 edition.
- **WinUI 3 native primary download is now the GitHub full offline package** (`GASW-WinUI3-Setup-0.5-Offline.exe`, 143.1 MB): bundles the Agent runtime so it installs without network; same Fluent installer/uninstaller; does not install the WebView2 edition; shares data with the WebView2 edition; Gitee keeps the 88.2 MB lite package (downloads Agent on demand) as the mainland fallback.
- **Store full-edition MSIX**: bundles the Agent runtime (`Assets/agent.zip`); on first launch it extracts to `%LOCALAPPDATA%\Programs\GASW` and starts the Agent, so no separate install is needed; an existing standard-edition Agent is shared. Locally verified on a clean no-Agent state: install, automatic extraction, Agent start and data loading all succeeded; SHA-256 `BA601C429FEF876B3386DD36AE83532DB503BF4116CE1F0FB09DE4CB781C6018` (unsigned; Store re-signs).
- **Background auto-start (no window)**: the Agent, relay and Cloudflare tunnel start hidden at logon; the WinUI 3 window does not pop up at logon (the app's own background/tray auto-start is planned for 1.0).
- **Shared data**: both Windows editions share the Agent and `%LOCALAPPDATA%\GASW` (config, history, relay binding).
- Android APK keeps the same debug signature since 0.2 and upgrades in place.
- Recommendation: **Windows 11 → WinUI 3 native**; **Windows 10 → WebView2 standard**; a Windows 7 compatibility edition is not part of 0.5 and is planned for 1.0 (WebView2 approach, verified in a VM).
- SHA-256 values and full release notes: [docs/RELEASE-0.5.md](docs/RELEASE-0.5.md)

## Historical release archive

Every release since 0.1 is preserved and mirrored to both Gitee and GitHub (source tags + release assets):

| Version | Gitee Release | GitHub Release |
| --- | --- | --- |
| v0.4 | [v0.4](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.4) | [v0.4](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.4) |
| v0.3.2 | [v0.3.2](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.3.2) | [v0.3.2](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.3.2) |
| v0.3.1 | [v0.3.1](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.3.1) | [v0.3.1](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.3.1) |
| v0.3 | [v0.3](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.3) | [v0.3](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.3) |
| v0.2 | [v0.2](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.2) | [v0.2](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.2) |
| v0.1 | [v0.1](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.1) | [v0.1](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.1) |
| v0.5 (current) | [v0.5](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.5) | [v0.5](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/releases/tag/v0.5) |

## Highlights of 0.5

- **History finalised**: "Last 30 minutes" is the default, plus 1h / 6h / 24h / Since boot; the X axis uses a relative scale for the selected range (`-30m / -20m / -10m / Now`), never wall-clock time; the window follows uptime, so a freshly booted PC never pretends to show a full hour.
- **History curves**: keep the original 0.3/0.4 smooth style (Catmull-Rom + area gradient + fixed 0–100 Y axis); new: separate CPU/GPU temperature curves (never merged or averaged), memory usage in the load chart, independent network throughput, external-device monitor (currently connected storage / USB / Bluetooth / gamepads only).
- **Persisted history**: `%LOCALAPPDATA%\GASW\history.bin`, survives Agent restarts; 5-second samples, 721 points at a full hour; fake 0% memory samples at startup removed.
- **WinUI 3 native**: real Store product identity (`55692B6F.Ga1ahadandScientificWitchery`), .NET self-contained MSIX, Mica/Acrylic, custom accent colour (including `#RRGGBB`), background image and panel opacity; standalone Fluent installer and uninstaller; available on the Microsoft Store.
- **Five-language localization**: Simplified Chinese, Traditional Chinese (Taiwan / Hong Kong), English and Japanese; Android 322 keys × 5, Web 433 messages + 71 rules, WinUI 270 entries + 63 Agent strings; no Chinese app text in EN/JA, zero simplified leftovers in Traditional Chinese.
- **Android history unified with the PC**: "Last 30 minutes" default, plus 1 h / 6 h / 24 h / Since boot; windows are capped by machine uptime, with 5-second sampling
- **Android 0.5**: the old "XP" slot becomes **WinUI 3 UI mode** — selecting it immediately switches to a complete second WinUI 3-style UI (left NavigationView rail, Fluent command bar, WinUI palettes, Mica-like surfaces, 8dp cards); Standard UI stays unchanged; legacy XP preference migrates automatically.
- **Capability registry reliability**: the Agent pushes the registry as soon as the relay link is live; the relay caches it and answers phone requests immediately; relay ticks are throttled to 1 s; Android retries while keeping the last known registry.
- **Full-name branding** across app, installer, tray, service display name, Web console, Android, WinUI and the website.

## What it is

- **Live observation**: CPU/GPU load, memory usage, CPU/GPU temperatures, network throughput, fans, disks; full sensor list and process/game recognition; optional AIDA64/HWiNFO64 + the built-in native provider.
- **History**: 30 minutes / 1 hour / 6 hours / 24 hours / Since boot, 5-second samples, persisted to disk.
- **Capabilities & Quick Launch**: launch apps configured on this PC, media play/pause and next/previous, quiet hours, fan/volume controls; Quick Launch syncs to the phone.
- **Phone companion**: Android client; local / LAN / self-hosted relay (Cloudflare named tunnel); no official public servers.
- **Appearance**: light / dark / system, Mica/Acrylic, custom accent colour, background image and panel opacity.

## What it is not

- Not a remote shell or arbitrary command executor: Quick Launch only accepts items configured on this PC.
- Not a cloud service: no official public servers, no data collection or upload; only if you configure your own relay does data pass through your relay to your phone.
- Does not bundle AIDA64/HWiNFO64 installers (their licences forbid redistribution; the installer only links to official downloads).
- Not a game-cheat/anti-cheat bypass; does not modify system settings or install drivers.

## Quick start

### With 0.5 artifacts

```powershell
# Windows WebView2 standard (administrator)
dist\GASW-Setup-0.5.exe

# Windows WinUI 3 native (administrator; standalone installer)
dist\GASW-WinUI3-Setup-0.5.exe
# If no Agent is installed it downloads and extracts GASW-AgentRuntime-0.5.zip into %LOCALAPPDATA%\Programs\GASW

# Android
apps\android\build-output\GASW-debug.apk
```

### Build from source

```powershell
# Windows Agent (.NET Framework / csc)
powershell -ExecutionPolicy Bypass -File apps\windows-agent\build.ps1

# WebView2 standard installer (builds the Agent first; needs the .tools toolchain)
powershell -ExecutionPolicy Bypass -File tools\build-installer.ps1 -Version 0.5

# WinUI 3 installer (.NET 8 + Windows App SDK 2.7.2)
powershell -ExecutionPolicy Bypass -File tools\build-winui3-installer.ps1 -Version 0.5

# WinUI 3 Store MSIX (real product identity, self-contained .NET, framework-dependent WinAppSDK)
dotnet build apps\windows-winui\Gasw.WinUI.csproj -c Release -p:Platform=x64 -p:WindowsPackageType=MSIX -p:SelfContained=true

# Android (JDK 21 + Android SDK 34)
powershell -ExecutionPolicy Bypass -File apps\android\build.ps1
```

See [docs/BUILD.md](docs/BUILD.md), [docs/WINUI.md](docs/WINUI.md) and [docs/WINDOWS-EDITIONS.md](docs/WINDOWS-EDITIONS.md) for details.

## Repository layout

```text
apps/
  windows-agent/        Windows Agent (C#: sensors/history/capabilities/HTTP/WS/relay client) + Web console
  windows-winui/        WinUI 3 native client (.NET 8 / Windows App SDK 2.7.2)
  android/              Android client (Kotlin/Compose; Standard UI + WinUI 3 UI mode)
  relay/                Self-hosted relay (Node.js: accounts/devices/history ring/forwarding)
installer/              WebView2 standard installer (Setup.cs + payload)
installer-winui3/       WinUI 3 standalone installer (Fluent-style UI + own uninstaller)
tools/                  Build/audit/release scripts
docs/                   Build, capabilities, localization, privacy, Store, WinUI, release notes
```

## Verification

```powershell
# Localization audit (Android 5 locales + PC scan: hard-coded Chinese / simplified leftovers in Traditional)
node tools\audit-l10n.mjs

# Android unit tests + build
powershell -ExecutionPolicy Bypass -File apps\android\build.ps1 -Test

# Relay tests
cd apps\relay; node --test
```

## Documentation

- [docs/RELEASE-0.5.md](docs/RELEASE-0.5.md) — 0.5 release notes, downloads and hashes
- [docs/BUILD.md](docs/BUILD.md) — build and artifact verification
- [docs/CAPABILITIES.md](docs/CAPABILITIES.md) — capability registry and protocol
- [docs/RELAY.md](docs/RELAY.md) — self-hosted relay
- [docs/LOCALIZATION.md](docs/LOCALIZATION.md) — five languages and audits
- [docs/WINUI.md](docs/WINUI.md) / [docs/WINDOWS-EDITIONS.md](docs/WINDOWS-EDITIONS.md) — WinUI 3 and the two-edition plan
- [docs/STORE-LISTING.md](docs/STORE-LISTING.md) — Microsoft Store listing and submission notes
- [docs/PRIVACY.md](docs/PRIVACY.md) — privacy policy
- [Changelog](https://www.liuzifeng.top/en/changelog/) — full release history

## Author

Same handle on Bilibili / Xiaoheihe: **我宣布个事叫我mc玩家**

| Platform | Homepage |
| --- | --- |
| Bilibili | [space.bilibili.com/en/1039201913](https://space.bilibili.com/en/1039201913) |
| Xiaoheihe | [xiaoheihe.cn/app/user/profile/61224411](https://www.xiaoheihe.cn/app/user/profile/61224411) |
| GitHub | [liuzifeng1145](https://github.com/liuzifeng1145) |
| Gitee | [liuzifeng114514](https://gitee.com/liuzifeng114514) |
| Main projects | [Ga1ahad and Scientific Witchery](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery) · [Excalibur](https://github.com/liuzifeng1145/Excalibur) |
| Feedback | [GitHub Issues](https://github.com/liuzifeng1145/Ga1ahad-and-Scientific-Witchery/issues) · [Gitee Issues](https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/issues) |

### Bilibili

![Bilibili profile: web and mobile](docs/assets/authors/bilibili-app.en.png)

### Xiaoheihe

![Xiaoheihe profile: web and mobile](docs/assets/authors/heihe-app.en.png)

## Naming and credits

- Official name: **Ga1ahad and Scientific Witchery** (Chinese: 加拉哈德1号与科学性巫术; abbreviation GASW, technical identifiers only)
- Named after the song of the same title on [Mili](https://projectmili.com/)'s second album *Miracle Milk* (2016); this project is not affiliated with Mili, and cover/lyrics rights belong to their respective owners.
- An independent rework fork of Excαlibur; original copyright and licence notices are in [LICENSE](LICENSE).

## Licence

MIT License — see [LICENSE](LICENSE).
