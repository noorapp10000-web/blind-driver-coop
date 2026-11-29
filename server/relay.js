// Blind Driver Coop relay: rooms of 2, forward everything else peer-to-peer.
const { WebSocketServer } = require('ws');

const PORT = process.env.PORT || 8080;
const wss = new WebSocketServer({ port: PORT });
const rooms = new Map(); // code -> Set<ws>

function code4() {
  for (;;) {
    const c = String(Math.floor(1000 + Math.random() * 9000));
    if (!rooms.has(c)) return c;
  }
}

function send(ws, obj) { if (ws.readyState === 1) ws.send(JSON.stringify(obj)); }

wss.on('connection', (ws) => {
  ws.room = null;

  ws.on('message', (buf) => {
    let m;
    try { m = JSON.parse(buf.toString()); } catch { return; }

    if (m.t === 'create' && !ws.room) {
      const code = code4();
      rooms.set(code, new Set([ws]));
      ws.room = code;
      send(ws, { t: 'room', code });
      return;
    }
    if (m.t === 'join' && !ws.room) {
      const r = rooms.get(m.code);
      if (!r) return send(ws, { t: 'error', msg: 'الكود غلط' });
      if (r.size >= 2) return send(ws, { t: 'error', msg: 'الأوضة مليانة' });
      r.add(ws);
      ws.room = m.code;
      for (const p of r) send(p, { t: 'peer_joined', count: r.size });
      return;
    }

    // relay to the other member of the room
    const r = ws.room && rooms.get(ws.room);
    if (!r) return send(ws, { t: 'error', msg: 'مش في أوضة' });
    for (const p of r) if (p !== ws) send(p, m);
  });

  ws.on('close', () => {
    const r = ws.room && rooms.get(ws.room);
    if (!r) return;
    r.delete(ws);
    if (r.size === 0) rooms.delete(ws.room);
    else for (const p of r) send(p, { t: 'peer_left', count: r.size });
  });
});

console.log('relay listening on ' + PORT);
