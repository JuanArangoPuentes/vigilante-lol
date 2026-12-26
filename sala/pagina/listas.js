// Las listas de canciones. Las guarda el programa en su carpeta y en la cuenta: siguen ahi al cerrar, al actualizar, sin
// sala y en cualquier equipo donde se entre.
// Las canciones propias se copian a la carpeta privada de esta ventana: si se mueve el archivo original, la lista no se rompe.
const carpeta = async () => (await navigator.storage.getDirectory()).getDirectoryHandle('canciones', { create: true });
export const TOPE_LISTA = 500;
/** Entre todas las listas, lo que admite el servidor en cada cuenta (LISTAS, en central.js): unas tres mil canciones. */
const CABEN = 500_000;
/** Que cancion es: su video, su archivo o, si viene de Spotify y todavia no se ha buscado, la de alli. */
const cual = c => c.ref || c.sp || c.titulo + '|' + c.artista;
const limpia = ({ tipo, ref, sp, titulo, artista, dura, tam, mime }) => ({ tipo, ref, ...(sp && { sp }), titulo, artista, dura, ...(tipo === 'archivo' && { tam, mime }) });

export class Listas extends EventTarget {
  constructor(programa, l) { super(); this.programa = programa; this.poner(l); }
  /** Las que tiene el programa: al abrir, y si se cambian en otro equipo con la misma cuenta. */
  poner(l) {
    this.l = Array.isArray(l) ? l.filter(x => x?.id && Array.isArray(x.canciones)) : [];
    for (const x of this.l) for (const c of x.canciones) if (!/^(youtube|archivo)$/.test(c.tipo)) { c.tipo = 'youtube'; c.ref = ''; }          // de antes: se buscan en YouTube por su nombre
    this.dispatchEvent(new Event('cambio'));
  }
  #guarda() { this.programa.decir({ t: 'listas', listas: this.l }); this.dispatchEvent(new Event('cambio')); }
  una(id) { return this.l.find(x => x.id === id); }
  #libre(nombre) { let n = 1, t = nombre; while (this.l.some(x => x.nombre === t)) t = `${nombre} ${++n}`; return t; }
  #nueva(nombre, canciones) { const x = { id: crypto.randomUUID(), nombre, canciones }; this.l.push(x); this.#guarda(); return x; }
  crear() { let n = 1; while (this.l.some(x => x.nombre === 'Lista ' + n)) n++; return this.#nueva('Lista ' + n, []); }
  /** Una lista entera, tal como venia en su enlace. null si no cabe. */
  guardar(nombre, canciones) { const l = canciones.slice(0, TOPE_LISTA).map(limpia); return this.#cabe(l) ? this.#nueva(this.#libre(nombre), l) : null; }
  #cabe(mas) { return JSON.stringify(this.l).length + JSON.stringify(mas).length < CABEN; }
  llamar(id, nombre) { const x = this.una(id); if (x && nombre.trim()) { x.nombre = nombre.trim().slice(0, 60); this.#guarda(); } }
  borrar(id) { const x = this.una(id); this.l = this.l.filter(y => y !== x); this.#guarda(); for (const c of x?.canciones ?? []) this.#suelta(c); }
  /** false si ya estaba o no cabe. */
  async meter(id, c, archivo) {
    const x = this.una(id), y = limpia(c);
    if (!x || x.canciones.length >= TOPE_LISTA || x.canciones.some(z => cual(z) === cual(y) || y.sp && z.sp === y.sp) || !this.#cabe(y)) return false;
    if (y.tipo === 'archivo' && archivo) {
      navigator.storage.persist?.();
      const w = await (await (await carpeta()).getFileHandle(y.ref, { create: true })).createWritable(); await w.write(archivo); await w.close();
    }
    x.canciones.push(y); this.#guarda(); return true;
  }
  sacar(id, c) { const x = this.una(id), y = x?.canciones.find(z => cual(z) === cual(c)); if (!y) return; x.canciones = x.canciones.filter(z => z !== y); this.#guarda(); this.#suelta(y); }
  async #suelta(c) { if (c?.tipo === 'archivo' && !this.l.some(x => x.canciones.some(y => y.ref === c.ref))) try { await (await carpeta()).removeEntry(c.ref); } catch { /* ya no estaba */ } }
  /** La copia guardada de una cancion propia, o null. */
  async archivo(ref) { try { return await (await (await carpeta()).getFileHandle(ref)).getFile(); } catch { return null; } }
}
