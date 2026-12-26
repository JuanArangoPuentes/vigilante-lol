// El reproductor oficial de YouTube, dentro de la ventana, a la vista y sin tocarle nada: es lo que piden sus normas. Va en una pagina
// del servidor (puertas.js), que hace de marco. Aqui se le dice que poner y desde donde, y se sabe por donde va; de que vaya a la vez
// que el de los demas se encarga musica.js.
const FIN = 0, SUENA = 1, PAUSA = 2, CARGANDO = 3;
/** Lo que tarda en oirse, en segundos: cambiar de video, saltar dentro del mismo y seguir tras una pausa. Se va corrigiendo con lo que tarde en cada equipo. */
const TARDA = { poner: 0.35, ir: 0.3, sigue: 0.15 };

export class Tele extends EventTarget {
  /** Los segundos que se le deja estar parado: al principio, por si es un anuncio, y despues. */
  static paciencia = { anuncio: 45, carga: 12 };
  /** @param hueco donde va en la pagina; se ve solo mientras hay reproductor @param url su pagina en el servidor */
  constructor(hueco, url) {
    super(); Object.assign(this, { hueco, url, sitio: new URL(url).origin, tarda: { ...TARDA }, vol: 100, n: 0 }); this.#nada();
    this.oye = e => { if (this.marco && e.source === this.marco.contentWindow && e.data) this.#oye(e.data); };
    addEventListener('message', this.oye);
  }
  #nada() { Object.assign(this, { marco: null, hola: false, lista: false, ref: '', quiere: false, que: '', orden: -1e9, visto: null, anda: false, arranco: false, acabo: false, parado: 0, v: 1, dura: 0, vivo: false, sono: false }); }          // sono: si ha llegado a sonar algo en este reproductor
  #pasa(que, dato) { this.dispatchEvent(Object.assign(new Event(que), { dato })); }
  #di(m) { if (this.hola) this.marco.contentWindow.postMessage(m, this.sitio); }
  #ordena(que, m) { this.que = que; this.orden = performance.now(); this.parado = 0; this.#di(m); }

  // ---------------------------------------------------------------- lo que se le manda
  /** Abre el reproductor sin ponerlo a sonar: avisa con «lista», y desde entonces lo que se le mande suena enseguida. */
  prepara(ref) { if (this.marco) return; this.#abre(); this.pide = { t: 'abre', n: ++this.n, ref }; }
  /** Pone un video desde el segundo que sea y lo deja sonando. */
  pon(ref, seg = 0) {
    const abre = !this.marco; if (abre) this.#abre();
    Object.assign(this, { ref, quiere: true, visto: null, anda: false, arranco: false, acabo: false, dura: 0, vivo: false, v: 1 }); this.pide = { t: 'pon', n: ++this.n, ref, seg: Math.max(0, seg) };
    this.#ordena(abre || !this.lista ? 'abrir' : 'poner', this.pide);
  }
  sigue() { this.quiere = true; this.#ordena('sigue', { t: 'sigue' }); this.#mira(300); }
  para() { if (!this.quiere) return; this.#quieto(this.va); this.quiere = false; this.#ordena('para', { t: 'para' }); }
  /** Parado, salta sin ponerse a sonar. Acabado, YouTube lo vuelve a poner. */
  ir(seg) { if (this.acabo) { this.acabo = false; this.quiere = true; } this.visto = null; this.anda = false; this.#ordena('ir', { t: 'ir', seg: Math.max(0, seg) }); this.#mira(250, 300); }
  /** Una pizca mas deprisa o mas despacio, para alcanzar a los demas sin que se note. */
  ritmo(v) { if (v !== this.v) { this.v = v; this.#di({ t: 'ritmo', v }); } }
  set volumen(v) { this.vol = Math.round(v * 100); this.#di({ t: 'vol', v: this.vol }); }
  /** Fuera del todo: no ocupa memoria ni se ve. */
  quita() { if (!this.marco) return; clearInterval(this.reloj); clearTimeout(this.luego); this.marco.remove(); this.#nada(); this.hueco.hidden = true; this.#pasa('marco'); }
  cerrar() { this.quita(); removeEventListener('message', this.oye); }

  // ---------------------------------------------------------------- por donde va
  /** El segundo que se esta oyendo, o null si todavia no se sabe. */
  get va() { const x = this.visto; return x && x.seg + (this.anda ? (performance.now() - x.en) / 1000 * this.v : 0); }
  #quieto(seg) { this.anda = false; if (seg !== null) this.visto = { seg, en: performance.now() }; }
  /** Que tarda en oirse lo que se mande ahora. */
  adelanto(que) { return this.tarda[que]; }
  /** Lo que se mando ha empezado con tantos segundos de mas o de menos: la proxima vez se le manda mas tarde o mas pronto. */
  aprende(que, dif) { if (que in this.tarda && Math.abs(dif) < 3) this.tarda[que] = Math.min(4, Math.max(0, this.tarda[que] - dif * 0.6)); }

  #abre() {
    const f = this.marco = document.createElement('iframe'); f.allow = 'autoplay; encrypted-media'; f.title = 'Reproductor de YouTube'; f.src = this.url;
    this.hueco.append(f); this.hueco.hidden = false; this.reloj = setInterval(() => this.#vigila(), 1000); this.#pasa('marco');
  }
  #mira(...luego) { this.#di({ t: 'mira', x: performance.now() }); if (!luego.length) return; clearTimeout(this.luego); this.luego = setTimeout(() => this.#mira(...luego.slice(1)), luego[0]); }
  #oye(m) {
    if (m.t === 'hola') { this.hola = true; this.#di({ t: 'vol', v: this.vol }); if (this.pide) this.#di(this.pide); return; }
    if (m.t === 'nollega') return this.#pasa('mala', 'nollega');
    if (m.t === 'lista') { this.lista = true; if (!this.quiere && this.pide.t === 'pon') this.#ordena('para', { t: 'para' }); return this.#pasa('lista'); }
    if (m.n !== this.n) return;                                 // es de la cancion de antes
    if (m.t === 'error') { this.quiere = false; return this.#pasa('mala', m.por); }
    if (m.t === 'mudo') return this.#pasa('mudo');
    if (m.t === 'estado') return this.#cambia(m);
    if (m.t === 'va' && m.e !== undefined) this.#mide(m, (m.x + performance.now()) / 2);
  }
  /** Que la pare o la siga alguien desde el propio video, o con las teclas de musica, tambien vale. Justo despues de una orden, es la orden. */
  #cambia({ e, seg, dura }) {
    const suyo = performance.now() - this.orden > 1200; this.e = e;
    if (e === FIN) { this.#quieto(seg); if (this.quiere) { this.quiere = false; this.acabo = true; this.#pasa('fin'); } }
    else if (e === PAUSA && this.quiere && suyo && !(dura > 0 && seg > dura - 1.5)) { this.#quieto(seg); this.quiere = false; this.#pasa('para'); }
    else if (e === SUENA) { if (!this.quiere) { if (suyo) { this.quiere = true; this.#pasa('sigue'); } else return this.#ordena('para', { t: 'para' }); } this.#mira(150, 400); }
    else if (e === CARGANDO) this.anda = false;
  }
  #mide({ e, seg, dura, vivo }, en) {
    const a = this.visto; this.e = e; this.visto = { seg, en }; if (dura > 0) this.dura = dura; this.vivo = vivo;
    // Sonando de verdad es que avanza: con un anuncio delante dice que suena y se queda quieto.
    if (a && en - a.en > 60) this.anda = e === SUENA && seg - a.seg > (en - a.en) / 2000;
    if (!this.anda) return;
    const que = this.que; this.que = ''; this.parado = 0; this.arranco = this.sono = true; this.#pasa('va', que);          // con lo que se habia mandado, si es la primera vez que se oye desde entonces
  }
  /** Una vez por segundo. Si se queda parada se dice, y musica.js la pone otra vez; al principio puede ser un anuncio, y hay que dejarlo acabar. */
  #vigila() {
    if (!this.quiere) return;
    this.#mira(); if (this.anda) return;
    if (this.e === PAUSA && this.parado >= 3) { this.quiere = false; this.parado = 0; return this.#pasa('para'); }          // la ha parado alguien justo cuando empezaba
    if (++this.parado > Tele.paciencia[!this.lista || this.arranco || this.e === CARGANDO ? 'carga' : 'anuncio']) { this.parado = 0; this.#pasa('atasco'); }
  }
}
