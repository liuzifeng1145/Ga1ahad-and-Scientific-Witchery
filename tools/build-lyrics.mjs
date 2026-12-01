// Build the static lyrics list for both language pages from an .lrc file.
// usage: node tools/build-lyrics.mjs path/to/song.lrc
import { readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

const root = process.cwd();
const input = process.argv[2];
if (!input) {
  console.error('usage: node tools/build-lyrics.mjs <song.lrc>');
  process.exit(2);
}

const esc = (s) => s.replaceAll('&', '&amp;').replaceAll('<', '&lt;').replaceAll('>', '&gt;').replaceAll('"', '&quot;');

const rows = [];
for (const raw of readFileSync(input, 'utf8').split(/\r?\n/)) {
  const m = raw.match(/^\[(\d{1,2}):(\d{2}(?:\.\d{1,3})?)\](.*)$/);
  if (!m) continue;
  const t = Number(m[1]) * 60 + Number(m[2]);
  const text = m[3].trim();
  rows.push({ t, text });
}
rows.sort((a, b) => a.t - b.t);

const items = rows.map(({ t, text }) => {
  const stamp = t.toFixed(2);
  if (!text) return `            <li class="lyric-line is-gap" data-t="${stamp}" aria-hidden="true"></li>`;
  return `            <li class="lyric-line" data-t="${stamp}"><span class="lyric-text">${esc(text)}</span></li>`;
}).join('\n');

const block = `<!-- LYRICS:START -->\n${items}\n            <!-- LYRICS:END -->`;
let changed = 0;
for (const page of ['site/index.html', 'site/en/index.html']) {
  const file = join(root, page);
  const html = readFileSync(file, 'utf8');
  const re = /<!-- LYRICS:START -->[\s\S]*?<!-- LYRICS:END -->/;
  if (!re.test(html)) { console.error(`markers missing in ${page}`); continue; }
  writeFileSync(file, html.replace(re, block), 'utf8');
  changed++;
}
console.log(`lyrics: ${rows.length} lines, empty ${rows.filter(r => !r.text).length}, pages ${changed}`);
