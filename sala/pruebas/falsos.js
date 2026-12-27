// Lo que hace falta para ver la ventana sin nadie detras: un programa, un microfono y una sala de mentira. aspecto.mjs lo
// sirve en lugar de programa.js, voz.js y red.js; todo lo demas (el chat, la musica, lo que se pinta) es lo de verdad.
const E = await (await fetch('datos.json')).json(), nada = () => {}, luego = ms => new Promise(r => setTimeout(r, ms));
const suceso = (de, que, dato) => de.dispatchEvent(Object.assign(new Event(que), { dato }));

export class Programa extends EventTarget {
  abierto = !E.sinPrograma;
  async conectar() {
    if (E.sinVentana) throw new Error('sin programa');
    setTimeout(() => suceso(this, 'listas', { listas: E.listas ?? [] }), 40);
    return { t: 'hola', usuario: E.yo ?? 'Ana', codigo: E.codigo ?? '7KQ2-M4XD', sesion: 'x', servidor: location.origin.replace('http', 'ws'), admin: !!E.admin, color: E.color, juego: false,
      sala: E.sinSala ? null : { id: 's1', nombre: E.sala ?? 'Los panas' }, ajustes: JSON.stringify(E.ajustes ?? {}), listas: E.listas ?? [] };
  }
  decir(o) {
    if (o.t === 'suenan') setTimeout(() => suceso(this, 'suenan', { l: E.suenan ?? [] }), 20);
    if (o.t === 'teclas') setTimeout(() => suceso(this, 'cogidas', { l: E.cogidas ?? '' }), 20);
  }
  async pide(a, con) { return (await fetch('/api/pide', { method: 'POST', body: JSON.stringify({ a, con }) })).json(); }
}

export class Voz extends EventTarget {
  constructor() {
    super();
    const a = (kind, deviceId, label) => ({ kind, deviceId, label });
    this.lista = [a('audioinput', 'm1', 'Micrófono (Realtek(R) Audio)'), a('audioinput', 'm2', 'Auriculares con micrófono (Audífonos de prueba de nombre muy largo, de verdad)'), a('audiooutput', 's1', 'Altavoces (Realtek(R) Audio)'), a('audiooutput', 's2', 'Auriculares (Audífonos de prueba)')];
    Object.assign(this, { micro: E.sinMicro ? null : this.lista[E.bluetooth ? 1 : 0], sonido: this.lista[2], bajo: !!E.bajo, fallo: E.sinMicro ? new DOMException('no hay', 'NotFoundError') : null, fijos: {}, nivel: -24, hablando: true, destino: E.sinSonido ? null : {}, pista: null });
    if (E.bluetooth) this.micro = a('audioinput', 'm3', 'Audífonos (WH-1000 Hands-Free AG Audio)');
  }
  async abrir() { if (E.entrando) await new Promise(nada); }
  medir(si) { if (si) setTimeout(() => this.dispatchEvent(new Event('nivel')), 30); }
  revisar() {} silenciar() {} limpiar() {} subir() {} usarTecla() {} pulsar() {} prestar() {} cerrar() {}
  aSolas(si) { if (si !== !!this.suelto) { this.suelto = si; setTimeout(() => this.dispatchEvent(new Event('cambio')), 30); } }
}

export const CALIDAD = { fluida: {}, nitida: {}, rapida: {} };
/** Una partida pintada a mano, para que haya algo que ver en la pantalla compartida. */
function pantalla() {
  const c = Object.assign(document.createElement('canvas'), { width: 1280, height: 720 }), g = c.getContext('2d');
  const pinta = () => { g.fillStyle = '#1b2a22'; g.fillRect(0, 0, 1280, 720); for (let i = 0; i < 40; i++) { g.fillStyle = `hsl(${100 + i * 7 % 60} 25% ${14 + i % 9}%)`; g.fillRect(i * 173 % 1280, i * 97 % 720, 190, 120); } g.fillStyle = '#d8c27a'; g.fillRect(610, 330, 26, 40); g.fillStyle = '#0009'; g.fillRect(380, 640, 520, 80); };
  pinta(); setInterval(pinta, 500); return c.captureStream(2);
}
const foto = (w, h, tono) => { const c = Object.assign(document.createElement('canvas'), { width: w, height: h }), g = c.getContext('2d'); for (let i = 0; i < 12; i++) { g.fillStyle = `hsl(${tono + i * 9} 45% ${20 + i * 4}%)`; g.fillRect(0, h * i / 12, w, h / 12 + 1); } return c.toDataURL('image/webp'); };

export class Red extends EventTarget {
  constructor(direccion, yo, pista, estado) { super(); Object.assign(this, { yo, estado, gente: new Map(), espera: new Map(), vivo: true, unida: false, mudo: !!E.mudo, sinchat: !!E.sinchat, pantalla: null, programa: null }); }
  async entrar() {
    if (E.conectando) return;
    await luego(20); this.unida = true; this.nombre = E.sala ?? 'Los panas';
    (E.gente ?? []).forEach((f, i) => {
      const { va = 'connected', habla, micro = true, sonido = true, pantalla: comparte = false, juego = false, musica = false, ...p } = f;
      this.gente.set('p' + i, { id: 'p' + i, codigo: 'C0D' + i + '-X' + i + 'Y2', ...p, estado: { micro, sonido, pantalla: comparte, juego, musica }, pc: { connectionState: va }, oye: [{ getSynchronizationSources: () => [{ audioLevel: habla ? .3 : 0 }] }], video: comparte ? pantalla() : null });
    });
    suceso(this, 'permisos'); suceso(this, 'cambio');
    suceso(this, 'chat', { t: 'historia', l: E.chat ?? [], mas: !!E.mas });
    for (const [id, w, h, tono] of E.fotos ?? []) suceso(this, 'chat', { t: 'foto', id, datos: foto(w, h, tono) });
    if (E.cola) for (const m of [{ t: 'cola', cv: 'c1', de: '', k: 0, n: 1, fuera: [], c: E.cola }, { t: 'musica', e: { v: 1, por: 'x', cv: 'c1', i: 0, suena: true, rep: E.rep ?? 0, t: E.va ?? 134, en: performance.now() } }]) suceso(this, 'dicho', { p: this.gente.get('p0') ?? {}, m });
  }
  quien() {} decir(o) { Object.assign(this.estado, o); suceso(this, 'cambio'); }
  pedir() {} sonar() {} hablar() {} salir() { this.vivo = false; }
  async calidad() { return null; }
  mirar(p, si) { p.viendo = si; }
  async compartir(f) { this.pantalla = f; suceso(this, 'cambio'); }
}
