# Contributing to GASW

GASW is a small, opinionated desktop-orchestration project. Changes should make the
capability → scene → automation model more coherent, not just add surface area.

## Ground rules

1. **Do not touch `baseline/`.** It holds the read-only Excαlibur 1.2 installers used
   for provenance and regression. Builds must never write there.
2. **Do not ship music.** The onboarding flow is intentionally silent; there is no
   `onboarding.*` audio in the installer payload. Website BGM stays outside the app.
3. **Keep the original framework stable.** Add capabilities behind the existing
   agent/relay/console boundaries instead of rewriting a subsystem for one feature.
4. **No secrets.** Keystores, tokens, relay `.env` and user data never enter git.

## Workflow

```powershell
git switch -c feat/capability-registry
# edit
.\apps\android\build.ps1 -Test      # Android compile + unit tests
.\apps\windows-agent\build.ps1      # Windows agent compile
.\tools\build-installer.ps1         # installer payload
node tools\brand-audit.mjs          # legacy-brand guard
```

Before opening a PR:

- build both targets and run `tools\verify-build.ps1`;
- run `node tools\brand-audit.mjs`;
- update `ROADMAP.md` and `docs/DECISIONS.md` when the change alters scope;
- keep the diff focused; do not reformat files you did not need to touch.

## Commit style

Conventional commits, Chinese or English body is fine:

```
feat(agent): add capability registry endpoint
fix(site): keep lyrics panel from covering the BGM pill
docs: record the 0.1.0-alpha signing decision
chore(android): rename Exc* design tokens to Gasw*
```

One logical change per commit. Do not commit `dist/`, `build-output/`, `.build/`,
`node_modules/`, `.tools/`, generated audio, or installers.

## Code expectations

- Kotlin: keep pure logic in `data/` testable without Android; add unit tests for
  parsing, formatting and state folding. UI composables stay thin.
- C#: no new runtime dependencies on .NET Framework 4.8; keep the agent a single
  exe + `web/`; write logs through the existing `Log` helper.
- PowerShell: files with non-ASCII text must be UTF-8 **with BOM** (Windows
  PowerShell 5.1 reads them as ANSI otherwise). Build scripts should fail loudly.
- Web: no build step, no CDN; progressive enhancement (`html.js`), keyboard access,
  and `prefers-reduced-motion` respected.
- Site copy: Chinese is the source of truth; update `site/en/index.html` in the same
  change so the two pages keep identical structure.

## Security

- LAN access is guarded by the rotating PIN; do not add an unauthenticated route that
  mutates machine state.
- Relay tokens are stored hashed server-side; never log them.
- Capability calls must validate their parameters and be auditable.

## Licensing

By contributing you agree your changes are licensed under the repository's MIT
license. Keep upstream attribution (`NOTICE`) and third-party notices intact.
