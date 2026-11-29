// Blind Driver Coop relay: rooms of 2, forward everything else peer-to-peer.
// Reconnect: each player gets a session id (sid). A dropped player keeps the slot for GRACE_MS
// and can rejoin with {t:'rejoin', code, sid}.
const http = require('http');
const crypto = require('crypto');
const { WebSocketServer } = require('ws');

const PORT = process.env.PORT || 8080;
const GRACE_MS = 90000;
const APK_URL = process.env.APK_URL || 'https://github.com/noorapp10000-web/blind-driver-coop/releases/latest/download/BlindDriver.apk';
const rooms = new Map(); // code -> { slots: Map<sid, {ws, timer}> }

function code4() {
  for (;;) {
    const c = String(Math.floor(1000 + Math.random() * 9000));
    if (!rooms.has(c)) return c;
  }
}
function send(ws, obj) { if (ws && ws.readyState === 1) ws.send(JSON.stringify(obj)); }
function sid() { return crypto.randomBytes(8).toString('hex'); }
function others(room, me) { return [...room.slots.entries()].filter(([k]) => k !== me).map(([, v]) => v); }
function liveCount(room) { return [...room.slots.values()].filter((s) => s.ws && s.ws.readyState === 1).length; }

// Invite page: https link works in WhatsApp; opens the game via intent, else offers the APK.
const server = http.createServer((req, res) => {
  const m = /^\/j\/(\d{4})/.exec(req.url || '');
  if (m) {
    const code = m[1];
    const intent = `intent://join/${code}#Intent;scheme=blinddriver;package=com.seif.blinddriver;S.browser_fallback_url=${encodeURIComponent(APK_URL)};end`;
    res.writeHead(200, { 'content-type': 'text/html; charset=utf-8' });
    res.end(`<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>السواق الأعمى</title><body style="font-family:sans-serif;background:#12182a;color:#fff;text-align:center;padding:40px" dir="rtl">
<h1 style="color:#ffd84d">السواق الأعمى 🚗</h1><p>صاحبك عايزك تلعب معاه. كود الأوضة:</p>
<div style="font-size:64px;letter-spacing:8px;color:#4dd">${code}</div>
<p><a href="${intent}" style="display:inline-block;background:#2a8;color:#fff;padding:18px 36px;border-radius:12px;font-size:24px;text-decoration:none">افتح اللعبة وادخل</a></p>
<p>لسه معاكش اللعبة؟</p>
<p><a href="${APK_URL}" style="color:#ffd84d;font-size:20px">نزّل اللعبة (APK)</a></p></body>`);
    return;
  }
  res.writeHead(200, { 'content-type': 'text/plain' });
  res.end('blind-driver relay ok');
});
const wss = new WebSocketServer({ server });

function dropSlot(code, id) {
  const room = rooms.get(code);
  if (!room) return;
  room.slots.delete(id);
  for (const o of others(room, id)) send(o.ws, { t: 'peer_gone', count: room.slots.size });
  if (room.slots.size === 0) rooms.delete(code);
}

wss.on('connection', (ws) => {
  ws.room = null; ws.sid = null; ws.isAlive = true;
  ws.on('pong', () => { ws.isAlive = true; });

  ws.on('message', (buf) => {
    let m;
    try { m = JSON.parse(buf.toString()); } catch { return; }
    ws.isAlive = true;
    if (m.t === 'ping') return send(ws, { t: 'pong' });

    if (m.t === 'create' && !ws.room) {
      const code = code4(); const id = sid();
      rooms.set(code, { slots: new Map([[id, { ws, timer: null }]]) });
      ws.room = code; ws.sid = id;
      send(ws, { t: 'room', code, sid: id });
      return;
    }
    if (m.t === 'join' && !ws.room) {
      const room = rooms.get(m.code);
      if (!room) return send(ws, { t: 'error', msg: 'الكود غلط' });
      if (room.slots.size >= 2) return send(ws, { t: 'error', msg: 'الأوضة مليانة' });
      const id = sid();
      room.slots.set(id, { ws, timer: null });
      ws.room = m.code; ws.sid = id;
      send(ws, { t: 'joined', code: m.code, sid: id });
      for (const s of room.slots.values()) send(s.ws, { t: 'peer_joined', count: room.slots.size });
      return;
    }
    if (m.t === 'rejoin') {
      const room = rooms.get(m.code);
      const slot = room && room.slots.get(m.sid);
      if (!slot) return send(ws, { t: 'rejoin_failed' });
      if (slot.timer) { clearTimeout(slot.timer); slot.timer = null; }
      if (slot.ws && slot.ws !== ws) { slot.ws.room = null; try { slot.ws.terminate(); } catch {} }
      slot.ws = ws; ws.room = m.code; ws.sid = m.sid;
      send(ws, { t: 'rejoined', code: m.code, peer: others(room, m.sid).some((o) => o.ws && o.ws.readyState === 1) });
      for (const o of others(room, m.sid)) send(o.ws, { t: 'peer_back' });
      return;
    }

    const room = ws.room && rooms.get(ws.room);
    if (!room) return send(ws, { t: 'error', msg: 'مش في أوضة' });
    for (const o of others(room, ws.sid)) send(o.ws, m);
  });

  ws.on('close', () => {
    const code = ws.room;
    const room = code && rooms.get(code);
    if (!room) return;
    const slot = room.slots.get(ws.sid);
    if (!slot || slot.ws !== ws) return; // replaced by a rejoin
    slot.ws = null;
    for (const o of others(room, ws.sid)) send(o.ws, { t: 'peer_left', count: liveCount(room) });
    const id = ws.sid;
    slot.timer = setTimeout(() => dropSlot(code, id), GRACE_MS);
  });
});

// detect dead connections (phone lost network without a clean close)
setInterval(() => {
  for (const ws of wss.clients) {
    if (!ws.isAlive) { try { ws.terminate(); } catch {} continue; }
    ws.isAlive = false;
    try { ws.ping(); } catch {}
  }
}, 10000);

server.listen(PORT, () => console.log('relay listening on ' + PORT));
