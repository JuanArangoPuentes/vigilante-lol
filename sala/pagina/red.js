// La gente de la sala y las llamadas entre equipos. El servidor solo presenta; la voz va cifrada de equipo a equipo.
//
// En cada pareja llama siempre el mismo, el que llego despues, y la llamada nace con sus tres vias (voz, pantalla y
// sonido de la pantalla) y con el canal del chat. Compartir la pantalla solo es llenar una via que ya estaba: nunca hay
// que volver a llamar.

/** Como se comparte la pantalla. La primera es la que menos le quita al juego de quien comparte. */
export const CALIDAD = {
  fluida: { ancho: 1280, alto: 720, maxFramerate: 30, maxBitrate: 2_500_000 },
  nitida: { ancho: 1920, alto: 1080, maxFramerate: 30, maxBitrate: 5_000_000 },
  rapida: { ancho: 1280, alto: 720, maxFramerate: 60, maxBitrate: 4_500_000 }
};
const dormir = ms => new Promise(r => setTimeout(r, ms));

/** El nombre de la sala sale de la clave y no se puede deshacer: ni el servidor sabe cual es la clave. */
export async function sala(clave) {
  const t = new TextEncoder(), k = await crypto.subtle.importKey('raw', t.encode(clave.trim().toLowerCase().replace(/\s+/g, ' ')), 'PBKDF2', false, ['deriveBits']);
  const b = await crypto.subtle.deriveBits({ name: 'PBKDF2', hash: 'SHA-256', salt: t.encode('panas-sala-1'), iterations: 200_000 }, k, 256);
  return Array.from(new Uint8Array(b), x => x.toString(16).padStart(2, '0')).join('');
}

/** La voz aguanta paquetes perdidos y no envia nada en los silencios; el sonido de un juego o de una cancion va en estereo y con mas calidad. */
function afina(sdp) {
  let n = 0;
  return sdp.split(/(?=^m=)/m).map(s => !s.startsWith('m=audio') ? s : s.replace(/^(a=fmtp:\d+ .*useinbandfec=1[^\r\n]*)/m, n++ ? '$1;stereo=1;sprop-stereo=1;maxaveragebitrate=128000' : '$1;usedtx=1;maxaveragebitrate=40000;stereo=0')).join('');
}

export class Red extends EventTarget {
  /** @param pista la voz ya limpia  @param estado lo que los demas ven de esta persona */
  constructor(direccion, yo, pista, estado) {
    super();
    Object.assign(this, { direccion, yo, pista, estado, calidadPantalla: 'fluida', programa: null, gente: new Map(), id: '', ice: [], pantalla: null, vivo: true, unida: false });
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
        w.send(JSON.stringify({ t: 'hola', nombre: this.yo.nombre, secreto: this.yo.secreto, estado: this.estado }));
        latido = setInterval(() => {
          if (performance.now() - visto > 45_000) return w.close();                  // hay cortes que no avisan
          w.send('ping');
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
      this.id = m.id; this.ice = m.ice?.length ? m.ice : this.ice; this.unida = true;
      const hay = new Set();
      for (const f of m.gente) { const p = this.#persona(f); hay.add(p.id); if (!p.pc) this.#llamar(p); }
      for (const p of [...this.gente.values()]) if (!hay.has(p.id)) this.#quiza(p);
    } else if (m.t === 'entra') this.#persona(m);                                  // llama el, que es quien llega
    else if (m.t === 'sale') { const p = this.gente.get(m.id); if (p) this.#quiza(p, m.ya); return; }
    else if (m.t === 'estado') { const p = this.gente.get(m.id); if (p) { p.estado = m.estado; if (!m.estado.pantalla) p.viendo = false; } }
    else if (m.t === 'a') { const p = this.gente.get(m.de); if (p) p.turno = p.turno.then(() => this.#charla(p, m.d)).catch(e => console.warn('llamada con ' + p.nombre, e)); return; }
    this.#avisa('cambio');
  }

  /** La persona de esa ficha. Si es alguien que vuelve de un corte (mismo codigo) y su llamada sigue viva, se conserva. */
  #persona(f) {
    let p = [...this.gente.values()].find(x => x.codigo === f.codigo);
    if (p) { this.gente.delete(p.id); clearTimeout(p.adios); p.adios = 0; if (p.pc && !['connected', 'connecting', 'new'].includes(p.pc.connectionState)) this.#cuelga(p); }
    else p = { turno: Promise.resolve(), viendo: false, ve: false };
    Object.assign(p, { id: f.id, codigo: f.codigo, nombre: f.nombre, estado: f.estado });
    this.gente.set(p.id, p);
    return p;
  }
  /** Se ha ido, o se le ha cortado el servidor: unos segundos de margen antes de colgar. */
  #quiza(p, seguro) {
    clearTimeout(p.adios); p.adios = 0;
    const ya = () => { this.#cuelga(p); this.gente.delete(p.id); this.#avisa('seva', p); this.#avisa('cambio'); };
    if (seguro || p.pc?.connectionState !== 'connected') return ya();
    p.adios = setTimeout(ya, 12_000);
  }

  // ---------------------------------------------------------------- llamadas
  #abre(p) {
    this.#cuelga(p);
    const pc = p.pc = new RTCPeerConnection({ iceServers: this.ice, bundlePolicy: 'max-bundle' });
    pc.onicecandidate = e => { if (e.candidate) this.#a(p, { c: e.candidate }); };
    pc.ontrack = e => {
      const via = pc.getTransceivers().indexOf(e.transceiver), s = new MediaStream([e.track]);
      if (via === 0) { p.oye = e.receiver; this.#avisa('voz', Object.assign(p, { flujo: s })); }
      else if (via === 1) p.video = s;
      else this.#avisa('sonido', Object.assign(p, { otro: s }));
    };
    pc.ondatachannel = e => { if (e.channel.label === 'charla') this.#charlar(p, e.channel); else this.#avisa('archivo', { p, canal: e.channel }); };
    pc.onconnectionstatechange = () => {
      clearTimeout(p.plazo);
      if (pc.connectionState === 'connected') { p.fallos = 0; if (this.programa) this.#pantallaA(p); }
      if (pc.connectionState === 'failed') this.#repara(p);
      else if (pc.connectionState === 'disconnected') p.plazo = setTimeout(() => this.#repara(p), 3000);      // a veces vuelve sola
      else if (pc.connectionState === 'closed' && p.adios) return;
      this.#avisa('cambio');
    };
    return pc;
  }
  #cuelga(p) {
    clearTimeout(p.plazo); p.pc?.close();
    p.pc = p.oye = p.flujo = p.video = p.otro = p.charla = null; p.viendo = p.ve = p.llamo = false;
  }
  #charlar(p, c) {
    p.charla = c;
    c.onmessage = e => { try { this.#avisa('dicho', { p, m: JSON.parse(e.data) }); } catch (x) { console.warn('chat de ' + p.nombre, x); } };
    c.onopen = () => this.#avisa('charla', p);
  }
  async #llamar(p) {
    const pc = this.#abre(p); p.llamo = true;
    this.#charlar(p, pc.createDataChannel('charla'));
    pc.addTransceiver(this.pista, { direction: 'sendrecv', sendEncodings: [{ networkPriority: 'high', priority: 'high' }] });
    pc.addTransceiver('video', { direction: 'sendrecv' });
    pc.addTransceiver('audio', { direction: 'sendrecv' });
    this.#prefiere(pc);
    await this.#oferta(p);
  }
  async #oferta(p, reinicio = false) {
    await p.pc.setLocalDescription(await p.pc.createOffer({ iceRestart: reinicio }));
    this.#a(p, { s: p.pc.localDescription, nueva: !reinicio });
  }
  /** Video por hardware si se puede: es lo que menos le quita al juego. */
  #prefiere(pc) {
    const c = RTCRtpSender.getCapabilities('video')?.codecs ?? [], peso = x => /h264/i.test(x.mimeType) ? 0 : /vp8|rtx|red|ulpfec/i.test(x.mimeType) ? 1 : 2;
    try { pc.getTransceivers()[1].setCodecPreferences([...c].sort((a, b) => peso(a) - peso(b))); } catch { /* lo que haya */ }
  }
  async #charla(p, d) {
    const viva = p.pc && p.pc.signalingState !== 'closed';
    if (d.s) {
      if (d.s.type === 'offer') {
        if (!d.nueva && !viva) return this.#a(p, { otra: 1 });                      // quiere arreglar una llamada que aqui ya no existe
        const nueva = d.nueva, pc = nueva ? this.#abre(p) : p.pc;
        await pc.setRemoteDescription({ type: 'offer', sdp: afina(d.s.sdp) });
        const v = pc.getTransceivers();
        if (nueva) {
          for (const t of v) t.direction = 'sendrecv';
          await v[0].sender.replaceTrack(this.pista);
          this.#prefiere(pc);
        }
        await pc.setLocalDescription();
        this.#a(p, { s: pc.localDescription });
      } else if (p.pc?.signalingState === 'have-local-offer') await p.pc.setRemoteDescription({ type: 'answer', sdp: afina(d.s.sdp) });
    } else if (d.c && viva) { try { await p.pc?.addIceCandidate(d.c); } catch { /* de una llamada anterior */ } }
    else if (d.repara) await (viva ? this.#repara(p) : this.#llamar(p));
    else if (d.otra) await this.#llamar(p);
    else if ('ver' in d) { p.ve = !!d.ver; await this.#pantallaA(p); }
  }
  /** La llamada se ha caido (cambio de red, wifi que falla): busca otro camino sin colgar. */
  async #repara(p) {
    if (!p.pc || p.pc.connectionState === 'connected' || !this.gente.has(p.id)) return;
    clearTimeout(p.plazo); p.plazo = setTimeout(() => this.#repara(p), 8000);
    p.fallos = (p.fallos ?? 0) + 1;
    if (p.fallos > 3) { p.fallos = 0; return this.#llamar(p); }                    // no hay manera: se cuelga y se llama de nuevo
    if (!p.llamo) return this.#a(p, { repara: 1 });
    try { p.pc.setConfiguration({ iceServers: this.ice, bundlePolicy: 'max-bundle' }); await this.#oferta(p, true); } catch (e) { console.warn(e); await this.#llamar(p); }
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
    const r = { ms: 0, pierde: 0, directa: true };
    for (const s of (await p.pc.getStats()).values()) {
      if (s.type === 'candidate-pair' && s.nominated && s.state === 'succeeded') r.ms = (s.currentRoundTripTime ?? 0) * 1000;
      if (s.type === 'local-candidate' && s.candidateType === 'relay') r.relevo = true;
      if (s.type === 'inbound-rtp' && s.kind === 'audio' && s.mid === '0') {
        const a = p.cuenta ?? { l: 0, r: 0 }, l = s.packetsLost - a.l, n = s.packetsReceived - a.r + l;
        p.cuenta = { l: s.packetsLost, r: s.packetsReceived };
        r.pierde = n > 0 ? Math.max(0, 100 * l / n) : 0;
      }
    }
    return r;
  }

  salir() {
    this.vivo = false; this.#manda({ t: 'adios' });
    for (const p of this.gente.values()) this.#cuelga(p);
    this.gente.clear(); this.ws?.close(1000);
  }
}
