// En este PC, para probar: el servidor entero (las mismas cuentas, salas y puertas que en Cloudflare) y, al lado, lo que hace
// el programa, que es servir la ventana y decirle quien es el usuario y cuando se pulsa la tecla.
import { createServer } from 'node:http';
import { createHash, randomUUID, pbkdf2Sync } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { DatabaseSync } from 'node:sqlite';
import { Central } from '../servidor/central.js';
import { Sala, lee, TOPE } from '../servidor/logica.js';
import { buscar } from '../servidor/buscador.js';
import { atender, deCasa, pagina, LARGO } from '../servidor/puertas.js';
import { gzipSync } from 'node:zlib';
import { contesta, deFuera } from './mentira.mjs';
const TIPO = { html: 'text/html; charset=utf-8', css: 'text/css; charset=utf-8', js: 'text/javascript; charset=utf-8', jpg: 'image/jpeg' };
export const memoria = () => { const d = new DatabaseSync(':memory:'); return { exec: (o, ...v) => { const s = d.prepare(o), r = /^SELECT/.test(o) ? s.all(...v) : (s.run(...v), []); return { toArray: () => r }; } }; };
/** Lo que el programa hace con la contraseña antes de enviarla. */
/** Lo mismo que hace el programa. Es lento a proposito y para todo mientras tanto, servidor incluido: no en un bucle. */
export const estira = (nombre, clave) => pbkdf2Sync(clave, 'panas-cuenta:' + nombre.normalize('NFKD').replace(/[\u0300-\u036f]/g, '').replace(/[A-Z]/g, c => c.toLowerCase()), 600_000, 32, 'sha256').toString('hex');

/** Un WebSocket minimo. */
function acepta(q, h, alMensaje, alCerrar) {
  h.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ' + createHash('sha1').update(q.headers['sec-websocket-key'] + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64') + '\r\n\r\n');
  let b = Buffer.alloc(0), fuera = false, partes = [], tipo = 0;
  const adios = () => { if (fuera) return; fuera = true; alCerrar(); h.destroy(); };
  const manda = (que, d) => {
    if (h.destroyed) return;
    const c = d.length < 126 ? Buffer.from([que, d.length]) : d.length < 65536 ? Buffer.from([que, 126, d.length >> 8, d.length & 255]) : Buffer.concat([Buffer.from([que, 127, 0, 0, 0, 0]), Buffer.from([d.length >>> 24, d.length >> 16 & 255, d.length >> 8 & 255, d.length & 255])]);
    h.write(Buffer.concat([c, d]));
  };
  h.on('data', d => {
    b = Buffer.concat([b, d]);
    while (b.length >= 6) {
      let n = b[1] & 127, p = 2;
      if (n === 126) { n = b.readUInt16BE(2); p = 4; } else if (n === 127) { if (b.length < 14) return; n = Number(b.readBigUInt64BE(2)); p = 10; }
      if (n > TOPE) return adios();
      if (b.length < p + 4 + n) return;
      const x = Buffer.from(b.subarray(p + 4, p + 4 + n)), k = b.subarray(p, p + 4), que = b[0] & 15, fin = b[0] > 127;
      for (let i = 0; i < n; i++) x[i] ^= k[i & 3];
      b = b.subarray(p + 4 + n);
      if (que === 8) return adios();
      if (que > 2) continue;                                    // avisos del propio WebSocket
      if (que) tipo = que;
      partes.push(x); if (partes.reduce((s, y) => s + y.length, 0) > TOPE) return adios();
      if (fin) { const t = Buffer.concat(partes); partes = []; alMensaje(tipo === 2 ? t : t.toString()); }          // Edge parte los mensajes grandes, como las fotos
    }
  });
  h.on('close', adios); h.on('error', adios);
  return { envia: t => manda(0x81, Buffer.from(t)), bytes: d => manda(0x82, d), adios };
}

/** Lo que un equipo le cuenta a otro de como llegar a el, sin sus direcciones de verdad: solo la del paso. Como si sus redes no los dejaran conectarse. */
const sinDirectos = d => d?.c ? / typ relay/.test(d.c.candidate) && d : d?.s ? { ...d, s: { ...d.s, sdp: d.s.sdp.replace(/^a=candidate:.*\r\n/gm, l => / typ relay/.test(l) ? l : '') } } : d;

export const ALTA = 'a1b2c3d4'.repeat(8);
export function arrancar(puerto) {
  const sql = memoria(), central = new Central(sql, { alta: ALTA, jefe: 'Jefe' }), salas = new Map(), abiertos = new Set(), programas = new Map(), idos = new Set(), usuarios = new Map(), propio = `http://127.0.0.1:${puerto}`;
  const youtube = { clave: 'de mentira', pide: async u => { const d = new URL(u).searchParams; return Response.json({ items: d.has('q') ? [1, 2, 3].map(n => ({ id: { videoId: 'video' + n + 'abcde' }, snippet: { title: d.get('q') + ' &amp; n&#250;mero ' + n, channelTitle: 'Cantante - Topic' } })) : d.get('id').split(',').map(id => ({ id, contentDetails: { duration: 'PT3M20S' } })) }); } };
  const tubos = new Set(), sala = id => { let s = salas.get(id); if (!s) salas.set(id, s = { sala: new Sala(memoria()), gente: new Set() }); return s; };
  const mundo = { central, buscar: (c, q) => buscar(sql, c, q, youtube.clave, Date.now(), youtube.pide), avisar: async o => { const s = sala(o.sala); s.sala.orden(o, [...s.gente]); } };
  let cortado = false, sordo = 0, niega = 0, camino = {}, semilla = 7, viejo = false;
  const azar = () => { semilla = semilla + 0x6D2B79F5 | 0; let x = Math.imul(semilla ^ semilla >>> 15, 1 | semilla); x = x + Math.imul(x ^ x >>> 7, 61 | x) ^ x; return ((x ^ x >>> 14) >>> 0) / 4294967296; };      // siempre los mismos numeros, para poder repetir un fallo
  const s = createServer(async (q, r) => {
    const ruta = q.url.split('?')[0], origen = q.headers.origin;
    if (q.method === 'POST' && ruta.startsWith('/api/')) {
      if (!deCasa(origen, propio)) { r.writeHead(403); return r.end(); }
      q.setEncoding('utf8'); let t = ''; for await (const x of q) t += x;
      if (t.length > LARGO(ruta.slice(5))) { r.writeHead(413); return r.end(); }
      const x = JSON.stringify(await atender(ruta.slice(5), lee(t), q.headers['x-prueba-ip'] ?? '127.0.0.1', mundo));
      r.writeHead(200, { 'Content-Type': 'application/json', ...(origen && { 'Access-Control-Allow-Origin': origen }) }); return r.end(x);
    }
    if (ruta.startsWith('/fuera/')) {                            // lo que el programa de verdad cree que son YouTube y Spotify
      q.setEncoding('utf8'); let t = ''; for await (const x of q) t += x;
      const u = decodeURIComponent(ruta.slice(7)), x = deFuera(u, t ? JSON.parse(t) : null, mandos.fuera); mandos.pedidos.push({ u, quien: q.headers['user-agent'], galletas: q.headers.cookie });
      if (!x.c) return q.socket.destroy(); r.writeHead(x.c, x.a ? { Location: x.a } : { 'Content-Type': 'text/html; charset=utf-8', 'Content-Encoding': 'gzip' }); return r.end(x.a ? '' : gzipSync(x.d));
    }
    const h = pagina(ruta); if (h) { r.writeHead(200, { 'Content-Type': h[0], ...h[2] }); return r.end(h[1]); }
    // /<usuario>/archivo: cada participante de mentira tiene su "programa".
    const m = ruta.match(/^\/([a-z]+)\/([a-z]+\.(?:html|css|js|jpg))?$/);
    if (!m) { r.writeHead(404); return r.end(); }
    const f = m[2] ?? 'index.html'; if (!m[2]) { idos.delete(m[1]); idos.delete(m[1] + ' panel'); }
    try { let b = await readFile(new URL(f === 'logo.jpg' ? '../../recursos/logo.jpg' : '../pagina/' + f, import.meta.url)); if (f === 'index.html') b = b.toString().replace('wss://*.workers.dev', propio.replace('http', 'ws')).replaceAll('https://*.workers.dev', propio); r.writeHead(200, { 'Content-Type': TIPO[f.split('.')[1]], 'Cache-Control': 'no-store' }); r.end(b); }
    catch { r.writeHead(404); r.end(); }
  });
  s.on('upgrade', (q, h) => {
    const p = q.url.match(/^\/([a-z]+)\/(programa|musica|panel)$/);
    if (p) {
      const u = usuarios.get(p[1]), cual = p[1] + (p[2] === 'panel' ? ' panel' : '');
      if (!u || idos.has(cual) || niega-- > 0) return h.destroy();
      const c = acepta(q, h, t => {
        const m = lee(t); u.dicho.push(m);
        if (m?.t === 'ajustes') u.ajustes = JSON.stringify(m.ajustes);
        if (m?.t === 'listas') u.listas = m.listas;
        if (m?.t === 'pide') { u.pedidas.push(m.a); setTimeout(() => c.envia(JSON.stringify({ t: 'pedido', n: m.n, ...contesta(m.a, m.con ? JSON.parse(Buffer.from(m.con, 'base64')) : null, mandos.fuera) })), 60); }
        if (m?.t === 'suenan') c.envia(JSON.stringify({ t: 'suenan', l: [{ pid: 41, nombre: 'Spotify' }, { pid: 42, nombre: 'Brave' }] }));
        if (m?.t === 'capta') {                                  // un tono de 880, a trozos de 10 milesimas como los de Windows
          clearInterval(u.tono); let n = 0; const t0 = performance.now();
          if (m.pid) u.tono = setInterval(() => { while (n * 10 < performance.now() - t0) { const d = Buffer.alloc(1920); for (let k = 0; k < 480; k++) { const v = Math.round(9000 * Math.sin(2 * Math.PI * 880 * (n * 480 + k) / 48000)); d.writeInt16LE(v, k * 4); d.writeInt16LE(v, k * 4 + 2); } c.bytes(d); n++; } }, 10);
        }
      }, () => { if (programas.get(cual) === c) programas.delete(cual); });
      programas.set(cual, c);
      c.envia(JSON.stringify({ t: 'hola', usuario: u.usuario, codigo: u.codigo, admin: u.admin, sesion: u.sesion, sala: u.sala, servidor: `ws://127.0.0.1:${puerto}`, juego: false, ajustes: u.ajustes, color: u.color }));
      return c.envia(JSON.stringify({ t: 'listas', listas: u.listas ?? [] }));
    }
    const m = q.url.match(/^\/sala\/([0-9a-f]{24})(\/paso)?$/);
    if (cortado || !m || (q.headers.origin && !deCasa(q.headers.origin, propio))) return h.destroy();
    const S = sala(m[1]);
    if (m[2]) {                                                  // lo que un equipo no puede mandar directamente a otro
      const c = acepta(q, h, x => {
        if (x === 'ping') return c.envia('pong');
        if (typeof x === 'string') return S.sala.tubo(yo, x, [...S.gente], central.paso({}).queda);
        mandos.pasan.mensajes++; mandos.pasan.bytes += x.length; mandos.pasan.guarda?.push(x); S.sala.lleva(yo, x, [...S.gente]);
        if (!central.paso({ mas: 1 }).queda) S.sala.sinPaso([...S.gente]);
      }, () => { abiertos.delete(c); tubos.delete(c); S.gente.delete(yo); });
      const yo = { enviar: o => c.envia(JSON.stringify(o)), bytes: b => c.bytes(Buffer.from(b.buffer, b.byteOffset, b.length)), cerrar: () => setImmediate(c.adios), datos: { tubo: true } };
      S.gente.add(yo); abiertos.add(c); tubos.add(c); return;
    }
    const c = acepta(q, h, t => {
      if (t === 'ping') return c.envia('pong');
      if (!S.gente.has(yo)) return;
      const o = lee(t); if (!yo.datos?.id && (o?.t !== 'hola' || sordo-- > 0)) return;
      if (o?.t === 'a' && camino.cerrado) { const d = sinDirectos(o.d); if (!d) return; t = JSON.stringify({ ...o, d }); }
      if (o?.t === 'a' && camino.pierde && azar() < camino.pierde) return;
      if (o?.t === 'a' && camino.tarda) return setTimeout(() => S.sala.mensaje(yo, t, [...S.gente], null), camino.tarda);
      S.sala.mensaje(yo, t, [...S.gente], yo.datos?.id ? null : { id: randomUUID(), pase: central.pase({ sesion: o.sesion, sala: m[1] }), ice: [], ...(!viejo && { paso: randomUUID() }) });
    }, () => { abiertos.delete(c); S.gente.delete(yo); S.sala.salida(yo, [...S.gente]); });
    const yo = { enviar: o => c.envia(JSON.stringify(o)), cerrar: () => setImmediate(c.adios), datos: null };
    S.gente.add(yo); abiertos.add(c);
  });
  let jefe = null;
  const mandos = {
    youtube, central,
    /** Lo que les pasa a YouTube y a Spotify: { frena, caido } (mentira.mjs). */
    fuera: {},
    /** Lo que les ha preguntado un programa de verdad. */
    pedidos: [],
    /** Como en el panel de administrador. */
    async admin(que, d = {}) { if (!jefe) { const clave = estira('Jefe', 'la del jefe'); central.cambiar({ enlace: ALTA, clave }); jefe = central.entrar({ nombre: 'jefe', clave, ip: 'jefe' }); } return atender('admin/' + que, { sesion: jefe.sesion, ...d }, 'jefe', mundo); },
    get jefe() { return jefe; },
    /** Crea una cuenta y la mete en la sala con ese nombre, como si le hubieran pasado el codigo. */
    async usuario(ruta, nombre, cual, ajustes = '') {
      let s = (await mandos.admin('panel')).salas.find(x => x.nombre === cual); if (cual && !s) s = await mandos.admin('crearsala', { nombre: cual });
      const c = usuarios.get(ruta) ?? central.registrar({ nombre, clave: createHash('sha256').update(ruta).digest('hex'), ip: ruta }); if (c.mal) throw new Error(c.mal);
      if (s) central.unirse({ sesion: c.sesion, codigo: s.codigo });
      const u = { usuario: nombre, codigo: c.codigo, sesion: c.sesion, admin: false, ajustes: ajustes || (c.ajustes ?? ''), listas: c.listas, dicho: [], pedidas: [], sala: s ? { id: s.id, nombre: s.nombre } : null }; usuarios.set(ruta, u); return u;
    },
    /** La ventana del administrador. */
    async comoJefe(ruta, cual) { const p = await mandos.admin('panel'), s = p.salas.find(x => x.nombre === cual); const u = { usuario: 'Jefe', codigo: jefe.codigo, sesion: jefe.sesion, admin: true, ajustes: '', dicho: [], pedidas: [], sala: s ? { id: s.id, nombre: s.nombre } : null }; usuarios.set(ruta, u); return u; },
    /** Lo que el programa le cuenta a su ventana: la tecla, o que ha empezado una partida. La del administrador es «ruta panel». */
    programa(ruta, o) { programas.get(ruta)?.envia(JSON.stringify(o)); },
    /** Se cierra, y ya no contesta hasta que se abra otra vez su ventana. */
    cerrarPrograma(ruta) { idos.add(ruta); programas.get(ruta)?.adios(); },
    /** A las siguientes n ventanas que llamen, el programa no les contesta. */
    negar(n) { niega = n; },
    /** Solo se corta: el programa sigue ahi. */
    cortarPrograma(ruta) { programas.get(ruta)?.adios(); },
    /** Se cae el servidor de la sala: corta a todos y no deja volver hasta levantar(). */
    caer() { cortado = true; for (const c of abiertos) c.adios(); }, levantar() { cortado = false; },
    /** Las siguientes n veces que alguien se presente, no se le contesta. */
    ensordecer(n) { sordo = n; },
    /** Lo que ha pasado por el servidor de un equipo a otro. Con guarda = [], ademas se queda ahi. */
    pasan: { mensajes: 0, bytes: 0, guarda: null },
    /** Se corta solo eso, y pueden volver. @returns cuantos habia */
    cortarTubos() { const n = tubos.size; for (const c of tubos) c.adios(); return n; },
    /** Un servidor de antes de que hubiera paso. */
    antiguo(si) { viejo = si; },
    /** Avisos entre personas que se pierden (pierde: parte de uno) o que tardan (tarda: ms), o equipos sin camino directo entre ellos (cerrado). Sin nada, todo normal. */
    camino(c = {}) { camino = c; },
    cerrar() { for (const c of [...abiertos, ...programas.values()]) c.adios(); for (const u of usuarios.values()) clearInterval(u.tono); s.close(); s.closeAllConnections(); }
  };
  return new Promise(listo => s.listen(puerto, '127.0.0.1', () => listo(mandos)));
}
