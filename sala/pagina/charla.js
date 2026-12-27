// El chat y los archivos. Los mensajes y las fotos (reducidas) los guarda el servidor: estan siempre, en cualquier equipo
// donde se entre con la misma cuenta. Los archivos van directos de un equipo a otro: por eso no hay limite de tamaño, y por
// eso solo se pueden bajar mientras quien los mando siga en la sala.
//
// Un archivo no se envia a nadie hasta que lo pide. Quien lo baja lo escribe en su disco segun llega (no pasa por la
// memoria) y va diciendo por donde va: si se corta, sigue desde ahi. Quien lo manda mira cuanto tarda en ir y volver un
// aviso, y si empieza a tardar mas, afloja: un archivo enorme no puede dejar sin conexion a la voz ni a una partida.

import { Ritmo, CADA } from './ritmo.js';

const TROZO = 64 * 1024, MB = 1 << 20, COLA = 256 * 1024, VENTANA = 24 * MB, FOTO_TOPE = 880_000;
export const TEXTO = 4000, IMAGEN = 40 * MB;
const FOTO = /^image\/(png|jpeg|gif|webp|avif|bmp)$/;
const uuid = () => crypto.randomUUID(), dormir = ms => new Promise(r => setTimeout(r, ms));
const texto = (v, n) => typeof v === 'string' ? v.slice(0, n) : '';
/** El nombre lo pone otra persona: sin rutas ni caracteres que Windows no admite. */
const nombre = v => texto(v, 180).replace(/[\u0000-\u001f\u200b-\u200f\u202a-\u202e<>:"/\\|?*]/g, '_').replace(/^[. ]+|[. ]+$/g, '') || 'archivo';

export class Charla extends EventTarget {
  constructor(red, yo) {
    super();
    Object.assign(this, { red, yo, lista: [], mas: false, mios: new Map(), bajadas: new Map(), subidas: new Set(), fotos: new Map(), jugando: false });
    red.addEventListener('chat', e => this.#llega(e.dato));
    red.addEventListener('charla', e => this.#sigue(e.dato));
    red.addEventListener('dicho', e => this.#oye(e.dato.p, e.dato.m));
    red.addEventListener('archivo', e => this.#sirve(e.dato.p, e.dato.canal).catch(x => console.warn('al enviar', x)));
  }
  #avisa(que, dato) { this.dispatchEvent(Object.assign(new Event(que), { dato })); }
  #manda(p, o) { if (p.charla?.readyState === 'open') p.charla.send(JSON.stringify(o)); }

  // ---------------------------------------------------------------- mensajes
  #limpio(m) {
    const a = m?.archivo, x = { n: +m?.n || Infinity, id: texto(m?.id, 40), de: texto(m?.de, 9), nombre: texto(m?.nombre, 24), hora: +m?.hora || 0, texto: texto(m?.texto, TEXTO), pendiente: !!m?.pendiente };
    if (a && typeof a === 'object') x.archivo = { id: texto(a.id, 40), nombre: nombre(a.nombre), tam: Math.max(0, Math.floor(+a.tam) || 0), tipo: texto(a.tipo, 80), foto: !!a.foto };
    return x;
  }
  /** En su sitio y sin repetir. true si ha cambiado algo mas que el final. */
  #mete(m) {
    const x = this.#limpio(m), i = this.lista.findIndex(y => y.id === x.id);
    if (i >= 0) { const estaba = this.lista[i]; if (!estaba.pendiente) return false; this.lista.splice(i, 1); }
    let k = this.lista.length; while (k > 0 && this.lista[k - 1].n > x.n) k--;
    this.lista.splice(k, 0, x);
    return i >= 0 || k < this.lista.length - 1;
  }
  #llega(m) {
    if (m.t === 'historia') {
      const primera = !this.lista.some(x => !x.pendiente), antes = this.lista.find(x => !x.pendiente)?.n ?? Infinity;
      for (const x of m.l) { this.red.espera.delete(x.id); this.#mete(x); }                  // si esta en la historia, llego: que no se envie otra vez
      if (primera || (m.l[0]?.n ?? 0) < antes) this.mas = m.mas;
      this.#avisa('historia', { primera });
    } else if (m.t === 'm') { this.red.espera.delete(m.m.id); const x = m.m, otro = this.#mete(x); this.#avisa('mensaje', { m: this.lista.find(y => y.id === x.id), mueve: otro }); }
    else if (m.t === 'nochat') { this.red.espera.delete(m.id); this.lista = this.lista.filter(x => x.id !== m.id); this.#avisa('historia', {}); this.#avisa('nochat', m.por); }
    else if (m.t === 'borrado') { this.lista = this.lista.filter(x => x.id !== m.id); this.#avisa('historia', {}); }
    else if (m.t === 'foto') { if (/^data:image\/(webp|jpeg|png);base64,/.test(m.datos)) { this.fotos.set(m.id, m.datos); this.#avisa('foto', { id: m.id }); } }
  }
  anteriores() { const x = this.lista.find(y => !y.pendiente); if (x && this.mas) this.red.pedir({ t: 'antes', n: x.n }); }
  borrar(id) { this.red.pedir({ t: 'borra', id }); }
  /** Se ve enseguida, y se queda marcado como pendiente hasta que el servidor lo tenga. */
  #publica(m, foto) {
    const id = uuid(); this.#mete({ ...m, id, de: this.yo.codigo, nombre: this.yo.nombre, hora: Date.now(), pendiente: true });
    this.#avisa('mensaje', { m: this.lista.find(x => x.id === id), mio: true });
    this.red.pedir({ t: 'm', id, ...m, ...(foto && { foto }) }, id);
  }
  decir(t) { t = t.trim(); if (t && !this.red.sinchat) this.#publica({ texto: t }); }
  async ofrecer(archivos) {
    if (this.red.sinchat) return this.#avisa('nochat');
    for (const f of archivos) {
      const id = uuid(), foto = this.esFoto({ tipo: f.type, tam: f.size }) ? await reduce(f) : null; this.mios.set(id, f);
      if (foto) this.fotos.set(id, foto);
      this.#publica({ archivo: { id, nombre: f.name || 'imagen.png', tam: f.size, tipo: f.type, foto: !!foto } }, foto);
    }
  }
  /** La foto de un mensaje, si ya esta; si no, se pide. */
  foto(a) { if (!this.fotos.has(a.id)) { this.fotos.set(a.id, null); this.red.pedir({ t: 'foto', id: a.id }); } return this.fotos.get(a.id); }
  #oye(p, m) {
    if (!m || typeof m !== 'object') return;
    if (m.t === 'eco') this.#manda(p, { t: 'oce', x: m.x, n: p.recibido ?? 0, h: performance.now() });
    else if (m.t === 'oce') { p.eco = 0; if (p.reloj && m.x > p.camino) p.ritmo.tarda(performance.now() - m.x, p.salidoAlEco, m.x, +m.n || 0, +m.h || 0, this.jugando || p.estado.juego); }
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
    let cola = [], junto = 0, luego = 0, llega = b.hecho;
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
      if (b.estado === 'error') return;
      if (typeof e.data !== 'string') { if ((llega += e.data.byteLength) > b.tam) return this.#falla(b, new Error('ha llegado más de lo que se anunció')); p.recibido = (p.recibido ?? 0) + e.data.byteLength; cola.push(e.data); if ((junto += e.data.byteLength) >= MB) escribe(); else luego ||= setTimeout(escribe, 500); return; }          // si va despacio, tambien se ve avanzar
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
    const mira = () => { if (p.ritmo?.paso !== !!p.paso) { p.ritmo = new Ritmo(!!p.paso); p.eco = 0; p.camino = performance.now(); } };          // ir por el servidor o directo no se parece en nada: se empieza de nuevo
    mira();
    if (p.reloj) return;
    p.reloj = setInterval(() => {
      if (![...this.subidas].some(s => s.p === p)) { clearInterval(p.reloj); p.reloj = 0; return; }
      mira();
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

/** Una foto para el chat: como mucho 1600 puntos de lado y menos de 900 KB. La original se puede bajar aparte. */
async function reduce(f) {
  try {
    const b = await createImageBitmap(f);
    for (const lado of [1600, 1200, 800, 500]) {
      const k = Math.min(1, lado / Math.max(b.width, b.height)), c = new OffscreenCanvas(Math.max(1, Math.round(b.width * k)), Math.max(1, Math.round(b.height * k)));
      c.getContext('2d').drawImage(b, 0, 0, c.width, c.height);
      const x = await c.convertToBlob({ type: 'image/webp', quality: 0.82 });
      if (x.size * 4 / 3 < FOTO_TOPE) return await new Promise(r => { const l = new FileReader(); l.onload = () => r(l.result); l.readAsDataURL(x); });
    }
  } catch { /* no era una imagen que se pueda abrir: va como archivo */ }
  return null;
}

/** Para personas: 1,4 GB. */
export const pesa = n => { const u = ['bytes', 'KB', 'MB', 'GB', 'TB']; let i = 0; while (n >= 1000 && i < 4) { n /= 1024; i++; } return n.toLocaleString('es', { maximumFractionDigits: i > 1 && n < 100 ? 1 : 0 }) + ' ' + u[i]; };
export const falta = s => {
  if (!isFinite(s)) return '';
  const seg = Math.max(1, Math.round(s)), min = Math.round(s / 60), h = Math.floor(min / 60), van = n => n === 1 ? 'falta' : 'faltan';
  return seg < 60 ? `${van(seg)} ${seg} s` : min < 60 ? `${van(min)} ${min} min` : `${van(h)} ${h} h` + (min % 60 ? ` ${min % 60} min` : '');
};
export const avance = x => `${pesa(x.hecho)} de ${pesa(x.tam)}` + (x.ritmo > 0 && x.hecho < x.tam ? ` · ${pesa(x.ritmo)}/s · ${falta((x.tam - x.hecho) / x.ritmo)}` : '');
