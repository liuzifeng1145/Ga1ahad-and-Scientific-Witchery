// End-to-end relay check: acts like the Android viewer.
// usage: node tools/relay-viewer-test.mjs <wsUrl> <token> <deviceId> [timeoutMs]
const [wsUrl, token, deviceId, timeoutArg] = process.argv.slice(2);
const timeoutMs = Number(timeoutArg || 25000);
if (!wsUrl || !token) {
  console.error('usage: node tools/relay-viewer-test.mjs <wsUrl> <token> <deviceId> [timeoutMs]');
  process.exit(2);
}

const seen = [];
const client = new WebSocket(`${wsUrl}?role=viewer`);
const timer = setTimeout(() => {
  console.error('TIMEOUT; frames seen:', seen.join(', ') || '(none)');
  process.exit(1);
}, timeoutMs);

client.onopen = () => {
  client.send(JSON.stringify({ type: 'auth', role: 'viewer', token, deviceId }));
};

client.onmessage = ev => {
  let msg;
  try { msg = JSON.parse(ev.data); } catch { return; }
  if (msg.type === 'hello') {
    seen.push('hello');
    if (msg.mode === 'relay') {
      client.send(JSON.stringify({ type: 'subscribe', topics: ['tick', 'alert'], intervalMs: 1000 }));
    }
  } else if (msg.type === 'snapshot') {
    seen.push('snapshot');
    const d = msg.device || {};
    console.log('snapshot:', d.name, '| cpu', d.cpuModel, '| sensors', (msg.sensors || []).length,
      '| sources', (msg.sources?.items || []).map(i => `${i.id}:${i.state}`).join(','));
  } else if (msg.type === 'tick') {
    seen.push('tick');
    const m = msg.metrics || {};
    if (m.cpu) {
      console.log('tick:', 'cpu', m.cpu.load + '%', m.cpu.temp ? m.cpu.temp + 'C' : 'no-temp',
        '| gpu', (m.gpu?.load ?? '?') + '%',
        '| mem', m.memory ? Math.round(m.memory.used / m.memory.total * 100) + '%' : '?',
        '| procs', (msg.processes || []).length);
    }
    if (seen.includes('snapshot')) {
      clearTimeout(timer);
      console.log('OK relay delivered snapshot + tick');
      client.close();
      process.exit(0);
    }
  } else if (msg.type === 'error') {
    console.error('relay error:', JSON.stringify(msg));
    clearTimeout(timer);
    process.exit(1);
  }
};

client.onerror = e => { console.error('ws error', e.message || ''); };
client.onclose = () => { if (!seen.length) { console.error('closed without frames'); process.exit(1); } };
