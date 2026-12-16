# Microsoft Store listing copy · English (en)

> Product: Microsoft Store · `Ga1ahad and Scientific Witchery` 0.5.0 (WinUI 3 native)
> Paste each section into the matching Partner Center field; add `Features` one item at a time (max 20).

## Product name
Ga1ahad and Scientific Witchery

## Short description (if the page has this field, ≤270 chars)
Your PC as a room: live hardware utilization, separate CPU/GPU temperatures, memory usage, network throughput, external devices and history, plus quick launch and media controls. WinUI 3 native UI; data stays on your PC.

## Description
Ga1ahad and Scientific Witchery is a desktop orchestrator for one machine: it brings hardware observation, capabilities, quick launch and automation together like a smart home for your PC. This release is the WinUI 3 native edition, optimised for Windows 11 and built with Fluent / Mica surfaces. Your data stays on your PC by default.

Live observation
The Overview shows CPU/GPU load, memory usage, separate CPU and GPU temperatures, network throughput, fans and disks. The Sensors page lists all available sensors; the Processes page shows per-process usage and recognises running games. Optional AIDA64 / HWiNFO64 shared memory is supported, and the built-in native provider works without third-party tools.

History
The History page defaults to the last 30 minutes, with 1 hour, 6 hours, 24 hours and Since boot. The X axis uses a relative scale for the selected range (-30m / -20m / -10m / Now), not wall-clock time; the window follows uptime so a freshly booted PC never pretends to show a full hour. Curves are drawn from 5-second samples: CPU and GPU temperatures are independent lines; memory usage sits in the load chart; download and upload are independent; the external-device monitor lists only currently connected storage, USB, Bluetooth and gamepads. History is persisted to disk and survives restarts.

Capabilities and Quick Launch
Collect everyday actions under Capabilities: launch apps configured on this PC, control media playback (play/pause, previous/next), and inspect device and scene state. Quick Launch entries can be added or removed freely and sync to the phone's capability page.

Appearance
Light, dark and follow-system themes; Mica / Acrylic surfaces; custom accent colour (including a #RRGGBB hex value); custom background image with panel opacity that applies only when a background is set.

Languages
Simplified Chinese, Traditional Chinese (Taiwan / Hong Kong), English and Japanese; switch languages instantly in Settings.

Phone companion
With the Android client you can view the same PC's live data and capabilities from your phone. You choose the data path: local, LAN, or a relay you deploy yourself. There are no official public servers.

Privacy
No analytics, no ads, no crash-reporting SDK, no account required. Hardware readings, process names and device information are processed locally; data leaves your PC only if you configure your own relay to forward it to your phone. Privacy policy: https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/blob/master/docs/PRIVACY.md

System notes
Windows 11 is recommended. Minimum: Windows 10 version 1809 (build 17763) x64. Windows 10 users can also use the WebView2 standard edition on the website. The Store MSIX bundles the Agent runtime; on first launch it extracts and starts the Agent automatically (no separate install needed; an existing standard-edition Agent is shared). The client connects over 127.0.0.1:8902.

## What's new in this version
0.5.0 · First Microsoft Store release of the WinUI 3 native edition.

- New WinUI 3 native UI: Fluent / Mica / Acrylic surfaces, left navigation, custom accent colour (including hex), background image and panel opacity.
- History: last 30 minutes by default, plus 1h / 6h / 24h / Since boot; relative time axis; separate CPU and GPU temperature curves; memory usage in the load chart; independent network throughput; external-device monitor (connected only); 5-second sampling; persisted across restarts.
- Full five-language localization: Simplified Chinese, Traditional Chinese (Taiwan / Hong Kong), English and Japanese.
- Software name unified to the full name Ga1ahad and Scientific Witchery.
- Complete sensors, processes, data sources, capabilities, Quick Launch and media controls.

## Features (add one at a time, 12 suggested)
1. Live CPU/GPU load, memory usage, temperatures, network, fans and disk readings
2. History: last 30 minutes / 1 hour / 6 hours / 24 hours / Since boot, 5-second sampling
3. Separate CPU and GPU temperature curves — never merged or averaged
4. Memory usage in the load chart with clear colour and text legends
5. Independent download and upload network stats
6. External-device monitor: only currently connected storage, USB, Bluetooth and gamepads
7. History persisted to disk across restarts
8. Full sensor list, process usage and game detection
9. Optional AIDA64 / HWiNFO64 shared memory plus the built-in native provider
10. Quick Launch: add/remove local apps and sync them to your phone
11. Media controls: play/pause, previous/next
12. Appearance: light / dark / system, Mica / Acrylic, custom accent colour and background image
13. Five languages: Simplified Chinese, Traditional Chinese (Taiwan / Hong Kong), English and Japanese
14. Android companion with local, LAN or self-hosted relay paths
15. No ads, no analytics, no account; data stays on your PC by default

## Privacy policy URL
https://gitee.com/liuzifeng114514/Ga1ahad-and-Scientific-Witchery/blob/master/docs/PRIVACY.md

## Support URL
https://site.liuzifeng.top/Ga1ahad-and-Scientific-Witchery/en/

## System requirements
- OS: Windows 10 version 1809 (build 17763) or later, x64; Windows 11 recommended
- Runtime: .NET 8 runtime is bundled in the package; Windows App Runtime 2.7.2 is provided by the Store
- Other: the full MSIX bundles the Agent (auto-extracted and started on first launch; an existing standard-edition Agent is shared); the WinUI 3 client connects over 127.0.0.1:8902
- Optional: AIDA64 / HWiNFO64 shared memory (more sensor readings); self-hosted relay (remote access)

## Age rating recommendation
Everyone / 3+. No violence, adult content, gambling, user-generated content, ads or in-app purchases. Optional networking is only between your own devices / self-hosted relay; no public social features.

## Category recommendation
Primary: Developer tools → Subcategory: Utilities
Secondary (optional): Utilities + tools; if a subcategory is forced for the secondary, leave it blank if possible, otherwise Backup + manage.
Why: Utilities + tools only offers Backup + manage / File managers subcategories, neither fits; Developer tools → Utilities fits system monitoring / process / diagnostics better, and Store peers Radiograph and Smart System Monitor are listed under Developer tools.

## Search terms suggestion (limit: ≤30 chars each, up to 7 terms, 21 unique words total)
hardware monitor / system monitor / temperature monitor / CPU monitor / GPU monitor / process manager / remote monitor
