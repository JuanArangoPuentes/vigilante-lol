// El servidor en Cloudflare: una oficina con las cuentas y los permisos y, por cada sala, un objeto con su gente y su chat.
import { Central } from './central.js';
import { Sala, lee } from './logica.js';
import { buscar } from './buscador.js';
import { atender, deCasa, pagina, redDe, LARGO } from './puertas.js';

const STUN = [{ urls: 'stun:stun.cloudflare.com:3478' }, { urls: 'stun:stun.l.google.com:19302' }];          // dos: hay redes que no dejan llegar a alguno
/** Cada cuantos mensajes le cuenta una sala a la oficina los que han pasado de un equipo a otro. */
const CUENTA = 1000;
/** Como poco cuenta estos por segundo: el plan gratuito limita tambien el rato que las salas estan despiertas, unas 29 horas al dia entre todas. Asi el tope del dia llega antes, a las 24. */
const SEGUNDO = 16;
const oficina = env => env.OFICINA.get(env.OFICINA.idFromName('oficina'));
/** Lo que se dicen la oficina y las salas va a «dentro». Lo que pide alguien por internet, a «fuera»: asi no puede hacerse pasar. */
const manda = (a, ruta, d) => a.fetch('https://dentro' + ruta, { method: 'POST', body: JSON.stringify(d) });
const pregunta = (env, ruta, d) => manda(oficina(env), ruta, d).then(r => r.json());

/** Direcciones para conectarse, y las de paso (TURN) para las redes que no dejan ir de un equipo a otro. */
async function direcciones(env) {
  if (!env.TURN_ID || !env.TURN_CLAVE) return STUN;
  try {
    const r = await fetch(`https://rtc.live.cloudflare.com/v1/turn/keys/${env.TURN_ID}/credentials/generate-ice-servers`, {
      method: 'POST', headers: { Authorization: `Bearer ${env.TURN_CLAVE}`, 'Content-Type': 'application/json' }, body: JSON.stringify({ ttl: 86400 }), signal: AbortSignal.timeout(4000)          // si no contesta, se entra igual, sin ellas
    });
    return r.ok ? (await r.json()).iceServers : STUN;
  } catch { return STUN; }
}

export class Oficina {
  constructor(ctx, env) { this.sql = ctx.storage.sql; this.env = env; this.central = new Central(this.sql, { alta: env.ADMIN_ALTA, jefe: env.ADMIN_NOMBRE }); }
  async fetch(p) {
    const { hostname, pathname } = new URL(p.url), d = lee(await p.text());
    if (hostname === 'dentro') return Response.json(this.central[{ '/hay': 'hay', '/paso': 'paso' }[pathname] ?? 'pase'](d));
    return Response.json(await atender(pathname.slice(1), d, p.headers.get('X-Ip') ?? '', {
      central: this.central, buscar: (cuenta, q) => buscar(this.sql, cuenta, q, this.env.YOUTUBE_CLAVE),
      avisar: o => manda(this.env.SALAS.get(this.env.SALAS.idFromName(o.sala)), '/orden', o)
    }));
  }
}

const envuelve = ws => ({
  ws,
  enviar(o) { try { ws.send(JSON.stringify(o)); } catch { /* ya se fue */ } },
  bytes(b) { try { ws.send(b); } catch { /* ya se fue */ } },
  cerrar() { try { ws.close(1000); } catch { /* ya estaba cerrada */ } },
  get datos() { return ws.deserializeAttachment(); },
  set datos(d) { ws.serializeAttachment(d); }
});

export class SalaViva {
  constructor(ctx, env) {
    this.ctx = ctx; this.env = env; this.sala = new Sala(ctx.storage.sql); this.van = 0;
    // El latido lo contesta Cloudflare sin despertar a la sala: asi, callada, no gasta nada del plan gratuito.
    ctx.setWebSocketAutoResponse(new WebSocketRequestResponsePair('ping', 'pong'));
  }
  todas() { return this.ctx.getWebSockets().map(envuelve); }
  async fetch(p) {
    const ruta = new URL(p.url).pathname;
    if (ruta === '/orden') { this.sala.orden(await p.json(), this.todas()); return new Response(''); }           // solo llega de la oficina
    const [cliente, servidor] = Object.values(new WebSocketPair()), tubo = ruta.endsWith('/paso');
    this.ctx.acceptWebSocket(servidor, tubo ? ['tubo'] : []); servidor.serializeAttachment(tubo ? { tubo } : { sala: ruta.slice(6) });
    return new Response(null, { status: 101, webSocket: cliente });
  }
  async webSocketMessage(ws, texto) {
    let alta = null;
    const d = ws.deserializeAttachment();
    if (d?.tubo) return this.paso(ws, texto);
    if (d?.sala && !d.id) {
      const m = lee(texto);
      if (m?.t !== 'hola') return;
      try {
        const [pase, ice] = await Promise.all([pregunta(this.env, '/pase', { sesion: m.sesion, sala: d.sala }), direcciones(this.env)]);
        alta = { id: crypto.randomUUID(), pase, ice, paso: crypto.randomUUID() };
      } catch (e) { console.error('pase', e); return ws.close(1011); }          // abierta y callada, la ventana esperaria siempre; cerrada, lo intenta otra vez
    }
    const todas = this.todas(), yo = todas.find(c => c.ws === ws);              // despues de esperar: puede haber cambiado
    if (yo) this.sala.mensaje(yo, texto, todas, alta);
  }
  /** Del programa: un texto es que se presenta; lo demas, trozos de una llamada para otros equipos. */
  async paso(ws, x) {
    const saluda = typeof x === 'string', queda = !saluda || await this.cuenta(), l = saluda ? this.todas() : this.ctx.getWebSockets('tubo').map(envuelve), yo = l.find(c => c.ws === ws);
    if (!yo) return;
    if (saluda) return this.sala.tubo(yo, x, l, queda);
    this.sala.lleva(yo, x, l);
    if (!this.van++) this.desde = Date.now();
    if (this.van >= CUENTA && !await this.cuenta()) this.sala.sinPaso(this.todas());
  }
  /** Le cuenta a la oficina los que han pasado. @returns si queda para mas. Si no contesta se sigue: es peor quedarse sin voz. */
  async cuenta() {
    const mas = this.van && Math.max(this.van, Math.round((Date.now() - this.desde) / 1000 * SEGUNDO)); this.van = 0;
    try { return (await pregunta(this.env, '/paso', { mas })).queda; } catch (e) { console.error('paso', e); return true; }
  }
  async webSocketClose(ws) { this.fuera(ws); if (this.van) await this.cuenta(); }
  async webSocketError(ws) { this.fuera(ws); }
  fuera(ws) {
    const yo = envuelve(ws);
    this.sala.salida(yo, this.todas().filter(c => c.ws !== ws));
    try { yo.datos = null; } catch { /* nada que olvidar */ }
    yo.cerrar();
  }
}

/** A una sala que no existe se le contesta desde aqui: probando numeros al azar no se despierta ni se crea nada. */
function sinSala() {
  const [cliente, servidor] = Object.values(new WebSocketPair());
  servidor.accept(); servidor.send('{"t":"fuera","por":"sala"}'); servidor.close(1000);
  return new Response(null, { status: 101, webSocket: cliente });
}

export default {
  async fetch(p, env) {
    const u = new URL(p.url), origen = p.headers.get('Origin');
    if (u.pathname.startsWith('/api/') && p.method === 'POST') {
      if (!deCasa(origen, u.origin)) return new Response('Origen no permitido', { status: 403 });
      const largo = LARGO(u.pathname.slice(5)), t = +p.headers.get('Content-Length') > largo * 3 ? null : await p.text();          // una letra son tres bytes como mucho
      if (t === null || t.length > largo) return new Response('Demasiado largo', { status: 413 });
      const r = await oficina(env).fetch('https://fuera' + u.pathname.slice(4), { method: 'POST', body: t, headers: { 'X-Ip': redDe(p.headers.get('CF-Connecting-IP') ?? '') } });
      return new Response(r.body, { headers: { 'Content-Type': 'application/json', 'Cache-Control': 'no-store', ...(origen && { 'Access-Control-Allow-Origin': origen }) } });
    }
    const s = u.pathname.match(/^\/sala\/([0-9a-f]{24})(\/paso)?$/);
    if (s) {
      if (p.headers.get('Upgrade') !== 'websocket') return new Response('Se esperaba una conexión de sala', { status: 426 });
      if (!origen || !deCasa(origen, '')) return new Response('Origen no permitido', { status: 403 });          // que ninguna web meta a nadie en una sala
      if (!(await pregunta(env, '/hay', { sala: s[1] })).hay) return sinSala();
      return env.SALAS.get(env.SALAS.idFromName(s[1])).fetch(p);
    }
    const h = pagina(u.pathname);
    if (h) return new Response(h[1], { headers: { 'Content-Type': h[0], 'X-Content-Type-Options': 'nosniff', ...h[2] } });
    return new Response('Panas crew game boost', { headers: { 'Content-Type': 'text/plain; charset=utf-8' } });
  }
};
