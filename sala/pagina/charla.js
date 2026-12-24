// El chat y los archivos. Todo va de un equipo a otro, sin guardarse en ningun servidor: por eso no hay limite de tamaño,
// y por eso un archivo solo se puede bajar mientras quien lo mando siga en la sala.
//
// Un archivo no se envia a nadie hasta que lo pide. Quien lo baja lo escribe en su disco segun llega (no pasa por la
// memoria) y va diciendo por donde va: si se corta, sigue desde ahi. Quien lo manda mira cuanto tarda en ir y volver un
// aviso, y si empieza a tardar mas, afloja: un archivo enorme no puede dejar sin conexion a la voz ni a una partida.

import { Ritmo, CADA } from './ritmo.js';

const TROZO = 64 * 1024, MB = 1 << 20, COLA = 256 * 1024, VENTANA = 24 * MB, RECUERDA = 60, MAXIMO = 400;
export const TEXTO = 4000, IMAGEN = 25 * MB;
const FOTO = /^image\/(png|jpeg|gif|webp|avif|bmp)$/;
const uuid = () => crypto.randomUUID(), dormir = ms => new Promise(r => setTimeout(r, ms));
const texto = (v, n) => typeof v === 'string' ? v.slice(0, n) : '';
/** El nombre lo pone otra persona: sin rutas ni caracteres que Windows no admite. */
const nombre = v => texto(v, 180).replace(/[\u0000-\u001f\u200b-\u200f\u202a-\u202e<>:"/\\|?*]/g, '_').replace(/^[. ]+|[. ]+$/g, '') || 'archivo';

export class Charla extends EventTarget {
  constructor(red, yo, sala) {
    super();
    Object.assign(this, { red, yo, lista: [], ids: new Set(), mios: new Map(), bajadas: new Map(), subidas: new Set(), clave: 'charla ' + sala.slice(0, 16), jugando: false });
    try { for (const m of JSON.parse(localStorage.getItem(this.clave)) ?? []) this.#mete(m); } catch { /* se empieza de cero */ }
    red.addEventListener('charla', e => { this.#manda(e.dato, { t: 'tengo', ids: this.lista.slice(-RECUERDA).map(m => m.id) }); this.#sigue(e.dato); });
    red.addEventListener('dicho', e => this.#oye(e.dato.p, e.dato.m));
    red.addEventListener('archivo', e => this.#sirve(e.dato.p, e.dato.canal).catch(x => console.warn('al enviar', x)));
  }
  #avisa(que, dato) { this.dispatchEvent(Object.assign(new Event(que), { dato })); }
  #manda(p, o) { if (p.charla?.readyState === 'open') p.charla.send(JSON.stringify(o)); }

  // ---------------------------------------------------------------- mensajes
  #mete(m) {
    const a = m?.archivo, limpio = { id: texto(m?.id, 40), de: texto(m?.de, 9), nombre: texto(m?.nombre, 24), hora: Math.min(+m?.hora || 0, Date.now() + 60_000), texto: texto(m?.texto, TEXTO) };
    if (a && typeof a === 'object') limpio.archivo = { id: texto(a.id, 40), nombre: nombre(a.nombre), tam: Math.max(0, Math.floor(+a.tam) || 0), tipo: texto(a.tipo, 80) };
    if (!limpio.id || this.ids.has(limpio.id) || !(limpio.texto || limpio.archivo)) return null;
    this.ids.add(limpio.id);
    let i = this.lista.length;
    while (i > 0 && this.lista[i - 1].hora > limpio.hora) i--;             // lo que llega de antes, en su sitio
    this.lista.splice(i, 0, limpio);
    if (this.lista.length > MAXIMO) this.ids.delete(this.lista.shift().id);
    return limpio;
  }
  #guarda() { try { localStorage.setItem(this.clave, JSON.stringify(this.lista.slice(-200))); } catch { /* sin sitio: no se recuerda */ } }
  #oye(p, m) {
    if (!m || typeof m !== 'object') return;
    if (m.t === 'm' && m.m && typeof m.m === 'object') {
      if (!m.viejo) m.m.de = p.codigo;                               // nadie escribe en nombre de otro
      const x = this.#mete(m.m);
      if (x) { this.#guarda(); this.#avisa('mensaje', { m: x, viejo: !!m.viejo }); }
    } else if (m.t === 'tengo' && Array.isArray(m.ids)) { const s = new Set(m.ids); for (const x of this.lista.slice(-RECUERDA)) if (!s.has(x.id)) this.#manda(p, { t: 'm', m: x, viejo: 1 }); }
    else if (m.t === 'eco') this.#manda(p, { t: 'oce', x: m.x, n: p.recibido ?? 0, h: performance.now() });
    else if (m.t === 'oce') { p.eco = 0; p.tarda = performance.now() - m.x; if (p.reloj) p.ritmo.tarda(performance.now() - m.x, p.salidoAlEco, m.x, +m.n || 0, +m.h || 0, this.jugando || p.estado.juego); }
  }
  #publica(m) {
    const x = this.#mete({ id: uuid(), de: this.yo.codigo, nombre: this.yo.nombre, hora: Date.now(), ...m });
    if (!x) return;
    for (const p of this.red.gente.values()) this.#manda(p, { t: 'm', m: x });
    this.#guarda(); this.#avisa('mensaje', { m: x });
  }
  decir(t) { t = t.trim(); if (t) this.#publica({ texto: t }); }
  ofrecer(archivos) {
    for (const f of archivos) { const id = uuid(); this.mios.set(id, f); this.#publica({ archivo: { id, nombre: f.name || 'imagen.png', tam: f.size, tipo: f.type } }); }
  }
  esFoto(a) { return FOTO.test(a.tipo) && a.tam > 0 && a.tam <= IMAGEN; }
  quien(codigo) { return [...this.red.gente.values()].find(p => p.codigo === codigo); }

  // ---------------------------------------------------------------- bajar
  /** @param destino donde se escribe: write(trozo), close() y abort(). Sin el, se queda en la memoria (para las fotos). */
  bajar(m, destino) {
    const partes = [], b = { m, id: m.archivo.id, tam: m.archivo.tam, hecho: 0, estado: 'baja', ritmo: 0, escrito: Promise.resolve(), enDisco: !!destino };
    b.destino = destino ?? { write: async x => { partes.push(x); }, close: async () => { b.blob = new Blob(partes, { type: m.archivo.tipo }); }, abort: async () => {} };
    this.bajadas.set(b.id, b); this.#pide(b);
    return b;
  }
  async #pide(b) {
    const antes = b.canal; b.canal = null; antes?.close();
    await b.escrito;                                            // lo que ya habia llegado se termina de escribir
    if (b.estado !== 'baja' && b.estado !== 'espera') return;
    const p = this.quien(b.m.de);
    if (p?.charla?.readyState !== 'open') { b.estado = 'espera'; b.ritmo = 0; return this.#avisa('avance', b); }
    b.estado = 'baja';
    const c = b.canal = p.pc.createDataChannel('archivo', { protocol: JSON.stringify({ id: b.id, desde: b.hecho }) });
    let cola = [], junto = 0, luego = 0;
    const escribe = () => {
      clearTimeout(luego); luego = 0;
      if (!junto) return;
      const x = new Blob(cola), n = junto; cola = []; junto = 0;
      b.escrito = b.escrito.then(async () => {
        if (b.estado === 'cancelada' || b.estado === 'error') return;
        await b.destino.write(x);
        b.hecho += n; this.#mide(b, b.hecho);
        if (c.readyState === 'open') c.send(String(b.hecho));
        this.#avisa('avance', b);
      }).catch(e => this.#falla(b, e));
    };
    c.binaryType = 'arraybuffer';
    c.onmessage = e => {
      if (typeof e.data !== 'string') { p.recibido = (p.recibido ?? 0) + e.data.byteLength; cola.push(e.data); if ((junto += e.data.byteLength) >= MB) escribe(); else luego ||= setTimeout(escribe, 500); return; }          // si va despacio, tambien se ve avanzar
      if (e.data === 'no') { b.estado = 'nohay'; c.close(); this.#avisa('avance', b); }
      else if (e.data === 'fin') { escribe(); b.escrito = b.escrito.then(() => this.#acaba(b)); }
    };
    c.onclose = () => { escribe(); if (b.canal === c && b.estado === 'baja') { b.estado = 'espera'; b.ritmo = 0; this.#avisa('avance', b); setTimeout(() => { if (b.estado === 'espera') this.#pide(b); }, 2000); } };
  }
  async #acaba(b) {
    if (b.estado !== 'baja') return;
    if (b.hecho !== b.tam) return this.#falla(b, new Error('ha llegado incompleto'));
    b.estado = 'cierra'; this.#avisa('avance', b);              // Windows tarda un momento en dar por bueno un archivo grande
    try { await b.destino.close(); b.estado = 'hecho'; } catch (e) { return this.#falla(b, e); }
    b.canal?.close(); this.#avisa('avance', b);
  }
  #falla(b, e) { if (b.estado === 'hecho' || b.estado === 'cancelada') return; b.estado = 'error'; b.fallo = e; b.canal?.close(); b.destino.abort?.().catch?.(() => {}); this.#avisa('avance', b); }
  cancelar(b) { b.estado = 'cancelada'; b.canal?.close(); b.escrito.then(() => b.destino.abort?.()).catch(() => {}); this.bajadas.delete(b.id); this.#avisa('avance', b); }
  /** Ha vuelto alguien: se sigue con lo que se le estaba bajando. */
  #sigue(p) { for (const b of this.bajadas.values()) if (b.estado === 'espera' && b.m.de === p.codigo) this.#pide(b); }

  // ---------------------------------------------------------------- enviar
  async #sirve(p, c) {
    let d;
    try { d = JSON.parse(c.protocol); } catch { return c.close(); }
    const f = this.mios.get(d.id), desde = Math.min(Math.max(0, Math.floor(+d.desde) || 0), f?.size ?? 0);
    if (c.readyState === 'connecting') await new Promise(r => { c.onopen = r; });
    if (!f) return c.send('no');
    const s = { id: d.id, p, tam: f.size, hecho: desde, enviado: desde, ritmo: 0, cuando: 0, canal: c };
    const abierto = () => c.readyState === 'open';
    c.bufferedAmountLowThreshold = COLA / 2;
    c.onbufferedamountlow = () => s.sigue?.(); c.onclose = () => { s.sigue?.(); };
    c.onmessage = e => { s.hecho = Math.min(f.size, +e.data || 0); this.#mide(s, s.hecho); s.sigue?.(); this.#avisa('avance', s); };
    this.subidas.add(s); this.#ritmo(p);
    try {
      for (let i = desde; i < f.size && abierto();) {
        const b = new Uint8Array(await f.slice(i, i + MB).arrayBuffer());
        if (!b.length) throw new Error('vacio');
        for (let k = 0; k < b.length && abierto(); k += TROZO) {
          const x = b.subarray(k, k + TROZO);
          await this.#hueco(p, s, x.length, abierto);
          if (!abierto()) break;
          c.send(x); s.enviado += x.length; p.salido = (p.salido ?? 0) + x.length;
        }
        i += b.length;
      }
      if (abierto()) c.send('fin');
      while (abierto()) await new Promise(r => { s.sigue = r; });          // hasta que lo tenga todo escrito
    } catch { if (abierto()) c.send('no'); }                                 // lo han borrado o movido mientras se enviaba
    finally { this.subidas.delete(s); s.fin = true; this.#avisa('avance', s); }
  }
  /** Espera a que toque enviar: al ritmo que aguanta la conexion, sin llenar colas y sin adelantarse a quien escribe. */
  async #hueco(p, s, n, abierto) {
    const ya = performance.now();
    s.cuando = Math.max(s.cuando, ya - 40);
    if (s.cuando > ya + 4) await dormir(s.cuando - ya);
    s.cuando += n / p.ritmo.v * 1000;
    while (abierto() && (s.canal.bufferedAmount > COLA || s.enviado - s.hecho > VENTANA)) await new Promise(r => { s.sigue = r; });
  }

  /** Mientras se le envia algo a alguien, mira cuanto tarda en contestar y ajusta el ritmo. */
  #ritmo(p) {
    p.ritmo ??= new Ritmo();
    if (p.reloj) return;
    p.reloj = setInterval(() => {
      if (![...this.subidas].some(s => s.p === p)) { clearInterval(p.reloj); p.reloj = 0; return; }
      const mucho = p.eco && performance.now() - p.eco > 2000;
      if (mucho) p.ritmo.calla();
      if (!p.eco || mucho) { p.eco = performance.now(); p.salidoAlEco = (p.salido ?? 0) - [...this.subidas].reduce((n, s) => s.p === p ? n + s.canal.bufferedAmount : n, 0); this.#manda(p, { t: 'eco', x: p.eco }); }
    }, CADA);
  }
  #mide(x, hecho) {
    const t = performance.now();
    x.marcas = (x.marcas ?? [[t, hecho]]).filter(m => t - m[0] < 8000); x.marcas.push([t, hecho]);
    const [t0, h0] = x.marcas[0]; x.ritmo = t - t0 > 300 ? (hecho - h0) / (t - t0) * 1000 : x.ritmo;
  }
}

/** Para personas: 1,4 GB. */
export const pesa = n => { const u = ['bytes', 'KB', 'MB', 'GB', 'TB']; let i = 0; while (n >= 1000 && i < 4) { n /= 1024; i++; } return n.toLocaleString('es', { maximumFractionDigits: i > 1 && n < 100 ? 1 : 0 }) + ' ' + u[i]; };
export const falta = s => !isFinite(s) ? '' : s < 60 ? `faltan ${Math.max(1, Math.round(s))} s` : s < 3600 ? `faltan ${Math.round(s / 60)} min` : `faltan ${Math.floor(s / 3600)} h ${Math.round(s % 3600 / 60)} min`;
export const avance = x => `${pesa(x.hecho)} de ${pesa(x.tam)}` + (x.ritmo > 0 && x.hecho < x.tam ? ` · ${pesa(x.ritmo)}/s · ${falta((x.tam - x.hecho) / x.ritmo)}` : '');
