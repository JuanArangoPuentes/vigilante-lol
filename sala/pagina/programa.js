// La ventana la sirve el propio programa desde este equipo, y por aqui se hablan: el dice quien es el usuario, avisa de la
// tecla para hablar (la ventana no puede verla con un juego delante) y de si hay una partida; ella le guarda los ajustes.
export class Programa extends EventTarget {
  /** @param sitio cada ventana entra por el suyo: «programa» la sala, «musica» solo la musica, «panel» la del administrador */
  conectar(sitio = this.sitio) {
    this.sitio = sitio;
    return new Promise((bien, mal) => {
      const w = this.w = new WebSocket(`ws://${location.host}${location.pathname}${sitio}`); let dentro = false;
      w.binaryType = 'arraybuffer';
      w.onmessage = e => { if (typeof e.data !== 'string') return this.alSonar?.(e.data); const m = JSON.parse(e.data); if (m.t === 'hola') { dentro = true; bien(m); } else { if (m.t === 'otra') this.fin = true; this.#pasa(m.t, m); } };
      w.onclose = () => { mal(new Error('sin programa')); if (dentro) this.#seCorta(); };
    });
  }
  #pasa(que, dato) { this.dispatchEvent(Object.assign(new Event(que), { dato })); }
  /** Si lo que se ha caido es la red del navegador, el programa sigue ahi: se vuelve a enganchar. Si no contesta, es que se ha cerrado. */
  async #seCorta() {
    this.#pasa('corte');
    for (const ms of [200, 1500]) {
      if (this.fin) break;                                      // se ha quedado con el otra ventana
      await new Promise(r => setTimeout(r, ms));
      try { return this.#pasa('vuelta', await this.conectar()); } catch { /* no contesta */ }
    }
    this.#pasa('cerrado');
  }
  /** Si el programa sigue ahi. Cuando se cierra o se actualiza, esta ventana ya no lo recupera: el nuevo la sirve en otra direccion. */
  get abierto() { return this.w?.readyState === 1; }
  decir(o) { if (this.abierto) this.w.send(JSON.stringify(o)); }
}
