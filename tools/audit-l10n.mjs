// GASW 0.5 localization audit: Android string resource parity + hardcoded Chinese,
// plus a rough PC console scan. Run: node tools/audit-l10n.mjs
import fs from 'node:fs';
import path from 'node:path';

const root = path.resolve('.');
const androidRes = path.join(root, 'apps/android/app/src/main/res');
const locales = ['values', 'values-en', 'values-ja', 'values-zh-rTW', 'values-zh-rHK'];
const zhRe = /[\u4e00-\u9fff]/g;

function readStrings(locale) {
  const p = path.join(androidRes, locale, 'strings.xml');
  if (!fs.existsSync(p)) return null;
  const xml = fs.readFileSync(p, 'utf8');
  const map = new Map();
  for (const m of xml.matchAll(/<string\s+name="([^"]+)"[^>]*>([\s\S]*?)<\/string>/g)) map.set(m[1], m[2]);
  return map;
}

const maps = Object.fromEntries(locales.map(l => [l, readStrings(l)]));
const allKeys = new Set();
for (const m of Object.values(maps)) if (m) for (const k of m.keys()) allKeys.add(k);

const keyReport = {};
for (const l of locales) {
  const m = maps[l];
  if (!m) { keyReport[l] = { keys: 0, missing: allKeys.size }; continue; }
  keyReport[l] = { keys: m.size, missing: [...allKeys].filter(k => !m.has(k)).length };
}

function stripComments(s) {
  return s.replace(/\/\*[\s\S]*?\*\//g, '').replace(/(^|[^:])\/\/.*$/gm, '$1');
}

const ktDir = path.join(root, 'apps/android/app/src/main/java');
const ktFiles = [];
(function walk(d) {
  for (const e of fs.readdirSync(d, { withFileTypes: true })) {
    const p = path.join(d, e.name);
    if (e.isDirectory()) walk(p);
    else if (e.name.endsWith('.kt')) ktFiles.push(p);
  }
})(ktDir);

const hard = [];
let hardTotal = 0;
for (const f of ktFiles) {
  const s = stripComments(fs.readFileSync(f, 'utf8'));
  const m = s.match(zhRe);
  if (m && m.length) {
    hardTotal += m.length;
    hard.push({ file: path.relative(root, f).replace(/\\/g, '/'), matches: m.length });
  }
}
hard.sort((a, b) => b.matches - a.matches);

const pcFiles = ['apps/windows-agent/web/index.html', 'apps/windows-agent/web/app.js', 'apps/windows-agent/web/i18n.js'];
const pc = pcFiles.map(p => {
  const s = fs.readFileSync(path.join(root, p), 'utf8');
  return { file: p, chinese: (s.match(zhRe) || []).length };
});

const report = {
  android: { locales: keyReport, hardcodedChinese: hardTotal, topFiles: hard.slice(0, 10) },
  pc: { files: pc },
  generatedAt: new Date().toISOString(),
};
console.log(JSON.stringify(report, null, 2));
