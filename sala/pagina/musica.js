// La musica. Cada equipo la toca por su cuenta (no pasa por la voz de nadie, asi que suena entera), y lo que se comparte es que suena
// y por donde va: todos oyen lo mismo a la vez.
//
// Sale de YouTube, con su reproductor oficial dentro de la ventana (tele.js), o de los archivos de cada uno. De Spotify se lee que
// canciones hay en una lista, y cada una se busca en YouTube cuando le va a tocar (catalogo.js). De ninguno de los dos se baja nada:
// sus normas no lo permiten, y por eso cerraron los bots que lo hacian.
import { TOPE, DIRECTO } from './catalogo.js';
/** La cancion de otra persona se trae sola y entera a la memoria: sin un tope, una de mentira se la llenaria a todos. */
const PESA = 500 * 1024 * 1024;
/** Canciones por mensaje, y cuantas de las que vienen se van buscando. */
const TROZO = 100, PREPARA = 3;
/** En la sala, los segundos que se dejan antes de cada cancion para que a todos les de tiempo a cargarla y nadie se pierda el principio: si ya sonaba algo y si hay que abrir el reproductor. */
const ANTES = 0.8, ABRIENDO = 2.2;
/** Cinco minutos en pausa y el reproductor de YouTube se quita, que ocupa casi 300 MB: al seguir se abre otra vez por donde iba. */
const OLVIDA = 300_000;
const T = (v, n) => typeof v === 'string' ? v.replace(/[\u0000-\u001f\u200b-\u200f\u202a-\u202e]/g, '').slice(0, n) : '', VIDEO = /^[\w-]{11}$/, PORQUE = /^(noesta|noexiste|prohibida)$/;
const tiempo = d => +d > 0 ? Math.min(DIRECTO, Math.max(1, +d)) : 0;
const valida = c => {
  if (!c || typeof c !== 'object') return null;
  const x = { id: T(c.id, 40), tipo: c.tipo === 'archivo' ? 'archivo' : 'youtube', ref: T(c.ref, 40), titulo: T(c.titulo, 140) || 'Sin título', artista: T(c.artista, 80), dura: tiempo(c.dura), de: T(c.de, 9), puso: T(c.puso, 24) };
  if (x.tipo === 'archivo') { x.tam = Math.max(0, Math.floor(+c.tam) || 0); x.mime = /^audio\/[\w.+-]{1,40}$/.test(c.mime) ? c.mime : 'audio/mpeg'; return x.id && x.dura > 0 && x.tam <= PESA && /^[0-9a-f-]{36}$/.test(x.ref) ? x : null; }
  if (/^[A-Za-z0-9]{22}$/.test(c.sp)) x.sp = c.sp; if (PORQUE.test(c.mal)) x.mal = c.mal;
  return x.id && (VIDEO.test(x.ref) || !x.ref && T(c.titulo, 1)) ? x : null;
};
/** Todavia no se sabe que video es: mientras no se encuentre, el reloj la espera. */
const falta = c => c.tipo === 'youtube' && !c.ref;
const nada = () => ({ v: 0, por: '', cv: '', cola: [], i: 0, t: 0, suena: false, rep: 0, en: performance.now() });

export class Musica extends EventTarget {
  /** @param x { red, la sala, o null para escuchar a solas; charla; yo; tele, el reproductor de YouTube; catalogo, para buscar } */
  constructor({ red = null, charla = null, yo, tele, catalogo }) {
    super();
    Object.assign(this, { red, charla, yo, tele, catalogo, sala: nada(), mia: nada(), solo: !red, cede: false, callada: false, audio: new Audio(), puesta: '', ultima: '', vueltas: 0, atasco: 0.15, intentos: 0, fallos: 0, buscando: '', espera: 0, vetada: false, sinRed: 0 });
    Object.assign(this, { direcciones: new Map(), malas: new Map(), propias: new Map(), colas: new Map(), piezas: new Map(), desde: new Map(), probadas: new Map() });
    this.audio.preload = 'auto';
    this.audio.onerror = () => {
      const id = this.puesta; if (!id || !this.audio.src) return;
      // La cancion esta bien: se ha perdido la salida de sonido (audifonos desenchufados). Se pone otra vez por donde vaya: enseguida y, si sigue sin haber por donde, cada diez segundos.
      if (/AUDIO_RENDERER/.test(this.audio.error?.message)) { clearTimeout(this.vuelve); this.vuelve = setTimeout(() => { if (this.puesta === id) { this.puesta = ''; this.#toca(); } }, this.vueltas++ < 5 ? 2000 : 10_000); return; }
      this.malas.set(id, 'archivo'); this.#avisa();
    };
    this.audio.onended = () => this.#toca();
    this.audio.onplaying = () => { this.sono = true; if (this.pedido) { this.atasco = Math.min(2, (performance.now() - this.pedido) / 1000); this.pedido = 0; } };      // lo que tarda en arrancar, para adelantarse la proxima vez
    for (const [que, f] of [['va', e => this.#va(e.dato)], ['fin', () => this.#fin()], ['mala', e => this.#noVale(e.dato)], ['atasco', () => this.#atasca()], ['lista', () => this.#toca()], ['para', () => this.#desdeElVideo(true)], ['sigue', () => this.#desdeElVideo(false)], ['mudo', () => this.#cuenta('mudo')]]) tele.addEventListener(que, f);
    this.reloj = setInterval(() => { this.#toca(); this.#suelta(); }, 1000);
    red?.addEventListener('charla', e => { const p = e.dato; p.desfase = undefined; p.ida = Infinity; this.#pideHora(p, 4); if (this.sala.v) { this.#mandaCola([p], this.sala.cv); this.#manda([p]); } });
    red?.addEventListener('dicho', e => { const { p, m } = e.dato, f = { musica: () => this.#recibe(p, m.e), cola: () => this.#pieza(p, m), quecola: () => this.#mandaCola([p], m.cv), cancion: () => this.#sabe(m), hora: () => this.#hora(p, m) }[m?.t]; f?.(); });
    if (red) this.enHora = setInterval(() => { if (this.sala.suena) for (const p of red.gente.values()) this.#pideHora(p, 2); }, 30_000);      // dos relojes nunca van exactamente igual de deprisa
  }
  #avisa() { this.dispatchEvent(new Event('cambio')); }
  #cuenta(que, dato) { this.dispatchEvent(Object.assign(new Event(que), { dato })); }
  /** Lo que suena para esta persona: lo de la sala o, si asi lo quiere, lo suyo. */
  get e() { return this.solo ? this.mia : this.sala; }
  get ahora() { return this.e.cola[this.e.i]; }
  /** Suena de verdad aqui: ni esta en pausa ni la ha parado esta persona solo para ella. */
  get sonando() { return this.e.suena && !this.callada; }
  /** Lo que tiene que sonar no ha podido ni empezar. El navegador no carga lo primero que se pone en una pagina que no se ve, y nadie lo oiria hasta volver a mirarla: mientras sea asi, la ventana le dice que se ve (VentanaWeb.cs). */
  get arrancando() { const c = this.ahora; return this.sonando && !!c && (c.tipo === 'youtube' ? !!this.tele.marco && !this.tele.sono : this.puesta === c.id && !this.sono); }
  /** Sin nadie con quien ir a la par manda el reproductor: ni se salta ni se corta nada. */
  get libre() { return this.solo || !this.red?.gente.size; }
  donde(e = this.e) {
    const c = e.cola[e.i]; if (!e.suena || !c || falta(c)) return e.t;
    if (e === this.e && this.libre) { if (this.puesta !== c.id || this.mueve) return e.t; if (c.tipo === 'youtube') return this.tele.va ?? e.t; }          // recien movida, manda donde la han puesto
    return e.t + (performance.now() - e.en) / 1000;
  }

  // ---------------------------------------------------------------- los relojes de los demas
  // Se pregunta que hora es alli y se mira cuanto tarda en volver la respuesta. De varias veces vale la mas rapida: si un
  // equipo esta ocupado y contesta tarde, esa no cuenta. Asi se dice a que hora empezo una cancion, y no importa cuando llegue.
  #pideHora(p, veces) {
    this.#di({ t: 'hora', x: performance.now() }, [p]);
    if (veces > 1) setTimeout(() => this.#pideHora(p, veces - 1), 300);
  }
  #hora(p, { x, y }) {
    const ya = performance.now();
    if (y === undefined) { if (typeof x === 'number') this.#di({ t: 'hora', x, y: ya }, [p]); return; }
    const ida = ya - x, suyo = y - (ya + x) / 2;
    if (!(ida >= 0) || !Number.isFinite(suyo) || ida > (p.ida ?? Infinity) + (ya - (p.cuando ?? 0)) / 2000) return;               // la de antes era mejor, y no es muy vieja
    if (this.sala.fuente === p && p.desfase !== undefined) { this.sala.en -= suyo - p.desfase; this.#toca(); }
    Object.assign(p, { desfase: suyo, ida, cuando: ya });
  }

  // ---------------------------------------------------------------- lo que se dicen los equipos
  #di(m, a = this.red?.gente.values() ?? []) { const s = JSON.stringify(m); for (const p of a) if (p.charla?.readyState === 'open') p.charla.send(s); }
  /** Que suena y por donde va. La cola no va aqui: solo cual es. */
  #manda(a) { const { v, por, cv, i, suena, rep } = this.sala; this.#di({ t: 'musica', e: { v, por, cv, i, suena, rep, t: this.donde(this.sala), en: performance.now() } }, a); }
  /** Quinientas canciones no caben en un mensaje, y mandarlas todas cada vez que alguien añade una se notaria en la partida: va lo que cambia, y a trozos. */
  #trozos(a, cv, de, fuera, c) { for (let k = 0, n = Math.max(1, Math.ceil(c.length / TROZO)); k < n; k++) this.#di({ t: 'cola', cv, de, k, n, fuera: k ? [] : fuera, c: c.slice(k * TROZO, (k + 1) * TROZO) }, a); }
  #mandaCola(a, cv) { const c = this.colas.get(cv); if (c) this.#trozos(a, cv, '', [], c); }
  #apuntaCola(cv, c) { this.colas.delete(cv); this.colas.set(cv, c); if (this.colas.size > 8) this.colas.delete(this.colas.keys().next().value); }
  #pieza(p, m) {
    const cv = T(m.cv, 12), n = Math.floor(+m.n), k = Math.floor(+m.k); if (!cv || !(n >= 1 && n <= 10) || !(k >= 0 && k < n) || !Array.isArray(m.c) || this.colas.has(cv)) return;
    let x = this.piezas.get(cv); if (!x || x.n !== n || x.de !== m.de) this.piezas.set(cv, x = { n, de: T(m.de, 12), fuera: [], c: [] });
    if (this.piezas.size > 6) this.piezas.delete(this.piezas.keys().next().value);
    x.c[k] = m.c.slice(0, TROZO).map(valida).filter(Boolean); if (Array.isArray(m.fuera) && !k) x.fuera = m.fuera.slice(0, TOPE).map(i => T(i, 40));
    for (let j = 0; j < n; j++) if (!x.c[j]) return;
    this.piezas.delete(cv);
    const base = x.de ? this.colas.get(x.de) : []; if (!base) return this.#di({ t: 'quecola', cv }, [p]);          // esa no la tengo: que la mande entera
    const fuera = new Set(x.fuera); this.#apuntaCola(cv, [...base.filter(c => !fuera.has(c.id)), ...x.c.flat()].slice(0, TOPE));
    if (this.recien) this.recien.canciones = this.recien.canciones.filter(c => !fuera.has(c.id));
    if (this.pendiente?.cv === cv) this.#recibe(this.pendiente.p, this.pendiente.x);
  }
  #recibe(p, x) {
    if (!x || typeof x !== 'object') return;
    const s = this.sala, v = Math.floor(+x.v) || 0, por = T(x.por, 9), cv = T(x.cv, 12);
    if (v < s.v || (v === s.v && por <= s.por) || v > s.v + 1e6) return;      // manda lo ultimo que se haya tocado; si coincide, todos eligen igual
    const cola = cv ? this.colas.get(cv) : [], sonaba = this.ahora?.id, iba = this.donde(); clearTimeout(this.reclama); this.pendiente = null;
    if (!cola) { this.pendiente = { p, x, cv }; this.reclama = setTimeout(() => this.#di({ t: 'quecola', cv }, [p]), 800); return; }
    const ya = performance.now(), alli = Number.isFinite(x.en) ? x.en : 0;
    p.desfase ??= alli - (ya - 20);                                          // aun no se sabe que hora es alli: se corrige en cuanto conteste
    this.sala = { v, por, cv, cola, i: Math.min(Math.max(0, Math.floor(+x.i) || 0), cola.length), suena: !!x.suena, rep: [1, 2].includes(x.rep) ? x.rep : 0, t: Math.max(-5, +x.t || 0), en: Math.min(ya, alli - p.desfase), fuente: p };
    if (cv) this.#apuntaCola(cv, cola);
    if (this.cede && this.sala.suena && cola[this.sala.i]) { this.ceder(); this.#cuenta('cede'); }
    if (this.solo) return this.#avisa();
    if (this.ahora?.id !== sonaba || Math.abs(this.donde() - iba) > 0.5) this.mueve = true; if (!x.suena) this.callada = false;
    // Si dos añaden algo a la vez solo queda lo de uno: el otro lo vuelve a poner.
    const r = this.recien, faltan = r && ya - r.cuando < 4000 ? r.canciones.filter(c => !cola.some(y => y.id === c.id)) : []; this.recien = null; if (faltan.length) { this.#mete(faltan); return; }
    this.#toca(); this.#avisa();
  }
  /** Algo que otro ha sabido de una cancion: que video es, cuanto dura o que no se puede poner. */
  #sabe(m) {
    const s = this.sala, c = s.cola.find(x => x.id === m.id); if (!c || c.tipo !== 'youtube') return;
    const esperaba = falta(c); if ('mal' in m) if (PORQUE.test(m.mal)) c.mal = m.mal; else delete c.mal;
    if (VIDEO.test(m.ref) && m.ref !== c.ref) { c.ref = m.ref; delete c.mal; this.malas.delete(c.id); if (esperaba && c === s.cola[s.i]) { s.t = -ANTES; s.en = performance.now(); } }
    if (tiempo(m.dura)) c.dura = tiempo(m.dura);
    if (!c.mal) this.#toca(); this.#avisa();
  }
  /** Se ha sabido aqui: se apunta y se cuenta, sin tocar por donde va. */
  #apunta(c, q) { Object.assign(c, q); if (!this.solo) this.#di({ t: 'cancion', id: c.id, ...q }); }
  /** A quien le toca ocuparse de una cancion: a quien la puso y, si no esta o no puede, a los demas por orden. Cero, a este equipo. */
  #turno(c) { if (this.libre) return 0; const l = [...this.red.gente.values()].map(p => p.codigo).concat(this.yo.codigo).sort(); return [...new Set(l.includes(c.de) ? [c.de, ...l] : l)].indexOf(this.yo.codigo); }

  /** Cualquier cambio que hace esta persona. Lo que cambie la cola tiene que hacer una nueva. */
  #cambia(f) {
    const e = this.e, cola = e.cola, cv = e.cv, c = this.ahora; e.t = this.donde(); e.en = performance.now(); e.fuente = null; const t = e.t;
    f(e); e.v++; e.por = this.yo.codigo;
    if (e.t !== t || this.ahora !== c) this.mueve = true;
    if (e.cola !== cola) e.cv = e.cola.length ? crypto.randomUUID().slice(0, 8) : '';
    if (!this.solo) {
      if (e.cola !== cola && e.cv) {
        this.#apuntaCola(e.cv, e.cola);
        const hay = new Set(e.cola), queda = cola.filter(x => hay.has(x)), igual = cv && queda.every((x, k) => e.cola[k] === x);
        if (igual) this.#trozos(undefined, e.cv, cv, cola.filter(x => !hay.has(x)).map(x => x.id), e.cola.slice(queda.length)); else this.#trozos(undefined, e.cv, '', [], e.cola);
      }
      this.#manda();
    }
    this.#toca(); this.#avisa();
  }

  // ---------------------------------------------------------------- mandos
  /** Desde donde empieza una cancion: en la sala, un poco antes del principio. */
  #entrada() { return this.libre ? 0 : this.tele.lista ? -ANTES : -ABRIENDO; }
  #lista(l) { return [l].flat().slice(0, TOPE).map(c => valida({ ...c, mal: '', id: crypto.randomUUID(), de: this.yo.codigo, puso: this.yo.nombre })).filter(Boolean); }
  /** Al final de la cola. Si no sonaba nada, empiezan. Devuelve cuantas han cabido. */
  poner(l) { const x = this.#lista(l); if (!x.length) return 0; this.ceder(); return this.#mete(x); }
  #mete(x) {
    const { cola: era, i } = this.e, cola = era.length + x.length > TOPE ? era.slice(i) : era, nuevas = x.slice(0, TOPE - cola.length); if (!nuevas.length) return 0;          // si no caben, fuera las que ya sonaron
    this.#cambia(e => { e.i -= era.length - cola.length; e.cola = [...cola, ...nuevas]; if (!cola[e.i]) { e.t = this.#entrada(); e.suena = true; this.callada = false; } });
    if (!this.solo) this.recien = { cuando: performance.now(), canciones: nuevas };
    return nuevas.length;
  }
  async ponerArchivos(archivos) {
    for (const f of archivos) {
      const id = crypto.randomUUID(), u = URL.createObjectURL(f), a = new Audio(), [artista, titulo] = (/^(.+?) - (.+)$/.exec(f.name.replace(/\.\w{2,5}$/, '')) ?? ['', '', f.name.replace(/\.\w{2,5}$/, '')]).slice(1);
      const dura = await new Promise(r => { a.onloadedmetadata = () => r(a.duration); a.onerror = () => r(0); a.src = u; });
      if (!isFinite(dura) || dura <= 0 || f.size > PESA) { URL.revokeObjectURL(u); this.#cuenta('nosirve', f.name); continue; }
      this.direcciones.set(id, u); this.tengo(id, f);
      this.poner({ tipo: 'archivo', ref: id, titulo, artista, dura, tam: f.size, mime: f.type });
    }
  }
  /** Cambia lo que haya por una lista entera. */
  ponerLista(l) { const x = this.#lista(l); if (x.length) this.ceder(); if (x.length) this.#cambia(e => { e.cola = x; e.i = 0; e.t = this.#entrada(); e.suena = true; this.callada = false; }); return x.length; }
  /** Una cancion propia que esta guardada en una lista: se puede tocar aqui y pasarsela a los demas. */
  tengo(ref, f) { this.charla?.mios.set(ref, f); if (!this.direcciones.has(ref)) this.direcciones.set(ref, URL.createObjectURL(f)); this.propias.set(ref, f); }
  archivoDe(ref) { return this.propias.get(ref) ?? this.charla?.bajadas.get(ref)?.blob; }
  /** Para todos, o para seguir si solo se habia parado aqui. */
  pausar(si) { const aqui = this.callada; this.callada = false; if (aqui && !si && this.e.suena) { this.mueve = true; this.#toca(); return this.#avisa(); } this.#cambia(e => { e.suena = !si && !!e.cola[e.i]; }); }
  #lleva(e, i) { e.i = i; e.t = this.#entrada(); e.suena = !!e.cola[i]; this.callada = false; this.puesta = ''; }
  siguiente() { this.#cambia(e => this.#lleva(e, e.i + 1 >= e.cola.length && e.rep === 1 ? 0 : Math.min(e.i + 1, e.cola.length))); }
  /** Al principio de esta o, si acaba de empezar, a la de antes. */
  anterior() { this.#cambia(e => this.#lleva(e, e.i > 0 && (e.t < 4 || !e.cola[e.i]) ? e.i - 1 : e.i)); }
  /** Si no se podia poner, se vuelve a probar. */
  saltar(id) { const i = this.e.cola.findIndex(c => c.id === id), c = this.e.cola[i]; if (!c) return; this.malas.delete(id); if (c.mal) this.#apunta(c, { mal: '' }); this.#cambia(e => this.#lleva(e, i)); }
  quitar(id) { this.#cambia(e => { const i = e.cola.findIndex(c => c.id === id); if (i < 0) return; e.cola = e.cola.filter(c => c.id !== id); if (i < e.i) e.i--; else if (i === e.i) { e.t = this.#entrada(); e.suena = e.suena && !!e.cola[e.i]; } }); }
  /** Quita lo que venga detras; lo que suena sigue. */
  vaciar() { this.#cambia(e => { e.cola = e.cola.slice(0, e.i + 1); }); }
  mezclar() { this.#cambia(e => { const l = e.cola.slice(e.i + 1); for (let i = l.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [l[i], l[j]] = [l[j], l[i]]; } e.cola = [...e.cola.slice(0, e.i + 1), ...l]; }); }
  /** 0 nada, 1 todas, 2 esta. */
  repetir(n) { this.#cambia(e => { e.rep = n; }); }
  ir(seg) { this.#cambia(e => { e.t = seg; }); }
  aSolas(si) { this.solo = si || !this.red; this.callada = this.cede = false; this.mueve = true; this.#toca(); this.#avisa(); }
  /** Lo que se oye a solas, para seguir con ello en otra ventana. Nada, si no lo hay. */
  get equipaje() { const e = this.mia; return this.solo && e.cola[e.i] ? { cola: e.cola, i: e.i, t: this.donde(e), suena: e.suena, rep: e.rep } : null; }
  /** Sigue por donde iba. En una sala, solo aqui y mientras no haya otra cosa: quien entra quiere oir lo mismo que los demas, y lo que añada es para todos. */
  seguir({ cola, i, t, suena, rep }) { this.mia = { ...nada(), v: 1, por: this.yo.codigo, cola: cola.map(valida).filter(Boolean), i, t, suena, rep }; this.solo = this.mueve = true; this.callada = false; this.cede = !!this.red; this.#toca(); this.#avisa(); }
  ceder() { if (this.cede) { this.solo = this.cede = this.callada = false; this.mueve = true; } }
  /** Lo que se oia a solas pasa a la sala, por donde iba. Si alli ya suena algo, va detras. Devuelve cuantas canciones. */
  paraTodos() {
    const e = this.mia, l = e.cola.slice(e.i), t = this.donde(e); if (!this.red || !l.length) return 0;
    this.mia = nada(); this.solo = this.callada = this.cede = false; if (this.ahora) { this.mueve = true; return this.#mete(l); }
    this.#cambia(s => { s.cola = l; s.i = 0; s.t = t; s.rep = e.rep; s.suena = true; }); return l.length;
  }
  set volumen(v) { this.audio.volume = v; this.tele.volumen = v; }

  // ---------------------------------------------------------------- tocar
  /** De donde se toca un archivo; si es de otra persona, primero hay que traerlo. */
  #direccion(c) {
    if (this.direcciones.has(c.ref)) return this.direcciones.get(c.ref);
    if (c.de === this.yo.codigo || !this.charla) { this.malas.set(c.id, 'archivo'); return null; }          // era de aqui, pero la ventana se cerro
    const b = this.charla.bajadas.get(c.ref) ?? this.charla.bajar({ de: c.de, nombre: c.puso, archivo: { id: c.ref, nombre: 'cancion', tam: c.tam, tipo: c.mime } });
    if (b.blob) { this.direcciones.set(c.ref, URL.createObjectURL(b.blob)); return this.direcciones.get(c.ref); }
    if (b.estado === 'nohay' || b.estado === 'error') this.malas.set(c.id, 'archivo');
    return null;
  }
  /** A la que toque despues. En la sala todos llegan a la vez, sin decirselo. */
  #otra(e, t) {
    if (e.rep !== 2 || e.cola[e.i]?.mal) e.i++; if (e.i >= e.cola.length && e.rep === 1) e.i = 0;
    e.t = t; e.en = performance.now(); if (e === this.e) this.puesta = ''; if (!e.cola[e.i]) { e.suena = false; e.t = 0; }
  }
  #cita(seg) { clearTimeout(this.toque); if (seg < 1.1) this.toque = setTimeout(() => this.#toca(), Math.max(0, seg * 1000 + 1)); }
  #toca() {
    const e = this.e; let c, pasa = false; clearTimeout(this.toque);
    for (let n = 0; e.suena && (c = e.cola[e.i]); pasa = true) {
      const d = this.donde(e);
      if (c.mal || this.libre && this.malas.has(c.id)) { if (++n > e.cola.length) { e.suena = false; break; } this.#otra(e, this.libre ? 0 : d); }
      else if (c.dura > 0 && !falta(c) && d >= c.dura && !(this.libre && c.tipo === 'youtube')) { n = 0; this.#otra(e, this.libre ? 0 : d - c.dura - ANTES); }
      else break;
    }
    if (pasa) this.#avisa();
    c = e.cola[e.i]; if (!c) return this.#calla(true);
    const d = this.libre ? Math.max(0, this.donde(e)) : this.donde(e), mueve = this.mueve; this.mueve = false; if (e.suena) { e.t = d; e.en = performance.now(); }          // siempre al dia: si alguien entra o sale, se sigue por donde iba
    if (!e.suena || this.callada || this.malas.has(c.id)) { this.#calla(); if (mueve && this.puesta === c.id && !e.suena) if (c.tipo === 'youtube') this.tele.ir(d); else this.audio.currentTime = Math.max(0, d); if (this.tele.marco && performance.now() - this.tele.orden > OLVIDA) { this.tele.quita(); this.puesta = ''; } return; }
    const sig = e.cola[e.i + 1]; if (sig?.tipo === 'archivo' && c.dura - d < 60) this.#direccion(sig); else if (sig?.ref && c.tipo === 'archivo' && c.dura - d < 15) this.tele.prepara(sig.ref);          // la siguiente, que ya este aqui
    this.#busca();
    if (falta(c)) { if (this.vetada && performance.now() < this.espera && this.#turno(c) === 0) this.#cuela(); else this.#calla(); return; }
    if (c.tipo === 'youtube') this.#enTele(c, d, mueve); else this.#enAudio(c, d, mueve);
    if (d >= 0 && c.dura > 0 && !(this.libre && c.tipo === 'youtube')) this.#cita(c.dura - d);
  }
  #calla(del) {
    const a = this.audio; if (!a.paused) a.pause(); this.tele.para();
    if (del && (this.puesta || this.tele.marco)) { this.puesta = ''; a.removeAttribute('src'); a.load(); this.tele.quita(); }          // no hay nada mas que poner: el reproductor de YouTube se quita, que si no enseña otros videos
  }
  #enTele(c, d, mueve) {
    const t = this.tele, vivo = c.dura >= DIRECTO; if (!this.audio.paused) this.audio.pause(); if (performance.now() < this.sinRed) return;
    if (mueve && d < 0) this.puesta = '';
    if (this.puesta !== c.id || t.ref !== c.ref) {
      // En la sala se abre primero y se pone cuando toca: asi da igual lo que tarde en abrirse en cada equipo.
      if (!this.libre && !t.lista) { if (!t.marco) { this.abierto = performance.now(); t.prepara(c.ref); } else if (performance.now() - this.abierto > 15_000) this.#nollega(); return; }
      const antes = this.libre ? 0 : t.adelanto('poner'); if (-d > antes) { t.para(); return this.#cita(-d - antes); }
      if (this.ultima !== c.id) { this.ultima = c.id; this.intentos = 0; } this.puesta = c.id; return t.pon(c.ref, vivo ? 0 : d + antes);
    }
    if (mueve && !vivo) { if (!t.quiere && !t.acabo) t.sigue(); t.ir(d + (this.libre ? 0 : t.adelanto('ir'))); }
    else if (!t.quiere && !t.acabo) t.sigue();
  }
  /** Cada segundo, y en cuanto se oye: por donde va el video. En la sala se cuadra con los demas; lo poco, una pizca mas deprisa o mas despacio, que no se nota. */
  #va(que) {
    const e = this.e, c = this.ahora, t = this.tele; if (!c || this.puesta !== c.id || c.tipo !== 'youtube' || !e.suena) return;
    this.fallos = this.intentos = 0;
    const dura = t.vivo ? DIRECTO : t.dura, mio = this.#turno(c) === 0; if (dura > 0 && Math.abs(dura - c.dura) > 0.05 && (mio || !c.dura)) { if (mio) this.#apunta(c, { dura }); else c.dura = dura; this.#avisa(); }
    if (this.libre) { e.t = t.va; e.en = performance.now(); return; }
    if (c.dura >= DIRECTO) return;
    const dif = t.va - this.donde(e); t.aprende(que, dif);
    if (Math.abs(dif) > 0.6) { if (que || performance.now() - t.orden > 2000) t.ir(this.donde(e) + t.adelanto('ir')); } else t.ritmo(Math.abs(dif) < (t.v === 1 ? 0.07 : 0.03) ? 1 : dif > 0 ? 0.95 : 1.05);
  }
  #fin() {
    const e = this.e, c = this.ahora; if (!c || this.puesta !== c.id || !e.suena) return;
    if (this.libre) { this.#otra(e, 0); e.v++; e.por = this.yo.codigo; } else if (!c.dura) c.dura = Math.max(1, this.donde(e));          // en la sala se espera a los demas: pasa todo el mundo a la vez
    this.#toca(); this.#avisa();
  }
  /** La ha parado o seguido pulsando en el video, o con las teclas de musica. En la sala es solo para esta persona. */
  #desdeElVideo(para) {
    if (this.libre || !para && !this.e.suena) return this.pausar(para);
    this.callada = para; this.mueve = !para; this.#toca(); this.#avisa();
  }
  /** YouTube no la pone. Si es cosa del video (ya no existe, o su dueño no lo deja fuera de YouTube), se busca otro igual; si no hay, se pasa a la siguiente. */
  async #noVale(por) {
    const c = this.ahora; if (por === 'nollega') return this.#nollega();
    if (!c || this.puesta !== c.id) return;
    if (![2, 100, 101, 150].includes(por)) return this.#atasca();
    if (this.#turno(c) > 0) { this.malas.set(c.id, 'video'); return this.#avisa(); }
    const no = [...this.probadas.get(c.id) ?? [], c.ref]; this.probadas.set(c.id, no); let x = null;
    if (no.length < 4) try { x = await this.catalogo.resuelve(c, no); } catch { /* no hay manera de buscar otra */ }
    if (this.ahora === c && no.at(-1) === c.ref) if (x) this.#encontrada(c, x); else this.#descarta(c, por === 100 ? 'noexiste' : 'prohibida');
  }
  /** No se llega a YouTube: se prueba otra vez cada poco, hasta que vuelva la conexion. */
  #nollega() { this.tele.quita(); this.puesta = ''; this.sinRed = performance.now() + 8000; this.#cuenta('sinyoutube'); }
  /** Se queda cargando. Se prueba otra vez; a la tercera, a la siguiente, y si con tres canciones seguidas pasa lo mismo no es cosa de ellas. */
  #atasca() {
    const c = this.ahora; if (!c || this.puesta !== c.id || !this.sonando) return;
    if (this.libre && c.dura > 0 && c.dura < DIRECTO && this.donde() > c.dura - 3) return this.#fin();          // le faltaba nada, y no ha dicho que se acabara
    if (!this.tele.lista) return this.#nollega();
    if (++this.intentos < 3) { this.puesta = ''; this.mueve = false; return this.#toca(); }
    this.intentos = 0; this.malas.set(c.id, 'atasco'); this.tele.quita(); this.puesta = '';
    if (++this.fallos >= 3 || !this.e.cola[this.e.i + 1]) { this.#cuenta('sinyoutube'); if (this.libre) { this.malas.delete(c.id); this.fallos = 0; return this.pausar(true); } }
    if (this.libre) this.siguiente(); else this.#avisa();
  }
  /** YouTube no contesta a las busquedas: mientras tanto pasa delante la primera que ya se sepa cual es. */
  #cuela() { const e = this.e, x = e.cola.find((x, k) => k > e.i && !falta(x) && !x.mal); if (x) this.#cambia(e => { e.cola = [...e.cola.slice(0, e.i), x, ...e.cola.slice(e.i).filter(y => y !== x)]; e.t = this.#entrada(); }); else this.#calla(); }
  #encontrada(c, x) { this.#apunta(c, { ref: x.ref, dura: x.dura || c.dura }); if (this.ahora === c) this.#cambia(e => { e.t = this.#entrada(); }); else this.#avisa(); }
  #descarta(c, por) { this.#apunta(c, { mal: por }); this.#cuenta('saltada', c); if (this.ahora === c) this.#cambia(e => this.#lleva(e, e.i + 1 >= e.cola.length && e.rep === 1 ? 0 : e.i + 1)); else this.#avisa(); }
  /** Las que estan al caer y todavia no se sabe que video son, de una en una. De una lista de cien no se buscan las cien: YouTube dejaria de contestar. */
  async #busca() {
    const e = this.e, ya = performance.now(), c = e.cola.slice(e.i, e.i + PREPARA).find(c => falta(c) && !c.mal); if (!c || this.buscando || ya < this.espera) return;
    if (!this.desde.has(c.id)) this.desde.set(c.id, ya); if (ya - this.desde.get(c.id) < this.#turno(c) * 7000) return;
    this.buscando = c.id; let x; if (c === this.ahora) this.#avisa();
    try { x = await this.catalogo.resuelve(c); this.vetada = false; } catch (f) { this.vetada = f.por !== 'red'; this.espera = performance.now() + (this.vetada ? Math.max(30_000, this.catalogo.descansa) : 6000); if (this.ahora === c) this.#cuenta('nobusca', f.por); }
    this.buscando = ''; this.desde.delete(c.id);
    if (falta(c) && !c.mal && x !== undefined) if (x) this.#encontrada(c, x); else this.#descarta(c, 'noesta');
    this.#avisa();
  }
  #enAudio(c, d, mueve) {
    const a = this.audio, e = this.e; if (e.cola.slice(e.i, e.i + 3).some(x => x.tipo === 'youtube')) this.tele.para(); else this.tele.quita();
    const nueva = this.puesta !== c.id; if (nueva) { const u = this.#direccion(c); if (!u) { if (!a.paused) a.pause(); return; } if (this.ultima !== c.id) { this.ultima = c.id; this.vueltas = 0; } this.puesta = c.id; a.src = u; a.playbackRate = 1; }
    if (this.libre) {
      if (a.ended && !mueve && !nueva) { this.#otra(e, 0); this.#avisa(); return this.#cita(0); }
      if (nueva || mueve) a.currentTime = Math.max(0, d); else { e.t = a.currentTime; e.en = performance.now(); }
      if (a.paused) a.play().catch(() => {}); return;
    }
    if (d < -this.atasco) { if (!a.paused) a.pause(); if (a.currentTime > 0) a.currentTime = 0; return this.#cita(-d - this.atasco); }
    if (nueva || !a.seeking && a.readyState >= 2 && Math.abs(a.currentTime - d) > 0.35) { this.pedido = performance.now(); a.currentTime = Math.max(0, d + (a.paused && !nueva ? 0.05 : this.atasco)); }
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
    clearInterval(this.reloj); clearInterval(this.enHora); for (const x of [this.vuelve, this.toque, this.reclama]) clearTimeout(x); this.audio.pause(); this.audio.removeAttribute('src'); this.tele.cerrar();
    for (const u of this.direcciones.values()) URL.revokeObjectURL(u);
    this.direcciones.clear(); this.propias.clear(); this.sala = nada(); this.mia = nada(); this.#suelta();
  }
}
export const reloj = s => { s = Math.max(0, s); const h = Math.floor(s / 3600), m = Math.floor(s / 60) % 60, x = String(Math.floor(s % 60)).padStart(2, '0'); return h ? `${h}:${String(m).padStart(2, '0')}:${x}` : `${m}:${x}`; };
