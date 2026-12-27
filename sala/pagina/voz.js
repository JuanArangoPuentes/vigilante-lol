// El microfono: que aparato se usa, la limpieza del ruido y silenciarse.
import { elegir } from './aparatos.js';

/** Las veces que se insiste, cada una esperando el doble que la anterior (minuto y medio en total). Despues, hasta que cambie algo. */
const INTENTOS = 5;
const micros = lista => lista.filter(d => d.kind === 'audioinput').length;

export class Voz extends EventTarget {
  constructor({ fijos = {}, limpieza = 'alta', volumen = 1, conTecla = false } = {}) {
    super();
    Object.assign(this, { fijos, limpieza, volumen, conTecla, encendido: true, bajo: false, envia: true, hay: true, dormida: false, sola: false, suelto: false, cerrada: false, quedan: INTENTOS, rato: 12_000 });
    this.micro = this.sonido = this.fallo = null; this.puesto = false; this.oido = ''; this.turno = Promise.resolve();
  }

  async abrir() {
    // Sin salida de sonido, porque de aqui no suena nada: solo se prepara lo que se envia. Atado a unos audifonos, al
    // desenchufarlos se para del todo, y los demas dejan de oir a esta persona. De diez en diez milesimas y no de dos en dos: gasta
    // menos, sin retrasar nada (si el navegador es antiguo, no hace caso).
    this.ctx = new AudioContext({ sampleRate: 48000, latencyHint: 'interactive', renderSizeHint: 480, sinkId: { type: 'none' } });
    await this.ctx.audioWorklet.addModule('puerta.js');
    if (this.cerrada) return;
    this.graves = new BiquadFilterNode(this.ctx, { type: 'highpass', frequency: 90 });      // golpes en la mesa y zumbidos
    this.puerta = new AudioWorkletNode(this.ctx, 'puerta', { numberOfInputs: 1, numberOfOutputs: 1, outputChannelCount: [1], channelCount: 1, channelCountMode: 'explicit', processorOptions: { activa: this.limpieza === 'alta' } });
    this.puerta.port.onmessage = ({ data: m }) => {
      if (m.nivel != null) { this.nivel = m.nivel; this.dispatchEvent(new Event('nivel')); }
      else if (m.bajo != null) { this.bajo = m.bajo; this.dispatchEvent(new Event('bajo')); }
      else if (m.envia != null) { this.hay = m.envia; this.#manda(); }
      else { this.hablando = m.abierta; this.dispatchEvent(new Event('hablando')); }
    };
    this.puerta.port.postMessage({ tecla: this.conTecla ? false : null });
    this.ganancia = new GainNode(this.ctx, { gain: this.volumen });
    this.destino = new MediaStreamAudioDestinationNode(this.ctx, { channelCount: 1 });
    this.graves.connect(this.puerta).connect(this.ganancia).connect(this.destino);
    await this.ctx.resume();
    await this.revisar();
    if (this.cerrada) return;
    this.alCambiar = () => { clearTimeout(this.espera); this.espera = setTimeout(() => this.revisar(), 700); };      // al enchufar, Windows avisa varias veces
    navigator.mediaDevices.addEventListener('devicechange', this.alCambiar);
  }

  /** La voz ya limpia: esta es la que se envia, y no cambia aunque cambie el microfono. */
  get pista() { return this.destino.stream.getAudioTracks()[0]; }
  get #vivo() { return this.flujo?.getAudioTracks()[0]?.readyState === 'live'; }

  /** Mira que hay enchufado y se pasa a lo mejor. */
  revisar() { this.quedan = INTENTOS; return this.#mira(); }

  /** De uno en uno: puede llegar otro aviso mientras se cambia. Si el que toca no se deja abrir, se vuelve a probar en un rato. */
  #mira(malo) {
    return this.turno = this.turno.then(() => this.#revisar(malo)).catch(e => { this.fallo = e; this.pendiente = !/^Not(Allowed|Found)Error$/.test(e.name); }).then(() => {
      clearTimeout(this.otra);
      if (this.cerrada) return;
      if (this.fallo?.name === 'NotFoundError') this.#aguarda(this.habia); else if (this.pendiente && this.quedan > 0) this.otra = setTimeout(() => this.#mira(), 3000 * 2 ** (INTENTOS - this.quedan--));
      this.dispatchEvent(new Event('cambio'));
    });
  }

  /** Sin ningun microfono aun no hay permiso, y sin el, el navegador no avisa de que se ha enchufado uno: se mira de vez en cuando. */
  #aguarda(habia) {
    const yo = this.otra = setTimeout(async () => {
      const hay = micros(await navigator.mediaDevices.enumerateDevices().catch(() => []));
      if (this.cerrada || this.otra !== yo) return;
      if (hay > habia) this.revisar(); else this.#aguarda(hay);
    }, 5000);
  }

  /** @param malo el que se acaba de cortar nada mas abrirlo: esta vez no cuenta */
  async #revisar(malo) {
    this.pendiente = false;
    if (this.cerrada) return;
    let lista = await navigator.mediaDevices.enumerateDevices(); this.habia = micros(lista);
    if (!lista.some(d => d.label)) {                            // hasta que no hay permiso, los aparatos no tienen nombre
      const p = await navigator.mediaDevices.getUserMedia({ audio: true });
      for (const t of p.getTracks()) t.stop();
      lista = await navigator.mediaDevices.enumerateDevices();
    }
    if (this.cerrada) return;
    this.lista = lista;
    // Del mejor al peor hasta que uno se abra: el de los audifonos puede tenerlo otro programa, o estar aun arrancando. El
    // que se usaba no se suelta hasta tener otro, asi que mientras siga vivo se sigue hablando por el.
    let l = lista.filter(d => d.kind !== 'audioinput' || d.deviceId !== malo), fallo = malo ? new DOMException('se corta nada más abrirlo', 'AbortError') : null, e;
    for (;;) {
      e = elegir(l, this.fijos);
      const d = e.micro, ya = this.#vivo && d?.deviceId === this.micro?.deviceId;
      if (!d || this.suelto || (ya && !this.rehacer)) break;     // suelto: se sabe cual se usara, y basta
      try { await this.#usar(d); break; } catch (x) { if (x.name === 'NotAllowedError') throw x; fallo ??= x; if (ya) break; l = l.filter(o => o !== d); }
    }
    if (this.cerrada) return;
    if (!e.micro) this.#soltar();
    this.micro = e.micro; this.puesto = e.puesto; this.pendiente = !!fallo;
    this.fallo = e.micro ? null : fallo ?? new DOMException('no hay ninguno', 'NotFoundError');
    if (e.sonido?.deviceId !== this.sonido?.deviceId) { this.sonido = e.sonido; this.dispatchEvent(new Event('sonido')); }
  }

  async #usar(d) {
    const flujo = await navigator.mediaDevices.getUserMedia({
      audio: { deviceId: { exact: d.deviceId }, channelCount: 1, echoCancellation: true, noiseSuppression: this.limpieza !== 'nada', autoGainControl: false }
    });
    if (this.cerrada || this.suelto) { for (const t of flujo.getTracks()) t.stop(); return; }         // mientras se abria se ha salido de la sala, o se han ido los demas
    this.#soltar();                                             // no queda abierto ningun microfono que no se use
    this.flujo = flujo; this.rehacer = false;
    this.fuente = new MediaStreamAudioSourceNode(this.ctx, { mediaStream: flujo });
    const cual = d.deviceId + this.limpieza; if (cual !== this.oido) this.puerta.port.postMessage({ otro: true }); this.oido = cual;          // si es el de antes, ya sabe como suena esta voz
    this.fuente.connect(this.graves);
    const pista = flujo.getAudioTracks()[0], desde = performance.now();
    pista.enabled = this.encendido;
    pista.onended = () => { const pronto = performance.now() - desde < 5000; if (!pronto) this.quedan = INTENTOS; this.#mira(pronto ? d.deviceId : undefined); };      // lo han desenchufado
  }

  #soltar() {
    this.fuente?.disconnect();
    for (const t of this.flujo?.getTracks() ?? []) { t.onended = null; t.stop(); }
    this.fuente = this.flujo = null;
  }

  silenciar(si) {
    this.encendido = !si;
    for (const t of this.flujo?.getAudioTracks() ?? []) t.enabled = !si;
    this.#descansa();
  }
  /** Por el mismo motor pasa el sonido de un programa que se comparte con la sala: mientras tanto no para, aunque el microfono este silenciado. */
  prestar(si) { this.prestado = si; this.#descansa(); }
  /** No hay nadie mas en la sala: lo que se diga no lo oye nadie. */
  aSolas(si) { if (si !== this.sola) { this.sola = si; this.#descansa(); } }
  /**
   * Silenciado un buen rato no se envia nada, diga lo que diga la puerta (sin la supresion alta esta siempre abierta), ni hace falta el motor de
   * sonido: al volver arranca antes de que de tiempo a decir nada. Y sin nadie mas en la sala sobra tambien el microfono, que con su limpieza es
   * lo que mas gasta: se suelta, y se abre otra vez en cuanto entra alguien, mientras todavia se esta conectando.
   */
  #descansa() {
    clearTimeout(this.siesta); if (this.cerrada) return;
    const nadie = this.sola && !this.midiendo, para = nadie || !this.encendido, duerme = si => { this.dormida = si; this.#manda(); };
    if (!nadie && this.suelto) { this.suelto = false; this.revisar(); }
    if (!para) duerme(false);
    else this.siesta = setTimeout(() => {
      duerme(true); if (!this.prestado) this.ctx?.suspend();
      if (nadie && !this.suelto) { this.suelto = true; this.#soltar(); if (this.hablando) { this.hablando = false; this.dispatchEvent(new Event('hablando')); } this.dispatchEvent(new Event('cambio')); }
    }, this.rato);
    if ((!para || this.prestado) && this.ctx?.state === 'suspended') this.ctx.resume();
  }
  /** Si hay que enviar: lo que dice la puerta, salvo que se lleve un buen rato silenciado. */
  #manda() { const si = this.hay && !this.dormida; if (si !== this.envia) { this.envia = si; this.dispatchEvent(new Event('envia')); } }

  /** Cuanto se le sube o se le baja la voz a esta persona antes de enviarla. */
  subir(cuanto) { this.volumen = cuanto; this.ganancia.gain.setTargetAtTime(cuanto, this.ctx.currentTime, 0.02); }
  /** Hablar solo con una tecla, o sin ella. */
  usarTecla(si) { this.conTecla = si; clearTimeout(this.suelta); this.puerta.port.postMessage({ tecla: si ? false : null }); }
  /** La tecla baja o sube. Al soltarla se espera un cuarto de segundo, para no cortar la ultima silaba. */
  pulsar(si) {
    if (!this.conTecla || this.cerrada) return;
    clearTimeout(this.suelta);
    if (si) this.puerta.port.postMessage({ tecla: true }); else this.suelta = setTimeout(() => this.puerta.port.postMessage({ tecla: false }), 250);
  }
  medir(si) { this.midiendo = si; this.puerta.port.postMessage({ medir: si ? 1 : 0 }); this.#descansa(); }          // con la configuracion delante se prueba el microfono, haya alguien o no

  /** El navegador solo cambia la limpieza abriendo el microfono otra vez. */
  limpiar(como) { this.limpieza = como; this.puerta.port.postMessage({ activa: como === 'alta' }); this.rehacer = true; return this.revisar(); }

  /** Se acabo: ni un aparato nuevo ni un aviso que venga de camino vuelven a abrir el microfono. */
  cerrar() {
    if (this.cerrada) return;
    this.cerrada = true; for (const t of [this.espera, this.otra, this.suelta, this.siesta]) clearTimeout(t);
    navigator.mediaDevices.removeEventListener('devicechange', this.alCambiar);
    this.#soltar(); this.ctx?.close();
  }
}
