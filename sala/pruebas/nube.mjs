// El envoltorio de Cloudflare (worker.js), de fuera adentro, en un Cloudflare de mentira. Imita lo que alli es distinto: los
// objetos se duermen entre un mensaje y otro y pierden lo que tuvieran en memoria, y hay limites de tamaño y de tipos.
import { createHash } from 'node:crypto';
import { memoria, estira } from './servidor.mjs';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (ok || dato === undefined ? '' : '  (' + JSON.stringify(dato) + ')')); if (!ok) mal++; };
const espera = ms => new Promise(r => setTimeout(r, ms));

// ---------------------------------------------------------------- lo que pone Cloudflare
class Punta {                                                   // un extremo de un WebSocket
  l = []; cerrada = false; ficha = null;
  send(x) { if (this.cerrada) throw new TypeError("Can't call WebSocket send() after close()."); if (typeof x !== 'string') throw new TypeError('texto'); this.otra.llega(x); }
  close() { if (!this.cerrada) { this.cerrada = this.otra.cerrada = true; this.objeto?.ido(this); this.otra.objeto?.ido(this.otra); } }
  llega(x) { if (this.objeto) this.objeto.mensaje(this, x); else this.l.push(x === 'pong' ? x : JSON.parse(x)); }
  serializeAttachment(d) { const t = JSON.stringify(d); if (t.length > 16_384) throw new Error('ficha demasiado grande'); this.ficha = t; }
  deserializeAttachment() { return this.ficha === null ? null : JSON.parse(this.ficha); }
}
globalThis.WebSocketPair = class { constructor() { this[0] = new Punta(); this[1] = new Punta(); this[0].otra = this[1]; this[1].otra = this[0]; } };
globalThis.WebSocketRequestResponsePair = class { constructor(pide, da) { Object.assign(this, { pide, da }); } };
const Normal = globalThis.Response;
globalThis.Response = class extends Normal { constructor(b, i = {}) { super(b, i.status === 101 ? { ...i, status: 200 } : i); if (i.status === 101) this.webSocket = i.webSocket; } get status() { return this.webSocket ? 101 : super.status; } };
let vidas = 0;
/** Un Durable Object: la memoria y las conexiones siguen; lo demas nace de nuevo con cada cosa que llega. */
class Objeto {
  constructor(clase, env) {
    const sql = memoria(); this.puntas = new Set(); this.clase = clase; this.env = env;
    this.ctx = {
      storage: { sql: { exec: (o, ...v) => { for (const x of v) if (x !== null && typeof x !== 'string' && !(typeof x === 'number' && Number.isFinite(x))) throw new TypeError('tipo no admitido en SQL: ' + typeof x); return sql.exec(o, ...v); } } },
      acceptWebSocket: ws => { ws.objeto = this; this.puntas.add(ws); }, getWebSockets: () => [...this.puntas], setWebSocketAutoResponse: p => { this.auto = p; }
    };
  }
  nace() { vidas++; return new this.clase(this.ctx, this.env); }
  async fetch(u, o) { return this.nace().fetch(typeof u === 'string' ? new Request(u, o) : u); }
  mensaje(ws, x) { if (this.auto && x === this.auto.pide) return ws.send(this.auto.da); queueMicrotask(() => this.nace().webSocketMessage(ws, x)); }
  ido(ws) { queueMicrotask(async () => { await this.nace().webSocketClose(ws); this.puntas.delete(ws); }); }
}
const casa = (clase, env) => { const l = new Map(); return { idFromName: n => n, get: n => { if (!l.has(n)) l.set(n, new Objeto(clase, env)); return l.get(n); }, l }; };

// ---------------------------------------------------------------- el servidor, como lo ve quien llama desde fuera
const { default: puerta, Oficina, SalaViva } = await import('../servidor/worker.js');
const ALTA = createHash('sha256').update('nube').digest('hex'), env = { ADMIN_ALTA: ALTA, ADMIN_NOMBRE: 'Mando' }, W = 'https://panas.example';
env.OFICINA = casa(Oficina, env); env.SALAS = casa(SalaViva, env);
const YO = 'http://127.0.0.1:47815', pide = (ruta, o) => puerta.fetch(new Request(W + ruta, o), env);
const api = async (que, d, cab = {}) => { const r = await pide('/api/' + que, { method: 'POST', body: typeof d === 'string' ? d : JSON.stringify(d), headers: { 'CF-Connecting-IP': '203.0.113.7', ...cab } }); return r.status === 200 ? r.json() : r.status; };
// El entorno de Node no deja poner «Upgrade» en una peticion: se le da a mano.
const pideSala = (id, cab) => { const p = new Request(W + '/sala/' + id), h = new Headers(cab); return puerta.fetch(new Proxy(p, { get: (o, k) => k === 'headers' ? { get: n => n === 'Upgrade' ? cab.Upgrade ?? null : n === 'Origin' ? cab.Origin ?? null : h.get(n) } : typeof o[k] === 'function' ? o[k].bind(o) : o[k] }), env); };
const entra = async (sesion, id) => { const r = await pideSala(id, { Upgrade: 'websocket', Origin: YO }), w = r.webSocket; w.send(JSON.stringify({ t: 'hola', sesion, estado: { micro: true } })); await espera(20); return { w, l: w.l, di: o => w.send(typeof o === 'string' ? o : JSON.stringify(o)), ultimo: t => w.l.findLast(m => m.t === t) }; };

ver('la cuenta del administrador nace con el servidor', (await api('quien', { enlace: ALTA })).nombre === 'Mando');
ver('y pone su contraseña con el enlace', (await api('cambiar', { enlace: ALTA, clave: estira('Mando', 'una de prueba') })).nombre === 'Mando' && !!(await api('quien', { enlace: ALTA })).mal);
const mando = await api('entrar', { nombre: 'mando', clave: estira('mando', 'una de prueba') }); ver('entra y es administrador', mando.admin === true);
const sala = await api('admin/crearsala', { sesion: mando.sesion, nombre: 'Los panas' }), ana = await api('registrar', { nombre: 'Ana', clave: estira('Ana', 'abcd') }), beto = await api('registrar', { nombre: 'Beto', clave: estira('Beto', 'abcd') });
ver('crea una sala, y los demás se unen con el código', (await api('unirse', { sesion: ana.sesion, codigo: sala.codigo })).sala?.id === sala.id && (await api('unirse', { sesion: beto.sesion, codigo: sala.codigo })).sala?.id === sala.id);
ver('el programa da señales y recibe sus salas', (await api('latido', { sesion: ana.sesion, version: '2.8', en: '' })).salas?.[0]?.nombre === 'Los panas');
const L = JSON.stringify([{ id: '1', nombre: 'Mía', canciones: Array.from({ length: 900 }, (_, i) => ({ ref: 'x' + i, titulo: 'ñ'.repeat(100) })) }]); ver('guarda y devuelve listas largas', (await api('guardar', { sesion: ana.sesion, listas: L })).cuando > 0 && (await api('traer', { sesion: ana.sesion })).listas === L);

ver('a la sala solo se llega desde el programa', (await pideSala(sala.id, { Upgrade: 'websocket' })).status === 403 && (await pideSala(sala.id, { Upgrade: 'websocket', Origin: 'https://malo.example' })).status === 403 && (await pideSala(sala.id, { Origin: YO })).status === 426);
const a = await entra(ana.sesion, sala.id), b = await entra(beto.sesion, sala.id);
ver('entran y se presentan', a.ultimo('dentro')?.sala === 'Los panas' && b.ultimo('dentro')?.gente[0]?.nombre === 'Ana' && a.ultimo('entra')?.nombre === 'Beto' && b.ultimo('dentro').ice[0].urls.startsWith('stun:'));
a.di({ t: 'a', para: b.ultimo('dentro').id, d: 'oferta' }); await espera(10); ver('se ponen de acuerdo para llamarse', b.ultimo('a')?.d === 'oferta');
a.di({ t: 'm', id: crypto.randomUUID(), texto: 'hola' }); await espera(10); ver('el chat llega a los dos', a.ultimo('m')?.m.texto === 'hola' && b.ultimo('m')?.m.nombre === 'Ana');
b.di({ t: 'estado', estado: { micro: false, pantalla: true } }); await espera(10); ver('y los cambios de estado', a.ultimo('estado')?.estado.pantalla === true);
const antes = vidas; a.di('ping'); await espera(10); ver('el latido no despierta a la sala', a.l.at(-1) === 'pong' && vidas === antes);
const c = await entra(beto.sesion, sala.id); ver('la misma cuenta en otro equipo se queda con el sitio', b.ultimo('fuera')?.por === 'otra' && b.w.cerrada && c.ultimo('historia')?.l[0]?.texto === 'hola' && !a.ultimo('sale'));
c.w.close(); await espera(20); ver('si se cae alguien, los demás se enteran', a.ultimo('sale')?.id === c.ultimo('dentro').id && !a.ultimo('sale').ya);
const d = await entra(beto.sesion, sala.id), panel = await api('admin/panel', { sesion: mando.sesion }), B = panel.cuentas.find(x => x.nombre === 'Beto').id;
await api('admin/miembro', { sesion: mando.sesion, sala: sala.id, cuenta: B, cambio: { mudo: true, sinchat: true } }); await espera(10); d.di({ t: 'm', id: crypto.randomUUID(), texto: 'no' }); await espera(10); ver('el administrador modera al momento', d.ultimo('permisos')?.sinchat === true && a.ultimo('permisos')?.mudo === true && a.ultimo('m').m.texto === 'hola');
await api('admin/miembro', { sesion: mando.sesion, sala: sala.id, cuenta: B, cambio: { fuera: true } }); await espera(20); ver('y saca de la sala', d.ultimo('fuera')?.por === 'expulsado' && d.w.cerrada && a.ultimo('sale')?.ya === true && (await entra(beto.sesion, sala.id)).ultimo('fuera')?.por === 'expulsado');
ver('sin cuenta no se entra', (await entra('f'.repeat(64), sala.id)).ultimo('fuera')?.por === 'usuario' && (await entra(ana.sesion, 'f'.repeat(24))).ultimo('fuera')?.por === 'sala');

// Direcciones de paso, para las redes cerradas: se piden a Cloudflare con la clave del servidor.
const real = globalThis.fetch; let pedido = null; env.TURN_ID = 'id'; env.TURN_CLAVE = 'clave';
globalThis.fetch = async (u, o) => { pedido = [String(u), o.headers.Authorization]; return Normal.json({ iceServers: [{ urls: ['turn:turn.cloudflare.com:3478'], username: 'u', credential: 'c' }] }); };
const e = await entra(mando.sesion, sala.id); ver('da direcciones de paso a quien entra', e.ultimo('dentro')?.ice[0].urls[0].startsWith('turn:') && /turn\/keys\/id\//.test(pedido[0]) && pedido[1] === 'Bearer clave');
globalThis.fetch = async () => { throw new Error('no hay'); }; ver('y si fallan, se entra igual', (await entra(mando.sesion, sala.id)).ultimo('dentro')?.ice[0].urls.startsWith('stun:')); globalThis.fetch = real;

ver('ninguna otra web puede llamar, ni mandar de más', await api('entrar', {}, { Origin: 'https://malo.example' }) === 403 && await api('entrar', 'x'.repeat(70_000)) === 413 && !!(await api('entrar', 'no es json')).mal);
const pag = await pide('/cambiar'); ver('sirve la página de la contraseña', pag.status === 200 && /default-src 'none'/.test(pag.headers.get('content-security-policy')) && (await pag.text()).includes('cambiar.js') && (await (await pide('/cambiar.js')).text()).includes('600000'));
await api('admin/borrarsala', { sesion: mando.sesion, sala: sala.id }); await espera(20); ver('al borrar la sala salen todos y se borra el chat', a.ultimo('fuera')?.por === 'sala' && (await api('latido', { sesion: ana.sesion })).salas.length === 0);
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
