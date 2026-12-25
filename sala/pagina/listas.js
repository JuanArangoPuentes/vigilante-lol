// Las listas de canciones. Las guarda el programa en su carpeta y en la cuenta: siguen ahi al cerrar, al actualizar, sin
// sala y en cualquier equipo donde se entre.
// Las canciones propias se copian a la carpeta privada de esta ventana: si se mueve el archivo original, la lista no se rompe.
const carpeta = async () => (await navigator.storage.getDirectory()).getDirectoryHandle('canciones', { create: true });
export const TOPE_LISTA = 500;

export class Listas extends EventTarget {
  constructor(programa, l) { super(); this.programa = programa; this.poner(l); }
  /** Las que tiene el programa: al abrir, y si se cambian en otro equipo con la misma cuenta. */
  poner(l) { this.l = Array.isArray(l) ? l.filter(x => x?.id && Array.isArray(x.canciones)) : []; this.dispatchEvent(new Event('cambio')); }
  #guarda() { this.programa.decir({ t: 'listas', listas: this.l }); this.dispatchEvent(new Event('cambio')); }
  una(id) { return this.l.find(x => x.id === id); }
  crear() { let n = 1; while (this.l.some(x => x.nombre === 'Lista ' + n)) n++; const x = { id: crypto.randomUUID(), nombre: 'Lista ' + n, canciones: [] }; this.l.push(x); this.#guarda(); return x; }
  llamar(id, nombre) { const x = this.una(id); if (x && nombre.trim()) { x.nombre = nombre.trim().slice(0, 60); this.#guarda(); } }
  borrar(id) { const x = this.una(id); this.l = this.l.filter(y => y !== x); this.#guarda(); for (const c of x?.canciones ?? []) this.#suelta(c); }
  /** false si ya estaba o no cabe. */
  async meter(id, { tipo, ref, titulo, artista, dura, tam, mime }, archivo) {
    const x = this.una(id);
    if (!x || x.canciones.length >= TOPE_LISTA || x.canciones.some(c => c.ref === ref)) return false;
    if (tipo === 'archivo' && archivo) {
      navigator.storage.persist?.();
      const w = await (await (await carpeta()).getFileHandle(ref, { create: true })).createWritable(); await w.write(archivo); await w.close();
    }
    x.canciones.push({ tipo, ref, titulo, artista, dura, ...(tipo === 'archivo' && { tam, mime }) }); this.#guarda(); return true;
  }
  sacar(id, ref) { const x = this.una(id); if (!x) return; const c = x.canciones.find(y => y.ref === ref); x.canciones = x.canciones.filter(y => y !== c); this.#guarda(); this.#suelta(c); }
  async #suelta(c) { if (c?.tipo === 'archivo' && !this.l.some(x => x.canciones.some(y => y.ref === c.ref))) try { await (await carpeta()).removeEntry(c.ref); } catch { /* ya no estaba */ } }
  /** La copia guardada de una cancion propia, o null. */
  async archivo(ref) { try { return await (await (await carpeta()).getFileHandle(ref)).getFile(); } catch { return null; } }
}
