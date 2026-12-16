/* =====================================================================
   GASW dashboard — vanilla JS, no build step.
   Talks to the agent over /api/state + /ws (see packages/protocol).
   ===================================================================== */
'use strict';

const $ = (sel, root = document) => root.querySelector(sel);
const $$ = (sel, root = document) => Array.from(root.querySelectorAll(sel));

// User-facing product name (0.5). Technical identifiers keep the short name:
// GASW.Agent / GASW.Agent.exe, gasw:// pair links, gasw-* localStorage keys,
// gasw:* sensor ids, GASWUserFont, GASW-Dev, data dirs, URLs, packaging.
const APP_NAME = 'Ga1ahad and Scientific Witchery';
const NATIVE_SOURCE_LABEL = APP_NAME + ' Native';

const RELAY_STATE_LABEL = { offline: '未连接', connecting: '连接中', awaitinglogin: '等待授权', live: '在线', error: '异常' };
const PROVIDER_META = {
  ms: { label: 'Microsoft 账户', icon: '#i-link', className: 'provider-ms' },
  qq: { label: 'QQ 登录', icon: '#i-link', className: 'provider-qq' },
  wechat: { label: '微信登录', icon: '#i-link', className: 'provider-wechat' },
  demo: { label: '演示账户', icon: '#i-chart', className: 'provider-demo' },
};

let relayProviders = null;
let relayLocal = null;
let pairCode = null;

const state = {
  hello: null,
  device: null,
  sources: null,
  catalogue: [],
  catalogueById: new Map(),
  thresholds: [],
  tick: null,
  hist: { cpu: [], gpu: [], mem: [], temp: [], netDown: [], netUp: [] },
  sensorHistory: new Map(),   // id -> number[]
  processes: [],
  view: 'overview',
  conn: 'connecting',         // connecting | live | dead
  range: 1800,
  sensorFilter: 'all',
  search: '',
  serverTs: 0,
  fpsHistory: [],
  games: [],
  onboardStep: 1,
};

const MAX_SENSOR_HISTORY = 360;

/* ------------------------------------------------------------------ format */
const fmt = {
  pct(v, digits = 0) { return Number.isFinite(v) ? v.toFixed(digits) + '%' : '—'; },
  temp(v) { return Number.isFinite(v) ? Math.round(v) + ' °C' : '—'; },
  mhz(v) { return Number.isFinite(v) ? (v >= 1000 ? (v / 1000).toFixed(2) + ' GHz' : Math.round(v) + ' MHz') : '—'; },
  bytes(v, digits = 1) {
    if (!Number.isFinite(v)) return '—';
    const units = ['B', 'KB', 'MB', 'GB', 'TB'];
    let i = 0, n = v;
    while (n >= 1024 && i < units.length - 1) { n /= 1024; i++; }
    return n.toFixed(n >= 100 || i === 0 ? 0 : digits) + ' ' + units[i];
  },
  bps(v) {
    if (!Number.isFinite(v)) return '—';
    if (v < 1024) return Math.round(v) + ' B/s';
    if (v < 1024 * 1024) return (v / 1024).toFixed(1) + ' KB/s';
    return (v / 1024 / 1024).toFixed(2) + ' MB/s';
  },
  watt(v) { return Number.isFinite(v) ? v.toFixed(1) + ' W' : '—'; },
  uptime(sec) {
    if (!Number.isFinite(sec)) return '—';
    const d = Math.floor(sec / 86400), h = Math.floor((sec % 86400) / 3600), m = Math.floor((sec % 3600) / 60);
    if (d > 0) return `${d} 天 ${h} 小时`;
    if (h > 0) return `${h} 小时 ${m} 分`;
    return `${m} 分钟`;
  },
  clock(ts) {
    const d = new Date(ts * 1000);
    return d.toLocaleTimeString('zh-CN', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
  },
  num(v, d = 0) { return Number.isFinite(v) ? v.toFixed(d) : '—'; },
};

function bytesPair(used, total) {
  if (!total) return '—';
  const units = ['B', 'KB', 'MB', 'GB', 'TB'];
  let i = 0, t = total, u = used || 0;
  while (t >= 1024 && i < units.length - 1) { t /= 1024; u /= 1024; i++; }
  const digits = t >= 100 ? 0 : 1;
  return `${u.toFixed(digits)} / ${t.toFixed(digits)} ${units[i]}`;
}

const SERIES_COLOR = {
  cpu: 'var(--cpu)', gpu: 'var(--gpu)', mem: 'var(--mem)',
  temp: 'var(--temp)', down: 'var(--net-down)', up: 'var(--net-up)',
};

/* ------------------------------------------------------------------ charts */
function smoothPath(points) {
  if (points.length < 2) return '';
  let d = `M${points[0][0].toFixed(2)},${points[0][1].toFixed(2)}`;
  for (let i = 0; i < points.length - 1; i++) {
    const p0 = points[Math.max(0, i - 1)], p1 = points[i], p2 = points[i + 1], p3 = points[Math.min(points.length - 1, i + 2)];
    const c1x = p1[0] + (p2[0] - p0[0]) / 6, c1y = p1[1] + (p2[1] - p0[1]) / 6;
    const c2x = p2[0] - (p3[0] - p1[0]) / 6, c2y = p2[1] - (p3[1] - p1[1]) / 6;
    d += ` C${c1x.toFixed(2)},${c1y.toFixed(2)} ${c2x.toFixed(2)},${c2y.toFixed(2)} ${p2[0].toFixed(2)},${p2[1].toFixed(2)}`;
  }
  return d;
}

function sparkline(el, values, color, opts = {}) {
  const w = 240, h = 54;
  if (!values || values.length < 2) { el.innerHTML = ''; return; }
  const min = opts.min != null ? opts.min : Math.min(...values, 0);
  const max = Math.max(opts.max != null ? opts.max : -Infinity, ...values, min + 1);
  const pad = 3;
  const pts = values.map((v, i) => [
    pad + (i / (values.length - 1)) * (w - pad * 2),
    h - pad - ((v - min) / (max - min)) * (h - pad * 2),
  ]);
  const line = smoothPath(pts);
  const area = `${line} L${pts[pts.length - 1][0].toFixed(2)},${h} L${pts[0][0].toFixed(2)},${h} Z`;
  const gid = 'sg' + Math.random().toString(36).slice(2, 7);
  el.innerHTML = `
    <svg viewBox="0 0 ${w} ${h}" preserveAspectRatio="none">
      <defs><linearGradient id="${gid}" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0" stop-color="${color}" stop-opacity=".26"/>
        <stop offset="1" stop-color="${color}" stop-opacity="0"/>
      </linearGradient></defs>
      <path d="${area}" fill="url(#${gid})"/>
      <path d="${line}" fill="none" stroke="${color}" stroke-width="2" stroke-linecap="round"/>
      <circle cx="${pts[pts.length - 1][0].toFixed(2)}" cy="${pts[pts.length - 1][1].toFixed(2)}" r="2.6" fill="${color}"/>
    </svg>`;
}

function areaChart(el, series, opts = {}) {
  // use the element's real pixel width so text is never stretched by the viewBox
  const w = Math.max(240, Math.round(el.clientWidth || 640));
  const h = opts.height || 180, padL = 4, padR = 42, padT = 12, padB = 16;
  const all = series.flatMap(s => s.values).filter(Number.isFinite);
  const meaningful = all.filter(v => v > 0.001);
  if (!all.length || meaningful.length === 0) {
    el.innerHTML = `<div class="chart-empty">${opts.empty || '暂无历史数据'}</div>`;
    return;
  }
  const max = opts.max != null ? opts.max : Math.max(...all) * 1.12;
  const min = opts.min != null ? opts.min : 0;

  const paths = series.map((s, idx) => {
    const n = s.values.length;
    if (n < 2) return '';
    const hasTime = opts.from != null && opts.to != null && opts.to > opts.from && opts.dataStart != null && opts.step;
    const spanT = hasTime ? (opts.to - opts.from) : 0;
    const pts = s.values.map((v, i) => [
      hasTime ? padL + Math.max(0, Math.min(1, ((opts.dataStart + i * opts.step) - opts.from) / spanT)) * (w - padL - padR) : padL + (i / (n - 1)) * (w - padL - padR),
      padT + (1 - (Math.max(min, Math.min(max, v)) - min) / (max - min)) * (h - padT - padB),
    ]);
    const line = smoothPath(pts);
    const gid = 'ag' + idx + Math.random().toString(36).slice(2, 6);
    const area = `${line} L${pts[pts.length - 1][0].toFixed(2)},${h - padB} L${pts[0][0].toFixed(2)},${h - padB} Z`;
    return `
      <defs><linearGradient id="${gid}" x1="0" y1="0" x2="0" y2="1">
        <stop offset="0" stop-color="${s.color}" stop-opacity=".3"/>
        <stop offset="1" stop-color="${s.color}" stop-opacity="0"/>
      </linearGradient></defs>
      <path d="${area}" fill="url(#${gid})"/>
      <path d="${line}" fill="none" stroke="${s.color}" stroke-width="2" stroke-linejoin="round" stroke-linecap="round"/>`;
  }).join('');

  const grid = [0, .25, .5, .75, 1].map(f => {
    const y = padT + f * (h - padT - padB);
    return `<line x1="${padL}" x2="${w - padR}" y1="${y}" y2="${y}" stroke="var(--sep)" stroke-width="1" stroke-dasharray="1 5"/>`;
  }).join('');

  const axis = [max, (max + min) / 2, min].map(v =>
    `<span>${opts.format ? opts.format(v) : Math.round(v)}</span>`).join('');

  el.innerHTML = `<svg viewBox="0 0 ${w} ${h}" preserveAspectRatio="none">${grid}${paths}</svg>
    <div class="chart-axis">${axis}</div>`;
}

/* ------------------------------------------------------------------ socket */
let ws = null, reconnectDelay = 1000, pingTimer = null, reconnectTimer = null;

function wsUrl() {
  const proto = location.protocol === 'https:' ? 'wss:' : 'ws:';
  const pin = new URLSearchParams(location.search).get('pin');
  return `${proto}//${location.host}/ws${pin ? '?pin=' + encodeURIComponent(pin) : ''}`;
}

function setConn(status) {
  state.conn = status;
  const pill = $('#connPill');
  const dot = $('.dot', pill);
  const label = $('span:last-child', pill) || pill;
  dot.className = 'dot' + (status === 'live' ? ' is-live' : status === 'dead' ? ' is-dead' : '');
  pill.lastChild.textContent = status === 'live' ? '实时' : status === 'dead' ? '已断开' : '连接中';
  const rail = $('#railStatus');
  if (rail) {
    rail.querySelector('.dot').className = 'dot' + (status === 'live' ? ' is-live' : status === 'dead' ? ' is-dead' : '');
    rail.querySelector('span:last-child').textContent =
      status === 'live' ? '实时连接' : status === 'dead' ? '连接断开 · 重试中' : '正在连接';
  }
}

function connect() {
  clearTimeout(reconnectTimer);
  setConn('connecting');
  try { ws = new WebSocket(wsUrl()); }
  catch { scheduleReconnect(); return; }

  ws.onopen = () => {
    reconnectDelay = 1000;
    setConn('live');
    clearInterval(pingTimer);
    pingTimer = setInterval(() => send({ type: 'ping', ts: Date.now() / 1000 }), 20000);
    send({ type: 'subscribe', topics: ['tick', 'alert'], intervalMs: 1000 });
  };
  ws.onmessage = ev => {
    let msg;
    try { msg = JSON.parse(ev.data); } catch { return; }
    handle(msg);
  };
  ws.onclose = () => { setConn('dead'); clearInterval(pingTimer); scheduleReconnect(); };
  ws.onerror = () => { try { ws.close(); } catch { } };
}

function scheduleReconnect() {
  clearTimeout(reconnectTimer);
  reconnectTimer = setTimeout(connect, reconnectDelay);
  reconnectDelay = Math.min(15000, reconnectDelay * 1.6);
}

function send(obj) {
  if (ws && ws.readyState === WebSocket.OPEN) ws.send(JSON.stringify(obj));
}

function handle(msg) {
  switch (msg.type) {
    case 'hello':
      state.hello = msg;
      break;
    case 'snapshot':
      applySnapshot(msg);
      break;
    case 'tick':
      applyTick(msg);
      break;
    case 'history':
      renderHistory(msg.series, msg.step, msg.from, msg.to);
      break;
    case 'alert':
      toast(msg.title, msg.level === 'crit' ? 'crit' : 'warn');
      break;
    case 'pong':
      break;
    case 'error':
      if (msg.code === 'pin_required') toast('需要配对 PIN', 'warn');
      break;
  }
}

function applySnapshot(snap) {
  state.device = snap.device;
  state.sources = snap.sources;
  state.catalogue = snap.sensors || [];
  state.catalogueById = new Map(state.catalogue.map(s => [s.id, s]));
  state.thresholds = snap.thresholds || [];
  $('#railSensorCount').textContent = state.catalogue.length;
  $('#sensorCount').textContent = state.catalogue.length + ' 项';
  renderHeader();
  renderSensors();
  renderSources();
  renderThresholds();
  $('#aboutSources').textContent = (snap.sources?.items || []).map(i => `${sourceTitle(i)} ${i.state}`).join(' · ');
  $('#aboutDevice').textContent = snap.device?.host || '';
  $('#footVer').textContent = 'agent ' + (snap.device?.agentVersion || '1.0.0');
}

function applyTick(tick) {
  state.tick = tick;
  if (tick.metrics?.memory?.total) state.memTotal = tick.metrics.memory.total;
  state.serverTs = tick.ts;
  if (tick.hist) state.hist = tick.hist;
  if (state.view === 'history') renderExternalDevices();
  if (tick.processes) state.processes = tick.processes;
  const fpsNow = tick.metrics?.game?.fps;
  state.fpsHistory.push(Number.isFinite(fpsNow) ? fpsNow : 0);
  if (state.fpsHistory.length > 180) state.fpsHistory.shift();

  if (tick.sensors) {
    for (const [id, value] of Object.entries(tick.sensors)) {
      let arr = state.sensorHistory.get(id);
      if (!arr) { arr = []; state.sensorHistory.set(id, arr); }
      arr.push(value);
      if (arr.length > MAX_SENSOR_HISTORY) arr.shift();
    }
  }
  scheduleRender();
}

let renderQueued = false;
function scheduleRender() {
  if (renderQueued) return;
  renderQueued = true;
  requestAnimationFrame(() => {
    renderQueued = false;
    renderOverview();
    if (state.view === 'sensors') renderSensors();
    if (state.view === 'processes') renderProcesses();
  });
}

/* ------------------------------------------------------------------ header */
function renderHeader() {
  const d = state.device;
  if (!d) return;
  $('#deviceName').textContent = d.name || APP_NAME;
  const nameInput = $('#deviceNameInput');
  if (nameInput && document.activeElement !== nameInput) nameInput.value = d.name || '';
  $('#heroTitle').textContent = d.name || APP_NAME;
  $('#hostLine').textContent = `${d.host} · ${d.os} ${d.osBuild || ''}`.trim();
  const meta = [
    d.cpuModel,
    `${d.cpuCores}C/${d.cpuThreads}T`,
    d.gpuModel,
    fmt.bytes(d.memTotal) + ' RAM',
    '开机 ' + fmt.uptime(state.tick?.uptimeSec ?? d.uptimeSec),
  ].filter(Boolean);
  $('#heroMeta').textContent = meta.join(' · ');
}

/* ------------------------------------------------------------------ overview */
function setRing(metric, ratio, valueText, unit, subText, warn) {
  const block = $(`.ring-block[data-metric="${metric}"]`);
  if (!block) return;
  const arc = $('.ring-arc', block);
  const circumference = 2 * Math.PI * 50;
  const clamped = Math.max(0, Math.min(1, ratio));
  arc.style.strokeDashoffset = String(circumference * (1 - clamped));
  $('.ring-value b', block).textContent = valueText;
  $('.ring-value i', block).textContent = unit;
  $(`.ring-sub[data-sub="${metric}"]`).textContent = subText;
  block.classList.toggle('is-warn', warn === 'warn');
  block.classList.toggle('is-crit', warn === 'crit');
}

function thresholdFor(key) {
  return state.thresholds.find(t => t.key === key) || { warn: 85, crit: 95 };
}

function tempState(key, value) {
  const t = thresholdFor(key);
  if (!Number.isFinite(value)) return null;
  if (value >= t.crit) return 'crit';
  if (value >= t.warn) return 'warn';
  return null;
}

function renderOverview() {
  const tick = state.tick;
  if (!tick) return;
  const m = tick.metrics || {};
  const cpu = m.cpu || {}, gpu = m.gpu || {}, mem = m.memory || {}, net = m.network || {};

  const memPct = mem.total ? (mem.used / mem.total) * 100 : null;
  const cpuTemp = cpu.temp;

  setRing('cpu', (cpu.load || 0) / 100, fmt.num(cpu.load, 0), '%',
    [cpuTemp ? fmt.temp(cpuTemp) : null, cpu.clock ? fmt.mhz(cpu.clock) : null].filter(Boolean).join(' · ') || '—',
    tempState('cpu.temp', cpuTemp));
  setRing('gpu', (gpu.load || 0) / 100, fmt.num(gpu.load, 0), '%',
    [gpu.temp ? fmt.temp(gpu.temp) : null, gpu.power ? fmt.watt(gpu.power) : null].filter(Boolean).join(' · ') || '—',
    tempState('gpu.temp', gpu.temp));
  setRing('mem', (memPct || 0) / 100, fmt.num(memPct, 0), '%',
    bytesPair(mem.used, mem.total), null);
  const tempRing = $(`.ring-block[data-metric="temp"]`);
  if (Number.isFinite(cpuTemp)) {
    $('.ring-label', tempRing).textContent = 'CPU 温度';
    setRing('temp', Math.min(1, cpuTemp / 100), fmt.num(cpuTemp, 0), '°C',
      cpuTemp >= thresholdFor('cpu.temp').warn ? '温度偏高' : '正常',
      tempState('cpu.temp', cpuTemp));
  } else {
    // no temperature provider: repurpose the fourth ring instead of showing an empty dial
    const disks = m.storage || [];
    const diskUsed = disks.reduce((a, d) => a + (d.used || 0), 0);
    const diskTotal = disks.reduce((a, d) => a + (d.total || 0), 0);
    const diskPct = diskTotal ? (diskUsed / diskTotal) * 100 : 0;
    $('.ring-label', tempRing).textContent = '磁盘占用';
    setRing('temp', diskPct / 100, fmt.num(diskPct, 0), '%',
      bytesPair(diskUsed, diskTotal), null);
  }

  // ---- CPU card
  $('#cpuModel').textContent = state.device?.cpuModel || '—';
  $('#cpuClock').textContent = cpu.clock ? fmt.mhz(cpu.clock) : '';
  $('#cpuBig').innerHTML = `${fmt.num(cpu.load, 0)}<small>% 负载</small>`;
  sparkline($('#sparkCpu'), state.hist.cpu, SERIES_COLOR.cpu, { min: 0, max: 100 });
  const cpuStats = [
    ['温度', fmt.temp(cpu.temp)],
    ['功耗', cpu.power ? fmt.watt(cpu.power) : '—'],
    ['电压', Number.isFinite(cpu.voltage) ? cpu.voltage.toFixed(3) + ' V' : '—'],
  ];
  if (!Number.isFinite(cpu.temp)) cpuStats[0] = ['温度源', '<span class="link" data-goto-sources>启用</span>'];
  $('#cpuStats').innerHTML = cpuStats.map(([k, v]) => `<div><b>${v}</b><small>${k}</small></div>`).join('');

  // ---- GPU card
  $('#gpuModel').textContent = gpu.name || state.device?.gpuModel || '—';
  $('#gpuClock').textContent = gpu.clock ? fmt.mhz(gpu.clock) : '';
  $('#gpuBig').innerHTML = `${fmt.num(gpu.load, 0)}<small>% 负载</small>`;
  sparkline($('#sparkGpu'), state.hist.gpu, SERIES_COLOR.gpu, { min: 0, max: 100 });
  const vram = gpu.memUsed && gpu.memTotal ? `${fmt.bytes(gpu.memUsed)} / ${fmt.bytes(gpu.memTotal)}` : '—';
  $('#gpuStats').innerHTML = [
    ['温度', fmt.temp(gpu.temp)],
    ['热点', gpu.hotspot ? fmt.temp(gpu.hotspot) : '—'],
    ['显存', vram],
  ].map(([k, v]) => `<div><b>${v}</b><small>${k}</small></div>`).join('');

  // ---- MEM card
  const speed = mem.speed ? Math.round(mem.speed) + ' MT/s' : '';
  $('#memModel').textContent = (mem.slots && mem.slots[0]?.type)
    ? `${mem.slots[0].type} · ${mem.slots.length} 条`
    : '物理内存';
  $('#memSpeed').textContent = speed;
  $('#memBig').innerHTML = `${fmt.bytes(mem.used)}<small>/ ${fmt.bytes(mem.total)}</small>`;
  const memTotal = mem.total || 0;
  const memHistPct = (state.hist.mem || []).map(v => memTotal ? (v / memTotal) * 100 : 0);
  sparkline($('#sparkMem'), memHistPct, SERIES_COLOR.mem, { min: 0, max: 100 });
  $('#memStats').innerHTML = [
    ['占用率', fmt.pct(memPct)],
    ['缓存', mem.cached ? fmt.bytes(mem.cached) : '—'],
    ['可用', fmt.bytes((mem.total || 0) - (mem.used || 0))],
  ].map(([k, v]) => `<div><b>${v}</b><small>${k}</small></div>`).join('');

  // ---- NET card
  const iface = (net.ifaces && net.ifaces[0]) || null;
  $('#netIface').textContent = iface ? `${iface.name}${iface.ip ? ' · ' + iface.ip : ''}` : '—';
  $('#netLink').textContent = iface && iface.linkMbps ? iface.linkMbps + ' Mbps' : '';
  $('#netBig').innerHTML = `${fmt.bps(net.downBps)}<small>↓ / ${fmt.bps(net.upBps)} ↑</small>`;
  const netWrap = $('#sparkNet');
  netWrap.innerHTML = '';
  const merged = state.hist.netDown;
  sparkline(netWrap, merged, SERIES_COLOR.down);
  const ifaceDown = (net.ifaces || []).reduce((a, i) => a + (i.totalDown || 0), 0);
  const ifaceUp = (net.ifaces || []).reduce((a, i) => a + (i.totalUp || 0), 0);
  const totalDown = net.totalDown || ifaceDown;
  const totalUp = net.totalUp || ifaceUp;
  $('#netStats').innerHTML = [
    ['累计下行', totalDown ? fmt.bytes(totalDown) : '—'],
    ['累计上行', totalUp ? fmt.bytes(totalUp) : '—'],
    ['网卡', (net.ifaces || []).length + ' 个'],
  ].map(([k, v]) => `<div><b>${v}</b><small>${k}</small></div>`).join('');

  renderPowerCard(m.powerTotals || null);
  renderDiskActivity(m.storage || []);
  renderStorageSpace(m.storage || []);
  renderFans(m.fans || [], m.power || {});
}

function renderGameCard(game) {
  const fps = game && Number.isFinite(game.fps) ? game.fps : null;
  const live = fps !== null && fps >= 5;
  $('#gameName').textContent = live ? (game.name || '游戏中') : '等待游戏运行';
  $('#gameSource').textContent = game && game.source === 'aida64' ? 'RTSS · AIDA64'
    : game && game.source === 'hwinfo' ? 'RTSS · HWiNFO' : 'RTSS';
  $('#gameBig').innerHTML = fps === null ? '—<small>FPS</small>' : `${Math.round(fps)}<small>FPS</small>`;
  sparkline($('#sparkFps'), state.fpsHistory, SERIES_COLOR.gpu, { min: 0, max: 240 });
  const sessions = state.games || [];
  const today = sessions.filter(g => g.start && (Date.now() / 1000 - g.start) < 86400);
  const avg = today.length ? Math.round(today.reduce((a, g) => a + (g.fpsAvg || 0), 0) / today.length) : null;
  $('#gameStats').innerHTML = [
    ['今日局数', today.length || '0'],
    ['平均帧', avg ? avg + ' FPS' : '—'],
    ['最高帧', today.length ? Math.max(...today.map(g => g.fpsMax || 0)) + ' FPS' : '—'],
  ].map(([k, v]) => `<div><b>${v}</b><small>${k}</small></div>`).join('');
}

function renderPowerCard(totals) {
  if (!totals) {
    $('#powerBig').innerHTML = '—<small>W</small>';
    $('#powerStats').innerHTML = '';
    return;
  }
  const estimate = Number(totals.estimate) || 0;
  $('#powerBig').innerHTML = `${Math.round(estimate)}<small>W 估算</small>`;
  $('#powerPsu').textContent = 'CPU + GPU + 平台估算';
  $('#powerEstimate').textContent = '';
  $('#powerStats').innerHTML = [
    ['CPU', Number.isFinite(totals.cpu) ? Math.round(totals.cpu) + ' W' : '—'],
    ['GPU', Number.isFinite(totals.gpu) ? Math.round(totals.gpu) + ' W' : '—'],
  ].map(([k, v]) => `<div><b>${v}</b><small>${k}</small></div>`).join('');
  const series = state.powerHistory || (state.powerHistory = []);
  series.push(estimate);
  if (series.length > 180) series.shift();
  sparkline($('#sparkPower'), series, SERIES_COLOR.down, { min: 0 });
}

function renderGames(games) {
  state.games = games || [];
  const list = $('#gameList');
  if (!list) return;
  $('#gameCount').textContent = state.games.length ? state.games.length + ' 局' : '';
  if (!state.games.length) {
    list.innerHTML = `<div class="row"><div class="row-main"><b>还没有记录</b><small>运行游戏后自动统计（需要 RTSS 或 AIDA64 的 FPS 读数）</small></div></div>`;
    return;
  }
  list.innerHTML = state.games.slice(0, 8).map(game => {
    const start = new Date((game.start || 0) * 1000);
    const mins = Math.max(1, Math.round(((game.end || start.getTime() / 1000) - (game.start || 0)) / 60));
    const when = `${start.getMonth() + 1}/${start.getDate()} ${String(start.getHours()).padStart(2, '0')}:${String(start.getMinutes()).padStart(2, '0')}`;
    return `<div class="row">
      <span class="chip chip-game"><svg><use href="#i-game"/></svg></span>
      <div class="row-main"><b>${game.name || '游戏'}${game.live ? ' · 进行中' : ''}</b>
        <small>${when} · ${mins} 分钟 · 最低 ${Math.round(game.fpsMin || 0)} / 最高 ${Math.round(game.fpsMax || 0)} FPS</small></div>
      <em>${Math.round(game.fpsAvg || 0)} FPS</em>
    </div>`;
  }).join('');
}

function renderStorage(disks) {
  const wrap = $('#storageList');
  if (!disks.length) { wrap.innerHTML = `<div class="row"><div class="row-main"><b>未发现磁盘</b></div></div>`; return; }
  let totalUsed = 0, totalAll = 0;
  wrap.innerHTML = disks.map(d => {
    const pct = d.total ? (d.used / d.total) * 100 : 0;
    totalUsed += d.used || 0; totalAll += d.total || 0;
    return `<div class="row storage-row">
      <span class="chip chip-disk"><svg><use href="#i-disk"/></svg></span>
      <div class="row-main">
        <b>${d.label || d.id} <small style="display:inline;color:var(--text-3)">${d.temp ? '· ' + Math.round(d.temp) + ' °C' : ''}</small></b>
        <small>${fmt.bytes(d.used)} / ${fmt.bytes(d.total)} · ${pct.toFixed(0)}%</small>
        <div class="meter"><i style="width:${pct.toFixed(1)}%"></i></div>
      </div>
      <em class="${typeof d.busy === 'number' && d.busy >= 90 ? 'is-hot' : ''}">${(() => {
        const busy = typeof d.busy === 'number' ? d.busy : (typeof d.busyPct === 'number' ? d.busyPct : null);
        if (busy !== null) return '占用 ' + Math.round(busy) + '%';
        const rw = [
          d.readBps ? '读 ' + fmt.bps(d.readBps) : '',
          d.writeBps ? '写 ' + fmt.bps(d.writeBps) : ''
        ].filter(Boolean).join(' · ');
        return rw;
      })()}</em>
    </div>`;
  }).join('');
  $('#storageTotal').textContent = totalAll ? `${fmt.bytes(totalUsed)} / ${fmt.bytes(totalAll)}` : '';
}

function renderFans(fans, power) {
  const wrap = $('#fanList');
  const rows = [];
  const gpuFan = state.tick?.metrics?.gpu;
  if (gpuFan && Number.isFinite(gpuFan.fanPercent) && gpuFan.fanPercent > 0) {
    fans = fans.concat([{ name: 'GPU 风扇', rpm: null, percent: gpuFan.fanPercent }]);
  }
  for (const f of fans) {
    const reading = f.rpm ? Math.round(f.rpm) + ' RPM' : (f.percent ? Math.round(f.percent) + '%' : '—');
    rows.push(`<div class="row"><span class="chip chip-fan"><svg><use href="#i-fan"/></svg></span>
      <div class="row-main"><b>${f.name}</b><small>${f.rpm ? '转速' : '占空比'}</small></div><em>${reading}</em></div>`);
  }
  if (power.batteryPercent != null) {
    rows.push(`<div class="row"><span class="chip chip-mem"><svg><use href="#i-power"/></svg></span>
      <div class="row-main"><b>电池 ${Math.round(power.batteryPercent)}%</b><small>${power.plugged ? '已接通电源' : '电池供电'}</small></div></div>`);
  }
  rows.push(`<div class="row"><span class="chip chip-net"><svg><use href="#i-power"/></svg></span>
    <div class="row-main"><b>${power.plugged ? '交流供电' : '电池供电'}</b><small>电源状态</small></div></div>`);
  wrap.innerHTML = rows.join('');
  $('#fanCount').textContent = fans.length ? fans.length + ' 个风扇' : '';
}

/* ------------------------------------------------------------------ sensors */
function sensorIcon(type) {
  switch (type) {
    case 'temperature': return '#i-temp';
    case 'fan': return '#i-fan';
    case 'voltage': return '#i-power';
    case 'power': return '#i-power';
    case 'clock': return '#i-chart';
    case 'usage': return '#i-cpu';
    default: return '#i-gpu';
  }
}

function typeLabel(type) {
  return ({ temperature: '温度', fan: '风扇', voltage: '电压', power: '功耗', clock: '频率', usage: '占用', current: '电流', other: '其他' })[type] || '其他';
}

function renderSensorFilters() {
  const types = ['all', 'temperature', 'fan', 'voltage', 'power', 'clock', 'usage'];
  const counts = {};
  for (const s of state.catalogue) counts[s.type] = (counts[s.type] || 0) + 1;
  $('#sensorFilters').innerHTML = types.map(t => {
    const n = t === 'all' ? state.catalogue.length : (counts[t] || 0);
    if (t !== 'all' && !n) return '';
    return `<button class="chip-btn ${state.sensorFilter === t ? 'is-active' : ''}" data-type="${t}">${t === 'all' ? '全部' : typeLabel(t)} ${n}</button>`;
  }).join('');
}

function renderSensors() {
  renderSensorFilters();
  const q = state.search.trim().toLowerCase();
  const groups = new Map();
  for (const s of state.catalogue) {
    if (state.sensorFilter !== 'all' && s.type !== state.sensorFilter) continue;
    if (q && !(s.name + ' ' + (s.sensor || '') + ' ' + s.id).toLowerCase().includes(q)) continue;
    const g = s.sensor || '其他';
    if (!groups.has(g)) groups.set(g, []);
    groups.get(g).push(s);
  }
  const order = ['CPU', 'GPU', 'Cooling', 'Temperature', 'Mainboard', 'Memory', 'Storage', 'Network', 'Battery', '其他'];
  const keys = Array.from(groups.keys()).sort((a, b) => {
    const ia = order.indexOf(a), ib = order.indexOf(b);
    return (ia < 0 ? 99 : ia) - (ib < 0 ? 99 : ib);
  });

  $('#sensorGroups').innerHTML = keys.map(group => {
    const rows = groups.get(group).map(s => {
      const value = state.tick?.sensors?.[s.id];
      const shown = Number.isFinite(value) ? (s.unit === 'B' ? fmt.bytes(value) : (Math.abs(value) >= 100 ? Math.round(value) : Number(value.toFixed(2)))) : '—';
      const unit = s.unit === 'B' ? '' : s.unit;
      const st = s.type === 'temperature' ? tempState('cpu.temp', value) : null;
      const src = s.source === 'aida64' ? 'AIDA64' : s.source === 'hwinfo' ? 'HWiNFO' : 'NATIVE';
      return `<div class="sensor-row" data-sensor="${encodeURIComponent(s.id)}">
        <span class="sensor-icon"><svg><use href="${sensorIcon(s.type)}"/></svg></span>
        <div class="sensor-name"><b>${s.name}</b><small>${s.sensor || ''} · ${typeLabel(s.type)} <span class="src-tag">${src}</span></small></div>
        <div class="sensor-val ${st || ''}"><b>${shown}</b><i>${unit}</i></div>
      </div>`;
    }).join('');
    return `<div class="sensor-group"><h4>${group} · ${groups.get(group).length}</h4><div class="sensor-list">${rows}</div></div>`;
  }).join('') || `<div class="card note-card"><p>没有匹配的传感器。</p></div>`;
}

/* ------------------------------------------------------------------ processes */
function renderProcesses() {
  const procs = state.processes || [];
  $('#procCount').textContent = procs.length + ' 个进程';
  $('#procList').innerHTML = procs.map(p => {
    const cpu = Math.max(0, Math.min(100, p.cpu || 0));
    return `<div class="row">
      <div class="row-main"><b>${p.name}</b><small>PID ${p.pid}</small></div>
      <div class="proc-bar"><i style="width:${Math.min(100, cpu)}%"></i></div>
      <span class="proc-num">${cpu.toFixed(1)}%</span>
      <span class="proc-num">${fmt.bytes(p.mem)}</span>
    </div>`;
  }).join('') || `<div class="row"><div class="row-main"><b>暂无数据</b></div></div>`;
}

/* ------------------------------------------------------------------ history */
async function loadHistory() {
  try {
    const uptime0 = Math.max(0, Number(state.tick?.uptimeSec || 0));
    const sel0 = state.range || 86400;
    const eff0 = Math.max(5, Math.min(sel0, uptime0 > 0 ? uptime0 : sel0));
    const res = await fetch(`/api/history?seconds=${Math.ceil(eff0)}`);
    const data = await res.json();
    renderHistory(data.series, data.step, data.from, data.to);
  } catch {
    toast('历史数据加载失败', 'warn');
  }
}

// History auto-refresh (5s) while the History view is open. setView() starts/stops it.
let historyRefreshTimer = null;
function startHistoryRefresh() {
  stopHistoryRefresh();
  historyRefreshTimer = setInterval(() => {
    if (state.view === 'history') loadHistory();
  }, 5000);
}
function stopHistoryRefresh() {
  if (historyRefreshTimer) { clearInterval(historyRefreshTimer); historyRefreshTimer = null; }
}

function renderHistory(series, step, from, to) {
  if (!series) return;
  const uptime = Math.max(0, Number(state.tick?.uptimeSec || 0));
  const lengths = ['cpu', 'gpu', 'memPct', 'tempCpu', 'tempGpu', 'netDown', 'netUp'].map(k => (series[k] || []).length).filter(n => n > 0);
  const n = lengths.length ? Math.max(...lengths) : 0;
  if (!n) return;
  const sel = state.range || 86400;
  const effSpan = Math.max(step, to - from);
  const dataSpan = Math.max(0, (n - 1) * step);
  const dataStart = to - dataSpan;
  const dataStartUp = Math.max(0, uptime - dataSpan);
  const durLabel = (sec) => {
    if (sec < 60) return `${Math.round(sec)} 秒`;
    if (sec < 3600) return `${Math.round(sec / 60)} 分钟`;
    const totalMin = Math.round(sec / 60), hh = Math.floor(totalMin / 60), mm = totalMin % 60;
    return mm > 0 ? `${hh} 小时 ${mm} 分` : `${hh} 小时`;
  };
  const fullLabel = state.range === 1800 ? '最近 30 分钟' : state.range === 3600 ? '最近 1 小时' : state.range === 21600 ? '最近 6 小时' : '最近 24 小时';
  const fmtUp = (sec) => { if (sec <= 0) return '0h'; const totalMin = Math.round(sec / 60); const hh = Math.floor(totalMin / 60), mm = totalMin % 60; if (hh > 0) return mm > 0 ? `${hh}h${String(mm).padStart(2, '0')}m` : `${hh}h`; return `${Math.max(1, mm)}m`; };
  let label = sel <= effSpan + step * 1.5 ? fullLabel : `开机以来 · ${durLabel(effSpan)}`;
  const mainText = `${label} · ${step}s 采样`;
  let infoHtml = `<span>${mainText}</span>`;
  if (dataSpan > 0 && dataSpan < effSpan - step * 2) infoHtml += ` · <span>数据自 -${fmtUp(dataSpan)} 起</span>`;
  $('#histRange').innerHTML = infoHtml;
  // 0.3/0.4 original curve language; X is placed on the boot timeline (from -> to), so a short data segment sits where it really happened.
  const timeOpts = { from: to - effSpan, to, dataStart, step };
  areaChart($('#chartLoad'), [
    { values: series.cpu || [], color: SERIES_COLOR.cpu },
    { values: series.gpu || [], color: SERIES_COLOR.gpu },
    { values: (series.memPct || []).length ? series.memPct : (series.mem || []).map(v => state.memTotal ? Math.min(100, v / state.memTotal * 100) : 0), color: SERIES_COLOR.mem },
  ], { max: 100, format: v => v + '%', ...timeOpts });
  const tempSeries = [];
  if ((series.tempCpu || []).some(v => v > 0)) tempSeries.push({ values: series.tempCpu, color: SERIES_COLOR.temp });
  if ((series.tempGpu || []).some(v => v > 0)) tempSeries.push({ values: series.tempGpu, color: SERIES_COLOR.gpu });
  areaChart($('#chartTemp'), tempSeries, { max: 100, format: v => v + '°', empty: '暂无温度数据 · 开启 AIDA64 / HWiNFO 共享内存后出现', ...timeOpts });
  const down = series.netDown || [], up = series.netUp || [];
  const peak = Math.max(...down, ...up, 1);
  areaChart($('#chartNet'), [
    { values: down, color: SERIES_COLOR.down },
    { values: up, color: SERIES_COLOR.up },
  ], { max: peak, format: v => fmt.bps(v).replace('/s', ''), empty: '暂无网络历史数据', ...timeOpts });
  // Boot-relative X ticks (never wall-clock time).
  const startUp = Math.max(0, uptime - effSpan);
  for (const id of ['chartLoad', 'chartTemp', 'chartNet']) {
    const el = $('#' + id); if (!el) continue;
    el.querySelector('.chart-times')?.remove();
    const div = document.createElement('div'); div.className = 'chart-times';
    for (let i = 0; i <= 3; i++) { const sp = document.createElement('span'); sp.textContent = i === 3 ? '现在' : '-' + fmtUp(effSpan * (3 - i) / 3); div.appendChild(sp); }
    el.appendChild(div);
  }
  renderExternalDevices();
}

/* 外部设备监测：只显示当前正常接入的设备，未接入 / 拔出 / 断连不显示 */
const EXT_KIND_LABEL = { storage: '外部存储', usb: 'USB 设备', bluetooth: '蓝牙设备', gamepad: '手柄' };
function extEsc(s) { return String(s == null ? '' : s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c])); }
function renderExternalDevices() {
  const box = $('#extDevices');
  if (!box) return;
  const list = state.tick?.metrics?.externalDevices || [];
  if (!list.length) {
    box.innerHTML = '<div class="chart-empty">当前没有已接入的外部设备</div>';
    return;
  }
  box.innerHTML = list.map(d => `<div class="ext-device"><span class="ext-kind">${EXT_KIND_LABEL[d.kind] || extEsc(d.kind)}</span><b>${extEsc(d.name)}</b><small>${extEsc(d.detail || '')}</small></div>`).join('');
}

/* ------------------------------------------------------------------ sources */
// Source labels arrive from the agent; the native engine label is the product name
// ("GASW Native" from the backend is mapped to the full name for display, incl. zh-CN).
function sourceTitle(item) {
  if (!item) return '';
  if (item.id === 'native') return NATIVE_SOURCE_LABEL;
  return String(item.label || '').replace(/^GASW(?=\s|$)/, APP_NAME);
}
function renderSources() {
  const items = state.sources?.items || [];
  const kind = {
    aida64: { icon: '#i-temp', title: 'AIDA64 Extreme', accent: 'var(--temp)' },
    hwinfo: { icon: '#i-cpu', title: 'HWiNFO64', accent: 'var(--cpu)' },
    native: { icon: '#i-chart', title: NATIVE_SOURCE_LABEL, accent: 'var(--mem)' },
  };
  $('#sourceCards').innerHTML = items.map(item => {
    const meta = kind[item.id] || { icon: '#i-gpu', title: sourceTitle(item), accent: 'var(--gpu)' };
    const live = item.state === 'live';
    const stateText = live ? '运行中' : item.state === 'stale' ? '已过期' : item.state === 'absent' ? '未启用' : '错误';
    const actions = [];
    if (item.id === 'aida64') {
      actions.push(`<button class="btn" data-launch="aida64">打开 AIDA64</button>`);
      actions.push(`<button class="btn" data-help="aida64">如何开启共享内存</button>`);
    }
    if (item.id === 'hwinfo') {
      actions.push(`<button class="btn" data-launch="hwinfo">打开 HWiNFO</button>`);
      actions.push(`<button class="btn" data-help="hwinfo">如何开启共享内存</button>`);
    }
    if (item.id === 'native') actions.push(`<button class="btn" data-refresh-native>始终可用</button>`);
    return `<article class="card source-card">
      <div class="source-head">
        <span class="chip" style="color:${meta.accent};background:color-mix(in srgb, ${meta.accent} 16%, transparent)">
          <svg><use href="${meta.icon}"/></svg></span>
        <div><h3 style="font-size:14.5px;font-weight:600">${meta.title}</h3>
          <small style="font-size:11.5px;color:var(--text-3)">${item.sensors ? item.sensors + ' 个读数' : '—'}</small></div>
        <span class="pill source-state"><span class="dot ${live ? 'is-live' : item.state === 'stale' ? '' : 'is-dead'}"></span>${stateText}</span>
      </div>
      <div class="source-detail">${item.detail || ''}</div>
      <div class="source-actions">${actions.join('')}</div>
    </article>`;
  }).join('') || `<div class="card note-card"><p>尚无数据源信息。</p></div>`;
}

async function loadPairing() {
  try {
    const res = await fetch('/api/pair');
    const data = await res.json();
    $('#pairPin').textContent = data.pin || '••••';
    // 配对链接：手机端「粘贴配对信息」直接用（后续二维码也编码这段）
    try {
      let link = `gasw://pair?u=${encodeURIComponent(location.origin)}&p=${encodeURIComponent(data.pin || '')}`;
      try {
        const cfg = await (await fetch('/api/settings')).json();
        const relayBase = cfg.relayPublic || cfg.relayUrl;
        if (relayBase && cfg.remoteDeviceCode) {
          link += `&r=${encodeURIComponent(relayBase)}&d=${encodeURIComponent(cfg.remoteDeviceCode)}`;
          if (cfg.remoteAccessPin) link += `&k=${encodeURIComponent(cfg.remoteAccessPin)}`;
        }
      } catch { }
      const img = $('#pairQr');
      if (img) {
        img.src = 'https://api.qrserver.com/v1/create-qr-code/?size=260x260&margin=0&data=' + encodeURIComponent(link);
      }
      const el = $('#pairLink');
      if (el) {
        el.textContent = link;
        el.dataset.link = link;
      }
      const btn = $('#pairCopy');
      if (btn && !btn.dataset.wired) {
        btn.dataset.wired = '1';
        btn.addEventListener('click', async () => {
          const txt = ($('#pairLink')?.dataset.link) || '';
          try { await navigator.clipboard.writeText(txt); toast('配对链接已复制'); }
          catch { toast('复制失败，请手动选中', 'warn'); }
        });
      }
    } catch { }
    const eps = (data.endpoints || []).map(e => `<code>${e}?pin=${data.pin}</code>`);
    $('#pairEndpoints').innerHTML = eps.join('') || `<code>${data.ws}</code>`;
  } catch { }
}

/* relay */
async function loadProviders() {
  try {
    const data = await (await fetch('/api/relay/providers')).json();
    relayProviders = data.providers || [];
  } catch { relayProviders = []; }
  return relayProviders;
}

async function loadLocalStatus() {
  try {
    relayLocal = await (await fetch('/api/relay/local/status')).json();
  } catch { relayLocal = { enabled: true, initialized: false, name: '' }; }
  return relayLocal;
}

async function renderRelay() {
  const card = $('#relayCard');
  if (!card) return;
  card.innerHTML = '<header class="card-head"><h3>云端中继 · 账号</h3><em>加载中</em></header><p class="source-detail">正在读取中继登录状态…</p>';
  let st = {};
  try { st = await (await fetch('/api/relay/status')).json(); } catch { }
  if (st.relayUrl) state.relayUrl = st.relayUrl;
  if (relayProviders === null) await loadProviders();
  if (relayLocal === null) await loadLocalStatus();
  if (state.remote === undefined) {
    try {
      const remotePromise = fetch('/api/relay/remote').then(r => r.json()).catch(() => ({}));
      state.remote = await Promise.race([remotePromise, new Promise(resolve => setTimeout(() => resolve({}), 1200))]);
    } catch { state.remote = {}; }
  }
  const remote = state.remote || {};
  const remoteSection = `<div class="relay-local">
      <div class="relay-local-title">远程访问 <span>· 手机不在 Wi-Fi 也能连</span></div>
      <div class="remote-row"><span>设备 ID</span><b>${remote.deviceCode || '—'}</b></div>
      <div class="remote-row"><span>访问密码</span><b>${remote.accessPin || '—'}</b></div>
      <div class="relay-form" style="margin-top:8px">
        <input id="remotePin" class="text-input" placeholder="自定义密码 6–16 位（留空随机）" maxlength="16">
        <button class="btn" data-relay-remote="save">保存</button>
      </div>
    </div>`;

  const dotClass = st.connected ? 'is-live' : st.state === 'error' ? 'is-dead' : '';
  const loggedIn = Boolean(st.account && st.account.name);
  const local = relayLocal || { enabled: false, initialized: false, name: '' };
  const ready = (relayProviders || []).filter(p => p.ready && p.id !== 'demo' && p.id !== 'local');

  let localSection = '';
  if (!st.relayUrl) {
    localSection = `<p class="source-detail" style="margin-top:10px">先填中继地址，再创建本地账户。</p>`;
  } else if (!local.initialized && !loggedIn) {
    localSection = `<div class="relay-local">
      <div class="relay-local-title">创建本地账户 <span>· 无需注册，数据只在这台中继上</span></div>
      <div class="relay-form">
        <input id="localName" class="text-input" placeholder="账户名（例如 Mili）" maxlength="64">
        <input id="localPass" class="text-input" type="password" placeholder="口令（至少 6 位）" maxlength="128">
      </div>
      <div class="relay-form" style="margin-top:8px">
        <button class="btn btn-primary" data-relay-local="setup">创建并登录</button>
      </div>
    </div>`;
  } else if (local.initialized && !loggedIn) {
    localSection = `<div class="relay-local">
      <div class="relay-local-title">登录本地账户 <span>· ${local.name || ''}</span></div>
      <div class="relay-form">
        <input id="localName" class="text-input" placeholder="账户名" value="${local.name || ''}" maxlength="64">
        <input id="localPass" class="text-input" type="password" placeholder="口令" maxlength="128">
      </div>
      <div class="relay-form" style="margin-top:8px">
        <button class="btn btn-primary" data-relay-local="login">登录</button>
      </div>
    </div>`;
  } else if (loggedIn) {
    localSection = `<div class="relay-local">
      <div class="relay-local-title">配对码 <span>· 在手机端「云端」里输入这 6 位数字</span></div>
      ${pairCode
        ? `<div class="pair-code" id="pairCode">${String(pairCode.code).split('').join(' ')}</div>
           <div class="relay-local-hint">${Math.max(0, pairCode.expiresIn)} 秒内有效 · 每次登录可重新生成</div>`
        : `<div class="relay-local-hint">点下面的按钮生成配对码</div>`}
      <div class="relay-form" style="margin-top:8px">
        <button class="btn" data-relay-local="pair-code">${pairCode ? '重新生成' : '生成配对码'}</button>
      </div>
    </div>`;
  }

  const buttons = ready.map(p => {
    const meta = PROVIDER_META[p.id] || { label: p.label, className: 'provider-generic' };
    return `<button class="provider-btn ${meta.className}" data-relay-login="${p.id}">
        <svg><use href="${meta.icon}"/></svg><span>${meta.label}</span></button>`;
  }).join('');

  const needsUrl = !st.relayUrl;
  const showUrl = needsUrl || state.showRelayUrl;

  card.innerHTML = `
    <header class="card-head"><h3>云端中继 · 账号</h3>
      <em><span class="dot ${dotClass}" style="display:inline-block;margin-right:6px"></span>${RELAY_STATE_LABEL[st.state] || '未连接'}</em></header>
    <p class="source-detail">${st.detail || '绑定后，手机在任何网络下都能看到这台电脑。'}</p>
    ${st.pendingCode ? `<div class="pin-box" style="margin-top:14px">
        <span style="font-size:26px;letter-spacing:5px">${st.pendingCode}</span>
        <small>在登录页输入此代码 · 剩余 ${st.pendingExpiresIn || 0} 秒</small>
        ${st.pendingUri ? `<a class="btn btn-primary" style="margin-top:8px" href="${st.pendingUri}" target="_blank" rel="noopener">打开登录页</a>` : ''}
      </div>` : ''}
    ${state.relayPending ? `<div class="relay-wait" style="margin-top:12px">
        <span class="pulse"></span><span>已打开 ${PROVIDER_META[state.relayPending.provider]?.label || state.relayPending.provider} 登录页，完成授权后会自动继续…</span>
        ${state.relayPending.url ? `<a class="link" href="${state.relayPending.url}" target="_blank" rel="noopener">重新打开</a>` : ''}
      </div>` : ''}
    ${localSection}
    ${remoteSection}
    ${ready.length ? `<div class="relay-local-title" style="margin-top:16px">或使用第三方账号</div>
      <div class="provider-row">${buttons}</div>` : ''}
    ${showUrl ? `<div class="relay-form">
      <input id="relayUrlInput" class="text-input" placeholder="https://relay.liuzifeng.top" value="${st.relayUrl || ''}">
      <button class="btn" data-relay="save">保存中继地址</button>
    </div>` : `<button class="link" style="margin-top:12px" data-relay="toggle-url">${st.relayUrl ? '修改中继地址' : '设置中继地址'}</button>`}
    ${st.linked ? `<div class="relay-form" style="margin-top:10px"><button class="btn" data-relay="disconnect">断开绑定</button></div>` : ''}
    ${loggedIn ? `<div class="row" style="margin-top:10px;border-bottom:0">
      <div class="row-main"><b>${st.account.name}</b><small>${st.account.email || '本地账户'}</small></div>
      <em>${st.deviceId || ''}</em></div>` : ''}`;
}

let relayPollTimer = null;
let relayProviderPoll = null;
let pairCodeTimer = null;

function tickPairCode() {
  clearInterval(pairCodeTimer);
  if (!pairCode) return;
  pairCodeTimer = setInterval(() => {
    if (!pairCode) { clearInterval(pairCodeTimer); return; }
    pairCode.expiresIn -= 1;
    const el = $('#pairCodeTimeout');
    if (el) el.textContent = Math.max(0, pairCode.expiresIn) + ' 秒内有效 · 每次登录可重新生成';
    if (pairCode.expiresIn <= 0) {
      pairCode = null;
      clearInterval(pairCodeTimer);
      renderRelay();
    }
  }, 1000);
}

function pollRelay(intervalSeconds) {
  clearTimeout(relayPollTimer);
  let attempts = 0;
  const tick = async () => {
    attempts++;
    try {
      const res = await fetch('/api/relay/poll', { method: 'POST' });
      const data = await res.json();
      if (data.status === 'ok') { toast('账户已绑定'); relayLocal = null; renderRelay(); return; }
      if (data.status === 'expired') { toast('登录已过期，请重试', 'warn'); renderRelay(); return; }
    } catch { }
    if (attempts < 60) relayPollTimer = setTimeout(tick, Math.max(2, intervalSeconds) * 1000);
    renderRelay();
  };
  relayPollTimer = setTimeout(tick, Math.max(2, intervalSeconds) * 1000);
}

async function startProviderLogin(provider) {
  try {
    const res = await fetch('/api/relay/start', {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ provider }),
    });
    const data = await res.json();
    if (data.error) { toast(data.error, 'warn'); return; }
    if (data.url) window.open(data.url, '_blank', 'noopener');
    state.relayPending = { provider, state: data.state, url: data.url };
    renderRelay();
    pollProviderLogin(provider, data.state);
  } catch (e) {
    toast('无法开始登录：' + e.message, 'warn');
  }
}

function pollProviderLogin(provider, loginState) {
  clearTimeout(relayProviderPoll);
  let attempts = 0;
  const tick = async () => {
    attempts++;
    try {
      const res = await fetch('/api/relay/session', {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ state: loginState }),
      });
      const data = await res.json();
      if (data.status === 'ok') {
        state.relayPending = null;
        toast((PROVIDER_META[provider]?.label || provider) + ' 已绑定');
        relayLocal = null;
        await loadProviders();
        renderRelay();
        return;
      }
      if (data.status === 'error') {
        state.relayPending = null;
        toast(data.message || '登录未完成', 'warn');
        renderRelay();
        return;
      }
    } catch { }
    if (attempts < 100) relayProviderPoll = setTimeout(tick, 2500);
    else { state.relayPending = null; renderRelay(); }
  };
  relayProviderPoll = setTimeout(tick, 2000);
}

async function runLocalAction(action) {
  const name = ($('#localName') || {}).value || '';
  const pass = ($('#localPass') || {}).value || '';
  try {
    if (action === 'setup' || action === 'login') {
      const path = action === 'setup' ? '/api/relay/local/setup' : '/api/relay/local/login';
      const res = await fetch(path, {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ name, passphrase: pass }),
      });
      const data = await res.json();
      if (data.error) { toast(data.error, 'warn'); return; }
      toast(action === 'setup' ? '本地账户已创建' : '已登录');
      relayLocal = null;
      await loadLocalStatus();
      await refreshPairCode();
      renderRelay();
      return;
    }
    if (action === 'pair-code') {
      await refreshPairCode();
      renderRelay();
    }
  } catch (e) {
    toast('操作失败：' + e.message, 'warn');
  }
}

async function refreshPairCode() {
  try {
    const res = await fetch('/api/relay/pair-code', { method: 'POST' });
    const data = await res.json();
    if (data.error) { pairCode = null; toast(data.error, 'warn'); return; }
    pairCode = { code: data.code, expiresIn: Math.round(data.expiresIn || 300) };
    setTimeout(tickPairCode, 10);
  } catch {
    pairCode = null;
  }
}

/* ------------------------------------------------------------------ settings */
function renderThresholds() {
  $('#thresholdList').innerHTML = state.thresholds.map(t => {
    const label = t.key === 'cpu.temp' ? 'CPU 温度' : t.key === 'gpu.temp' ? 'GPU 温度' : t.key;
    return `<div class="row"><div class="row-main"><b>${label}</b><small>预警 ${t.warn} °C · 危险 ${t.crit} °C</small></div>
      <em>${fmt.temp(state.tick?.metrics?.[t.key.startsWith('gpu') ? 'gpu' : 'cpu']?.temp)}</em></div>`;
  }).join('');
}

/* ------------------------------------------------------------------ sheet */
let sheetSensorId = null;

function openSensorSheet(id) {
  const sensor = state.catalogueById.get(id);
  if (!sensor) return;
  sheetSensorId = id;
  const hist = state.sensorHistory.get(id) || [];
  const current = hist[hist.length - 1];
  const min = hist.length ? Math.min(...hist) : NaN;
  const max = hist.length ? Math.max(...hist) : NaN;
  const avg = hist.length ? hist.reduce((a, b) => a + b, 0) / hist.length : NaN;
  const unit = sensor.unit === 'B' ? '' : sensor.unit;
  const fmtVal = v => sensor.unit === 'B' ? fmt.bytes(v) : (Math.abs(v) >= 100 ? Math.round(v) : Number(v.toFixed(2)));

  $('#sheetBody').innerHTML = `
    <h2>${sensor.name}</h2>
    <div class="sheet-sub">${sensor.sensor || ''} · ${typeLabel(sensor.type)} · 来源 ${sensor.source || ''}</div>
    <div class="chart" id="sheetChart"></div>
    <div class="sheet-stats">
      <div><small>当前</small><b>${Number.isFinite(current) ? fmtVal(current) : '—'}${unit}</b></div>
      <div><small>最小</small><b>${Number.isFinite(min) ? fmtVal(min) : '—'}${unit}</b></div>
      <div><small>平均</small><b>${Number.isFinite(avg) ? fmtVal(avg) : '—'}${unit}</b></div>
    </div>`;
  const color = sensor.type === 'temperature' ? SERIES_COLOR.temp
    : sensor.type === 'fan' ? 'var(--fan)'
    : sensor.type === 'voltage' ? 'var(--disk)'
    : sensor.type === 'power' ? 'var(--net-up)' : SERIES_COLOR.cpu;
  areaChart($('#sheetChart'), [{ values: hist, color }], {
    height: 150,
    format: v => sensor.unit === 'B' ? fmt.bytes(v) : Math.round(v),
  });
  $('#sheetBackdrop').classList.add('is-open');
  $('#sheet').classList.add('is-open');
}

function closeSheet() {
  $('#sheetBackdrop').classList.remove('is-open');
  $('#sheet').classList.remove('is-open');
  sheetSensorId = null;
}

/* ------------------------------------------------------------------ toast */
function toast(text, kind) {
  const el = document.createElement('div');
  el.className = 'toast' + (kind ? ' is-' + kind : '');
  el.textContent = text;
  $('#toasts').appendChild(el);
  setTimeout(() => {
    el.style.transition = 'opacity .3s, transform .3s';
    el.style.opacity = '0';
    el.style.transform = 'translateY(6px)';
    setTimeout(() => el.remove(), 320);
  }, 3400);
}

/* ------------------------------------------------------------------ routing */
async function loadCapabilities() {
  const list = $('#capList');
  if (!list) return;
  list.innerHTML = '<div class="cap-empty">加载中…</div>';
  try {
    const res = await fetch('/api/capabilities');
    const data = await res.json();
    renderCapabilities(data || {});
  } catch (e) {
    list.innerHTML = '<div class="cap-empty">能力列表加载失败</div>';
  }
}

function renderCapabilities(data) {
  const list = $('#capList');
  if (!list) return;
  const caps = data.capabilities || [];
  const audit = data.audit || [];
  const ready = caps.filter(c => c.state === 'ready').length;
  const count = $('#capCount');
  if (count) count.textContent = `${ready} 个可用 / ${caps.length} 个已登记`;
  list.innerHTML = '';

  for (const cap of caps) {
    const item = document.createElement('div');
    item.className = 'cap-item';
    const head = document.createElement('div');
    head.className = 'cap-head';
    const title = document.createElement('div');
    const b = document.createElement('b');
    b.textContent = cap.name || cap.id;
    title.appendChild(b);
    const code = document.createElement('code');
    code.textContent = cap.id || '';
    title.appendChild(code);
    head.appendChild(title);
    const chip = document.createElement('span');
    chip.className = 'cap-state ' + (cap.state === 'ready' ? 'ready' : 'planned');
    chip.textContent = cap.state === 'ready' ? '可用' : '规划中';
    head.appendChild(chip);
    item.appendChild(head);

    const desc = document.createElement('p');
    desc.textContent = cap.description || '';
    item.appendChild(desc);

    const meta = document.createElement('small');
    const params = (cap.params || []).map(p => `${p.name}${p.required ? '*' : ''}`).join(', ') || '无参数';
    const target = cap.target ? ` · 目标：${cap.target}` : '';
    meta.textContent = `参数：${params} · 风险：${cap.risk || 'low'}${target}`;
    item.appendChild(meta);

    const actions = document.createElement('div');
    actions.className = 'cap-actions';
    const addBtn = (label, fn) => {
      const btn = document.createElement('button');
      btn.textContent = label;
      btn.addEventListener('click', fn);
      actions.appendChild(btn);
    };

    if (cap.id === 'media.transport') {
      const labels = { playpause: '播放 / 暂停', prev: '上一首', next: '下一首' };
      ['playpause', 'prev', 'next'].forEach(action => {
        addBtn(labels[action], () => invokeCapability('media.transport', { action }));
      });
    } else if (cap.id === 'fan.manual') {
      const range = document.createElement('input');
      range.type = 'range';
      range.min = '30';
      range.max = '100';
      range.value = '50';
      const pct = document.createElement('span');
      pct.className = 'cap-pct';
      pct.textContent = '50%';
      range.addEventListener('input', () => { pct.textContent = range.value + '%'; });
      const apply = document.createElement('button');
      apply.textContent = '应用';
      apply.addEventListener('click', () => invokeCapability('fan.manual', { percent: Number(range.value) }));
      actions.appendChild(range);
      actions.appendChild(pct);
      actions.appendChild(apply);
    } else if (cap.id === 'volume.set') {
      const range = document.createElement('input');
      range.type = 'range';
      range.min = '0';
      range.max = '100';
      range.value = '50';
      const pct = document.createElement('span');
      pct.className = 'cap-pct';
      pct.textContent = '50%';
      range.addEventListener('input', () => { pct.textContent = range.value + '%'; });
      const apply = document.createElement('button');
      apply.textContent = '应用主音量';
      apply.addEventListener('click', () => invokeCapability('volume.set', { percent: Number(range.value) }));
      actions.appendChild(range);
      actions.appendChild(pct);
      actions.appendChild(apply);
    } else if (cap.id === 'fan.auto') {
      addBtn('恢复自动', () => invokeCapability('fan.auto', {}));
    }

    if (actions.childElementCount) item.appendChild(actions);
    list.appendChild(item);
  }

  const auditEl = $('#capAudit');
  if (auditEl) {
    auditEl.innerHTML = '';
    if (!audit.length) {
      auditEl.innerHTML = '<div class="cap-empty">暂无调用记录</div>';
    } else {
      for (const entry of audit) {
        const row = document.createElement('div');
        row.className = 'row';
        const main = document.createElement('div');
        main.className = 'row-main';
        const name = document.createElement('b');
        name.textContent = entry.id || '';
        const note = document.createElement('small');
        const time = entry.at ? new Date(entry.at * 1000).toLocaleTimeString() : '';
        note.textContent = `${time} · ${entry.ok ? '成功' : '失败'}${entry.error ? ' · ' + entry.error : ''}`;
        main.appendChild(name);
        main.appendChild(note);
        row.appendChild(main);
        auditEl.appendChild(row);
      }
    }
  }
}

async function invokeCapability(id, params) {
  try {
    const res = await fetch('/api/capabilities/invoke', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ id, params: params || {} })
    });
    const data = await res.json();
    if (data.ok) toast('已执行：' + id);
    else toast('调用失败：' + (data.error || '未知错误'), 'warn');
    loadCapabilities();
  } catch (e) {
    toast('调用失败：网络错误', 'warn');
  }
}

function setView(view) {
  state.view = view;
  $$('.view').forEach(v => { v.hidden = v.dataset.view !== view; });
  $$('[data-nav] .nav-item, [data-nav] .tab').forEach(b => b.classList.toggle('is-active', b.dataset.view === view));
  if (view === 'history') { loadHistory(); startHistoryRefresh(); } else stopHistoryRefresh();
  if (view === 'settings') loadSettings();
  if (view === 'capabilities') loadCapabilities();
  if (view === 'sources') { loadPairing(); relayLocal = null; relayProviders = null; renderRelay(); }
  window.scrollTo({ top: 0, behavior: 'smooth' });
}

/* ------------------------------------------------------------------ theme */
function applyTheme(mode) {
  const root = document.documentElement;
  if (mode === 'dark') mode = 'gasw'; // backward compatibility
  const resolved = mode === 'system'
    ? (matchMedia('(prefers-color-scheme: light)').matches ? 'light' : 'gasw')
    : mode === 'light' ? 'light' : mode === 'oled' ? 'oled' : mode === 'clear' ? 'clear' : 'gasw';
  root.dataset.theme = resolved;
  const themeColor = document.querySelector('meta[name="theme-color"]');
  if (themeColor) themeColor.setAttribute('content', resolved === 'oled' ? '#000000' : resolved === 'light' ? '#f2f2f7' : '#08110D');
  localStorage.setItem('gasw-theme', mode);
  $$('#themeSeg button').forEach(b => b.classList.toggle('is-active', b.dataset.themeValue === mode));
  const icon = resolved === 'light' ? '#i-sun' : '#i-moon';
  $('#themeBtn').innerHTML = `<svg><use href="${icon}"/></svg>`;
}

/* ------------------------------------------------------------------ boot */
function bindEvents() {
  $$('[data-nav] [data-view]').forEach(btn => btn.addEventListener('click', () => setView(btn.dataset.view)));

  $('#refreshBtn').addEventListener('click', () => {
    send({ type: 'request', id: 'r' + Date.now(), what: 'snapshot' });
    toast('已请求刷新');
  });
  $('#pairBtn').addEventListener('click', () => { setView('sources'); loadPairing(); });
  $('#themeBtn').addEventListener('click', toggleTheme);
  const settingsBtn = $('#settingsBtn');
  if (settingsBtn) settingsBtn.addEventListener('click', () => setView('settings'));
  const settingsRail = $('#settingsBtnRail');
  if (settingsRail) settingsRail.addEventListener('click', () => setView('settings'));
  $$('#themeSeg button').forEach(b => b.addEventListener('click', () => applyTheme(b.dataset.themeValue)));

  $('#sensorSearch').addEventListener('input', e => { state.search = e.target.value; renderSensors(); });
  $('#sensorFilters').addEventListener('click', e => {
    const btn = e.target.closest('[data-type]');
    if (!btn) return;
    state.sensorFilter = btn.dataset.type;
    renderSensors();
  });
  $('#sensorGroups').addEventListener('click', e => {
    const row = e.target.closest('[data-sensor]');
    if (row) openSensorSheet(decodeURIComponent(row.dataset.sensor));
  });

  $$('.chip-btn[data-range]').forEach(btn => btn.addEventListener('click', () => {
    state.range = Number(btn.dataset.range);
    $$('.chip-btn[data-range]').forEach(b => b.classList.toggle('is-active', b === btn));
    loadHistory();
  }));

  $('#sourcesCards')?.addEventListener('click', () => { });

  document.addEventListener('click', async e => {
    const launch = e.target.closest('[data-launch]');
    if (launch) {
      const app = launch.dataset.launch;
      const res = await fetch('/api/source/launch?app=' + app);
      const data = await res.json();
      if (data.ok) toast('已启动 ' + (app === 'aida64' ? 'AIDA64' : 'HWiNFO'));
      else toast(data.detail === 'not_installed' ? '未检测到该软件' : '启动失败：' + data.detail, 'warn');
      return;
    }
    if (e.target.closest('[data-goto-sources]')) { setView('sources'); return; }

    const renameBtn = e.target.closest('[data-rename]');
    if (renameBtn) {
      const value = $('#deviceNameInput').value.trim();
      if (!value) return;
      send({ type: 'command', id: 'rn' + Date.now(), action: 'rename', value });
      toast('设备名已更新');
      state.device = { ...(state.device || {}), name: value };
      renderHeader();
      return;
    }

    const localBtn = e.target.closest('[data-relay-local]');
    if (localBtn) {
      await runLocalAction(localBtn.dataset.relayLocal);
      return;
    }

    const providerBtn = e.target.closest('[data-relay-login]');
    if (providerBtn) {
      const provider = providerBtn.dataset.relayLogin;
      if (provider === 'ms') {
        await fetch('/api/relay/config', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ url: state.relayUrl || '' }) });
        const res = await fetch('/api/relay/login', { method: 'POST' });
        const data = await res.json();
        if (data.error) { toast(data.error, 'warn'); return; }
        if (data.verificationUri) window.open(data.verificationUri, '_blank', 'noopener');
        renderRelay();
        pollRelay(data.interval || 5);
      } else {
        startProviderLogin(provider);
      }
      return;
    }

    const relayBtn = e.target.closest('[data-relay]');
    if (relayBtn) {
      const action = relayBtn.dataset.relay;
      if (action === 'toggle-url') {
        state.showRelayUrl = true;
        renderRelay();
        return;
      }
      if (action === 'save') {
        const url = $('#relayUrlInput').value.trim();
        await fetch('/api/relay/config', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ url }) });
        toast('中继地址已保存');
        renderRelay();
        return;
      }
      if (action === 'disconnect') {
        await fetch('/api/relay/disconnect', { method: 'POST' });
        toast('已断开中继绑定');
        renderRelay();
        return;
      }
      if (action === 'login') {
        const url = $('#relayUrlInput').value.trim();
        if (!url) { toast('请先填写中继地址', 'warn'); return; }
        await fetch('/api/relay/config', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ url }) });
        const res = await fetch('/api/relay/login', { method: 'POST' });
        const data = await res.json();
        if (data.error) { toast(data.error, 'warn'); return; }
        if (data.verificationUri) window.open(data.verificationUri, '_blank', 'noopener');
        renderRelay();
        pollRelay(data.interval || 5);
        return;
      }
    }
    const help = e.target.closest('[data-help]');
    if (help) {
      const app = help.dataset.help;
      const text = app === 'aida64'
        ? 'AIDA64 → 文件 → 设置 → 硬件监视 → 外部应用程序 → 勾选「启用共享内存」，并勾选需要导出的传感器。'
        : 'HWiNFO64 → Sensors 窗口 → 设置 → 勾选「Shared Memory Support」，保持传感器窗口最小化即可。';
      toast(text);
      return;
    }
  });

  document.addEventListener('click', async e => {
    const remoteBtn = e.target.closest('[data-relay-remote]');
    if (remoteBtn) {
      const pin = (($('#remotePin') || {}).value || '').trim();
      if (pin && (pin.length < 6 || pin.length > 16)) { toast('密码需要 6–16 位', 'warn'); return; }
      const res = await fetch('/api/relay/remote', {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ pin }),
      });
      const data = await res.json();
      if (data.error) { toast(data.error, 'warn'); return; }
      state.remote = data;
      toast(pin ? '远程访问密码已更新' : '已生成新的设备 ID / 密码');
      renderRelay();
      return;
    }

    const langBtn = e.target.closest('#langSeg button');
    if (langBtn) {
      localStorage.setItem('gasw-lang', langBtn.dataset.lang);
      fetch('/api/settings', { method: 'POST', headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ lang: langBtn.dataset.lang }) }).catch(() => {});
      location.reload();
      return;
    }

    const fanBtn = e.target.closest('#fanSeg button');
    if (fanBtn) {
      const n = Number(fanBtn.dataset.fan);
      if (!confirm(`即将切换 Afterburner 预设 ${n}\n\n该预设可能同时修改核心/显存频率、电压与风扇转速，确定继续？`)) return;
      try {
        const r = await (await fetch('/api/fan', {
          method: 'POST', headers: { 'content-type': 'application/json' },
          body: JSON.stringify({ profile: n }),
        })).json();
        if (r.ok) {
          $$('#fanSeg button').forEach(b => b.classList.toggle('is-active', Number(b.dataset.fan) === n));
          const hint = $('#fanHint');
          if (hint) hint.textContent = `已切换到预设 ${n}`;
          toast(`风扇预设 ${n}`);
        } else {
          toast(r.hint || '切换失败', 'warn');
        }
      } catch { toast('切换失败', 'warn'); }
      return;
    }

    const srcBtn = e.target.closest('#sourceSeg button');
    if (srcBtn) { await saveSettings({ sourcePreference: srcBtn.dataset.src }); return; }

    const seg = e.target.closest('#sampleSeg button');
    if (seg) { await saveSettings({ sampleMs: Number(seg.dataset.ms) }); return; }

    const act = e.target.closest('[data-settings]');
    if (act) {
      if (act.dataset.settings === 'save') {
        const value = Number(($('#sampleInput') || {}).value || 0);
        if (!value) { toast('请输入 200 – 10000 之间的毫秒数', 'warn'); return; }
        await saveSettings({ sampleMs: value });
        return;
      }
      if (act.dataset.settings === 'autoStart') {
        const next = act.getAttribute('aria-pressed') !== 'true';
        act.setAttribute('aria-pressed', next ? 'true' : 'false');
        await saveSettings({ autoStart: next });
        return;
      }
    }
  });

  $('#sheetBackdrop').addEventListener('click', closeSheet);
  $('#sheet').addEventListener('click', e => {
    if (e.target.closest('.grabber') || e.target === $('#sheet')) closeSheet();
  });

  let resizeTimer = null;
  window.addEventListener('resize', () => {
    clearTimeout(resizeTimer);
    resizeTimer = setTimeout(() => {
      if (state.view === 'history') loadHistory();
    }, 220);
  }, { passive: true });

  window.addEventListener('scroll', () => {
    const compact = window.scrollY > 24;
    $('.titles').classList.toggle('is-compact', compact);
  }, { passive: true });
}

function toggleTheme() {
  const resolved = document.documentElement.dataset.theme;
  applyTheme(resolved === 'light' ? 'gasw' : 'light');
}

async function boot() {
  applyTheme(localStorage.getItem('gasw-theme') || 'gasw');
  bindEvents();
  setView('overview');

  try {
    const res = await fetch('/api/state');
    if (res.ok) {
      const data = await res.json();
      if (data.snapshot) applySnapshot(data.snapshot);
      if (data.tick) applyTick(data.tick);
    }
  } catch { }

  connect();
  loadPairing();
  initOnboarding();
  setInterval(() => {
    if (state.tick) renderHeader();
  }, 30000);
}

async function loadSettings() {
  try {
    const st = await (await fetch('/api/settings')).json();
    state.settings = st;
    const input = $('#sampleInput');
    if (input) input.value = String(st.sampleMs || 1000);
    $$('#sampleSeg button').forEach(btn => btn.classList.toggle('is-active', Number(btn.dataset.ms) === Number(st.sampleMs)));
    $$('#sourceSeg button').forEach(btn => btn.classList.toggle('is-active', (st.sourcePreference || 'auto') === btn.dataset.src));
    const curLang = localStorage.getItem('gasw-lang') || 'zh-CN';
    $$('#langSeg button').forEach(btn => btn.classList.toggle('is-active', curLang === btn.dataset.lang));
    const sw = $('#autoStartSwitch');
    if (sw) sw.setAttribute('aria-pressed', st.autoStart ? 'true' : 'false');
    const hint = $('#autoStartHint');
    if (hint) hint.textContent = st.serviceInstalled
      ? '已安装 Windows 服务，登录后由服务自动启动'
      : '登录 Windows 后最小化到托盘';
    const badge = $('#serviceState');
    if (badge) badge.textContent = st.serviceRunning ? '服务运行中' : st.serviceInstalled ? '服务已安装' : '托盘模式';
  } catch { }
}

async function saveSettings(patch) {
  try {
    const res = await fetch('/api/settings', {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify(patch || {}),
    });
    const data = await res.json();
    if (data.ok) {
      toast('设置已保存');
      await loadSettings();
    } else {
      toast('保存失败', 'warn');
    }
  } catch (e) {
    toast('保存失败：' + e.message, 'warn');
  }
}

async function loadGames() {
  try {
    const data = await (await fetch('/api/games')).json();
    renderGames(data.games || []);
  } catch { renderGames([]); }
}

/* ------------------------------------------------------------------ onboarding */
const ONBOARD_STEPS = 4;

async function initOnboarding() {
  const done = localStorage.getItem('gasw-onboarded') === '1';
  const force = new URLSearchParams(location.search).has('onboard');
  if (done && !force) return;

  const overlay = $('#onboard');
  if (!overlay) return;
  overlay.hidden = false;
  state.onboardStep = 1;

  // pairing PIN on step 3
  try {
    const pair = await (await fetch('/api/pair')).json();
    if (pair && pair.pin) $('#onboardPin').textContent = String(pair.pin).split('').join(' ');
  } catch { }

  // 新手引导不播放音乐：0.1 起移除引导音轨与相关开关。

  const goto = (step) => {
    state.onboardStep = Math.max(1, Math.min(ONBOARD_STEPS, step));
    $$('.onboard-step', overlay).forEach((el, index) => { el.hidden = index !== state.onboardStep - 1; });
    $$('#onboardDots i', overlay).forEach((dot, index) => dot.classList.toggle('is-on', index === state.onboardStep - 1));
    $('#onboardNext').textContent = state.onboardStep === ONBOARD_STEPS ? '开始使用' : '下一步';
  };

  const finish = () => {
    localStorage.setItem('gasw-onboarded', '1');
    overlay.style.transition = 'opacity .25s ease';
    overlay.style.opacity = '0';
    setTimeout(() => { overlay.hidden = true; overlay.style.opacity = ''; }, 260);
  };

  $('#onboardNext').addEventListener('click', () => {
    if (state.onboardStep >= ONBOARD_STEPS) finish();
    else goto(state.onboardStep + 1);
  });
  $('#onboardSkip').addEventListener('click', finish);
  document.addEventListener('keydown', (e) => {
    if (overlay.hidden) return;
    if (e.key === 'Escape') finish();
    if (e.key === 'Enter') { if (state.onboardStep >= ONBOARD_STEPS) finish(); else goto(state.onboardStep + 1); }
  });

  goto(1);
}

document.addEventListener('DOMContentLoaded', boot);

/* ------------------------------------------------------------------ IEC units
 * 全站统一用二进制单位（1 KiB = 1024 B），避免 Windows「标称 GB」与
 * 实际 GiB 之间的换算误导（237 GB 的盘其实只有 220 GiB）。
 */
// IEC units
const IEC_UNITS = ['B', 'KiB', 'MiB', 'GiB', 'TiB', 'PiB'];
fmt.bytes = function (n) {
  let v = Number(n) || 0;
  let i = 0;
  while (Math.abs(v) >= 1024 && i < IEC_UNITS.length - 1) { v /= 1024; i++; }
  return (i === 0 ? Math.round(v) : v.toFixed(v < 10 ? 2 : v < 100 ? 1 : 0)) + ' ' + IEC_UNITS[i];
};
fmt.bps = function (n) {
  return fmt.bytes(n) + '/s';
};

/* ---------------------------------------------------- 磁盘活动时间（独立于容量）
 * busy = PercentDiskTime（磁盘活动时间百分比），用来判断是否在疯狂读写。
 */
function renderDiskActivity(disks) {
  const wrap = $('#diskActivityList');
  if (!wrap) return;
  if (!disks.length) {
    wrap.innerHTML = `<div class="row"><div class="row-main"><b>未发现磁盘</b></div></div>`;
    return;
  }
  let peak = 0;
  wrap.innerHTML = disks.map(d => {
    const busy = typeof d.busy === 'number' ? Math.round(d.busy) : 0;
    if (busy > peak) peak = busy;
    const hot = busy >= 90;
    return `<div class="row disk-activity-row">
      <span class="chip chip-disk"><svg><use href="#i-disk"/></svg></span>
      <div class="row-main">
        <b>${d.label || d.id}</b>
        <small>${d.readBps ? '读 ' + fmt.bps(d.readBps) : '读 0 B/s'} · ${d.writeBps ? '写 ' + fmt.bps(d.writeBps) : '写 0 B/s'}</small>
        <div class="meter"><i style="width:${busy}%;${hot ? 'background:var(--crit)' : ''}"></i></div>
      </div>
      <em class="${hot ? 'is-hot' : ''}">${busy}%</em>
    </div>`;
  }).join('');
  const badge = $('#diskActivityPeak');
  if (badge) badge.textContent = peak >= 90 ? '满载 ' + peak + '%' : '峰值 ' + peak + '%';
}

/* ---------------------------------------------------- 存储空间（只讲容量） */
function renderStorageSpace(disks) {
  const wrap = $('#storageSpaceList');
  if (!wrap) return;
  if (!disks.length) {
    wrap.innerHTML = `<div class="row"><div class="row-main"><b>未发现磁盘</b></div></div>`;
    return;
  }
  let used = 0, all = 0;
  wrap.innerHTML = disks.map(d => {
    const pct = d.total ? (d.used / d.total) * 100 : 0;
    used += d.used || 0; all += d.total || 0;
    return `<div class="row storage-row">
      <span class="chip chip-disk"><svg><use href="#i-disk"/></svg></span>
      <div class="row-main">
        <b>${d.label || d.id} <small style="display:inline;color:var(--text-3)">${d.temp ? Math.round(d.temp) + ' °C' : ''}</small></b>
        <small>${fmt.bytes(d.used)} / ${fmt.bytes(d.total)} · 已用 ${pct.toFixed(0)}%</small>
        <div class="meter"><i style="width:${pct.toFixed(1)}%"></i></div>
      </div>
      <em>${fmt.bytes(d.total - d.used)} 可用</em>
    </div>`;
  }).join('');
  const total = $('#storageTotal');
  if (total) total.textContent = all ? `${fmt.bytes(used)} / ${fmt.bytes(all)}` : '';
}

/* 更新检查：Gitee Release 源。 */
let updateInfo = null;

async function checkForUpdates() {
  const hint = $('#updateHint');
  const btn = $('#checkUpdate');
  const install = $('#installUpdate');
  if (btn) { btn.disabled = true; btn.textContent = '检查中…'; }
  if (install) install.style.display = 'none';
  try {
    const data = await fetch('/api/update').then(r => r.json());
    if (!data.ok) throw new Error(data.error || 'Gitee 不可用');
    updateInfo = data;
    if (data.available) {
      hint.textContent = `发现 ${data.latest} · Gitee 源`;
      if (install) install.style.display = 'inline-flex';
    } else {
      hint.textContent = `${data.current || '0.1'} · 已是最新（Gitee 源）`;
    }
  } catch (e) {
    hint.textContent = `检查失败：${e.message || '网络错误'}`;
  } finally {
    if (btn) { btn.disabled = false; btn.textContent = '检查更新'; }
  }
}

async function installUpdate() {
  const hint = $('#updateHint');
  const btn = $('#installUpdate');
  if (btn) btn.disabled = true;
  try {
    const data = await fetch('/api/update/install', { method: 'POST' }).then(r => r.json());
    if (!data.ok) throw new Error(data.error || '下载失败');
    hint.textContent = `已下载 ${data.version || ''}，正在启动安装器…`;
  } catch (e) {
    hint.textContent = `安装失败：${e.message || '网络错误'}`;
  } finally {
    if (btn) btn.disabled = false;
  }
}

document.addEventListener('click', (e) => {
  if (e.target && e.target.id === 'checkUpdate') checkForUpdates();
  if (e.target && e.target.id === 'installUpdate') installUpdate();
});

/* 风扇：手动滑板 / 曲线 / 自动 */
async function fanPost(body) {
  const r = await (await fetch('/api/fan', {
    method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body),
  })).json();
  const hint = $('#fanPctHint');
  if (hint) {
    if (body.percent !== undefined) hint.textContent = r.ok ? `已设为 ${body.percent}%` : (r.error || '设置失败');
    else if (body.curve !== undefined) hint.textContent = r.curve ? '曲线已启用（按温度自动）' : '曲线已关闭';
    else if (body.auto) hint.textContent = '已交回固件控制';
  }
  return r;
}
document.addEventListener('input', (e) => {
  if (e.target && e.target.id === 'fanRange') {
    const el = $('#fanPct');
    if (el) el.textContent = e.target.value + '%';
  }
});
document.addEventListener('click', (e) => {
  const t = e.target;
  if (!t) return;
  if (t.id === 'fanApply') {
    const v = Number($('#fanRange')?.value || 50);
    fanPost({ percent: v }).catch(() => toast('设置失败', 'warn'));
  } else if (t.id === 'fanCurve') {
    fanPost({ curve: true }).catch(() => toast('启用失败', 'warn'));
  } else if (t.id === 'fanAuto') {
    fanPost({ auto: true }).catch(() => toast('恢复失败', 'warn'));
  }
});

/* ---------------- 8 点风扇曲线编辑器 ---------------- */
const CURVE_DEFAULT = [[30,30],[35,40],[40,45],[45,55],[50,65],[55,75],[60,90],[65,100]];

function renderCurveEditor(points) {
  const box = $('#curveEditor');
  if (!box) return;
  const cell = 'width:100%;background:var(--fill);border:0;border-radius:6px;padding:5px 6px;color:var(--text);font-size:13px;text-align:center';
  const dim = 'width:100%;background:var(--fill);border:0;border-radius:6px;padding:5px 6px;color:var(--text-3);font-size:13px;text-align:center';
  const label = 'color:var(--text-3);font-size:12px;text-align:right;padding-right:4px;white-space:nowrap';
  let html = `<span style="${label}">温度 °C</span>`;
  points.forEach((p, i) => { html += `<input class="curve-t" data-i="${i}" type="number" min="20" max="100" value="${p[0]}" title="温度 °C" placeholder="温度" style="${cell}">`; });
  html += `<span style="${label}">转速 %</span>`;
  points.forEach((p, i) => { html += `<input class="curve-p" data-i="${i}" type="number" min="30" max="100" step="5" value="${p[1]}" title="转速 %" placeholder="转速" style="${dim}">`; });
  box.innerHTML = html;
}

function readCurveEditor() {
  const ts = $$('.curve-t'), ps = $$('.curve-p');
  const out = [];
  for (let i = 0; i < ts.length; i++) {
    const t = Number(ts[i].value), v = Number(ps[i].value);
    if (Number.isFinite(t) && Number.isFinite(v)) out.push([t, v]);
  }
  return out.sort((a, b) => a[0] - b[0]);
}

async function loadCurve() {
  try {
    const st = await (await fetch('/api/settings')).json();
    const spec = st.fanCurve || '';
    const pts = spec.split(',').map(x => x.split(':').map(Number)).filter(a => a.length === 2 && a[0] && a[1]);
    renderCurveEditor(pts.length >= 2 ? pts : CURVE_DEFAULT);
  } catch { renderCurveEditor(CURVE_DEFAULT); }
}

document.addEventListener('click', async (e) => {
  if (e.target?.id === 'curveApply') {
    const pts = readCurveEditor();
    const r = await (await fetch('/api/fan', {
      method: 'POST', headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ curve: true, points: pts }),
    })).json();
    const hint = $('#curveHint');
    if (hint) hint.textContent = r.ok ? '已保存并启用' : '保存失败';
  } else if (e.target?.id === 'curveReset') {
    renderCurveEditor(CURVE_DEFAULT);
  }
});

setTimeout(loadCurve, 1200);

/* 概览页风扇卡 */
document.addEventListener('input', (e) => {
  if (e.target?.id === 'ovFanRange') {
    const el = $('#ovFanPct');
    if (el) el.textContent = e.target.value + '%';
  }
});
document.addEventListener('click', (e) => {
  const b = e.target?.closest('#ovFanSeg button');
  if (!b) return;
  const mode = b.dataset.ovfan;
  const hint = $('#ovFanHint');
  if (mode === 'apply') {
    const v = Number($('#ovFanRange')?.value || 50);
    fanPost({ percent: v }).then(r => { if (hint) hint.textContent = r.ok ? `已设为 ${v}%` : (r.error || '失败'); });
  } else if (mode === 'curve') {
    fanPost({ curve: true }).then(() => { if (hint) hint.textContent = '曲线已启用'; });
  } else if (mode === 'auto') {
    fanPost({ auto: true }).then(() => { if (hint) hint.textContent = '已交回固件'; });
  }
});

/* Afterburner 安装/运行状态 */
async function refreshAbStatus() {
  const el = $('#abStatus');
  if (!el) return;
  try {
    const st = await (await fetch('/api/settings')).json();
    if (!st.afterburnerInstalled) {
      el.textContent = '❌ 未安装 MSI Afterburner（预设切换不可用）';
      el.style.color = 'var(--warn)';
    } else if (!st.afterburnerRunning) {
      el.textContent = '⚠️ 已安装但未运行（切换时会自动拉起）';
      el.style.color = 'var(--warn)';
    } else {
      el.textContent = '✅ MSI Afterburner 已安装并运行';
      el.style.color = 'var(--ok)';
    }
    // AB 在跑且它会接管风扇 → 提示可能覆盖我们的曲线
    const hint = $('#fanPctHint');
    if (hint && st.afterburnerRunning) {
      hint.textContent = '⚠️ 检测到 MSI Afterburner 正在运行：它可能覆盖风扇设置，建议在 AB 里关闭「自动风扇转速控制」或用 AB 曲线';
    }
  } catch { el.textContent = '状态未知'; }
}
setInterval(refreshAbStatus, 15000);
setTimeout(refreshAbStatus, 1500);

// ---------- 控制台背景 ----------
function applyBackground(has) {
  if (has) {
    document.body.style.setProperty('--app-bg-image', `url('/api/background?v=${Date.now()}')`);
    document.body.classList.add('has-bg');
    const hint = document.getElementById('bgHint');
    if (hint) hint.textContent = '已设置 · 点击「选择图片」可替换';
  } else {
    document.body.classList.remove('has-bg');
    document.body.style.removeProperty('--app-bg-image');
    const hint = document.getElementById('bgHint');
    if (hint) hint.textContent = '未设置 · 支持 PNG / JPG，建议 < 12 MB';
  }
}

async function loadBackground() {
  try {
    const r = await fetch('/api/settings', { cache: 'no-store' });
    if (!r.ok) return;
    const cfg = await r.json();
    applyBackground(!!cfg.background);
  } catch { }
}

async function uploadBackground(file) {
  if (!file) return;
  if (file.size > 12 * 1024 * 1024) { alert('图片超过 12 MB'); return; }
  const reader = new FileReader();
  reader.onload = async () => {
    try {
      const r = await fetch('/api/background', {
        method: 'POST',
        headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ data: String(reader.result) }),
      });
      const j = await r.json();
      if (j.ok) applyBackground(true);
      else alert('上传失败：' + (j.error || r.status));
    } catch (e) { alert('上传失败：' + e); }
  };
  reader.readAsDataURL(file);
}

async function clearBackground() {
  try {
    await fetch('/api/background', {
      method: 'POST',
      headers: { 'content-type': 'application/json' },
      body: JSON.stringify({ clear: true }),
    });
    applyBackground(false);
  } catch { }
}

document.addEventListener('DOMContentLoaded', () => {
  const pick = document.getElementById('bgPick');
  const input = document.getElementById('bgFile');
  const clear = document.getElementById('bgClear');
  if (pick && input) {
    pick.addEventListener('click', () => input.click());
    input.addEventListener('change', () => {
      uploadBackground(input.files && input.files[0]);
      input.value = '';
    });
  }
  if (clear) clear.addEventListener('click', clearBackground);
  loadBackground();
});

/* ------------------------------------------------------------------ quick launch */
async function loadQuickLaunch() {
  try {
    const data = await (await fetch('/api/quicklaunch', { cache: 'no-store' })).json();
    const apps = data.apps || [];
    const grid = document.getElementById('quickGrid');
    if (!grid) return;
    grid.innerHTML = apps.map(a => `<span class="quick-item"><button class="quick-btn" data-quick="${a.id}"><span class="qdot"></span>${a.name}</button><button class="quick-del" data-quick-del="${a.id}" title="删除">×</button></span>`).join('') || '<span style="font-size:12px;color:var(--text-3)">还没有快捷启动项，添加一个吧</span>';
  } catch { }
}
async function addQuickLaunch() {
  const name = document.getElementById('quickName')?.value.trim();
  const path = document.getElementById('quickPath')?.value.trim();
  if (!name || !path) { toast('填写名称和程序路径', 'warn'); return; }
  const r = await (await fetch('/api/quicklaunch/add', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ name, path }) })).json();
  if (r.ok) { document.getElementById('quickName').value = ''; document.getElementById('quickPath').value = ''; toast('已添加快捷启动'); loadQuickLaunch(); }
  else toast(r.error === 'not_found' ? '路径不存在，请检查' : '添加失败：' + (r.error || ''), 'warn');
}
document.addEventListener('click', async (e) => {
  const del = e.target.closest('[data-quick-del]');
  if (del) {
    const r = await (await fetch('/api/quicklaunch/remove', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ id: del.dataset.quickDel }) })).json();
    if (r.ok) loadQuickLaunch(); else toast('删除失败', 'warn');
    return;
  }
  const b = e.target.closest('[data-quick]');
  if (!b) return;
  b.disabled = true;
  try {
    const r = await (await fetch('/api/quicklaunch/launch', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ id: b.dataset.quick }) })).json();
    if (r.ok) toast('已启动 ' + b.textContent.trim()); else toast('启动失败：' + (r.error || ''), 'warn');
  } catch { toast('启动失败', 'warn'); }
  setTimeout(() => { b.disabled = false; }, 700);
});
document.addEventListener('DOMContentLoaded', () => {
  document.getElementById('quickAdd')?.addEventListener('click', addQuickLaunch);
});
setTimeout(loadQuickLaunch, 900);

/* ------------------------------------------------------------------ custom font (PC only) */
function applyCustomFont(has) {
  let st = document.getElementById('gaswFontFace');
  if (!st) {
    st = document.createElement('style');
    st.id = 'gaswFontFace';
    document.head.appendChild(st);
  }
  if (has) {
    st.textContent = "@font-face{font-family:'GASWUserFont';src:url('/api/font?v=" + Date.now() + "');font-display:swap}body{font-family:'GASWUserFont','HarmonyOS Sans SC','Microsoft YaHei',sans-serif!important}";
    const hint = document.getElementById('fontHint');
    if (hint) hint.textContent = '已应用本地字体 · 仅影响控制台界面';
  } else {
    st.textContent = '';
    const hint = document.getElementById('fontHint');
    if (hint) hint.textContent = '默认字体 · 支持 TTF / OTF / WOFF';
  }
}
async function loadCustomFont() {
  try {
    const cfg = await (await fetch('/api/settings', { cache: 'no-store' })).json();
    applyCustomFont(!!cfg.customFont);
  } catch { }
}
async function uploadCustomFont(file) {
  if (!file) return;
  const reader = new FileReader();
  reader.onload = async () => {
    try {
      const r = await fetch('/api/font', {
        method: 'POST', headers: { 'content-type': 'application/json' },
        body: JSON.stringify({ data: String(reader.result) }),
      });
      const j = await r.json();
      if (j.ok) applyCustomFont(true); else alert('字体上传失败：' + (j.error || r.status));
    } catch (e) { alert('字体上传失败：' + e); }
  };
  reader.readAsDataURL(file);
}
async function clearCustomFont() {
  try {
    await fetch('/api/font', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ clear: true }) });
    applyCustomFont(false);
  } catch { }
}
document.addEventListener('DOMContentLoaded', () => {
  const pick = document.getElementById('fontPick');
  const input = document.getElementById('fontFile');
  const clear = document.getElementById('fontClear');
  if (pick && input) {
    pick.addEventListener('click', () => input.click());
    input.addEventListener('change', () => { uploadCustomFont(input.files && input.files[0]); input.value = ''; });
  }
  if (clear) clear.addEventListener('click', clearCustomFont);
  loadCustomFont();
});
