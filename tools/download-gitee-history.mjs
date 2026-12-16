import fs from 'node:fs';
import path from 'node:path';
import { spawnSync } from 'node:child_process';

const repo = 'liuzifeng114514/Ga1ahad-and-Scientific-Witchery';
const api = `https://gitee.com/api/v5/repos/${repo}`;
const outRoot = path.resolve(process.argv[2] || '.build/gh-archive');
fs.mkdirSync(outRoot, { recursive: true });

const releases = await (await fetch(`${api}/releases?per_page=100`)).json();
const old = releases.filter((r) => /^v0\.[1-4](\.\d+)?$/.test(r.tag_name)).sort((a, b) => a.tag_name.localeCompare(b.tag_name, undefined, { numeric: true }));
console.log('old releases:', old.map((r) => r.tag_name).join(', '));

for (const rel of old) {
  const dir = path.join(outRoot, rel.tag_name);
  fs.mkdirSync(dir, { recursive: true });
  const meta = { tag: rel.tag_name, name: rel.name, body: rel.body || '', assets: [] };
  for (const a of rel.assets || []) {
    if (/\.(zip|tar\.gz)$/.test(a.name)) continue;
    const dest = path.join(dir, a.name);
    if (fs.existsSync(dest) && fs.statSync(dest).size > 0) {
      console.log('skip existing', rel.tag_name, a.name, fs.statSync(dest).size);
      meta.assets.push({ name: a.name, file: dest, size: fs.statSync(dest).size });
      continue;
    }
    console.log('download', rel.tag_name, a.name, '...');
    const res = await fetch(a.browser_download_url);
    if (!res.ok) throw new Error(`download failed ${a.name}: ${res.status}`);
    const buf = Buffer.from(await res.arrayBuffer());
    fs.writeFileSync(dest, buf);
    console.log('  done', a.name, (buf.length / 1048576).toFixed(1) + 'MB');
    meta.assets.push({ name: a.name, file: dest, size: buf.length });
  }
  fs.writeFileSync(path.join(dir, 'meta.json'), JSON.stringify(meta, null, 2), 'utf8');
}
console.log('ALL DOWNLOADED');
