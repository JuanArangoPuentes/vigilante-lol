// Lo que hace una sala, sin saber donde corre: igual en el servidor de verdad y en el de pruebas. Presenta a la gente, guarda
// el chat y aplica lo que decida el administrador. La voz, la pantalla y los archivos van cifrados de un equipo a otro, y
// directamente. Solo pasan por aqui, igual de cifrados, entre dos equipos a los que su red no deja conectarse.
//
// Una conexion es { enviar(objeto), bytes(trozos), cerrar(), datos } y "datos" es lo unico que se recuerda de ella.
export const MAXIMO = 10;               // personas a la vez: con mas, cada equipo tendria que enviar demasiadas copias de su voz
export const TOPE = 1 << 20;            // un mensaje de conexion ronda los 5 KB; las fotos del chat, unos cientos
export const TANDA = 60, TEXTO = 4000, FOTO = 900_000;
/** Lo que puede poner cada cuenta al dia en el chat (unas cien fotos de las mas grandes o cuatro mil mensajes) y lo que puede
 *  ocupar una sala. La memoria del servidor (5 GB) es una sola para las cuentas y las salas: si se llenara, no podria entrar
 *  nadie. Con doce salas llenas (SALAS, en central.js) y mil cuentas con sus listas, aun sobra. */
export const AL_DIA = 100_000_000, MINIMO = 25_000, SALA = 350_000_000;

export const lee = texto => { try { const m = typeof texto === 'string' && texto.length <= TOPE ? JSON.parse(texto) : null; return m && typeof m === 'object' ? m : null; } catch { return null; } };
const T = (v, n) => typeof v === 'string' ? v.slice(0, n) : '';
const estado = e => ({ micro: !!e?.micro, sonido: !!e?.sonido, pantalla: !!e?.pantalla, juego: !!e?.juego, musica: !!e?.musica });
const ficha = ({ datos: d }) => ({ id: d.id, codigo: d.codigo, nombre: d.nombre, admin: d.admin, mudo: d.mudo, estado: d.estado });
const dentro = todas => todas.filter(c => c.datos?.id), tubos = todas => todas.filter(c => c.datos?.ip);
/** La direccion de una cuenta en el paso: inventada (10.x.x.x) y siempre la misma, para que una llamada sobreviva a un corte. */
export const casa = cuenta => { let h = 0x811C9DC5; for (let i = 0; i < cuenta.length; i++) h = Math.imul(h ^ cuenta.charCodeAt(i), 0x01000193) >>> 0; return 0x0A000000 + (h >>> 16) * 256 + 1 + (h & 0xFFFF) % 254; };
const une = l => { const r = new Uint8Array(l.reduce((n, x) => n + x.length, 0)); let p = 0; for (const x of l) { r.set(x, p); p += x.length; } return r; };
const apaga = c => { c.datos = null; c.cerrar(); };
const archivo = a => a && typeof a === 'object' ? { id: T(a.id, 40), nombre: T(a.nombre, 180), tam: Math.max(0, Math.floor(+a.tam) || 0), tipo: T(a.tipo, 80), foto: !!a.foto } : null;

export class Sala {
  /** @param sql la memoria de esta sala */
  constructor(sql, tope = SALA) {
    this.sql = sql; this.tope = tope;
    sql.exec('CREATE TABLE IF NOT EXISTS mensajes (n INTEGER PRIMARY KEY AUTOINCREMENT, id TEXT UNIQUE, cuenta TEXT, codigo TEXT, nombre TEXT, hora INTEGER, texto TEXT, archivo TEXT)');
    sql.exec('CREATE TABLE IF NOT EXISTS fotos (id TEXT PRIMARY KEY, datos TEXT)');
    sql.exec('CREATE TABLE IF NOT EXISTS gasto (cuenta TEXT PRIMARY KEY, dia INTEGER, lleva INTEGER)');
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
      yo.datos = { id: alta.id, ...quien, estado: estado(m.estado), paso: alta.paso };
      yo.enviar({ t: 'dentro', id: alta.id, sala, mudo: quien.mudo, sinchat: quien.sinchat, gente: resto.map(ficha), ice: alta.ice, paso: alta.paso });
      for (const c of resto) c.enviar({ t: 'entra', ...ficha(yo) });
      yo.enviar(this.historia());                               // lo ultimo: si la memoria falla, que la voz funcione igual
      return;
    }
    if (!yo.datos?.id) return;                                  // sin presentarse no se habla con nadie
    if (m.t === 'adios') { this.#cierra(yo.datos.cuenta, todas); for (const c of otras) c.enviar({ t: 'sale', id: yo.datos.id, ya: true }); yo.datos = null; }         // se va a proposito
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
    if (foto && this.sql.exec('SELECT 1 FROM fotos WHERE id = ?', a.id).toArray().length) return;                              // la foto de otro mensaje no se cambia
    const dia = Math.floor(ahora / 86_400_000), va = this.#gasto(yo.datos.cuenta), lleva = (va?.dia === dia ? va.lleva : 0) + Math.max(MINIMO, texto.length + foto.length);
    if (lleva > AL_DIA) return yo.enviar({ t: 'nochat', id, por: 'tope' });
    if (a) a.foto = !!foto;
    let n;
    try {
      this.#ocupa(500 + texto.length * 3 + foto.length);
      if (foto) this.sql.exec('INSERT INTO fotos VALUES (?, ?)', a.id, foto);
      this.sql.exec('INSERT INTO mensajes (id, cuenta, codigo, nombre, hora, texto, archivo) VALUES (?, ?, ?, ?, ?, ?, ?)', id, yo.datos.cuenta, yo.datos.codigo, yo.datos.nombre, ahora, texto, a ? JSON.stringify(a) : null);
      this.sql.exec('INSERT OR REPLACE INTO gasto VALUES (?, ?, ?)', yo.datos.cuenta, dia, lleva);
      n = this.sql.exec('SELECT n FROM mensajes WHERE id = ?', id).toArray()[0].n;
    } catch (e) { console.error('chat', e); return yo.enviar({ t: 'nochat', id, por: 'lleno' }); }          // no queda sitio, o se ha gastado lo que da el plan para hoy
    for (const c of todos) c.enviar({ t: 'm', m: { n, id, de: yo.datos.codigo, nombre: yo.datos.nombre, hora: ahora, texto, ...(a && { archivo: a }) } });
  }
  #gasto(cuenta) { return this.sql.exec('SELECT * FROM gasto WHERE cuenta = ?', cuenta).toArray()[0]; }
  /** Lo que ocupa la sala, en la fila sin cuenta. Si pasa de su tope se van las fotos mas antiguas; los mensajes se quedan. */
  #ocupa(mas) {
    let van = Math.max(0, (this.#gasto('')?.lleva ?? 0) + mas);
    for (let f; van > this.tope && (f = this.sql.exec('SELECT id, LENGTH(datos) AS n FROM fotos ORDER BY rowid LIMIT 1').toArray()[0]); van -= f.n) this.sql.exec('DELETE FROM fotos WHERE id = ?', f.id);
    if (van > this.tope) throw new Error('la sala está llena');
    this.sql.exec('INSERT OR REPLACE INTO gasto VALUES (?, ?, ?)', '', 0, van);
  }
  /** Cada uno borra lo suyo; el administrador, lo de cualquiera. */
  #borra(yo, id, todos) {
    const m = this.sql.exec('SELECT cuenta, archivo FROM mensajes WHERE id = ?', id).toArray()[0];
    if (!m || (m.cuenta !== yo.datos.cuenta && !yo.datos.admin)) return;
    this.sql.exec('DELETE FROM mensajes WHERE id = ?', id);
    const a = m.archivo && JSON.parse(m.archivo), f = a?.foto && this.sql.exec('SELECT LENGTH(datos) AS n FROM fotos WHERE id = ?', a.id).toArray()[0];
    if (f) { this.sql.exec('DELETE FROM fotos WHERE id = ?', a.id); this.#ocupa(-f.n); }
    for (const c of todos) c.enviar({ t: 'borrado', id });
  }

  // ---------------------------------------------------------------- el paso
  /**
   * El programa de alguien que esta en la sala (Paso.cs) abre aqui su tubo, con el permiso que se le dio a su ventana. Si se corta
   * la ventana, el tubo sigue: la voz no tiene por que notarlo. El de antes se cierra cuando ya esta el nuevo.
   * @param queda si al servidor le queda algo que gastar hoy en esto
   */
  tubo(yo, texto, todas, queda) {
    const m = lee(texto), c = m?.t === 'paso' && typeof m.clave === 'string' && m.clave !== '' && dentro(todas).find(c => c.datos.id === m.id && c.datos.paso === m.clave);
    if (!c || !queda) { yo.enviar({ t: 'no', por: c ? 'tope' : 'permiso' }); return apaga(yo); }
    const { cuenta } = c.datos, ip = casa(cuenta);
    for (const x of tubos(todas)) if (x !== yo && x.datos.de === cuenta) apaga(x);
    yo.datos = { ...yo.datos, de: cuenta, ip };
    yo.enviar({ t: 'paso', ip: [24, 16, 8, 0].map(n => ip >>> n & 255).join('.') });
  }
  /** Trozos de un equipo para otros: direccion de a quien va (4), su puerto (2), el de quien lo manda (2), largo (2) y lo que lleva, cifrado. Aqui solo se cambia a quien va por quien lo manda. */
  lleva(yo, datos, todas) {
    const de = yo.datos?.ip, b = new Uint8Array(datos), v = new DataView(b.buffer), para = new Map();
    if (!de) return;
    for (let p = 0, n; p + 10 <= b.length && p + (n = 10 + v.getUint16(p + 8)) <= b.length; p += n) {
      const a = v.getUint32(p); v.setUint32(p, de);
      if (!para.has(a)) para.set(a, []); para.get(a).push(b.subarray(p, p + n));
    }
    for (const c of tubos(todas)) { const l = para.get(c.datos.ip); if (l && c.datos.ip !== de) c.bytes(une(l)); }
  }
  /** Por hoy no hay mas. */
  sinPaso(todas) { for (const c of tubos(todas)) { c.enviar({ t: 'no', por: 'tope' }); apaga(c); } }
  #cierra(cuenta, todas) { for (const c of tubos(todas)) if (c.datos.de === cuenta) apaga(c); }

  fuera(c, por) { c.enviar({ t: 'fuera', por }); apaga(c); }

  /** El administrador ha cambiado algo de alguien (o de la sala entera): se aplica a quien este conectado. */
  orden(o, todas) {
    if (o.borrada) { for (const c of todas) this.fuera(c, 'sala'); for (const t of ['mensajes', 'fotos', 'gasto']) this.sql.exec('DELETE FROM ' + t); return; }
    if (o.fuera) this.#cierra(o.cuenta, todas);
    for (const c of dentro(todas).filter(c => c.datos.cuenta === o.cuenta)) {
      if (o.fuera) { const id = c.datos.id; this.fuera(c, 'expulsado'); for (const x of dentro(todas)) if (x !== c) x.enviar({ t: 'sale', id, ya: true }); continue; }
      c.datos = { ...c.datos, mudo: !!o.mudo, sinchat: !!o.sinchat };
      for (const x of dentro(todas)) x.enviar({ t: 'permisos', id: c.datos.id, mudo: !!o.mudo, ...(x === c && { sinchat: !!o.sinchat }) });
    }
  }
  /** Una conexion se ha cerrado. */
  salida(yo, todas) { if (yo.datos?.id) for (const c of dentro(todas)) if (c !== yo) c.enviar({ t: 'sale', id: yo.datos.id }); }
}
