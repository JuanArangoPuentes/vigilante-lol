// Lo que hace una sala, sin saber donde corre: igual en el servidor de verdad y en el de pruebas. Presenta a la gente, guarda
// el chat y aplica lo que decida el administrador. La voz, la pantalla y los archivos van cifrados de un equipo a otro y
// nunca pasan por aqui.
//
// Una conexion es { enviar(objeto), cerrar(), datos } y "datos" es lo unico que se recuerda de ella.
export const MAXIMO = 10;               // personas a la vez: con mas, cada equipo tendria que enviar demasiadas copias de su voz
export const TOPE = 1 << 20;            // un mensaje de conexion ronda los 5 KB; las fotos del chat, unos cientos
export const TANDA = 60, TEXTO = 4000, FOTO = 900_000;

export const lee = texto => { try { const m = typeof texto === 'string' && texto.length <= TOPE ? JSON.parse(texto) : null; return m && typeof m === 'object' ? m : null; } catch { return null; } };
const T = (v, n) => typeof v === 'string' ? v.slice(0, n) : '';
const estado = e => ({ micro: !!e?.micro, sonido: !!e?.sonido, pantalla: !!e?.pantalla, juego: !!e?.juego, musica: !!e?.musica });
const ficha = ({ datos: d }) => ({ id: d.id, codigo: d.codigo, nombre: d.nombre, admin: d.admin, mudo: d.mudo, estado: d.estado });
const dentro = todas => todas.filter(c => c.datos?.id);
const archivo = a => a && typeof a === 'object' ? { id: T(a.id, 40), nombre: T(a.nombre, 180), tam: Math.max(0, Math.floor(+a.tam) || 0), tipo: T(a.tipo, 80), foto: !!a.foto } : null;

export class Sala {
  /** @param sql la memoria de esta sala */
  constructor(sql) {
    this.sql = sql;
    sql.exec('CREATE TABLE IF NOT EXISTS mensajes (n INTEGER PRIMARY KEY AUTOINCREMENT, id TEXT UNIQUE, cuenta TEXT, codigo TEXT, nombre TEXT, hora INTEGER, texto TEXT, archivo TEXT)');
    sql.exec('CREATE TABLE IF NOT EXISTS fotos (id TEXT PRIMARY KEY, datos TEXT)');
  }
  /** Los ultimos mensajes, o los de antes de uno. */
  historia(antes = Number.MAX_SAFE_INTEGER) {
    const l = this.sql.exec('SELECT * FROM mensajes WHERE n < ? ORDER BY n DESC LIMIT ?', antes, TANDA).toArray().reverse();
    return { t: 'historia', mas: l.length === TANDA, l: l.map(({ n, id, codigo, nombre, hora, texto, archivo }) => ({ n, id, de: codigo, nombre, hora, texto, ...(archivo && { archivo: JSON.parse(archivo) }) })) };
  }

  /**
   * Llega un mensaje de una conexion. "todas" son las que hay ahora, con ella incluida. "pase" es lo que dice la central de
   * quien se presenta: { cuenta, nombre, codigo, admin, mudo, sinchat, sala } o { mal }.
   */
  mensaje(yo, texto, todas, alta, ahora = Date.now()) {
    const m = lee(texto);
    if (!m) return;
    const otras = dentro(todas).filter(c => c !== yo);
    if (m.t === 'hola' && !yo.datos?.id) {
      if (!alta?.pase || alta.pase.mal) return this.fuera(yo, alta?.pase?.mal ?? 'usuario');
      // El mismo usuario que ya estaba: vuelve de un corte o lo ha abierto en otro equipo. Se queda con el sitio, y a los demas
      // no se les dice que se fue: por el codigo saben que es el mismo y no cortan la llamada.
      const { sala, ...quien } = alta.pase, mismo = otras.filter(c => c.datos.cuenta === quien.cuenta), resto = otras.filter(c => !mismo.includes(c));
      if (resto.length >= MAXIMO) return this.fuera(yo, 'llena');
      for (const c of mismo) this.fuera(c, 'otra');
      yo.datos = { id: alta.id, ...quien, estado: estado(m.estado) };
      yo.enviar({ t: 'dentro', id: alta.id, sala, mudo: quien.mudo, sinchat: quien.sinchat, gente: resto.map(ficha), ice: alta.ice });
      yo.enviar(this.historia());
      for (const c of resto) c.enviar({ t: 'entra', ...ficha(yo) });
      return;
    }
    if (!yo.datos?.id) return;                                  // sin presentarse no se habla con nadie
    if (m.t === 'adios') { for (const c of otras) c.enviar({ t: 'sale', id: yo.datos.id, ya: true }); yo.datos = null; }         // se va a proposito
    else if (m.t === 'a') otras.find(c => c.datos.id === m.para)?.enviar({ t: 'a', de: yo.datos.id, d: m.d });
    else if (m.t === 'estado') { yo.datos = { ...yo.datos, estado: estado(m.estado) }; for (const c of otras) c.enviar({ t: 'estado', id: yo.datos.id, estado: yo.datos.estado }); }
    else if (m.t === 'antes') yo.enviar(this.historia(Math.floor(+m.n) || 0));
    else if (m.t === 'foto') { const f = this.sql.exec('SELECT datos FROM fotos WHERE id = ?', T(m.id, 40)).toArray()[0]; yo.enviar({ t: 'foto', id: T(m.id, 40), datos: f?.datos ?? '' }); }
    else if (m.t === 'm') this.#escribe(yo, m, dentro(todas), ahora);
    else if (m.t === 'borra') this.#borra(yo, T(m.id, 40), dentro(todas));
  }

  #escribe(yo, m, todos, ahora) {
    const id = T(m.id, 40), texto = T(m.texto, TEXTO).trim(), a = archivo(m.archivo), foto = a?.foto ? T(m.foto, FOTO + 1) : '';
    if (yo.datos.sinchat) return yo.enviar({ t: 'nochat', id });
    if (!/^[0-9a-f-]{36}$/.test(id) || !(texto || a) || foto.length > FOTO || (foto && !/^data:image\/(webp|jpeg|png);base64,[\w+/=]+$/.test(foto))) return;
    if (this.sql.exec('SELECT 1 FROM mensajes WHERE id = ?', id).toArray().length) return;                                     // repetido tras un corte
    if (a) a.foto = !!foto;
    this.sql.exec('INSERT INTO mensajes (id, cuenta, codigo, nombre, hora, texto, archivo) VALUES (?, ?, ?, ?, ?, ?, ?)', id, yo.datos.cuenta, yo.datos.codigo, yo.datos.nombre, ahora, texto, a ? JSON.stringify(a) : null);
    if (foto) this.sql.exec('INSERT OR REPLACE INTO fotos VALUES (?, ?)', a.id, foto);
    const n = this.sql.exec('SELECT n FROM mensajes WHERE id = ?', id).toArray()[0].n;
    for (const c of todos) c.enviar({ t: 'm', m: { n, id, de: yo.datos.codigo, nombre: yo.datos.nombre, hora: ahora, texto, ...(a && { archivo: a }) } });
  }
  /** Cada uno borra lo suyo; el administrador, lo de cualquiera. */
  #borra(yo, id, todos) {
    const m = this.sql.exec('SELECT cuenta, archivo FROM mensajes WHERE id = ?', id).toArray()[0];
    if (!m || (m.cuenta !== yo.datos.cuenta && !yo.datos.admin)) return;
    this.sql.exec('DELETE FROM mensajes WHERE id = ?', id); if (m.archivo) this.sql.exec('DELETE FROM fotos WHERE id = ?', JSON.parse(m.archivo).id);
    for (const c of todos) c.enviar({ t: 'borrado', id });
  }

  fuera(c, por) { c.enviar({ t: 'fuera', por }); c.datos = null; c.cerrar(); }

  /** El administrador ha cambiado algo de alguien (o de la sala entera): se aplica a quien este conectado. */
  orden(o, todas) {
    if (o.borrada) { for (const c of todas) this.fuera(c, 'sala'); this.sql.exec('DELETE FROM mensajes'); this.sql.exec('DELETE FROM fotos'); return; }
    for (const c of dentro(todas).filter(c => c.datos.cuenta === o.cuenta)) {
      if (o.fuera) { const id = c.datos.id; this.fuera(c, 'expulsado'); for (const x of dentro(todas)) if (x !== c) x.enviar({ t: 'sale', id, ya: true }); continue; }
      c.datos = { ...c.datos, mudo: !!o.mudo, sinchat: !!o.sinchat };
      for (const x of dentro(todas)) x.enviar({ t: 'permisos', id: c.datos.id, mudo: !!o.mudo, ...(x === c && { sinchat: !!o.sinchat }) });
    }
  }
  /** Una conexion se ha cerrado. */
  salida(yo, todas) { if (yo.datos?.id) for (const c of dentro(todas)) if (c !== yo) c.enviar({ t: 'sale', id: yo.datos.id }); }
}
