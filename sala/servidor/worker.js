// La sala en Cloudflare: por cada sala, un objeto que presenta a la gente. La ventana la trae el propio programa.
import { mensaje, salida, esSala, lee, codigo } from './logica.js';

const STUN = [{ urls: 'stun:stun.cloudflare.com:3478' }];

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

const envuelve = ws => ({
  ws,
  enviar(o) { try { ws.send(JSON.stringify(o)); } catch { /* ya se fue */ } },
  cerrar() { try { ws.close(1000); } catch { /* ya estaba cerrada */ } },
  get datos() { return ws.deserializeAttachment(); },
  set datos(d) { ws.serializeAttachment(d); }
});

export class Sala {
  constructor(ctx, env) {
    this.ctx = ctx; this.env = env;
    // El latido lo contesta Cloudflare sin despertar a la sala: asi, callada, no gasta nada del plan gratuito.
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair('ping', 'pong'));
  }
  todas() { return this.ctx.getWebSockets().map(envuelve); }
  async fetch() {
    const [cliente, servidor] = Object.values(new WebSocketPair());
    this.ctx.acceptWebSocket(servidor);
    return new Response(null, { status: 101, webSocket: cliente });
  }
  async webSocketMessage(ws, texto) {
    let alta = null;
    if (!envuelve(ws).datos?.id && lee(texto)?.t === 'hola') {
      const [cod, ice] = await Promise.all([codigo(lee(texto).secreto), direcciones(this.env)]);
      alta = { id: crypto.randomUUID(), codigo: cod, ice };
    }
    const todas = this.todas(), yo = todas.find(c => c.ws === ws);              // despues de esperar: puede haber cambiado
    if (yo) mensaje(yo, texto, todas, alta);
  }
  async webSocketClose(ws) { this.fuera(ws); }
  async webSocketError(ws) { this.fuera(ws); }
  fuera(ws) {
    const yo = envuelve(ws);
    salida(yo, this.todas().filter(c => c.ws !== ws));
    try { yo.datos = null; } catch { /* nada que olvidar */ }
    yo.cerrar();
  }
}

export default {
  async fetch(peticion, env) {
    const m = new URL(peticion.url).pathname.match(/^\/sala\/([^/]+)$/);
    if (!m) return new Response('Sala de voz de Panas crew game boost', { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
    if (!esSala(m[1])) return new Response('Sala no válida', { status: 400 });
    if (peticion.headers.get('Upgrade') !== 'websocket') return new Response('Se esperaba una conexión de sala', { status: 426 });
    // Solo desde la ventana que sirve el programa en el propio equipo: que ninguna web meta a nadie en una sala.
    if (!/^http:\/\/127\.0\.0\.1:\d+$/.test(peticion.headers.get('Origin') ?? '')) return new Response('Origen no permitido', { status: 403 });
    return env.SALA.get(env.SALA.idFromName(m[1])).fetch(peticion);
  }
};
