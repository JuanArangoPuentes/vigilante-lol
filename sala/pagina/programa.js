// La ventana la sirve el propio programa desde este equipo, y por aqui se hablan: el dice quien es el usuario, avisa de la
// tecla para hablar (la ventana no puede verla con un juego delante) y de si hay una partida; ella le guarda los ajustes.
export class Programa extends EventTarget {
  /** @param sitio cada ventana entra por el suyo: «programa» la sala, «musica» solo la musica, «panel» la del administrador */
  conectar(sitio) {
    return new Promise((bien, mal) => {
      const w = this.w = new WebSocket(`ws://${location.host}${location.pathname}${sitio}`);
      w.binaryType = 'arraybuffer';
      w.onmessage = e => { if (typeof e.data !== 'string') return this.alSonar?.(e.data); const m = JSON.parse(e.data); if (m.t === 'hola') bien(m); else this.dispatchEvent(Object.assign(new Event(m.t), { dato: m })); };
      w.onclose = () => { mal(new Error('sin programa')); this.dispatchEvent(new Event('cerrado')); };
    });
  }
  /** Si el programa sigue ahi. Cuando se cierra o se actualiza, esta ventana ya no lo recupera: el nuevo la sirve en otra direccion. */
  get abierto() { return this.w?.readyState === 1; }
  decir(o) { if (this.abierto) this.w.send(JSON.stringify(o)); }
}
