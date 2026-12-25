// El servidor en Cloudflare: una oficina con las cuentas y los permisos y, por cada sala, un objeto con su gente y su chat.
import { Central } from './central.js';
import { Sala, lee } from './logica.js';
import { buscar } from './buscador.js';
import { atender, deCasa, pagina, LARGO } from './puertas.js';

const STUN = [{ urls: 'stun:stun.cloudflare.com:3478' }];
const oficina = env => env.OFICINA.get(env.OFICINA.idFromName('oficina'));
const manda = (a, ruta, d, mas = {}) => a.fetch('https://dentro' + ruta, { method: 'POST', body: typeof d === 'string' ? d : JSON.stringify(d), headers: mas });

/** Direcciones para conectarse, y las de paso (TURN) para las redes que no dejan ir de un equipo a otro. */
async function direcciones(env) {
  if (!env.TURN_ID || !env.TURN_CLAVE) return STUN;
  try {
    const r = await fetch(`https://rtc.live.cloudflare.com/v1/turn/keys/${env.TURN_ID}/credentials/generate-ice-servers`, {
      method: 'POST', headers: { Authorization: `Bearer ${env.TURN_CLAVE}`, 'Content-Type': 'application/json' }, body: JSON.stringify({ ttl: 86400 })
    });
    return r.ok ? (await r.json()).iceServers : STUN;
  } catch { return STUN; }
}

export class Oficina {
  constructor(ctx, env) { this.sql = ctx.storage.sql; this.env = env; this.central = new Central(this.sql, { alta: env.ADMIN_ALTA, jefe: env.ADMIN_NOMBRE }); }
  async fetch(p) {
    const ruta = new URL(p.url).pathname, d = lee(await p.text());
    if (ruta === '/pase') return Response.json(this.central.pase(d));
    return Response.json(await atender(ruta.slice(1), d, p.headers.get('X-Ip') ?? '', {
      central: this.central, buscar: (cuenta, q) => buscar(this.sql, cuenta, q, this.env.YOUTUBE_CLAVE),
      avisar: o => manda(this.env.SALAS.get(this.env.SALAS.idFromName(o.sala)), '/orden', o)
    }));
  }
}

const envuelve = ws => ({
  ws,
  enviar(o) { try { ws.send(JSON.stringify(o)); } catch { /* ya se fue */ } },
  cerrar() { try { ws.close(1000); } catch { /* ya estaba cerrada */ } },
  get datos() { return ws.deserializeAttachment(); },
  set datos(d) { ws.serializeAttachment(d); }
});

export class SalaViva {
  constructor(ctx, env) {
    this.ctx = ctx; this.env = env; this.sala = new Sala(ctx.storage.sql);
    // El latido lo contesta Cloudflare sin despertar a la sala: asi, callada, no gasta nada del plan gratuito.
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair('ping', 'pong'));
  }
  todas() { return this.ctx.getWebSockets().map(envuelve); }
  async fetch(p) {
    const ruta = new URL(p.url).pathname;
    if (ruta === '/orden') { this.sala.orden(await p.json(), this.todas()); return new Response(''); }           // solo llega de la oficina
    const [cliente, servidor] = Object.values(new WebSocketPair());
    this.ctx.acceptWebSocket(servidor); servidor.serializeAttachment({ sala: ruta.slice(6) });
    return new Response(null, { status: 101, webSocket: cliente });
  }
  async webSocketMessage(ws, texto) {
    let alta = null;
    const d = ws.deserializeAttachment();
    if (d?.sala && !d.id) {
      const m = lee(texto);
      if (m?.t !== 'hola') return;
      const [pase, ice] = await Promise.all([manda(oficina(this.env), '/pase', { sesion: m.sesion, sala: d.sala }).then(r => r.json()), direcciones(this.env)]);
      alta = { id: crypto.randomUUID(), pase, ice };
    }
    const todas = this.todas(), yo = todas.find(c => c.ws === ws);              // despues de esperar: puede haber cambiado
    if (yo) this.sala.mensaje(yo, texto, todas, alta);
  }
  async webSocketClose(ws) { this.fuera(ws); }
  async webSocketError(ws) { this.fuera(ws); }
  fuera(ws) {
    const yo = envuelve(ws);
    this.sala.salida(yo, this.todas().filter(c => c.ws !== ws));
    try { yo.datos = null; } catch { /* nada que olvidar */ }
    yo.cerrar();
  }
}

export default {
  async fetch(p, env) {
    const u = new URL(p.url), origen = p.headers.get('Origin');
    if (u.pathname.startsWith('/api/') && p.method === 'POST') {
      if (!deCasa(origen, u.origin)) return new Response('Origen no permitido', { status: 403 });
      const t = await p.text(); if (t.length > LARGO(u.pathname.slice(5))) return new Response('Demasiado largo', { status: 413 });
      const r = await manda(oficina(env), u.pathname.slice(4), t, { 'X-Ip': p.headers.get('CF-Connecting-IP') ?? '' });
      return new Response(r.body, { headers: { 'Content-Type': 'application/json', 'Cache-Control': 'no-store', ...(origen && { 'Access-Control-Allow-Origin': origen }) } });
    }
    const s = u.pathname.match(/^\/sala\/([0-9a-f]{24})$/);
    if (s) {
      if (p.headers.get('Upgrade') !== 'websocket') return new Response('Se esperaba una conexión de sala', { status: 426 });
      if (!origen || !deCasa(origen, '')) return new Response('Origen no permitido', { status: 403 });          // que ninguna web meta a nadie en una sala
      return env.SALAS.get(env.SALAS.idFromName(s[1])).fetch(p);
    }
    const h = pagina(u.pathname);
    if (h) return new Response(h[1], { headers: { 'Content-Type': h[0], 'X-Content-Type-Options': 'nosniff', ...h[2] } });
    return new Response('Panas crew game boost', { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
  }
};
