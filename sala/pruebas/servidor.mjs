// En este PC, para probar: el servidor de la sala (la misma logica que en Cloudflare) y, al lado, lo que hace el programa,
// que es servir la ventana y decirle quien es el usuario y cuando se pulsa la tecla.
import { createServer } from 'node:http';
import { createHash, randomUUID } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { mensaje, salida, esSala, lee, codigo, TOPE } from '../servidor/logica.js';
import { buscar } from '../servidor/buscador.js';
import { DatabaseSync } from 'node:sqlite';
export const memoria = () => { const d = new DatabaseSync(':memory:'); return { exec: (o, ...v) => { const s = d.prepare(o), r = /^SELECT/.test(o) ? s.all(...v) : (s.run(...v), []); return { toArray: () => r }; } }; };
const TIPO = { html: 'text/html; charset=utf-8', css: 'text/css; charset=utf-8', js: 'text/javascript; charset=utf-8', jpg: 'image/jpeg' };

/** Un WebSocket minimo: solo texto, que es lo unico que se usa. */
function acepta(q, h, alMensaje, alCerrar) {
  h.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ' + createHash('sha1').update(q.headers['sec-websocket-key'] + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64') + '\r\n\r\n');
  let b = Buffer.alloc(0), fuera = false;
  const adios = () => { if (fuera) return; fuera = true; alCerrar(); h.destroy(); };
  const envia = t => {
    const d = Buffer.from(t), c = d.length < 126 ? Buffer.from([0x81, d.length]) : d.length < 65536 ? Buffer.from([0x81, 126, d.length >> 8, d.length & 255]) : null;
    if (c && !h.destroyed) h.write(Buffer.concat([c, d]));
  };
  h.on('data', d => {
    b = Buffer.concat([b, d]);
    while (b.length >= 6) {
      let n = b[1] & 127, p = 2;
      if (n === 126) { n = b.readUInt16BE(2); p = 4; } else if (n === 127) return adios();
      if (n > TOPE) return adios();
      if (b.length < p + 4 + n) return;
      const x = Buffer.from(b.subarray(p + 4, p + 4 + n)), k = b.subarray(p, p + 4), que = b[0] & 15;
      for (let i = 0; i < n; i++) x[i] ^= k[i & 3];
      b = b.subarray(p + 4 + n);
      if (que === 8) return adios();
      if (que === 1) alMensaje(x.toString());
    }
  });
  h.on('close', adios); h.on('error', adios);
  const bytes = d => { if (!h.destroyed) h.write(Buffer.concat([Buffer.from([0x82, 126, d.length >> 8, d.length & 255]), d])); };
  return { envia, bytes, adios };
}

export function arrancar(puerto) {
  const salas = new Map(), abiertos = new Set(), programas = new Map(), usuarios = new Map();
  let cortado = false;
  const sql = memoria(), youtube = { clave: 'de mentira', pide: async u => Response.json({ items: [1, 2, 3].map(n => ({ id: { videoId: 'video' + n + 'abcde' }, snippet: { title: decodeURIComponent(/&q=([^&]*)/.exec(u)[1]) + ' &amp; n&#250;mero ' + n, channelTitle: 'Cantante - Topic' } })) }) };
  const s = createServer(async (q, r) => {
    if (q.method === 'POST' && q.url === '/buscar') {
      let t = ''; for await (const x of q) t += x;
      const m = lee(t), quien = await codigo(m?.secreto);
      r.writeHead(quien ? 200 : 403, { 'Content-Type': 'application/json' }); return r.end(quien ? JSON.stringify(await buscar(sql, quien, m.q, youtube.clave, Date.now(), youtube.pide)) : '');
    }
    // /<usuario>/archivo: cada participante de mentira tiene su "programa".
    const m = q.url.split('?')[0].match(/^\/([a-z]+)\/([a-z]+\.(?:html|css|js|jpg))?$/);
    if (!m) { r.writeHead(404); return r.end(); }
    const f = m[2] ?? 'index.html';
    try { const b = await readFile(new URL(f === 'logo.jpg' ? '../../recursos/logo.jpg' : '../pagina/' + f, import.meta.url)); r.writeHead(200, { 'Content-Type': TIPO[f.split('.')[1]], 'Cache-Control': 'no-store' }); r.end(b); }
    catch { r.writeHead(404); r.end(); }
  });
  s.on('upgrade', (q, h) => {
    const p = q.url.match(/^\/([a-z]+)\/programa$/);
    if (p) {
      const u = usuarios.get(p[1]);
      if (!u) return h.destroy();
      const c = acepta(q, h, t => { const m = lee(t); if (m?.t === 'ajustes') u.ajustes = JSON.stringify(m.ajustes); if (m?.t === 'listas') u.listas = m.listas; if (m?.t === 'titulo') c.envia(JSON.stringify({ t: 'titulo', url: m.url, titulo: 'Título de YouTube', autor: 'Canal' })); u.dicho.push(m);
        if (m?.t === 'suenan') c.envia(JSON.stringify({ t: 'suenan', l: [{ pid: 41, nombre: 'Spotify' }, { pid: 42, nombre: 'Brave' }] }));
        if (m?.t === 'capta') {                                  // un tono de 880, a trozos de 10 milesimas como los de Windows
          clearInterval(u.tono); let n = 0; const t0 = performance.now();
          if (m.pid) u.tono = setInterval(() => { while (n * 10 < performance.now() - t0) { const d = Buffer.alloc(1920); for (let k = 0; k < 480; k++) { const v = Math.round(9000 * Math.sin(2 * Math.PI * 880 * (n * 480 + k) / 48000)); d.writeInt16LE(v, k * 4); d.writeInt16LE(v, k * 4 + 2); } c.bytes(d); n++; } }, 10);
        }
      }, () => programas.delete(p[1]));
      programas.set(p[1], c);
      c.envia(JSON.stringify({ t: 'hola', usuario: u.usuario, codigo: u.codigo, secreto: u.secreto, clave: u.clave, servidor: `ws://127.0.0.1:${puerto}`, juego: false, ajustes: u.ajustes }));
      return c.envia(JSON.stringify({ t: 'listas', listas: u.listas ?? [] }));
    }
    const m = q.url.match(/^\/sala\/([^/]+)$/);
    if (cortado || !m || !esSala(m[1])) return h.destroy();
    const sala = salas.get(m[1]) ?? salas.set(m[1], new Set()).get(m[1]);
    let turno = Promise.resolve();
    const c = acepta(q, h, t => {
      if (t === 'ping') return c.envia('pong');
      turno = turno.then(async () => {
        const o = lee(t), alta = !yo.datos?.id && o?.t === 'hola' ? { id: randomUUID(), codigo: await codigo(o.secreto), ice: [] } : null;
        if (sala.has(yo)) mensaje(yo, t, [...sala], alta);
      });
    }, () => { abiertos.delete(c); sala.delete(yo); salida(yo, [...sala]); });
    const yo = { enviar: o => c.envia(JSON.stringify(o)), cerrar: () => setImmediate(c.adios), datos: null };
    sala.add(yo); abiertos.add(c);
  });
  return new Promise(listo => s.listen(puerto, '127.0.0.1', () => listo({
    youtube,
    /** Da de alta a alguien, como hace el programa la primera vez. */
    async usuario(ruta, nombre, clave, ajustes = '') { const secreto = createHash('md5').update(ruta).digest('hex'), u = { usuario: nombre, codigo: await codigo(secreto), secreto, clave, ajustes, dicho: [] }; usuarios.set(ruta, u); return u; },
    /** Lo que el programa le cuenta a su ventana: la tecla, o que ha empezado una partida. */
    programa(ruta, o) { programas.get(ruta)?.envia(JSON.stringify(o)); },
    cerrarPrograma(ruta) { programas.get(ruta)?.adios(); },
    /** Se cae el servidor de la sala: corta a todos y no deja volver hasta levantar(). */
    caer() { cortado = true; for (const c of abiertos) c.adios(); }, levantar() { cortado = false; },
    cerrar() { for (const c of [...abiertos, ...programas.values()]) c.adios(); s.close(); s.closeAllConnections(); }
  })));
}
