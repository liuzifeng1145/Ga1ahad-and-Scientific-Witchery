// Static QA for site/: local asset refs, bilingual structure parity, lyrics count.
import { existsSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';

const root = process.cwd();
const pages = ['site/index.html', 'site/en/index.html'];
let fail = 0;
const check = (ok, label) => { console.log(`${ok ? '[ok]' : '[x] '} ${label}`); if (!ok) fail++; };

const stats = [];
for (const rel of pages) {
  const file = join(root, rel);
  const html = readFileSync(file, 'utf8');
  const base = dirname(file);
  const refs = [...html.matchAll(/(?:href|src)="([^"]+)"/g)].map(m => m[1]);
  const local = refs.filter(r => !/^(#|https?:|mailto:|data:|javascript:)/.test(r));
  const missing = local.filter(r => !existsSync(resolve(base, r.split('#')[0].split('?')[0])));
  check(missing.length === 0, `${rel}: ${local.length} local refs, missing ${missing.length}${missing.length ? ' -> ' + missing.join(', ') : ''}`);

  const sections = (html.match(/class="section-head/g) || []).length;
  const lyrics = (html.match(/class="lyric-line/g) || []).length;
  const lang = (html.match(/<html lang="([^"]+)"/) || [])[1];
  check(!!lang, `${rel}: html lang is set (${lang})`);
  check(lyrics > 60, `${rel}: lyrics injected (${lyrics} lines)`);
  stats.push({ rel, sections, lyrics, lang });
}

check(stats[0].sections === stats[1].sections, `zh/en section parity (${stats[0].sections} vs ${stats[1].sections})`);
check(stats[0].lyrics === stats[1].lyrics, `zh/en lyrics parity (${stats[0].lyrics} vs ${stats[1].lyrics})`);

const required = [
  'site/assets/css/site.css', 'site/assets/js/site.js', 'site/assets/img/mark.svg',
  'site/assets/img/ga1ahad-cover.jpg', 'site/assets/lyrics/ga1ahad.lrc',
];
for (const r of required) check(existsSync(join(root, r)), `asset ${r}`);

if (fail) { console.log(`SITE CHECK FAILED (${fail})`); process.exit(1); }
console.log('SITE CHECK OK');
