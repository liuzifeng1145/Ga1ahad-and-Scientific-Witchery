// Tiny static server for UI screenshots: serves web/ and stubs the agent API.
import { createServer } from 'node:http';
import { readFileSync, existsSync } from 'node:fs';
import path from 'node:path';

const root = path.join(import.meta.dirname, '..', 'apps', 'windows-agent', 'web');
const port = Number(process.argv[2] || 8901);

const json = (res, body) => {
  res.writeHead(200, { 'content-type': 'application/json' });
  res.end(JSON.stringify(body));
};

const types = { '.html': 'text/html; charset=utf-8', '.css': 'text/css; charset=utf-8', '.js': 'application/javascript; charset=utf-8' };

createServer((req, res) => {
  const url = new URL(req.url, 'http://x');
  if (url.pathname === '/api/state') {
    return json(res, {
      hello: { device: { id: 'dev_demo', name: 'X79 WORKSTATION' }, mode: 'direct', auth: 'none' },
      snapshot: {
        type: 'snapshot',
        device: {
          id: 'dev_demo', name: 'X79 WORKSTATION', host: 'DESKTOP-X79',
          os: 'Windows 11 Pro for Workstations', osBuild: '29648.1000', agentVersion: '1.0.0',
          board: 'HUANANZHI X79-16D', cpuModel: 'Intel Xeon E5-2696 v2 @ 2.50GHz',
          cpuCores: 12, cpuThreads: 24, gpuModel: 'NVIDIA GeForce RTX 2080', memTotal: 34282795008,
        },
        sources: { primary: 'aida64', confidence: 0.98, items: [
          { id: 'aida64', label: 'AIDA64 Extreme', state: 'live', detail: 'shared memory · 10 ms', sensors: 84 },
          { id: 'hwinfo', label: 'HWiNFO64', state: 'absent', detail: 'not running' },
          { id: 'native', label: 'Excαlibur Native', state: 'live', detail: 'WMI · PDH · NVML', sensors: 46 },
        ] },
        sensors: [], thresholds: [],
        games: [
          { name: 'Cyberpunk2077.exe', start: Date.now() / 1000 - 5400, end: Date.now() / 1000 - 3600, fpsAvg: 78.4, fpsMin: 52, fpsMax: 96 },
          { name: 'ForzaHorizon5.exe', start: Date.now() / 1000 - 90000, end: Date.now() / 1000 - 88200, fpsAvg: 112.6, fpsMin: 88, fpsMax: 141 },
        ],
      },
      tick: {
        type: 'tick', seq: 12, ts: Date.now() / 1000, uptimeSec: 28138,
        metrics: {
          cpu: { load: 42, temp: 61, clock: 3100, power: 95.2, voltage: 1.048, cores: [] },
          gpu: { load: 37, temp: 48, hotspot: 62, memUsed: 2109509632, memTotal: 8589934592, power: 112.5, clock: 1515, fanPercent: 69, name: 'NVIDIA GeForce RTX 2080' },
          memory: { used: 16307453952, total: 34282795008, cached: 891498496, speed: 1600 },
          storage: [{ id: 'C:', label: '系统', used: 225557954560, total: 253965418496, temp: 41, readBps: 1200000 }],
          network: { downBps: 1013884, upBps: 64056, ifaces: [{ name: '以太网', ip: '192.168.10.23', linkMbps: 1000 }] },
          power: { plugged: true, batteryPercent: null },
          powerTotals: { cpu: 95.2, gpu: 112.5, psu: null, estimate: 253 },
          game: { fps: 96, name: 'Cyberpunk2077.exe', source: 'aida64' },
          fans: [{ name: 'CPU Fan', rpm: 1520 }],
        },
        sensors: {}, processes: [],
        hist: { step: 2, cpu: [40, 42, 44], gpu: [30, 33, 37], mem: [40, 41, 42], temp: [58, 60, 61], netDown: [400000, 800000, 1013884], netUp: [20000, 40000, 64056] },
      },
    });
  }
  if (url.pathname === '/api/pair') return json(res, { pin: '4821', endpoints: ['ws://192.168.10.23:8899/ws'], device: { id: 'dev_demo', name: 'X79 WORKSTATION' } });
  if (url.pathname === '/api/games') return json(res, { games: [
    { name: 'Cyberpunk2077.exe', start: Date.now() / 1000 - 5400, end: Date.now() / 1000 - 3600, fpsAvg: 78.4, fpsMin: 52, fpsMax: 96 },
    { name: 'ForzaHorizon5.exe', start: Date.now() / 1000 - 90000, end: Date.now() / 1000 - 88200, fpsAvg: 112.6, fpsMin: 88, fpsMax: 141 },
  ] });
  if (url.pathname === '/api/media/onboarding') return json(res, { exists: false, hint: 'drop onboarding.mp3' });
  if (url.pathname === '/api/relay/status') return json(res, { state: 'live', detail: '已通过中继在线', relayUrl: 'https://relay.example.com', linked: true, connected: true, account: { name: 'Mili', email: '' }, deviceId: 'dev_demo' });
  if (url.pathname === '/api/relay/providers') return json(res, { providers: [{ id: 'local', label: '本地账户', kind: 'local', ready: true, initialized: true, name: 'Mili' }] });
  if (url.pathname === '/api/relay/local/status') return json(res, { enabled: true, initialized: true, name: 'Mili' });
  if (url.pathname === '/api/relay/pair-code') return json(res, { code: '547015', expiresIn: 300 });

  const file = path.join(root, url.pathname === '/' ? 'index.html' : url.pathname);
  if (!file.startsWith(root) || !existsSync(file)) {
    res.writeHead(404); res.end('not found'); return;
  }
  res.writeHead(200, { 'content-type': types[path.extname(file)] || 'application/octet-stream' });
  res.end(readFileSync(file));
}).listen(port, '127.0.0.1', () => console.log('preview on', port));
