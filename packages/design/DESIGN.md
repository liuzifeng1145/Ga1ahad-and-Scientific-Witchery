# Excαlibur Design System — "Aether Glass"

A calm, dense, Apple-grade monitoring surface. Reference points: iOS 17 Settings +
Screen Time usage rings, Apple Health cards, macOS System Settings insets. Dark is
the primary theme; light must be a first-class citizen, not an afterthought.

Brand: *Excαlibur* — Mili reference. The alpha is part of the wordmark: `Excαlibur`.
Never write `Excalibur` in UI copy. Accent is an iridescent aether gradient
(violet → cyan) used sparingly: one hero element per screen.

## 1. Colour tokens

| token | dark | light | use |
| --- | --- | --- | --- |
| `bg` | `#08090C` | `#F2F2F7` | window background |
| `bg-2` | `#0E1015` | `#FFFFFF` | grouped list background |
| `card` | `#15171E` | `#FFFFFF` | card fill |
| `card-2` | `#1C1F27` | `#F7F7FA` | nested / pressed fill |
| `stroke` | `rgba(255,255,255,.075)` | `rgba(0,0,0,.065)` | 1px hairlines |
| `text` | `#F4F5F7` | `#0B0C10` | primary |
| `text-2` | `#9AA1AF` | `#6B7280` | secondary |
| `text-3` | `#656C7A` | `#9CA3AF` | tertiary / units |
| `sep` | `rgba(255,255,255,.08)` | `rgba(60,60,67,.20)` | separators |
| `fill` | `rgba(255,255,255,.06)` | `rgba(120,120,128,.12)` | tracks, chips |
| `accent-a` | `#8B5CF6` | `#7C3AED` | gradient start |
| `accent-b` | `#22D3EE` | `#0891B2` | gradient end |
| `ok` | `#30D158` | `#248A3D` | online, healthy |
| `warn` | `#FFD60A` | `#B25000` | warning |
| `crit` | `#FF453A` | `#D70015` | critical |

Semantic series colours (same in both themes, tuned per theme):

| series | dark | light |
| --- | --- | --- |
| CPU | `#A78BFA` | `#7C3AED` |
| GPU | `#38BDF8` | `#0284C7` |
| Memory | `#34D399` | `#059669` |
| Storage | `#60A5FA` | `#2563EB` |
| Network ↓ | `#FBBF24` | `#B45309` |
| Network ↑ | `#F472B6` | `#BE185D` |
| Temp | `#FB7185` | `#E11D48` |
| Fan | `#94A3B8` | `#475569` |

Rules: never more than 2 accent hues per card; gradient is used for the *hero ring*
and the app mark only; every number is tabular-nums.

## 2. Type scale

Font stack: `-apple-system, BlinkMacSystemFont, "SF Pro Text", "Segoe UI Variable Text",
"Segoe UI", Roboto, "Helvetica Neue", Arial, "Noto Sans SC", "PingFang SC", "Microsoft YaHei", sans-serif`.

| role | size / line | weight | tracking |
| --- | --- | --- | --- |
| LargeTitle | 34 / 41 | 700 | -0.4 |
| Title1 | 28 / 34 | 700 | -0.3 |
| Title2 | 22 / 28 | 600 | -0.2 |
| Headline | 17 / 22 | 600 | -0.1 |
| Body | 17 / 22 | 400 | 0 |
| Callout | 16 / 21 | 400 | 0 |
| Subhead | 15 / 20 | 400 | 0 |
| Footnote | 13 / 18 | 400 | 0 |
| Caption | 12 / 16 | 400 | 0.1 |
| Mono | 13 / 18 | 500 | 0 | (metrics identifier, mono stack)

Numbers: `font-variant-numeric: tabular-nums`. Big metric values use 44/48 w600 with
-1.2 tracking (the "hero number").

## 3. Spacing, radius, elevation

* Spacing scale: 4, 8, 12, 16, 20, 24, 32, 40. Screen gutter **16**. Card padding **16** (compact 14).
* Radius: `sm 10`, `md 14`, `lg 20`, `xl 28`, `pill 999`. Cards use **20**; sheets **28** top corners.
* Elevation dark: `0 1px 0 rgba(255,255,255,.04) inset, 0 8px 24px rgba(0,0,0,.45)`.
  Light: `0 1px 2px rgba(0,0,0,.06), 0 8px 24px rgba(0,0,0,.06)`.
* Hairlines are 1 physical px (`0.5px` CSS on 2x), never a full 1px border on all sides —
  use inset separators between rows.

## 4. Motion

* Standard curve `cubic-bezier(.32,.72,0,1)`, 280 ms; springs for interactive elements
  `response .35, dampingFraction .82`.
* Numbers animate by interpolating the value, never the layout.
* Ring arcs animate stroke-dashoffset 450 ms; sparkline draws left→right 600 ms once, then morphs.
* Respect `prefers-reduced-motion`: no springs, opacity-only.

## 5. Layout archetypes

**Large-title navigation.** 34 pt title, collapses to a 17 pt centered title with a
translucent blurred bar once scrolled 32 px. Right-side circular icon buttons (36 pt,
`fill` background) for add/refresh/settings.

**Inset grouped list** (Settings/Sensors): rounded 20 card, rows 52 pt min, 16 pt
horizontal inset, leading 28 pt icon tile (radius 7, semantic tint at 18 % opacity),
title 17, trailing value 17 `text-2` tabular, hairline separator inset 60 from left.

**Hero ring card.** 2×2 ring grid on phone: 148 pt ring, 10 pt stroke, rounded caps,
track = 12 % white. Centre: value 28/`semibold` + unit 12 `text-3` underneath.
Label + threshold colour under the ring. Tapping a ring opens its detail sheet.

**Metric card.** Title row (icon + name + trailing chevron), big number, sub-line,
then a 56 pt sparkline with 18 % gradient fill. Cards 20 radius, 16 padding, 12 gap.

**Status pill.** 6 pt dot + 12 pt caption uppercase tracking .08em; online green,
stale amber, offline red, paused slate.

**Tab bar.** 5 items max (Overview / Sensors / Processes / History / Settings), 49 pt +
safe area, translucent blur `saturate(180%) blur(20px)`, selected tint = accent-a,
unselected `text-3`, 10 pt labels.

## 6. Component notes

* **RingGauge** — value 0…1, optional second (thin) arc for min/max; colour semantic;
  warning state swaps arc to `warn`/`crit` and adds a 2 px outer glow.
* **Sparkline** — monotone cubic interpolation, 2 pt line, 18 % → 0 gradient fill, no axes,
  optional end dot pulsing when live.
* **SensorRow** — name, source chip (`AIDA64` / `HWiNFO` / `Native`, 10 pt uppercase,
  `fill` bg), value + unit right aligned, tap → line chart sheet with min/avg/max.
* **ProcessRow** — 2-line: name + pid; trailing CPU %, thin 3 pt bar under the row tinted by load.
* **EmptyState** — 64 pt glyph in `fill` circle, Title2, one-line Subhead in `text-2`,
  primary button (pill, 48 pt, gradient only for the single primary CTA on that screen).
* **Sheet** — 28 radius top, grabber 36×5, 20 padding, detents: 55 % and full.
* **Skeleton** — shimmer used only on first load, max 800 ms.

## 7. Copy

Chinese-first UI with an English voice option. Tone: quiet, technical, confident.
Device states: 在线 / 休眠 / 离线 / 已暂停. Sensor source chips stay Latin
(`AIDA64`, `HWiNFO`, `NATIVE`). Units always separated by a thin space.

The app mark: a 24 pt alpha `α` inside a 1.5 pt gradient-stroked circle; the letter is
clipped by the circle on the right, echoing a blade. Wordmark `Excαlibur` in Title1
with the `α` in `accent-b`.
