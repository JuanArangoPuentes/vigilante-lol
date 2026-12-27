// El envoltorio de Cloudflare (worker.js), de fuera adentro, en un Cloudflare de mentira. Imita lo que alli es distinto: los
// objetos se duermen entre un mensaje y otro y pierden lo que tuvieran en memoria, y hay limites de tamaño y de tipos.
//   node nube.mjs                                       con el de mentira, que es como va en el conjunto
//   node nube.mjs http://127.0.0.1:<puerto> <ALTA>      con el motor de Cloudflare en este equipo (npx wrangler dev), entero
//   node nube.mjs https://<servidor> [ALTA]             con el ya publicado: solo mira. No crea nada ni gasta el enlace
import { createHash, randomBytes } from 'node:crypto';
import http from 'node:http';
import https from 'node:https';
import { memoria, estira } from './servidor.mjs';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (ok || dato === undefined ? '' : '  (' + JSON.stringify(dato) + ')')); if (!ok) mal++; };
const [W = 'https://panas.example', ALTA = createHash('sha256').update('nube').digest('hex')] = process.argv.slice(2), DE_VERDAD = process.argv.length > 2, AQUI = !DE_VERDAD || /^http:\/\/127\.0\.0\.1:\d+$/.test(W);
const espera = ms => new Promise(r => setTimeout(r, DE_VERDAD ? ms * 25 : ms));
// Node se cae en Windows si se sale con una peticion recien acabada: por eso espera un poco.
const fin = async () => { console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); await new Promise(r => setTimeout(r, 300)); process.exit(mal ? 1 : 0); };

// ---------------------------------------------------------------- lo que pone Cloudflare
class Punta {                                                   // un extremo de un WebSocket
  l = []; cerrada = false; ficha = null;
  accept() {}
  send(x) { if (this.cerrada) { if (this.objeto) throw new TypeError("Can't call WebSocket send() after close()."); return; } if (typeof x !== 'string' && !(x instanceof ArrayBuffer) && !ArrayBuffer.isView(x)) throw new TypeError('ni texto ni bytes'); this.otra.llega(typeof x === 'string' ? x : Uint8Array.from(ArrayBuffer.isView(x) ? new Uint8Array(x.buffer, x.byteOffset, x.byteLength) : new Uint8Array(x)).buffer); }
  close() { if (!this.cerrada) { this.cerrada = this.otra.cerrada = true; this.objeto?.ido(this); this.otra.objeto?.ido(this.otra); } }
  llega(x) { if (this.objeto) this.objeto.mensaje(this, x); else this.l.push(x === 'pong' || typeof x !== 'string' ? x : JSON.parse(x)); }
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
      acceptWebSocket: (ws, etiquetas = []) => { ws.objeto = this; ws.etiquetas = etiquetas; this.puntas.add(ws); }, getWebSockets: cual => [...this.puntas].filter(ws => !cual || ws.etiquetas.includes(cual)), setWebSocketAutoResponse: p => { this.auto = p; }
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
const env = { ADMIN_ALTA: ALTA, ADMIN_NOMBRE: 'Mando' };
env.OFICINA = casa(Oficina, env); env.SALAS = casa(SalaViva, env);
const YO = 'http://127.0.0.1:47815', pide = (ruta, o) => DE_VERDAD ? fetch(W + ruta, o) : puerta.fetch(new Request(W + ruta, o), env);
const api = async (que, d, cab = {}) => { const r = await pide('/api/' + que, { method: 'POST', body: typeof d === 'string' ? d : JSON.stringify(d), headers: { ...(!DE_VERDAD && { 'CF-Connecting-IP': '203.0.113.7' }), ...cab } }); return r.status === 200 ? r.json() : r.status; };
// El entorno de Node no deja poner «Upgrade» en una peticion: se le da a mano.
const deMentira = (id, cab) => { const p = new Request(W + '/sala/' + id), h = new Headers(cab); return puerta.fetch(new Proxy(p, { get: (o, k) => k === 'headers' ? { get: n => n === 'Upgrade' ? cab.Upgrade ?? null : n === 'Origin' ? cab.Origin ?? null : h.get(n) } : typeof o[k] === 'function' ? o[k].bind(o) : o[k] }), env); };
const deFuera = (id, cab) => new Promise(r => {
  const q = (W.startsWith('https') ? https : http).request(W + '/sala/' + id, { headers: { ...cab, ...(cab.Upgrade && { Connection: 'Upgrade', 'Sec-WebSocket-Version': '13', 'Sec-WebSocket-Key': randomBytes(16).toString('base64') }) } });
  q.on('response', x => { x.resume(); r({ status: x.statusCode }); }).on('upgrade', (x, s) => { s.destroy(); r({ status: 101 }); }).on('error', e => r({ status: e.code })).end();
});
const pideSala = DE_VERDAD ? deFuera : deMentira;
const enchufa = async id => {
  if (!DE_VERDAD) return (await pideSala(id, { Upgrade: 'websocket', Origin: YO })).webSocket;
  const w = new WebSocket(W.replace('http', 'ws') + '/sala/' + id, { headers: { Origin: YO } }); w.l = []; w.cerrada = false;
  w.binaryType = 'arraybuffer'; w.onmessage = e => w.l.push(e.data === 'pong' || typeof e.data !== 'string' ? e.data : JSON.parse(e.data)); w.onclose = () => { w.cerrada = true; };
  await new Promise((r, x) => { w.onopen = r; w.onerror = () => x(new Error('no abre la sala')); }); return w;
};
const entra = async (sesion, id) => { const w = await enchufa(id); w.send(JSON.stringify({ t: 'hola', sesion, estado: { micro: true } })); await espera(20); return { w, l: w.l, di: o => w.send(typeof o === 'string' ? o : JSON.stringify(o)), ultimo: t => w.l.findLast(m => m.t === t) }; };

// ---------------------------------------------------------------- lo que no deja rastro
const NADIE = '0'.repeat(24);
ver('contesta', (await (await pide('/')).text()) === 'Panas crew game boost');
let JEFE = '';
if (AQUI || process.argv[3]) { const q = await api('quien', { enlace: ALTA }); JEFE = q.nombre ?? ''; ver('la cuenta del administrador nace con el servidor' + (DE_VERDAD ? ', y se llama ' + q.nombre : ''), DE_VERDAD ? !!q.nombre : q.nombre === 'Mando', q); }
ver('a la sala solo se llega desde el programa', (await pideSala(NADIE, { Upgrade: 'websocket' })).status === 403 && (await pideSala(NADIE, { Upgrade: 'websocket', Origin: 'https://malo.example' })).status === 403 && (await pideSala(NADIE, { Origin: YO })).status === 426);
ver('ni al paso de una llamada', (await pideSala(NADIE + '/paso', { Upgrade: 'websocket', Origin: 'https://malo.example' })).status === 403 && (await pideSala(NADIE + '/paso', { Origin: YO })).status === 426 && (await pideSala(NADIE + '/otra', { Upgrade: 'websocket', Origin: YO })).status !== 101);
const inventada = await entra('f'.repeat(64), NADIE); ver('probando salas al azar no se entra' + (DE_VERDAD ? '' : ' ni se crea ninguna'), inventada.ultimo('fuera')?.por === 'sala' && inventada.w.cerrada && (DE_VERDAD || env.SALAS.l.size === 0), inventada.l);
ver('sin cuenta no se entra', /no son correctos/.test((await api('entrar', { nombre: 'nadie' + randomBytes(4).toString('hex'), clave: 'f'.repeat(64) })).mal));
ver('ninguna otra web puede llamar, ni mandar de más', await api('entrar', {}, { Origin: 'https://malo.example' }) === 403 && await api('entrar', 'x'.repeat(70_000)) === 413 && await api('entrar', 'x'.repeat(400_000)) === 413 && !!(await api('entrar', 'no es json')).mal);
const pag = await pide('/cambiar'); ver('sirve la página de la contraseña', pag.status === 200 && /default-src 'none'/.test(pag.headers.get('content-security-policy')) && (await pag.text()).includes('cambiar.js') && (await (await pide('/cambiar.js')).text()).includes('600000'));
if (!AQUI) await fin();

// ---------------------------------------------------------------- lo demas: con cuentas y salas de prueba
ver('y pone su contraseña con el enlace', (await api('cambiar', { enlace: ALTA, clave: estira(JEFE, 'una de prueba') })).nombre === JEFE && !!(await api('quien', { enlace: ALTA })).mal);
const mando = await api('entrar', { nombre: JEFE.toLowerCase(), clave: estira(JEFE, 'una de prueba') }); ver('entra y es administrador', mando.admin === true);
const sala = await api('admin/crearsala', { sesion: mando.sesion, nombre: 'Los panas' }), ana = await api('registrar', { nombre: 'Ana', clave: estira('Ana', 'abcd') }), beto = await api('registrar', { nombre: 'Beto', clave: estira('Beto', 'abcd') });
ver('crea una sala, y los demás se unen con el código', !!sala.id && (await api('unirse', { sesion: ana.sesion, codigo: sala.codigo })).sala?.id === sala.id && (await api('unirse', { sesion: beto.sesion, codigo: sala.codigo })).sala?.id === sala.id);
ver('el programa da señales y recibe sus salas', (await api('latido', { sesion: ana.sesion, version: '2.8', sala: sala.id })).salas?.[0]?.nombre === 'Los panas');
ver('y ve quién hay dentro', (await api('latido', { sesion: mando.sesion, version: '2.8', sala: '' })).salas[0].dentro.join() === 'Ana' && (await api('latido', { sesion: ana.sesion, version: '2.8', sala: '' })).salas[0].dentro.length === 0 && (await api('latido', { sesion: mando.sesion, version: '2.8', sala: '' })).salas[0].dentro.length === 0);
const L = JSON.stringify([{ id: '1', nombre: 'Mía', canciones: Array.from({ length: 900 }, (_, i) => ({ ref: 'x' + i, titulo: 'ñ'.repeat(100) })) }]); ver('guarda y devuelve listas largas', (await api('guardar', { sesion: ana.sesion, listas: L })).cuando > 0 && (await api('traer', { sesion: ana.sesion })).listas === L);

ver('lo que se dicen por dentro no se puede pedir desde fuera', (await Promise.all(['pase', 'hay', 'paso', 'orden'].map(q => api(q, { sesion: ana.sesion, sala: sala.id, borrada: true })))).every(r => /no existe/.test(r.mal)));
ver('en una sala que sí existe, sin cuenta tampoco', (await entra('f'.repeat(64), sala.id)).ultimo('fuera')?.por === 'usuario');
const a = await entra(ana.sesion, sala.id), b = await entra(beto.sesion, sala.id);
ver('entran y se presentan', a.ultimo('dentro')?.sala === 'Los panas' && b.ultimo('dentro')?.gente[0]?.nombre === 'Ana' && a.ultimo('entra')?.nombre === 'Beto' && String(b.ultimo('dentro')?.ice[0]?.urls).startsWith('stun:'));
a.di({ t: 'a', para: b.ultimo('dentro').id, d: 'oferta' }); await espera(10); ver('se ponen de acuerdo para llamarse', b.ultimo('a')?.d === 'oferta');
a.di({ t: 'm', id: crypto.randomUUID(), texto: 'hola' }); await espera(10); ver('el chat llega a los dos', a.ultimo('m')?.m.texto === 'hola' && b.ultimo('m')?.m.nombre === 'Ana');
b.di({ t: 'estado', estado: { micro: false, pantalla: true } }); await espera(10); ver('y los cambios de estado', a.ultimo('estado')?.estado.pantalla === true);
const antes = vidas; a.di('ping'); await espera(10); ver(DE_VERDAD ? 'contesta al latido' : 'el latido no despierta a la sala', a.l.at(-1) === 'pong' && vidas === antes);

// ---------------------------------------------------------------- el paso: lo que un equipo no puede mandar directamente a otro
const tubo = async (x, permiso = x.ultimo('dentro').paso) => { const w = await enchufa(sala.id + '/paso'); w.send(JSON.stringify({ t: 'paso', id: x.ultimo('dentro').id, clave: permiso })); await espera(20); return w; };
const trozo = (ip, texto) => { const t = new TextEncoder().encode(texto), r = new Uint8Array(10 + t.length); r.set(ip.split('.').map(Number)); r.set([4, 1, 4, 2, 0, t.length], 4); r.set(t, 10); return r; }, llegado = w => w.l.filter(x => x instanceof ArrayBuffer).map(x => new Uint8Array(x)), dice = x => new TextDecoder().decode(x.subarray(10)) + ' de ' + x.subarray(0, 4).join('.');
const tA = await tubo(a), tB = await tubo(b), malo = await tubo(a, crypto.randomUUID()), dA = tA.l[0]?.ip, dB = tB.l[0]?.ip; ver('el programa abre el paso con el permiso de su ventana, y sin él no', /^10\./.test(dA) && /^10\./.test(dB) && dA !== dB && malo.l[0].por === 'permiso' && malo.cerrada && !tA.cerrada, [tA.l, tB.l, malo.l]);
tA.send(trozo(dB, 'voz')); await espera(20); tB.send(trozo(dA, 'más voz')); await espera(20); ver('y lo que manda uno le llega al otro', dice(llegado(tB)[0]) === 'voz de ' + dA && dice(llegado(tA)[0]) === 'más voz de ' + dB && llegado(tA).length === 1);
const quietas = vidas; tA.send('ping'); await espera(10); ver('su latido tampoco despierta a la sala', tA.l.at(-1) === 'pong' && vidas === quietas);
if (!DE_VERDAD) {
  const memo = env.OFICINA.l.get('oficina').ctx.storage.sql, suma = () => memo.exec('SELECT lleva FROM paso').toArray()[0]?.lleva ?? 0, nace = Objeto.prototype.nace, despierta = new Map(), van = suma();
  Objeto.prototype.nace = function () { if (!despierta.has(this)) despierta.set(this, nace.call(this)); return despierta.get(this); };          // mientras no para de llegar algo, no se duerme
  for (let i = 0; i < 2100; i++) tA.send(trozo(dB, 'x')); await espera(60); ver('cuenta lo que pasa, de mil en mil', suma() - van === 2000 && llegado(tB).length === 2101, suma() - van);
  const hora = Date.now, iban = suma(); Date.now = () => hora() + 100_000; for (let i = 0; i < 900; i++) tA.send(trozo(dB, 'x')); await espera(60); Date.now = hora; ver('y si pasa poco, el rato que la sala está despierta', suma() - iban >= 1600 && suma() - iban < 1650, suma() - iban);
  memo.exec('INSERT OR REPLACE INTO paso VALUES (?, ?)', Math.floor(Date.now() / 864e5), 5_000_000); for (let i = 0; i < 1000; i++) tA.send(trozo(dB, 'x')); await espera(60); Objeto.prototype.nace = nace;
  ver('y cuando se acaba lo del día lo dice y corta, sin sacar a nadie', tA.l.at(-1).por === 'tope' && tA.cerrada && tB.cerrada && !a.w.cerrada && (await tubo(a)).l[0].por === 'tope'); memo.exec('DELETE FROM paso');
}
const tA2 = await tubo(a), c = await entra(beto.sesion, sala.id); ver('la misma cuenta en otro equipo se queda con el sitio', b.ultimo('fuera')?.por === 'otra' && b.w.cerrada && c.ultimo('historia')?.l[0]?.texto === 'hola' && !a.ultimo('sale'));
c.w.close(); await espera(20); ver('si se cae alguien, los demás se enteran', a.ultimo('sale')?.id === c.ultimo('dentro').id && !a.ultimo('sale').ya);
const d = await entra(beto.sesion, sala.id), panel = await api('admin/panel', { sesion: mando.sesion }), B = panel.cuentas.find(x => x.nombre === 'Beto').id;
await api('admin/miembro', { sesion: mando.sesion, sala: sala.id, cuenta: B, cambio: { mudo: true, sinchat: true } }); await espera(10); d.di({ t: 'm', id: crypto.randomUUID(), texto: 'no' }); await espera(10); ver('el administrador modera al momento', d.ultimo('permisos')?.sinchat === true && a.ultimo('permisos')?.mudo === true && a.ultimo('m').m.texto === 'hola');
await api('admin/miembro', { sesion: mando.sesion, sala: sala.id, cuenta: B, cambio: { fuera: true } }); await espera(20); ver('y saca de la sala', d.ultimo('fuera')?.por === 'expulsado' && d.w.cerrada && a.ultimo('sale')?.ya === true && (await entra(beto.sesion, sala.id)).ultimo('fuera')?.por === 'expulsado');
ver('ni en una sala que no existe', (await entra(ana.sesion, 'f'.repeat(24))).ultimo('fuera')?.por === 'sala');
const f = await entra(mando.sesion, sala.id), FOTO = 'data:image/webp;base64,' + 'A'.repeat(890_000), idFoto = crypto.randomUUID();
a.di({ t: 'm', id: crypto.randomUUID(), archivo: { id: idFoto, nombre: 'foto.png', tam: 5, tipo: 'image/png', foto: true }, foto: FOTO }); await espera(30); f.di({ t: 'foto', id: idFoto }); await espera(30); ver('las fotos más grandes caben', f.ultimo('foto')?.datos === FOTO);
if (DE_VERDAD) await new Promise(r => setTimeout(r, 15_000));                  // a los diez segundos callada, la sala se duerme
f.di({ t: 'm', id: crypto.randomUUID(), texto: 'después de dormir' }); await espera(20); ver('al despertar la sala, siguen todos', a.ultimo('m')?.m.texto === 'después de dormir' && a.ultimo('m').m.nombre === JEFE); f.w.close(); await espera(20);

// Si la oficina no contesta, la conexion no se puede quedar abierta y callada.
if (!DE_VERDAD) {
  const oficina = env.OFICINA, grita = console.error; let dicho = 0; const g = await enchufa(sala.id);
  env.OFICINA = { ...oficina, get: () => ({ fetch: async () => { throw new Error('la oficina no contesta'); } }) }; console.error = () => dicho++; g.send(JSON.stringify({ t: 'hola', sesion: mando.sesion })); await espera(20); env.OFICINA = oficina; console.error = grita;
  ver('si el servidor tropieza al entrar, corta para que se vuelva a intentar', g.cerrada && !g.l.length && dicho === 1 && !!(await entra(mando.sesion, sala.id)).ultimo('dentro'));
}
// Direcciones de paso, para las redes cerradas: se piden a Cloudflare con la clave del servidor.
if (!DE_VERDAD) {
  const real = globalThis.fetch; let pedido = null; env.TURN_ID = 'id'; env.TURN_CLAVE = 'clave';
  globalThis.fetch = async (u, o) => { pedido = [String(u), o.headers.Authorization]; return Normal.json({ iceServers: [{ urls: ['turn:turn.cloudflare.com:3478'], username: 'u', credential: 'c' }] }); };
  const e = await entra(mando.sesion, sala.id); ver('da direcciones de paso a quien entra', e.ultimo('dentro')?.ice[0].urls[0].startsWith('turn:') && /turn\/keys\/id\//.test(pedido[0]) && pedido[1] === 'Bearer clave');
  globalThis.fetch = async () => { throw new Error('no hay'); }; ver('y si fallan, se entra igual', (await entra(mando.sesion, sala.id)).ultimo('dentro')?.ice[0].urls.startsWith('stun:')); globalThis.fetch = real;
}
await api('admin/borrarsala', { sesion: mando.sesion, sala: sala.id }); await espera(20); ver('al borrar la sala salen todos y se borra el chat', a.ultimo('fuera')?.por === 'sala' && tA2.cerrada && (await api('latido', { sesion: ana.sesion })).salas.length === 0);
await fin();
