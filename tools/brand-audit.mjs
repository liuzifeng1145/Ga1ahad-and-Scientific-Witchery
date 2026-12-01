// Guard against legacy Excαlibur identifiers leaking into shipped code.
// Attribution strings (LICENSE/NOTICE/docs) are intentionally allowed.
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join, relative } from 'node:path';

const root = process.cwd();
const scanDirs = ['apps', 'installer', 'site', 'packages', 'tools'];
const skipDirs = new Set(['node_modules', '.git', '.tools', '.build', 'dist', 'build', 'build-output', '.gradle', 'assets']);
const exts = new Set(['.cs', '.kt', '.kts', '.xml', '.html', '.js', '.mjs', '.css', '.json', '.ps1', '.cmd', '.md', '.properties']);
const forbidden = [
  ['cn.excalibur', 'old Android package id'],
  ['Excalibur.Agent', 'old Windows executable name'],
  ['Excalibur-Setup', 'old installer name'],
  ['Excalibur-android', 'old APK name'],
  ['EXCALIBUR_DATA_DIR', 'old data-dir env var'],
  ['EXCALIBUR_TLS_INSECURE', 'old TLS env var'],
  ['/api/media/onboarding', 'removed onboarding-audio route'],
  ['Mili《GASW》', 'wrong song credit'],
  ['Mili’s “GASW”', 'wrong song credit'],
  ['exa-', 'old localStorage prefix'],
  ['api.github.com/repos/dasabi114514/GASW', 'dead update endpoint'],
];

const hits = [];
function walk(dir) {
  for (const name of readdirSync(dir)) {
    const p = join(dir, name);
    const st = statSync(p);
    if (st.isDirectory()) { if (!skipDirs.has(name)) walk(p); continue; }
    const dot = name.lastIndexOf('.');
    if (dot < 0 || !exts.has(name.slice(dot).toLowerCase())) continue;
    if (p.endsWith('brand-audit.mjs')) continue;
    let text;
    try { text = readFileSync(p, 'utf8'); } catch { continue; }
    const lines = text.split(/\r?\n/);
    for (const [needle, why] of forbidden) {
      lines.forEach((line, i) => {
        if (line.includes(needle)) hits.push({ file: relative(root, p), line: i + 1, needle, why });
      });
    }
  }
}
for (const d of scanDirs) {
  try { walk(join(root, d)); } catch { /* missing dir is fine */ }
}

if (!hits.length) {
  console.log('BRAND AUDIT OK — no legacy functional identifiers found');
  process.exit(0);
}
for (const h of hits) console.log(`${h.file}:${h.line}  ${h.needle}  (${h.why})`);
console.log(`BRAND AUDIT FAILED — ${hits.length} hit(s)`);
process.exit(1);
