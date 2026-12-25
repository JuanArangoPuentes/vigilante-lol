// Deja pasar la voz de quien usa el equipo y calla lo demas.
//  - La voz tiene tono (las cuerdas vocales vibran entre 50 y 400 veces por segundo) y se sostiene. Un teclado o un
//    raton suenan y caen en milesimas; un ventilador no tiene tono.
//  - Quien usa el equipo esta cerca del microfono: lo que suena mucho mas bajo que su voz es otra persona o la tele.
// Mientras no hay voz sale silencio de verdad, y entonces no se envia nada. El sonido va 64 ms por detras de la
// decision, para no comerse el principio de las palabras. El volumen se iguala segun la voz, no segun el ruido.

const HZ = 8000, VENTANA = 256, SALTO = 128, LARGO = Math.round(HZ / 50), CORTO = Math.round(HZ / 400);
const LEJOS = 18, AGUANTA = 22, IDEAL = -22, INICIAL = -34;
const SEGUIDAS = 4;                     // 64 ms de tono: medido con teclados, con 3 se cuela casi la mitad de los golpes y con 5 se pierden principios de palabra
const FLOJAS = 62;                      // 1 s de tono en total, que son unos pocos hablando
const ANTES = 2, RATO = 500, POCO = 188;   // cuando hace falta poder enviar: desde 32 ms de tono (dos tramos antes de abrir) hasta 8 s despues de la voz, o 3 si al final no era voz
const db = x => 10 * Math.log10(x + 1e-12);

class Puerta extends AudioWorkletProcessor {
  constructor(o) {
    super();
    this.cola = new Float32Array(Math.round(sampleRate * 0.064)); this.i = 0;
    this.paso = Math.round(sampleRate / HZ); this.suma = 0; this.cuenta = 0;
    this.x = new Float32Array(VENTANA + LARGO); this.nuevas = 0;         // lo ultimo, a 8000 muestras por segundo
    this.g = 0; this.sube = 1 - Math.exp(-1 / (sampleRate * 0.004)); this.baja = 1 - Math.exp(-1 / (sampleRate * 0.06));
    this.activa = o?.processorOptions?.activa ?? true; this.bajo = false; this.envia = true; this.hace = RATO;
    this.olvidar();
    this.tecla = null;                                                    // null: habla sin tecla; si no, si esta pulsada
    this.port.onmessage = ({ data: m }) => {
      if (m.otro) this.olvidar();
      if ('activa' in m) this.activa = m.activa;
      if ('tecla' in m) this.tecla = m.tecla;
      if ('medir' in m) this.medir = m.medir;
    };
  }

  /** Empieza de cero: otro microfono suena a otro volumen. */
  olvidar() {
    this.piso = -60; this.voz = INICIAL; this.volumen = 1;               // ruido de fondo, volumen de esta persona y cuanto se le sube
    this.seguidas = 0; this.queda = 0; this.abierta = false; this.antes = -99; this.retardo = 0;
    this.flojas = 0;                                                      // tramos con voz demasiado baja; -1 en cuanto pasa algo
  }

  /** Cada 16 ms: ¿hay voz ahora? */
  decide() {
    const x = this.x, n = x.length;
    let e0 = 0;
    for (let k = n - VENTANA; k < n; k++) e0 += x[k] * x[k];
    const nivel = db(e0 / VENTANA);
    this.piso = nivel < this.piso ? this.piso + (nivel - this.piso) * 0.3 : Math.min(this.piso + 0.03, -35);       // baja rapido, sube 2 dB por segundo
    let tono = 0, retardo = 0;
    if (nivel > this.piso + 8 && nivel > -62) {
      for (let l = CORTO; l <= LARGO; l++) {
        let c = 0, e1 = 0;
        for (let k = n - VENTANA; k < n; k++) { const y = x[k - l]; c += x[k] * y; e1 += y * y; }
        const r = c / Math.sqrt(e0 * e1 + 1e-12);
        if (r > tono) { tono = r; retardo = l; }
      }
    }
    // Voz: con tono, que no se este apagando de golpe, y sin saltar de una nota a otra (salvo a su doble o su mitad).
    const salto = this.retardo ? Math.max(retardo, this.retardo) / Math.max(1, Math.min(retardo, this.retardo)) : 1;
    const igual = salto < 1.2 || Math.abs(salto - 2) < 0.25;
    if (tono > 0.6 && nivel > this.antes - 5 && (this.seguidas === 0 || igual)) this.seguidas++;
    else this.seguidas = 0;
    this.antes = nivel; this.retardo = tono > 0.6 ? retardo : 0;
    if (this.seguidas >= SEGUIDAS) {
      const cerca = nivel > this.voz - LEJOS;
      // Aprende deprisa que alguien habla mas alto y despacio que habla mas bajo. De lo que suena lejos casi no aprende:
      // harian falta unos minutos seguidos, por si de verdad es la misma persona con el microfono mas bajo.
      this.voz += cerca ? (nivel - this.voz) * (nivel > this.voz ? 0.06 : 0.003) : -0.001;
      if (cerca) { this.queda = AGUANTA; this.flojas = -1; }              // 350 ms: las eses y las tes no tienen tono
      else if (this.flojas >= 0) this.flojas++;
    }
    if (this.queda > 0) this.queda--;
    const ideal = Math.min(8, Math.max(0.12, 10 ** ((IDEAL - this.voz) / 20)));
    this.volumen += (ideal - this.volumen) * 0.02;
    const abierta = this.tecla ?? (!this.activa || this.queda > 0);         // con la tecla manda la persona
    if (abierta !== this.abierta) { this.abierta = abierta; this.port.postMessage({ abierta }); }
    // Para enviar la voz hay un codificador en marcha por cada persona de la sala, y gastan lo mismo con silencio que con voz.
    this.hace = abierta ? RATO : Math.max(this.hace - 1, this.seguidas >= ANTES && nivel > this.voz - LEJOS - 6 ? POCO : 0);
    if (this.hace > 0 !== this.envia) this.port.postMessage({ envia: this.envia = this.hace > 0 });
    // Se oye hablar y nunca lo bastante alto: con un microfono casi mudo los demas no oyen nada, y si no se dice nadie sabe por que.
    const bajo = this.flojas > FLOJAS && this.activa && this.tecla === null;
    if (bajo !== this.bajo) { this.bajo = bajo; this.port.postMessage({ bajo }); }
    if (this.medir && ++this.medir > 5) { this.medir = 1; this.port.postMessage({ nivel: nivel + 20 * Math.log10(this.volumen), abierta }); }
  }

  process(entradas, salidas) {
    const e = entradas[0][0], s = salidas[0][0];
    if (!s) return true;
    for (let k = 0; k < s.length; k++) {
      const m = e ? e[k] : 0;
      this.suma += m;
      if (++this.cuenta === this.paso) {
        this.x.copyWithin(0, 1); this.x[this.x.length - 1] = this.suma / this.paso;
        this.suma = 0; this.cuenta = 0;
        if (++this.nuevas === SALTO) { this.nuevas = 0; this.decide(); }
      }
      const quiere = this.abierta ? 1 : 0;
      this.g += (quiere - this.g) * (quiere > this.g ? this.sube : this.baja);
      if (this.g < 0.001 && !quiere) this.g = 0;
      const v = this.cola[this.i] * this.g * this.volumen;
      s[k] = v > 0.7 || v < -0.7 ? Math.sign(v) * (0.7 + 0.3 * Math.tanh((Math.abs(v) - 0.7) / 0.3)) : v;           // un grito no rompe los oidos
      this.cola[this.i] = m;
      if (++this.i === this.cola.length) this.i = 0;
    }
    return true;
  }
}
registerProcessor('puerta', Puerta);
