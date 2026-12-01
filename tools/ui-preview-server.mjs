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
          os: 'Windows 11 Pro for Workstations', osBuild: '29648.1000', agentVersion: '0.1dev',
          board: 'HUANANZHI X79-16D', cpuModel: 'Intel Xeon E5-2696 v2 @ 2.50GHz',
          cpuCores: 12, cpuThreads: 24, gpuModel: 'NVIDIA GeForce RTX 2080', memTotal: 34282795008,
        },
        sources: { primary: 'aida64', confidence: 0.98, items: [
          { id: 'aida64', label: 'AIDA64 Extreme', state: 'live', detail: 'shared memory · 10 ms', sensors: 84 },
          { id: 'hwinfo', label: 'HWiNFO64', state: 'absent', detail: 'not running' },
          { id: 'native', label: 'GASW Native', state: 'live', detail: 'WMI · PDH · NVML', sensors: 46 },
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
  if (url.pathname === '/api/capabilities') return json(res, {
    ok: true,
    capabilities: [
      { id: 'media.transport', name: '媒体播放控制', group: '媒体', state: 'ready', risk: 'low',
        description: '控制 Windows 当前媒体会话：播放 / 暂停、上一首、下一首。场景可调用它切歌或静音前暂停。',
        params: [{ name: 'action', type: 'enum', required: true, options: ['playpause', 'next', 'prev'] }] },
      { id: 'fan.manual', name: '风扇手动转速', group: '散热', state: 'ready', risk: 'medium',
        description: '设置 GPU 风扇百分比（30–100）。低于 30% 会被拒绝；无 NVIDIA GPU 或 NVML 不可用时调用失败。',
        params: [{ name: 'percent', type: 'number', required: true, min: 30, max: 100 }] },
      { id: 'fan.auto', name: '风扇恢复自动', group: '散热', state: 'ready', risk: 'low',
        description: '结束手动/曲线控制，把风扇交还给驱动或厂商工具。', params: [] },
      { id: 'device.rename', name: '设备重命名', group: '设备', state: 'ready', risk: 'low',
        description: '修改当前电脑在手机与中继上的显示名称。',
        params: [{ name: 'name', type: 'string', required: true, min: 1, max: 64 }] },
      { id: 'volume.set', name: '主音量', group: '媒体', state: 'planned', risk: 'low', target: '1.0',
        description: '设置 Windows 主音量。当前版本尚未接入 Core Audio，计划在 0.2 能力批次实现。',
        params: [{ name: 'percent', type: 'number', required: true, min: 0, max: 100 }] },
      { id: 'display.brightness', name: '屏幕亮度', group: '显示', state: 'planned', risk: 'low', target: '后续',
        description: '设置屏幕亮度。台式机通常不支持；计划先检测 WMI 亮度接口再暴露。',
        params: [{ name: 'percent', type: 'number', required: true, min: 0, max: 100 }] },
      { id: 'focus.dnd', name: '免打扰', group: '专注', state: 'planned', risk: 'low', target: '1.0',
        description: '开启/关闭 Windows 通知免打扰。需要接入专注助手/通知状态，当前未实现。',
        params: [{ name: 'enabled', type: 'boolean', required: true }] },
      { id: 'process.launch', name: '启动进程', group: '进程', state: 'planned', risk: 'high', target: '1.0',
        description: '启动一个可执行文件或 URI。出于安全考虑会先做白名单与参数校验，当前未实现。',
        params: [{ name: 'target', type: 'string', required: true }] },
    ],
    audit: [
      { at: Date.now() / 1000 - 90, id: 'media.transport', ok: true, params: { action: 'playpause' } },
      { at: Date.now() / 1000 - 240, id: 'fan.manual', ok: true, params: { percent: 55 } },
    ],
  });
  if (url.pathname === '/api/capabilities/invoke') {
    res.writeHead(200, { 'content-type': 'application/json' });
    res.end(JSON.stringify({ ok: true, id: 'preview', result: { preview: true } }));
    return;
  }
  if (url.pathname === '/api/relay/status') return json(res, { state: 'live', detail: '已通过中继在线', relayUrl: 'https://relay.example.com', linked: true, connected: true, account: { name: 'Mili', email: '' }, deviceId: 'dev_demo' });
  if (url.pathname === '/api/relay/providers') return json(res, { providers: [{ id: 'local', label: '本地账户', kind: 'local', ready: true, initialized: true, name: 'Mili' }] });
  if (url.pathname === '/api/relay/local/status') return json(res, { enabled: true, initialized: true, name: 'Mili' });
  if (url.pathname === '/api/relay/pair-code') return json(res, { code: '547015', expiresIn: 300 });

  const file = path.join(root, url.pathname === '/' ? 'index.html' : url.pathname);
  if (!file.startsWith(root) || !existsSync(file)) {
    res.writeHead(404); res.end('not found'); return;
  }
  res.writeHead(200, { 'content-type': types[path.extname(file)] || 'application/octet-stream', 'cache-control': 'no-store' });
  res.end(readFileSync(file));
}).listen(port, '127.0.0.1', () => console.log('preview on', port));
