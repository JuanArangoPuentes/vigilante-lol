// El servidor de la sala en este PC, para probar: la misma logica que en Cloudflare sobre un WebSocket minimo.
import { createServer } from 'node:http';
import { createHash, randomUUID } from 'node:crypto';
import { readFile } from 'node:fs/promises';
import { mensaje, salida, esSala, TOPE } from '../servidor/logica.js';
const TIPO = { html: 'text/html; charset=utf-8', js: 'text/javascript; charset=utf-8', jpg: 'image/jpeg' };

export function arrancar(puerto) {
  const salas = new Map(), abiertos = new Set();
  let cortado = false;
  const s = createServer(async (q, r) => {
    const f = q.url.split('?')[0].slice(1) || 'index.html';
    if (!/^[a-z]+\.(html|js|jpg)$/.test(f)) { r.writeHead(404); return r.end(); }
    try { const b = await readFile(new URL('../pagina/' + f, import.meta.url)); r.writeHead(200, { 'Content-Type': TIPO[f.split('.')[1]], 'Cache-Control': 'no-store' }); r.end(b); }
    catch { r.writeHead(404); r.end(); }
  });
  s.on('upgrade', (q, h) => {
    const m = q.url.match(/^\/sala\/([^/]+)$/);
    if (cortado || !m || !esSala(m[1])) return h.destroy();
    h.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ' + createHash('sha1').update(q.headers['sec-websocket-key'] + '258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64') + '\r\n\r\n');
    const sala = salas.get(m[1]) ?? salas.set(m[1], new Set()).get(m[1]);
    const envia = t => {
      const b = Buffer.from(t), c = b.length < 126 ? Buffer.from([0x81, b.length]) : b.length < 65536 ? Buffer.from([0x81, 126, b.length >> 8, b.length & 255]) : null;
      if (c && !h.destroyed) h.write(Buffer.concat([c, b]));
    };
    const yo = { enviar: o => envia(JSON.stringify(o)), datos: null };
    sala.add(yo); abiertos.add(h);
    let b = Buffer.alloc(0), fuera = false;
    const adios = () => { if (fuera) return; fuera = true; abiertos.delete(h); sala.delete(yo); salida(yo, [...sala]); h.destroy(); };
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
        if (que !== 1) continue;
        const t = x.toString();
        if (t === 'ping') envia('pong'); else mensaje(yo, t, [...sala], [], randomUUID);
      }
    });
    h.on('close', adios); h.on('error', adios);
  });
  return new Promise(listo => s.listen(puerto, '127.0.0.1', () => listo({
    /** Se cae el servidor: corta a todos y no deja volver hasta levantar(). */
    caer() { cortado = true; for (const h of abiertos) h.destroy(); }, levantar() { cortado = false; },
    gente: () => [...salas.values()].map(x => x.size), cerrar() { for (const h of abiertos) h.destroy(); s.close(); s.closeAllConnections(); }
  })));
}
if (process.argv[1]?.endsWith('servidor.mjs')) { const p = +(process.argv[2] ?? 8770); await arrancar(p); console.log('http://localhost:' + p); }
