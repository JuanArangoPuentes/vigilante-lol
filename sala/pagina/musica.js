// La musica. Cada equipo la baja y la toca por su cuenta (no pasa por la voz de nadie, asi que suena entera), y lo que se
// comparte es que suena y por donde va: todos oyen lo mismo a la vez.
//
// Sale de un catalogo libre, Audius, que se puede escuchar sin cuenta y sin anuncios, o de los archivos de cada uno. No se
// saca musica de YouTube ni de Spotify: sus normas no lo permiten y por eso cerraron los programas que lo hacian. Quien
// los use puede compartir en la sala el sonido de ese programa.
const API = 'https://api.audius.co/v1', APP = 'app_name=PanasCrewGameBoost', CANCIONES = 100;
/** La cancion de otra persona se trae sola y entera a la memoria: sin un tope, una de mentira se la llenaria a todos. */
const PESA = 500 * 1024 * 1024;
const T = (v, n) => typeof v === 'string' ? v.replace(/[\u0000-\u001f\u200b-\u200f\u202a-\u202e]/g, '').slice(0, n) : '';
const valida = c => {
  if (!c || typeof c !== 'object') return null;
  const x = { id: T(c.id, 40), tipo: c.tipo === 'archivo' ? 'archivo' : 'audius', ref: T(c.ref, 40), titulo: T(c.titulo, 140) || 'Sin título', artista: T(c.artista, 80), dura: Math.min(6 * 3600, Math.max(1, +c.dura || 0)), de: T(c.de, 9), puso: T(c.puso, 24) };
  if (x.tipo === 'archivo') { x.tam = Math.max(0, Math.floor(+c.tam) || 0); x.mime = /^audio\/[\w.+-]{1,40}$/.test(c.mime) ? c.mime : 'audio/mpeg'; }
  return x.id && !(x.tam > PESA) && (x.tipo === 'archivo' ? /^[0-9a-f-]{36}$/ : /^\w{3,14}$/).test(x.ref) ? x : null;
};
const cancion = t => ({ tipo: 'audius', ref: t.id, titulo: T(t.title, 140), artista: T(t.user?.name, 80), dura: t.duration });

/** Por nombre, o con un enlace de Audius. */
export async function busca(texto) {
  const enlace = /^https?:\/\/(www\.)?audius\.co\//i.test(texto);
  const r = await fetch(enlace ? `${API}/resolve?url=${encodeURIComponent(texto)}&${APP}` : `${API}/tracks/search?query=${encodeURIComponent(texto)}&${APP}`, { signal: AbortSignal.timeout(12_000) });
  if (!r.ok) throw new Error('el catálogo no responde');
  const d = (await r.json()).data;
  return (Array.isArray(d) ? d : [d]).filter(t => t?.id && t.duration > 0 && t.is_streamable !== false && !t.is_stream_gated).slice(0, 25).map(cancion);
}
const nada = () => ({ v: 0, por: '', cola: [], i: 0, t: 0, suena: false, en: performance.now() });

export class Musica extends EventTarget {
  /** @param red la sala, o null para escuchar a solas */
  constructor(red, charla, yo) {
    super();
    Object.assign(this, { red, charla, yo, sala: nada(), mia: nada(), solo: !red, audio: new Audio(), puesta: '', ultima: '', vueltas: 0, direcciones: new Map(), malas: new Set(), propias: new Map(), atasco: 0.15 });
    this.audio.preload = 'auto';
    this.audio.onerror = () => {
      const id = this.puesta; if (!id || !this.audio.src) return;
      // La cancion esta bien: se ha perdido la salida de sonido (audifonos desenchufados). Se pone otra vez por donde vaya: enseguida y, si sigue sin haber por donde, cada diez segundos.
      if (/AUDIO_RENDERER/.test(this.audio.error?.message)) { clearTimeout(this.vuelve); this.vuelve = setTimeout(() => { if (this.puesta === id) { this.puesta = ''; this.#toca(); } }, this.vueltas++ < 5 ? 2000 : 10_000); return; }
      this.malas.add(id); this.#avisa();
    };
    this.audio.onplaying = () => { if (this.pedido) { this.atasco = Math.min(2, (performance.now() - this.pedido) / 1000); this.pedido = 0; } };      // lo que tarda en arrancar, para adelantarse la proxima vez
    this.reloj = setInterval(() => { this.#toca(); this.#suelta(); }, 1000);
    red?.addEventListener('charla', e => { const p = e.dato; p.desfase = undefined; p.ida = Infinity; this.#pideHora(p, 4); if (this.sala.v) this.#manda([p]); });
    red?.addEventListener('dicho', e => { const { p, m } = e.dato; if (m?.t === 'musica') this.#recibe(p, m.e); else if (m?.t === 'hora') this.#hora(p, m); });
    if (red) this.enHora = setInterval(() => { if (this.sala.suena) for (const p of red.gente.values()) this.#pideHora(p, 2); }, 30_000);      // dos relojes nunca van exactamente igual de deprisa
  }
  #avisa() { this.dispatchEvent(new Event('cambio')); }
  /** Lo que suena para esta persona: lo de la sala o, si asi lo quiere, lo suyo. */
  get e() { return this.solo ? this.mia : this.sala; }
  get ahora() { return this.e.cola[this.e.i]; }
  donde(e = this.e) { return e.suena ? e.t + (performance.now() - e.en) / 1000 : e.t; }

  // ---------------------------------------------------------------- los relojes de los demas
  // Se pregunta que hora es alli y se mira cuanto tarda en volver la respuesta. De varias veces vale la mas rapida: si un
  // equipo esta ocupado y contesta tarde, esa no cuenta. Asi se dice a que hora empezo una cancion, y no importa cuando llegue.
  #pideHora(p, veces) {
    if (p.charla?.readyState === 'open') p.charla.send(JSON.stringify({ t: 'hora', x: performance.now() }));
    if (veces > 1) setTimeout(() => this.#pideHora(p, veces - 1), 300);
  }
  #hora(p, { x, y }) {
    const ya = performance.now();
    if (y === undefined) { if (p.charla?.readyState === 'open' && typeof x === 'number') p.charla.send(JSON.stringify({ t: 'hora', x, y: ya })); return; }
    const ida = ya - x, suyo = y - (ya + x) / 2;
    if (!(ida >= 0) || !Number.isFinite(suyo) || ida > (p.ida ?? Infinity) + (ya - (p.cuando ?? 0)) / 2000) return;               // la de antes era mejor, y no es muy vieja
    if (this.sala.fuente === p && p.desfase !== undefined) { this.sala.en -= suyo - p.desfase; this.#toca(); }
    Object.assign(p, { desfase: suyo, ida, cuando: ya });
  }

  // ---------------------------------------------------------------- compartir por donde va
  #manda(a) {
    const { v, por, cola, i, suena } = this.sala, m = JSON.stringify({ t: 'musica', e: { v, por, cola, i, suena, t: this.donde(this.sala), en: performance.now() } });
    for (const p of a) if (p.charla?.readyState === 'open') p.charla.send(m);
  }
  #recibe(p, x) {
    if (!x || typeof x !== 'object' || !Array.isArray(x.cola)) return;
    const s = this.sala, v = Math.floor(+x.v) || 0, por = T(x.por, 9);
    if (v < s.v || (v === s.v && por <= s.por) || v > s.v + 1e6) return;      // manda lo ultimo que se haya tocado; si coincide, todos eligen igual
    const cola = x.cola.slice(0, CANCIONES).map(valida).filter(Boolean), ya = performance.now(), alli = Number.isFinite(x.en) ? x.en : 0;
    p.desfase ??= alli - (ya - 20);                                          // aun no se sabe que hora es alli: se corrige en cuanto conteste
    this.sala = { v, por, cola, i: Math.min(Math.max(0, Math.floor(+x.i) || 0), cola.length), suena: !!x.suena, t: Math.max(0, +x.t || 0), en: Math.min(ya, alli - p.desfase), fuente: p };
    this.#toca(); this.#avisa();
  }
  #cambia(f) {
    const e = this.e; e.t = this.donde(); e.en = performance.now(); e.fuente = null;
    f(e); e.v++; e.por = this.yo.codigo;
    if (!this.solo && this.red) this.#manda(this.red.gente.values());
    this.#toca(); this.#avisa();
  }

  // ---------------------------------------------------------------- mandos
  poner(c) {
    const x = valida({ ...c, id: crypto.randomUUID(), de: this.yo.codigo, puso: this.yo.nombre });
    if (!x) return;
    this.#cambia(e => {
      if (e.cola.length >= CANCIONES) { e.cola.splice(0, e.i); e.i = 0; }
      if (e.cola.length >= CANCIONES) return;
      const acabada = !e.cola[e.i];
      e.cola.push(x); if (acabada) { e.i = e.cola.length - 1; e.t = 0; e.suena = true; }
    });
  }
  async ponerArchivos(archivos) {
    for (const f of archivos) {
      const id = crypto.randomUUID(), u = URL.createObjectURL(f), a = new Audio(), [artista, titulo] = (/^(.+?) - (.+)$/.exec(f.name.replace(/\.\w{2,5}$/, '')) ?? ['', '', f.name.replace(/\.\w{2,5}$/, '')]).slice(1);
      const dura = await new Promise(r => { a.onloadedmetadata = () => r(a.duration); a.onerror = () => r(0); a.src = u; });
      if (!isFinite(dura) || dura <= 0 || f.size > PESA) { URL.revokeObjectURL(u); this.dispatchEvent(Object.assign(new Event('mala'), { dato: f.name })); continue; }
      this.direcciones.set(id, u); this.tengo(id, f);
      this.poner({ tipo: 'archivo', ref: id, titulo, artista, dura, tam: f.size, mime: f.type });
    }
  }
  /** Cambia lo que haya por una lista entera. */
  ponerLista(l) {
    const x = l.slice(0, CANCIONES).map(c => valida({ ...c, id: crypto.randomUUID(), de: this.yo.codigo, puso: this.yo.nombre })).filter(Boolean);
    if (x.length) this.#cambia(e => { e.cola = x; e.i = 0; e.t = 0; e.suena = true; });
  }
  /** Una cancion propia que esta guardada en una lista: se puede tocar aqui y pasarsela a los demas. */
  tengo(ref, f) { this.charla?.mios.set(ref, f); if (!this.direcciones.has(ref)) this.direcciones.set(ref, URL.createObjectURL(f)); this.propias.set(ref, f); }
  archivoDe(ref) { return this.propias.get(ref) ?? this.charla?.bajadas.get(ref)?.blob; }
  pausar(si) { this.#cambia(e => { e.suena = !si; }); }
  siguiente() { this.#cambia(e => { e.i = Math.min(e.i + 1, e.cola.length); e.t = 0; e.suena = !!e.cola[e.i]; }); }
  saltar(id) { this.#cambia(e => { const i = e.cola.findIndex(c => c.id === id); if (i >= 0) { e.i = i; e.t = 0; e.suena = true; } }); }
  quitar(id) { this.#cambia(e => { const i = e.cola.findIndex(c => c.id === id); if (i < 0) return; e.cola.splice(i, 1); if (i < e.i) e.i--; else if (i === e.i) { e.t = 0; e.suena = e.suena && !!e.cola[e.i]; } }); }
  ir(seg) { this.#cambia(e => { e.t = seg; }); }
  aSolas(si) { this.solo = si || !this.red; this.#toca(); this.#avisa(); }
  set volumen(v) { this.audio.volume = v; }

  // ---------------------------------------------------------------- tocar
  /** De donde se toca una cancion; si es el archivo de otra persona, primero hay que traerlo. */
  #direccion(c) {
    if (c.tipo === 'audius') return `${API}/tracks/${c.ref}/stream?${APP}`;
    if (this.direcciones.has(c.ref)) return this.direcciones.get(c.ref);
    if (c.de === this.yo.codigo || !this.charla) { this.malas.add(c.id); return null; }          // era de aqui, pero la ventana se cerro
    const b = this.charla.bajadas.get(c.ref) ?? this.charla.bajar({ de: c.de, nombre: c.puso, archivo: { id: c.ref, nombre: 'cancion', tam: c.tam, tipo: c.mime } });
    if (b.blob) { this.direcciones.set(c.ref, URL.createObjectURL(b.blob)); return this.direcciones.get(c.ref); }
    if (b.estado === 'nohay' || b.estado === 'error') this.malas.add(c.id);
    return null;
  }
  #toca() {
    const e = this.e, a = this.audio;
    let fin = false;
    while (e.suena && e.cola[e.i] && this.donde(e) >= e.cola[e.i].dura) { e.t = this.donde(e) - e.cola[e.i].dura; e.en = performance.now(); e.i++; if (!e.cola[e.i]) { e.suena = false; e.t = 0; } fin = true; }       // todos llegan a la vez a la siguiente, sin decirselo
    const c = e.cola[e.i];
    if (fin) this.#avisa();
    if (!c || !e.suena || this.malas.has(c.id)) { if (!a.paused) a.pause(); if (!c && this.puesta) { this.puesta = ''; a.removeAttribute('src'); a.load(); } return; }
    if (e.cola[e.i + 1]?.tipo === 'archivo' && c.dura - this.donde(e) < 60) this.#direccion(e.cola[e.i + 1]);            // la siguiente, que ya este aqui
    if (this.puesta !== c.id) { const u = this.#direccion(c); if (!u) { if (!a.paused) a.pause(); return; } if (this.ultima !== c.id) { this.ultima = c.id; this.vueltas = 0; } this.puesta = c.id; a.src = u; this.pedido = performance.now(); a.currentTime = this.donde(e) + this.atasco; }
    else if (!a.seeking && a.readyState >= 2 && Math.abs(a.currentTime - this.donde(e)) > 0.35) { this.pedido = performance.now(); a.currentTime = this.donde(e) + (a.paused ? 0.05 : this.atasco); }
    // Lo que queda se iguala sin que se note: una pizca mas deprisa o mas despacio.
    const va = a.currentTime - this.donde(e); a.playbackRate = !a.seeking && Math.abs(va) > 0.03 && Math.abs(va) <= 0.35 ? 1 - Math.max(-0.04, Math.min(0.04, va / 4)) : 1;
    if (a.paused) a.play().catch(() => {});
  }
  /** Las canciones que han traido de otros equipos ocupan memoria: fuera las que ni suenan ni van a sonar. Las de aqui no ocupan, y hay que poder pasarselas a los demas. */
  #suelta() {
    const hacen = new Set([this.sala, this.mia].flatMap(e => e.cola.slice(e.i)).map(c => c.ref)), sobra = ref => !hacen.has(ref) && !this.propias.has(ref);
    for (const [ref, u] of this.direcciones) if (sobra(ref) && this.audio.src !== u) { URL.revokeObjectURL(u); this.direcciones.delete(ref); }
    for (const [ref, b] of this.charla?.bajadas ?? []) if (!b.enDisco && sobra(ref) && !this.direcciones.has(ref)) { if (b.blob) this.charla.bajadas.delete(ref); else this.charla.cancelar(b); }
  }
  cerrar() {
    clearInterval(this.reloj); clearInterval(this.enHora); clearTimeout(this.vuelve); this.audio.pause(); this.audio.removeAttribute('src');
    for (const u of this.direcciones.values()) URL.revokeObjectURL(u);
    this.direcciones.clear(); this.propias.clear(); this.sala = nada(); this.mia = nada(); this.#suelta();
  }
}
export const reloj = s => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, '0')}`;
