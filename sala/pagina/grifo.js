// El sonido de un programa, que llega a trozos desde Windows. Se guardan 60 milesimas antes de empezar, para que no se
// entrecorte, y si se acumula de mas se salta: lo que oye la sala no se va quedando atras.
const N = 48000, DE_MARGEN = 2880, DEMASIADO = 12000;
class Grifo extends AudioWorkletProcessor {
  constructor() {
    super();
    this.b = [new Float32Array(N), new Float32Array(N)]; this.lee = 0; this.hay = 0; this.abierto = false;
    this.port.onmessage = e => {
      const x = new Int16Array(e.data), n = x.length >> 1;
      for (let k = 0; k < n; k++) { const i = (this.lee + this.hay + k) % N; this.b[0][i] = x[k * 2] / 32768; this.b[1][i] = x[k * 2 + 1] / 32768; }
      this.hay += n;
      if (this.hay > DEMASIADO) { this.lee = (this.lee + this.hay - DE_MARGEN) % N; this.hay = DE_MARGEN; }
    };
  }
  process(_, [s]) {
    const n = s[0].length;
    if (this.hay >= DE_MARGEN) this.abierto = true; else if (this.hay < n) this.abierto = false;
    if (this.abierto) { for (let c = 0; c < s.length; c++) for (let k = 0; k < n; k++) s[c][k] = this.b[c][(this.lee + k) % N]; this.lee = (this.lee + n) % N; this.hay -= n; }
    return true;
  }
}
registerProcessor('grifo', Grifo);
