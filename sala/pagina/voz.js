// El microfono: que aparato se usa, la limpieza del ruido y silenciarse.
import { elegir } from './aparatos.js';

export class Voz extends EventTarget {
  constructor({ fijos = {}, limpieza = 'alta', volumen = 1, conTecla = false } = {}) {
    super();
    Object.assign(this, { fijos, limpieza, volumen, conTecla, encendido: true });
    this.micro = this.sonido = null; this.puesto = false; this.turno = Promise.resolve();
  }

  async abrir() {
    this.ctx = new AudioContext({ sampleRate: 48000, latencyHint: 'interactive' });
    await this.ctx.audioWorklet.addModule('puerta.js');
    this.graves = new BiquadFilterNode(this.ctx, { type: 'highpass', frequency: 90 });      // golpes en la mesa y zumbidos
    this.puerta = new AudioWorkletNode(this.ctx, 'puerta', { numberOfInputs: 1, numberOfOutputs: 1, outputChannelCount: [1], channelCount: 1, channelCountMode: 'explicit', processorOptions: { activa: this.limpieza === 'alta' } });
    this.puerta.port.onmessage = ({ data: m }) => {
      if (m.nivel != null) { this.nivel = m.nivel; this.dispatchEvent(new Event('nivel')); }
      else { this.hablando = m.abierta; this.dispatchEvent(new Event('hablando')); }
    };
    this.puerta.port.postMessage({ tecla: this.conTecla ? false : null });
    this.ganancia = new GainNode(this.ctx, { gain: this.volumen });
    this.destino = new MediaStreamAudioDestinationNode(this.ctx, { channelCount: 1 });
    this.graves.connect(this.puerta).connect(this.ganancia).connect(this.destino);
    await this.ctx.resume();
    await this.revisar();
    let espera;
    navigator.mediaDevices.addEventListener('devicechange', () => { clearTimeout(espera); espera = setTimeout(() => this.revisar(), 700); });      // al enchufar, Windows avisa varias veces
  }

  /** La voz ya limpia: esta es la que se envia, y no cambia aunque cambie el microfono. */
  get pista() { return this.destino.stream.getAudioTracks()[0]; }

  /** Mira que hay enchufado y se pasa a lo mejor. De uno en uno: puede llegar otro aviso mientras se cambia. */
  revisar() { return this.turno = this.turno.then(() => this.#revisar()).catch(e => { this.fallo = e; this.dispatchEvent(new Event('cambio')); }); }

  async #revisar() {
    let lista = await navigator.mediaDevices.enumerateDevices();
    if (!lista.some(d => d.label)) {                            // hasta que no hay permiso, los aparatos no tienen nombre
      const p = await navigator.mediaDevices.getUserMedia({ audio: true });
      for (const t of p.getTracks()) t.stop();
      lista = await navigator.mediaDevices.enumerateDevices();
    }
    this.lista = lista;
    const e = elegir(lista, this.fijos), vivo = this.flujo?.getAudioTracks()[0]?.readyState === 'live';
    if (e.micro && (!vivo || e.micro.deviceId !== this.micro?.deviceId)) await this.#usar(e.micro);
    if (!e.micro) this.#soltar();
    this.micro = e.micro; this.puesto = e.puesto; this.fallo = null;
    if (e.sonido?.deviceId !== this.sonido?.deviceId) { this.sonido = e.sonido; this.dispatchEvent(new Event('sonido')); }
    this.dispatchEvent(new Event('cambio'));
  }

  async #usar(d) {
    const flujo = await navigator.mediaDevices.getUserMedia({
      audio: { deviceId: { exact: d.deviceId }, channelCount: 1, echoCancellation: true, noiseSuppression: this.limpieza !== 'nada', autoGainControl: false }
    });
    this.#soltar();                                             // no queda abierto ningun microfono que no se use
    this.flujo = flujo;
    this.fuente = new MediaStreamAudioSourceNode(this.ctx, { mediaStream: flujo });
    this.puerta.port.postMessage({ otro: true });
    this.fuente.connect(this.graves);
    const pista = flujo.getAudioTracks()[0];
    pista.enabled = this.encendido;
    pista.onended = () => this.revisar();                       // lo han desenchufado
  }

  #soltar() {
    this.fuente?.disconnect();
    for (const t of this.flujo?.getTracks() ?? []) { t.onended = null; t.stop(); }
    this.fuente = this.flujo = null;
  }

  silenciar(si) {
    this.encendido = !si;
    for (const t of this.flujo?.getAudioTracks() ?? []) t.enabled = !si;
  }

  /** Cuanto se le sube o se le baja la voz a esta persona antes de enviarla. */
  subir(cuanto) { this.volumen = cuanto; this.ganancia.gain.setTargetAtTime(cuanto, this.ctx.currentTime, 0.02); }
  /** Hablar solo con una tecla, o sin ella. */
  usarTecla(si) { this.conTecla = si; clearTimeout(this.suelta); this.puerta.port.postMessage({ tecla: si ? false : null }); }
  /** La tecla baja o sube. Al soltarla se espera un cuarto de segundo, para no cortar la ultima silaba. */
  pulsar(si) {
    if (!this.conTecla) return;
    clearTimeout(this.suelta);
    if (si) this.puerta.port.postMessage({ tecla: true }); else this.suelta = setTimeout(() => this.puerta.port.postMessage({ tecla: false }), 250);
  }
  medir(si) { this.puerta.port.postMessage({ medir: si ? 1 : 0 }); }

  async limpiar(como) {
    this.limpieza = como; this.puerta.port.postMessage({ activa: como === 'alta' });
    if (this.micro) await (this.turno = this.turno.then(() => this.#usar(this.micro)));
  }

  cerrar() { this.#soltar(); this.ctx?.close(); }
}
