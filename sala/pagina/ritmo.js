// A que velocidad se envia un archivo. No se mira lo que se pierde (cuando se pierde algo ya es tarde: la cola del router
// esta llena y el ping, por las nubes) sino lo que tarda en volver un aviso, y si va llegando todo lo que se envia.
//  - Si el aviso tarda de mas y ademas llega menos de lo que sale, se esta formando cola en la red: se baja de golpe por
//    debajo de lo que llega, que es lo que la conexion da de si, y la cola se vacia.
//  - Si tarda de mas pero llega todo, casi siempre es que uno de los dos equipos esta ocupado: si dura, se afloja un poco,
//    y a los treinta segundos esa tardanza se toma ya por lo normal.
//  - Por el servidor todo sale a golpes, de unos cincuenta milisegundos en cada equipo, y un aviso suelto no dice nada: se mira
//    solo la ida (la hora del otro al contestar, menos la de aqui al preguntar), el mejor de los cuatro ultimos, y mas rato.
export const MINIMO = 48 * 1024, TOPE_LIBRE = 80 << 20, TOPE_JUGANDO = 1.5 * (1 << 20);
export const ESPERA_LIBRE = 50, ESPERA_JUGANDO = 14;            // milisegundos de mas que se consienten
const DIRECTO = { espera: ESPERA_LIBRE, jugando: ESPERA_JUGANDO, tope: TOPE_LIBRE, topeJugando: TOPE_JUGANDO, sube: 1.2, marcas: 4, rato: 100 };
const SERVIDOR = { espera: 60, jugando: 35, tope: 1 << 20, topeJugando: 400 * 1024, sube: 1.08, marcas: 9, rato: 500 };           // por el servidor no cabe mas de un mega por segundo
export const CADA = 150;                                        // milisegundos entre avisos
const MEMORIA = 30_000 / CADA;

export class Ritmo {
  /** @param paso va por el servidor */
  constructor(paso = false) { this.paso = paso; this.v = 384 * 1024; this.techo = Infinity; this.tardas = []; this.malas = 0; this.marcas = []; }
  /**
   * Ha vuelto un aviso.
   * @param ms lo que ha tardado
   * @param salido bytes enviados en total, y @param ya la hora de este equipo, cuando salio el aviso
   * @param llegado bytes que el otro habia recibido en total, y @param alli la hora del otro, cuando lo contesto
   * @param jugando hay una partida en alguno de los dos equipos
   */
  tarda(ms, salido, ya, llegado, alli, jugando) {
    const l = this.tardas, m = this.marcas, c = this.paso ? SERVIDOR : DIRECTO, tope = jugando ? c.jugando : c.espera;
    l.push(this.paso ? alli - ya : ms); if (l.length > MEMORIA) l.shift();
    m.push({ salido, ya, llegado, alli }); if (m.length > c.marcas) m.shift();             // el ultimo medio segundo, o segundo y medio
    const cola = (this.paso ? Math.min(...l.slice(-4)) : ms) - Math.min(...l), a = m[0], hay = ya - a.ya > c.rato && alli - a.alli > c.rato;
    const envia = hay ? (salido - a.salido) / (ya - a.ya) * 1000 : 0, llega = hay ? (llegado - a.llegado) / (alli - a.alli) * 1000 : 0;
    this.malas = cola > tope ? this.malas + 1 : 0;
    if (hay && cola > tope && llega < envia * (jugando ? 0.98 : 0.94) && (jugando || this.malas > 1 || cola > tope * 1.4)) {
      this.techo = Math.max(MINIMO, llega); this.v = llega * (cola > tope * 3 ? 0.4 : jugando ? 0.6 : 0.7); this.marcas = [];
    } else if (this.malas > 5) { this.techo = this.v; this.v *= 0.85; this.malas = 1; }
    else if (cola < tope / 2 && (!hay || envia > this.v * 0.5)) this.v *= this.v < this.techo * 0.75 ? c.sube : jugando ? 1.01 : 1.015;       // cerca de donde se lleno la ultima vez, con cuidado
    if (this.v > this.techo) this.techo = this.v;               // la red da mas que antes: se sigue subiendo, pero igual de despacio
    this.v = Math.min(Math.max(this.v, MINIMO), jugando ? c.topeJugando : c.tope);
  }
  /** Ni contesta: esta saturada. */
  calla() { this.techo = this.v; this.v = Math.max(MINIMO, this.v / 2); this.marcas = []; }
}
