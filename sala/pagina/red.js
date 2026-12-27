// La gente de la sala y las llamadas entre equipos. El servidor solo presenta; la voz va cifrada de equipo a equipo. Si sus redes
// no los dejan conectarse, va por el servidor, igual de cifrada: lo atiende el programa (Paso.cs), y para el navegador es un
// camino mas, el ultimo de la lista. Si aparece otro mejor, se cambia solo.
//
// En cada pareja llama el que llego despues, y la llamada nace con todas sus vias (voz, pantalla, sonido de la pantalla y
// otra vez voz) y con el canal del chat. Compartir la pantalla solo es llenar una via que ya estaba: nunca hay que volver a
// llamar.

/**
 * Las vias de la voz. Quien lleva un rato callado no envia nada, y al volver a hablar lo hace por la otra: los paquetes no dicen
 * cuanto ha durado el hueco, y si es corto y por la misma via, quien escucha lo toma por un retraso y arrastra segundos.
 */
const VOZ = [0, 3];

/** Como se comparte la pantalla. La primera es la que menos le quita al juego de quien comparte. */
export const CALIDAD = {
  fluida: { ancho: 1280, alto: 720, maxFramerate: 30, maxBitrate: 2_500_000 },
  nitida: { ancho: 1920, alto: 1080, maxFramerate: 30, maxBitrate: 5_000_000 },
  rapida: { ancho: 1280, alto: 720, maxFramerate: 60, maxBitrate: 4_500_000 }
};
/** Espera un rato, o menos si vuelve internet. */
const dormir = ms => new Promise(r => { const ya = () => { clearTimeout(t); removeEventListener('online', ya); r(); }, t = setTimeout(ya, ms); addEventListener('online', ya); });

/** De que clase son los caminos que nombra un texto: «host», su propia red; «srflx», por internet; «relay», por el servidor. */
const caminos = t => Array.from(String(t).matchAll(/ typ ([a-z]+)/g), m => m[1]);
/** Cuanto se espera antes de decir que una llamada no hay manera. */
const NO_HAY_MANERA = 30_000;

/** Lo que se espera a que una llamada conecte. Cada vez mas: a un equipo lento no hay que atosigarlo. */
const paciencia = (p, ms) => Math.min(30_000, ms * 1.5 ** p.fallos);

/** La voz aguanta paquetes perdidos y no envia nada en los silencios; el sonido de un juego o de una cancion va en estereo y con mas calidad. */
function afina(sdp) {
  let n = 0;
  return sdp.split(/(?=^m=)/m).map(s => !s.startsWith('m=audio') ? s : s.replace(/^(a=fmtp:\d+ .*useinbandfec=1[^\r\n]*)/m, n++ === 1 ? '$1;stereo=1;sprop-stereo=1;maxaveragebitrate=128000' : '$1;usedtx=1;maxaveragebitrate=40000;stereo=0')).join('');
}

export class Red extends EventTarget {
  /** @param pista la voz ya limpia  @param estado lo que los demas ven de esta persona */
  constructor(direccion, yo, pista, estado) {
    super();
    Object.assign(this, { direccion, yo, pista, estado, calidadPantalla: 'fluida', programa: null, habla: true, via: VOZ[0], mudo: false, sinchat: false, espera: new Map(), gente: new Map(), id: '', ice: [], puente: null, permiso: '', llamadas: 0, pantalla: null, vivo: true, unida: false });
  }
  #avisa(que, dato) { this.dispatchEvent(Object.assign(new Event(que), { dato })); }

  // ---------------------------------------------------------------- servidor
  /** Se mantiene en la sala hasta salir(). Si se corta, vuelve sola; las llamadas que siguen vivas no se cortan. */
  async entrar() {
    for (let intento = 0; this.vivo; intento++) {
      const duro = await this.#conectar();
      if (!this.vivo) return;
      if (duro > 20_000) intento = 0;
      this.unida = false; this.#avisa('cambio');
      await dormir(Math.min(10_000, 500 * 2 ** intento) * (0.7 + Math.random() * 0.6));        // si se cae el servidor, que no vuelvan todos a la vez
    }
  }
  #conectar() {
    return new Promise(fin => {
      const w = this.ws = new WebSocket(this.direccion), desde = performance.now();
      let latido, visto = performance.now();
      w.onopen = () => {
        w.send(JSON.stringify({ t: 'hola', sesion: this.yo.sesion, estado: this.estado }));
        latido = setInterval(() => {
          if (performance.now() - visto > 45_000 || !this.unida) return w.close();   // hay cortes que no avisan, y servidores que abren y no contestan
          if (w.readyState === 1) w.send('ping');
        }, 15_000);
      };
      w.onmessage = e => {
        visto = performance.now();
        if (e.data === 'pong') return;
        const m = JSON.parse(e.data);
        if (m.t === 'fuera') { this.vivo = false; this.#avisa('fuera', m.por); return w.close(); }
        this.#recibe(m);
      };
      w.onclose = () => { clearInterval(latido); fin(performance.now() - desde); };
    });
  }
  #manda(o) { if (this.ws?.readyState === 1) this.ws.send(JSON.stringify(o)); }
  #a(p, d) { this.#manda({ t: 'a', para: p.id, d }); }

  #recibe(m) {
    if (m.t === 'dentro') {
      this.id = m.id; this.ice = m.ice?.length ? m.ice : this.ice; this.unida = true; this.mudo = m.mudo; this.sinchat = m.sinchat; this.nombre = m.sala;
      this.permiso = m.paso ?? ''; this.#avisa('paso');                                     // antes que las llamadas: el programa tiene que ir abriendolo
      this.#manda({ t: 'estado', estado: this.estado });                                    // pudo cambiar mientras se entraba
      for (const o of this.espera.values()) this.#manda(o);                                 // lo que se escribio durante un corte
      this.#avisa('permisos');
      const hay = new Set();
      for (const f of m.gente) { const p = this.#persona(f); hay.add(p.id); if (p.pc?.connectionState !== 'connected') this.#llamar(p); }
      for (const p of [...this.gente.values()]) if (!hay.has(p.id)) this.#quiza(p);
    } else if (m.t === 'entra') this.#persona(m);                                  // llama el, que es quien llega
    else if (m.t === 'sale') { const p = this.gente.get(m.id); if (p) this.#quiza(p, m.ya); return; }
    else if (m.t === 'estado') { const p = this.gente.get(m.id); if (p) { p.estado = m.estado; if (!m.estado.pantalla) p.viendo = false; } }
    else if (m.t === 'permisos') {
      if (m.id === this.id) { this.mudo = m.mudo; if ('sinchat' in m) this.sinchat = m.sinchat; this.#avisa('permisos'); } else { const p = this.gente.get(m.id); if (p) p.mudo = m.mudo; }
    } else if (m.t === 'a') { const p = this.gente.get(m.de); if (p && m.d && typeof m.d === 'object') this.#charla(p, m.d); return; }
    else return this.#avisa('chat', m);                                               // historia, mensajes, fotos
    this.#avisa('cambio');
  }
  /** Algo del chat para el servidor. Con id, se guarda hasta que conteste: si se corta, se vuelve a enviar. */
  pedir(o, id) { if (id) this.espera.set(id, o); this.#manda(o); }

  /** La persona de esa ficha. Si es alguien que vuelve de un corte (mismo codigo) y su llamada sigue viva, se conserva. */
  #persona(f) {
    let p = [...this.gente.values()].find(x => x.codigo === f.codigo);
    if (p) { this.gente.delete(p.id); clearTimeout(p.adios); p.adios = 0; }
    else p = { viendo: false, ve: false, llamo: false, fallos: 0 };
    Object.assign(p, { id: f.id, codigo: f.codigo, nombre: f.nombre, admin: f.admin, mudo: f.mudo, estado: f.estado });
    this.gente.set(p.id, p);
    return p;
  }
  /** Se ha ido, o se le ha cortado el servidor. Mientras su llamada siga viva se le espera mas de lo que puede tardar en volver. */
  #quiza(p, seguro) {
    clearTimeout(p.adios); p.adios = 0;
    const ya = () => { this.#cuelga(p); this.gente.delete(p.id); this.#avisa('seva', p); this.#avisa('cambio'); };
    if (seguro || p.pc?.connectionState !== 'connected') return ya();
    p.adios = setTimeout(ya, 30_000);
  }

  // ---------------------------------------------------------------- llamadas
  // Cada llamada tiene su nombre (k) y cada oferta suya, un numero (n): lo que llegue tarde de otra anterior no estropea la de
  // ahora. Quien insiste es el que llama. Mientras no le contesten repite la misma oferta, sin empezar de nuevo, y asi un
  // equipo ahogado o una conexion mala acaban contestando; si ya le han contestado y no conecta, busca otro camino.
  get #como() { return { iceServers: this.puente && this.permiso ? [...this.ice, this.puente] : this.ice, bundlePolicy: 'max-bundle' }; }
  #abre(p, k, llamo) {
    this.#cuelga(p);
    const pc = p.pc = new RTCPeerConnection(this.#como);
    Object.assign(p, { k, llamo, n: 0, veces: 0, turno: Promise.resolve(), aqui: new Set(), alli: new Set() });                  // cola nueva: al colgar, lo que estuviera a medias ya no acaba nunca
    p.desde ??= performance.now();
    pc.onicecandidate = e => { if (e.candidate) { for (const c of caminos(e.candidate.candidate)) p.aqui.add(c); this.#a(p, { k, c: e.candidate }); } };
    pc.ontrack = e => {
      const via = pc.getTransceivers().indexOf(e.transceiver), s = new MediaStream([e.track]);
      if (VOZ.includes(via)) { (p.oye ??= []).push(e.receiver); if (p.oye.length === VOZ.length) this.#avisa('voz', Object.assign(p, { flujo: new MediaStream(p.oye.map(r => r.track)) })); }
      else if (via === 1) p.video = s;
      else this.#avisa('sonido', Object.assign(p, { otro: s }));
    };
    pc.ondatachannel = e => { if (e.channel.label === 'charla') this.#charlar(p, e.channel); else this.#avisa('archivo', { p, canal: e.channel }); };
    pc.onconnectionstatechange = () => {
      const va = pc.connectionState;
      if (p.adios && va !== 'connected') return this.#quiza(p);                      // no esta en la sala y su llamada tambien se ha ido
      if (va === 'connected') { clearTimeout(p.plazo); p.fallos = 0; p.desde = null; p.atasco = false; this.#porDonde(p, pc); if (this.programa || p.ve) this.#pantallaA(p); }
      else p.desde ??= performance.now();
      if (va === 'failed') this.#insiste(p);
      else if (va === 'disconnected') this.#plazo(p, 3000);                          // a veces vuelve sola
      this.#avisa('cambio');
    };
    this.#plazo(p, 15_000);
  }
  #cuelga(p) {
    clearTimeout(p.plazo); clearTimeout(p.asienta); p.pc?.close();
    p.pc = p.k = p.oye = p.flujo = p.video = p.otro = p.charla = null; p.viendo = p.ve = p.llamo = p.paso = false;
  }
  /** Si la llamada va por el servidor. Puede empezar por el y encontrar enseguida uno directo: se mira cuando lleva un rato sin cambiar. */
  #porDonde(p, pc) {
    const t = pc.getTransceivers()[0]?.sender.transport?.iceTransport;
    if (!t) return;
    const mira = () => {
      if (p.pc !== pc) return;
      const x = t.getSelectedCandidatePair(), si = [x?.local, x?.remote].some(c => c?.type === 'relay');
      if (si !== p.paso) { p.paso = si; if (si) this.#avisa('camino', p); this.#avisa('cambio'); }
    };
    (t.onselectedcandidatepairchange = () => { clearTimeout(p.asienta); p.asienta = setTimeout(mira, 3000); })();
  }
  /** Lo de una llamada, de una cosa en una. Si entretanto se ha colgado, ya no se hace. */
  #cola(p, f) {
    const pc = p.pc;
    p.turno = p.turno.then(() => p.pc === pc && f(pc)).catch(e => { if (this.vivo && p.pc === pc) console.warn('llamada con ' + p.nombre, e); });
  }
  /** Si para entonces no hay conexion, otro intento. */
  #plazo(p, ms) { clearTimeout(p.plazo); p.plazo = setTimeout(() => this.#insiste(p), ms); }
  #insiste(p, pedido) {
    if (!p.pc || !this.gente.has(p.id)) return;
    if (p.pc.signalingState === 'closed') return this.#llamar(p);
    const va = p.pc.connectionState === 'connected', sinOir = p.pc.signalingState === 'have-local-offer';
    if (va && !pedido) return;
    if (!va && !p.atasco && performance.now() - p.desde > NO_HAY_MANERA) { p.atasco = true; this.#avisa('camino', p); this.#avisa('cambio'); }
    if (p.llamo && sinOir && ++p.veces < 10) { this.#plazo(p, 4000); return this.#a(p, { k: p.k, n: p.n, s: p.pc.localDescription }); }
    p.fallos = va ? 1 : p.fallos + 1;
    if (!p.llamo) { this.#plazo(p, paciencia(p, 15_000)); return this.#a(p, { k: p.k, repara: 1 }); }
    if (sinOir || p.fallos % 4 === 0) return this.#llamar(p);                        // no hay manera: se cuelga y se llama de nuevo
    this.#plazo(p, 15_000);
    this.#cola(p, pc => this.#oferta(p, pc, true));
  }
  #charlar(p, c) {
    p.charla = c;
    c.onmessage = e => { try { this.#avisa('dicho', { p, m: JSON.parse(e.data) }); } catch (x) { console.warn('chat de ' + p.nombre, x); } };
    c.onopen = () => this.#avisa('charla', p);
  }
  #llamar(p) {
    this.#abre(p, this.id + ' ' + ++this.llamadas, true);
    const pc = p.pc;
    this.#charlar(p, pc.createDataChannel('charla'));
    const voz = { direction: 'sendrecv', sendEncodings: [{ networkPriority: 'high', priority: 'high' }] };
    pc.addTransceiver('audio', voz);
    pc.addTransceiver('video', { direction: 'sendrecv' });
    pc.addTransceiver('audio', { direction: 'sendrecv' });
    pc.addTransceiver('audio', voz);
    this.#prefiere(pc); this.#voz(p);
    this.#cola(p, () => this.#oferta(p, pc));
  }
  async #oferta(p, pc, reinicio = false) {
    if (reinicio) pc.setConfiguration(this.#como);
    await pc.setLocalDescription(await pc.createOffer({ iceRestart: reinicio }));
    p.veces = 0; this.#a(p, { k: p.k, n: ++p.n, s: pc.localDescription }); this.#plazo(p, 4000);
  }
  async #contesta(p, pc, { n, s }) {
    if (n > p.n) {                                                                   // si es la misma, es que no le llego la respuesta: se repite
      await pc.setRemoteDescription({ type: 'offer', sdp: afina(s.sdp) });
      if (!p.n) {
        for (const t of pc.getTransceivers()) t.direction = 'sendrecv';
        this.#prefiere(pc); this.#voz(p);
      }
      await pc.setLocalDescription(); p.n = n;
      if (pc.connectionState !== 'connected') this.#plazo(p, paciencia(p, 15_000));
    }
    this.#a(p, { k: p.k, n: p.n, s: pc.localDescription });
  }
  /** Si hay algo que decir o se lleva un rato callado (lo decide puerta.js). Callado, ningun codificador trabaja. */
  hablar(si) {
    if (si === this.habla) return;
    this.habla = si; if (si) this.via = VOZ.find(v => v !== this.via);
    for (const p of this.gente.values()) this.#voz(p);
  }
  #voz(p) { const v = p.pc?.getTransceivers(); for (const n of VOZ) v?.[n]?.sender.replaceTrack(this.habla && n === this.via ? this.pista : null).catch(() => { /* se ha colgado mientras tanto */ }); }
  /** Video por hardware si se puede: es lo que menos le quita al juego. */
  #prefiere(pc) {
    const c = RTCRtpSender.getCapabilities('video')?.codecs ?? [], peso = x => /h264/i.test(x.mimeType) ? 0 : /vp8|rtx|red|ulpfec/i.test(x.mimeType) ? 1 : 2;
    try { pc.getTransceivers()[1].setCodecPreferences([...c].sort((a, b) => peso(a) - peso(b))); } catch { /* lo que haya */ }
  }
  /** Lo que dice el otro equipo sobre la llamada. */
  #charla(p, d) {
    if ('ver' in d) { p.ve = !!d.ver; return this.#pantallaA(p); }
    const llama = d.s?.type === 'offer';
    if (p.pc?.signalingState === 'closed') this.#cuelga(p);                          // una llamada muerta es como si no estuviera
    if (d.k !== p.k) {
      if (d.repara) { if (!p.llamo) this.#llamar(p); return; }                       // cree que llamo este, y no: pues que llame
      if (!llama) return;                                                            // de una llamada anterior
      if (d.n > 1) return this.#a(p, { k: d.k, otra: 1 });                           // quiere arreglar una que aqui ya no existe
      if (p.llamo && p.pc.signalingState === 'have-local-offer' && this.id > p.id) return;      // se llaman los dos a la vez: vale la de este
      this.#abre(p, d.k, false);
    }
    for (const c of caminos(d.c?.candidate ?? d.s?.sdp)) p.alli.add(c);
    if (llama) this.#cola(p, pc => this.#contesta(p, pc, d));
    else if (d.s) this.#cola(p, async pc => { if (d.n === p.n && pc.signalingState === 'have-local-offer') { await pc.setRemoteDescription({ type: 'answer', sdp: afina(d.s.sdp) }); if (pc.connectionState !== 'connected') this.#plazo(p, paciencia(p, 8000)); } });
    else if (d.c) this.#cola(p, pc => pc.addIceCandidate(d.c).catch(() => { /* de un intento anterior */ }));
    else if (d.repara) this.#insiste(p, true);
    else if (d.otra && p.llamo) this.#llamar(p);
  }

  // ---------------------------------------------------------------- pantalla
  /** Solo se envia a quien la esta mirando: si nadie mira, no gasta nada. */
  async compartir(flujo) {
    this.pantalla = flujo;
    this.decir({ pantalla: !!flujo });
    await Promise.all([...this.gente.values()].map(p => { if (!flujo) p.ve = false; return this.#pantallaA(p); }));
  }
  async #pantallaA(p) {
    if (!p.pc || p.pc.connectionState === 'closed') return;
    const v = p.pc.getTransceivers();
    if (v.length < 3) return;
    const f = p.ve ? this.pantalla : null;
    try {
      await v[1].sender.replaceTrack(f?.getVideoTracks()[0] ?? null);
      await v[2].sender.replaceTrack((this.programa ?? f)?.getAudioTracks()[0] ?? null);
    } catch { return; }                                         // se ha colgado mientras tanto
    if (f) {
      const q = v[1].sender.getParameters();
      if (q.encodings?.length) { const { maxBitrate, maxFramerate } = CALIDAD[this.calidadPantalla]; Object.assign(q.encodings[0], { maxBitrate, maxFramerate }); q.degradationPreference = 'maintain-framerate'; await v[1].sender.setParameters(q).catch(() => {}); }
    }
  }
  /** El sonido de un programa (Spotify, YouTube...): a diferencia de la pantalla, va a todos sin que lo pidan. */
  async sonar(flujo) {
    this.programa = flujo; this.decir({ musica: !!flujo });
    await Promise.all([...this.gente.values()].map(p => this.#pantallaA(p)));
  }
  mirar(p, si) { p.viendo = si; this.#a(p, { ver: si }); this.#avisa('cambio'); }

  // ---------------------------------------------------------------- resto
  decir(cambio) { Object.assign(this.estado, cambio); this.#manda({ t: 'estado', estado: this.estado }); }

  /** Como va la llamada con alguien: retraso en ms y paquetes de voz perdidos, en %. */
  async calidad(p) {
    if (!p.pc) return null;
    const r = { ms: 0, pierde: 0 }, antes = p.cuenta ?? { l: 0, r: 0 }, ya = p.cuenta = { l: 0, r: 0 }, l = await p.pc.getStats();
    for (const s of l.values()) {
      if (s.type === 'transport') r.ms = (l.get(s.selectedCandidatePairId)?.currentRoundTripTime ?? 0) * 1000;
      if (s.type === 'inbound-rtp' && VOZ.includes(+s.mid)) { ya.l += s.packetsLost; ya.r += s.packetsReceived; }
    }
    const no = ya.l - antes.l, n = ya.r - antes.r + no;
    if (n > 0) r.pierde = Math.max(0, 100 * no / n);
    return r;
  }

  salir() {
    this.vivo = false; this.#manda({ t: 'adios' });
    for (const p of this.gente.values()) this.#cuelga(p);
    this.gente.clear(); this.ws?.close(1000);
  }
}
