// La ventana la sirve el propio programa desde este equipo, y por aqui se hablan: el dice quien es el usuario, avisa de la
// tecla para hablar (la ventana no puede verla con un juego delante) y de si hay una partida; ella le guarda los ajustes.
export class Programa extends EventTarget {
  conectar() {
    return new Promise((bien, mal) => {
      const w = this.w = new WebSocket(`ws://${location.host}${location.pathname}programa`);
      w.binaryType = 'arraybuffer';
      w.onmessage = e => { if (typeof e.data !== 'string') return this.alSonar?.(e.data); const m = JSON.parse(e.data); if (m.t === 'hola') bien(m); else this.dispatchEvent(Object.assign(new Event(m.t), { dato: m })); };
      w.onclose = () => { mal(new Error('sin programa')); this.dispatchEvent(new Event('cerrado')); };
    });
  }
  decir(o) { if (this.w?.readyState === 1) this.w.send(JSON.stringify(o)); }
}
