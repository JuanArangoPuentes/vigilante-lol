// Las cuentas, las salas y los permisos. Aqui no hay nada de Cloudflare: recibe una base de datos y contesta, y asi se
// prueba entera en cualquier equipo. Cada funcion publica recibe lo que manda el programa y devuelve un objeto; si algo no
// se puede, { mal: 'por que' }.
import { createHash, randomBytes } from 'node:crypto';

const DIA = 86_400_000, MIN = 60_000, LETRAS = '0123456789ABCDEFGHJKMNPQRSTVWXYZ';            // sin I, L, O ni U, que se confunden
const USADO = 'Este enlace ya se ha usado o ha caducado. Si se acaba de cambiar la contraseña, ya se puede entrar con la nueva; si no, pide otro al administrador.';
export const CUENTAS = 1000, SALAS = 12, LISTAS = 512 * 1024, ACTIVA = 7 * MIN;                                  // el programa da señales cada cinco minutos
/** Los mensajes que pueden pasar en un dia de un equipo a otro por el servidor, entre todas las salas. El plan gratuito da 100.000
 *  peticiones y cuenta veinte mensajes como una: esto son 70.000. Lo demas queda para entrar y para el chat, que si se acabara
 *  no podria entrar nadie. Una sala por la que pasa poco cuenta de mas, por el rato que esta despierta (worker.js). Pasarse no se cobra: deja de ir. */
export const PASAN = 1_400_000;
const hash = t => createHash('sha256').update(t).digest('hex');
const azar = n => randomBytes(n).toString('hex');
const letras = n => Array.from(randomBytes(n), b => LETRAS[b & 31]).join('');
// Igual que Limpio() en Cuenta.cs, con las letras escritas una a una: que lo que es un espacio no dependa de cada sistema.
const limpio = (v, n) => String(typeof v === 'string' ? v : '').normalize('NFC').replace(/[\u0000-\u001f\u007f-\u009f\u00ad\u061c\u180e\u200b-\u200f\u2028-\u202e\u2060-\u206f\ufeff\ufff0-\uffff<>]/g, '').replace(/[ \u00a0\u1680\u2000-\u200a\u202f\u205f\u3000]+/g, ' ').replace(/^ | $/g, '').slice(0, n).replace(/[\ud800-\udbff]$/, '');
/** Para comparar nombres: «Jose», «JOSE» y «josé» son el mismo. */
const igual = n => Array.from(n.normalize('NFKD').replace(/[\u0300-\u036f]/g, ''), c => c.toLowerCase()).join('');
/** Las listas de canciones de dos equipos que las cambiaron sin saber uno del otro: quedan las de los dos. Puede volver alguna
 *  cancion que se habia quitado, pero no se pierde ninguna. */
const juntar = (unas, otras) => {
  const lee = t => { try { return JSON.parse(t).filter(q => q && Array.isArray(q.canciones)); } catch { return []; } }, cual = c => c?.ref || c?.sp || c?.titulo, r = lee(otras), por = new Map(r.map(q => [q.id, q]));
  for (const q of lee(unas)) { const x = por.get(q.id); if (!x) { r.push(q); continue; } const hay = new Set(x.canciones.map(cual)); for (const c of q.canciones) if (!hay.has(cual(c))) x.canciones.push(c); }
  return JSON.stringify(r);
};
const CLAVE = /^[0-9a-f]{64}$/, T = v => typeof v === 'string' ? v : '', esClave = v => CLAVE.test(T(v));
const DE_ADMIN = new Map([['panel', '_panel'], ['crearsala', '_crearSala'], ['borrarsala', '_borrarSala'], ['codigosala', '_codigoSala'], ['miembro', '_miembro'], ['bloquear', '_bloquear'], ['eliminar', '_eliminar'], ['enlace', '_enlace'], ['descartar', '_descartar']]);

export class Central {
  /**
   * @param alta 64 cifras al azar: con ellas se forma el enlace para que el administrador ponga su contraseña, la primera vez
   * o si la pierde. Cada valor sirve una sola vez, y con uno nuevo sale un enlace nuevo.
   * @param jefe como se llama la cuenta de administrador, que nace aqui: por el programa no se puede crear. Mientras falte no
   * nace: las claves se pueden guardar de una en una, y se quedaria para siempre con un nombre que nadie eligio
   */
  constructor(sql, { alta = '', jefe = '' } = {}, ahora = Date.now()) {
    this.sql = sql;
    for (const t of ['cuentas (id TEXT PRIMARY KEY, codigo TEXT UNIQUE, nombre TEXT, igual TEXT, sal TEXT, clave TEXT, admin INTEGER DEFAULT 0, bloqueada INTEGER DEFAULT 0, creada INTEGER, vista INTEGER, version TEXT)',
      "sesiones (h TEXT PRIMARY KEY, cuenta TEXT, creada INTEGER, en TEXT DEFAULT '', vista INTEGER DEFAULT 0)", 'salas (id TEXT PRIMARY KEY, nombre TEXT, codigo TEXT UNIQUE, creada INTEGER)',
      'miembros (sala TEXT, cuenta TEXT, desde INTEGER, mudo INTEGER DEFAULT 0, sinchat INTEGER DEFAULT 0, fuera INTEGER DEFAULT 0, PRIMARY KEY (sala, cuenta))',
      'enlaces (h TEXT PRIMARY KEY, cuenta TEXT, hasta INTEGER)', 'avisos (cuenta TEXT PRIMARY KEY, cuando INTEGER)', 'intentos (quien TEXT, cuando INTEGER)',
      'altas (h TEXT PRIMARY KEY)', 'casas (cuenta TEXT, red TEXT, PRIMARY KEY (cuenta, red))', 'listas (cuenta TEXT PRIMARY KEY, datos TEXT, cuando INTEGER)', 'paso (dia INTEGER PRIMARY KEY, lleva INTEGER)']) sql.exec('CREATE TABLE IF NOT EXISTS ' + t);
    sql.exec('CREATE INDEX IF NOT EXISTS porNombre ON cuentas (igual)'); sql.exec('CREATE INDEX IF NOT EXISTS porCuenta ON sesiones (cuenta)'); sql.exec("CREATE INDEX IF NOT EXISTS porSala ON sesiones (en) WHERE en <> ''"); sql.exec('CREATE INDEX IF NOT EXISTS porQuien ON intentos (quien, cuando)'); sql.exec('CREATE INDEX IF NOT EXISTS porCuando ON intentos (cuando)');
    const nombre = limpio(jefe, 24);
    if (!nombre || !esClave(alta) || this.una('SELECT 1 FROM altas WHERE h = ?', hash(alta))) return;
    const c = this.una('SELECT id FROM cuentas WHERE admin = 1') ?? this.#nueva(nombre, azar(32), 1, ahora);           // con una contraseña que nadie sabe
    sql.exec('INSERT INTO altas VALUES (?)', hash(alta)); sql.exec('INSERT INTO enlaces VALUES (?, ?, ?)', hash(alta), c.id, ahora + 30 * DIA);
  }
  #nueva(nombre, clave, admin, ahora) {
    const c = { id: azar(12), codigo: '', nombre, admin }, sal = azar(16);
    do { c.codigo = letras(4) + '-' + letras(4); } while (this.una('SELECT 1 FROM cuentas WHERE codigo = ?', c.codigo));
    this.sql.exec('INSERT INTO cuentas (id, codigo, nombre, igual, sal, clave, admin, creada, vista) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)', c.id, c.codigo, nombre, igual(nombre), sal, hash(sal + clave), admin, ahora, admin ? 0 : ahora);
    return c;
  }
  todas(o, ...v) { return this.sql.exec(o, ...v).toArray(); }
  una(o, ...v) { return this.todas(o, ...v)[0] ?? null; }

  // ---------------------------------------------------------------- entrar
  /** Deja pasar unos cuantos intentos en un cuarto de hora y unos cuantos en un dia, por persona y por conexion: que no se puedan
   *  probar contraseñas ni gastar lo que da el plan. @returns 'rato' o 'dia' si ya no, o nada */
  #frena(quien, rato, dia, ahora) {
    this.sql.exec('DELETE FROM intentos WHERE cuando <= ?', ahora - DIA);
    const van = desde => this.una('SELECT COUNT(*) AS n FROM intentos WHERE quien = ? AND cuando > ?', quien, desde).n;
    if (van(ahora - 15 * MIN) >= rato) return 'rato';
    if (van(ahora - DIA) >= dia) return 'dia';
    this.sql.exec('INSERT INTO intentos VALUES (?, ?)', quien, ahora); return '';
  }
  /** Desde que redes se ha entrado ya con cada cuenta, resumidas. Ahi los intentos se cuentan aparte: quien falle a proposito
   *  desde otro sitio no deja a nadie sin poder entrar en su casa. */
  #conocida(c, ip) { return !!this.una('SELECT 1 FROM casas WHERE cuenta = ? AND red = ?', c.id, hash(c.id + ip)); }
  #conoce(c, ip) { this.sql.exec('INSERT OR IGNORE INTO casas VALUES (?, ?)', c.id, hash(c.id + ip)); }
  #perdona(i) { this.sql.exec('DELETE FROM intentos WHERE quien = ?', 'nombre ' + i); }
  #sesion(c, ahora) { const s = azar(32); this.sql.exec('INSERT INTO sesiones (h, cuenta, creada) VALUES (?, ?, ?)', hash(s), c.id, ahora); return s; }
  #ficha(c) { return { nombre: c.nombre, codigo: c.codigo, admin: !!c.admin }; }
  /** La clave llega ya estirada por el programa (600.000 vueltas): aqui no se ve nunca la contraseña. */
  #cuadra(c, clave) { return hash(c.sal + clave) === c.clave; }

  registrar({ nombre, clave, ip }, ahora = Date.now()) {
    const n = limpio(nombre, 24), i = igual(n);
    if (n.length < 2) return { mal: 'El nombre tiene que tener al menos 2 letras.' };
    if (!esClave(clave)) return { mal: 'Falta la contraseña.' };
    if (this.#frena('alta ' + ip, 8, 24, ahora)) return { mal: 'Demasiadas cuentas seguidas desde esta conexión. Prueba más tarde.' };
    if (this.una('SELECT 1 FROM cuentas WHERE admin = 1 AND igual = ?', i)) return { mal: 'Ese nombre es del administrador. Si es tu cuenta, pulsa «Entrar con una cuenta que ya existe»; si no, elige otro.' };
    // Dos personas pueden llamarse igual, y las distingue el codigo; lo que no pueden es tener tambien la misma contraseña.
    if (this.todas('SELECT * FROM cuentas WHERE igual = ?', i).some(c => this.#cuadra(c, clave))) return { mal: 'Ya hay una cuenta con ese nombre. Para usarla, pulsa «Entrar con una cuenta que ya existe»; si es de otra persona, cambia el nombre o la contraseña.' };
    if (this.una('SELECT COUNT(*) AS n FROM cuentas').n >= CUENTAS) return { mal: 'No caben más cuentas. Hay que hablar con el administrador.' };
    const c = this.#nueva(n, clave, 0, ahora); this.#conoce(c, ip);
    return { sesion: this.#sesion(c, ahora), ...this.#ficha(c) };
  }

  entrar({ nombre, clave, ip }, ahora = Date.now()) {
    const i = igual(limpio(nombre, 24)), l = this.todas('SELECT * FROM cuentas WHERE igual = ?', i);
    const quien = l.length && l.every(c => this.#conocida(c, ip)) ? i + '<' + ip : i;                 // un nombre no puede llevar «<»: no se confunden
    const no = this.#frena('entra ' + ip, 40, 200, ahora) || this.#frena('nombre ' + quien, 12, 40, ahora);
    if (no) return { mal: no === 'rato' ? 'Demasiados intentos seguidos. Espera un cuarto de hora.' : 'Demasiados intentos en un día. Prueba mañana, o pide al administrador un enlace para cambiar la contraseña.' };
    const c = esClave(clave) && l.find(x => this.#cuadra(x, clave));
    if (!c) return { mal: 'El nombre o la contraseña no son correctos.' };
    if (c.bloqueada) return { mal: 'El administrador ha bloqueado esta cuenta.', bloqueada: true };
    this.#perdona(quien); this.#conoce(c, ip);
    return { sesion: this.#sesion(c, ahora), ...this.#ficha(c) };
  }

  /** La cuenta de una sesion, o null. «en» es la sala en la que esta ese equipo. */
  de(sesion) {
    if (!esClave(sesion)) return null;
    const c = this.una('SELECT c.*, s.en FROM sesiones s JOIN cuentas c ON c.id = s.cuenta WHERE s.h = ?', hash(sesion));
    return c && !c.bloqueada ? c : null;
  }
  /** Una sala cuenta los mensajes que han pasado por ella, y pregunta si pueden pasar mas. El dia es el de Cloudflare: empieza a las 0:00 UTC. */
  paso({ mas = 0 }, ahora = Date.now()) {
    const dia = Math.floor(ahora / DIA), lleva = (this.una('SELECT lleva FROM paso WHERE dia = ?', dia)?.lleva ?? 0) + mas;
    if (mas) { this.sql.exec('DELETE FROM paso WHERE dia < ?', dia); this.sql.exec('INSERT OR REPLACE INTO paso VALUES (?, ?)', dia, lleva); }
    return { queda: lleva < PASAN };
  }
  salir({ sesion }) { if (typeof sesion === 'string') this.sql.exec('DELETE FROM sesiones WHERE h = ?', hash(sesion)); return {}; }

  /** El programa da señales de vida y se entera de como esta todo.
   *  @param sala en la que esta ese equipo ahora, si esta en alguna */
  latido({ sesion, version, sala }, ahora = Date.now()) {
    const c = this.de(sesion);
    if (!c) { const b = typeof sesion === 'string' && this.una('SELECT c.bloqueada FROM sesiones s JOIN cuentas c ON c.id = s.cuenta WHERE s.h = ?', hash(sesion)); return { mal: b?.bloqueada ? 'El administrador ha bloqueado esta cuenta.' : 'Hay que volver a entrar.', bloqueada: !!b?.bloqueada, fuera: true }; }
    const l = this.salasDe(c), en = l.some(s => s.id === sala) ? sala : '';
    this.sql.exec('UPDATE cuentas SET vista = ?, version = ? WHERE id = ?', ahora, limpio(version, 12), c.id);
    if (en || c.en) this.sql.exec('UPDATE sesiones SET en = ?, vista = ? WHERE h = ?', en, ahora, hash(sesion));
    return { ...this.#ficha(c), salas: l.map(s => ({ ...s, dentro: this.#dentro(s.id, c.id, ahora) })), listas: this.una('SELECT cuando FROM listas WHERE cuenta = ?', c.id)?.cuando ?? 0, ...(c.admin && { avisos: this.una('SELECT COUNT(*) AS n FROM avisos').n }) };
  }

  /** Sus listas de canciones, para tenerlas en cualquier equipo.
   *  @param desde las que tenia ese equipo antes de cambiarlas. Si aqui ya hay otras, es que se cambiaron tambien en otro. */
  guardar({ sesion, listas, desde }, ahora = Date.now()) {
    const c = this.de(sesion);
    if (!c) return { mal: 'Hay que volver a entrar.', fuera: true };
    if (!/^\[[^]*\]$/.test(T(listas)) || listas.length > LISTAS) return { mal: 'Las listas no caben.' };
    const va = this.una('SELECT datos, cuando FROM listas WHERE cuenta = ?', c.id), choca = !!va && va.cuando !== desde, l = choca ? juntar(va.datos, listas) : listas, cuando = Math.max(ahora, (va?.cuando ?? 0) + 1);
    if (l.length > LISTAS) return { mal: 'Las listas no caben.' };
    this.sql.exec('INSERT OR REPLACE INTO listas VALUES (?, ?, ?)', c.id, l, cuando); return { cuando, ...(choca && { listas: l }) };
  }
  traer({ sesion }) { const c = this.de(sesion), l = c && this.una('SELECT datos, cuando FROM listas WHERE cuenta = ?', c.id); return c ? { listas: l?.datos ?? '[]', cuando: l?.cuando ?? 0 } : { mal: 'Hay que volver a entrar.', fuera: true }; }

  // ---------------------------------------------------------------- contraseña olvidada
  olvido({ nombre, ip }, ahora = Date.now()) {
    if (this.#frena('olvido ' + ip, 5, 20, ahora)) return { mal: 'Ya se ha pedido varias veces. Prueba más tarde.' };
    for (const c of this.todas('SELECT id FROM cuentas WHERE igual = ? AND bloqueada = 0 AND admin = 0', igual(limpio(nombre, 24)))) this.sql.exec('INSERT OR REPLACE INTO avisos VALUES (?, ?)', c.id, ahora);
    return {};                                                  // no se dice si la cuenta existe
  }
  #deEnlace(token, ahora) { return esClave(token) ? this.una('SELECT c.* FROM enlaces e JOIN cuentas c ON c.id = e.cuenta WHERE e.h = ? AND e.hasta > ?', hash(token), ahora) : null; }
  quien({ enlace }, ahora = Date.now()) { const c = this.#deEnlace(enlace, ahora); return c ? { nombre: c.nombre, codigo: c.codigo } : { mal: USADO }; }
  cambiar({ enlace, clave, ip }, ahora = Date.now()) {
    const c = this.#deEnlace(enlace, ahora);
    if (!c) return { mal: USADO };
    if (!esClave(clave)) return { mal: 'Falta la contraseña.' };
    if (this.todas('SELECT * FROM cuentas WHERE igual = ? AND id <> ?', c.igual, c.id).some(x => this.#cuadra(x, clave))) return { mal: 'Elige otra contraseña.' };
    const sal = azar(16);
    this.sql.exec('UPDATE cuentas SET sal = ?, clave = ? WHERE id = ?', sal, hash(sal + clave), c.id);
    for (const t of ['enlaces', 'sesiones', 'avisos']) this.sql.exec(`DELETE FROM ${t} WHERE cuenta = ?`, c.id);        // donde estuviera abierta, hay que volver a entrar
    this.#perdona(c.igual); this.#perdona(c.igual + '<' + ip); this.#conoce(c, ip);
    return { nombre: c.nombre };
  }

  // ---------------------------------------------------------------- salas
  /** Quien mas esta en una sala. Lo repite cada equipo con su señal: el que deja de darla, a los siete minutos ya no cuenta. */
  #dentro(sala, menos, ahora) { return this.todas("SELECT c.nombre FROM sesiones s JOIN cuentas c ON c.id = s.cuenta WHERE s.en = ? AND s.en <> '' AND s.vista > ? AND c.id <> ? AND c.bloqueada = 0 GROUP BY c.id ORDER BY c.igual, c.codigo", sala, ahora - ACTIVA, menos).map(x => x.nombre); }
  salasDe(c) { return c.admin ? this.todas('SELECT id, nombre FROM salas ORDER BY creada') : this.todas('SELECT s.id, s.nombre FROM miembros m JOIN salas s ON s.id = m.sala WHERE m.cuenta = ? AND m.fuera = 0 ORDER BY m.desde', c.id); }
  unirse({ sesion, codigo, ip }, ahora = Date.now()) {
    const c = this.de(sesion);
    if (!c) return { mal: 'Hay que volver a entrar.', fuera: true };
    if (this.#frena('sala ' + c.id, 15, 60, ahora)) return { mal: 'Demasiados intentos seguidos. Prueba más tarde.' };
    const s = this.una('SELECT * FROM salas WHERE codigo = ?', limpio(codigo, 20).toUpperCase().replace(/[^0-9A-Z]/g, '').replace(/O/g, '0').replace(/[IL]/g, '1'));
    if (!s) return { mal: 'Ese código no es de ninguna sala.' };
    const m = this.una('SELECT * FROM miembros WHERE sala = ? AND cuenta = ?', s.id, c.id);
    if (m?.fuera) return { mal: 'El administrador ha sacado esta cuenta de esa sala.' };
    if (!m) this.sql.exec('INSERT INTO miembros (sala, cuenta, desde) VALUES (?, ?, ?)', s.id, c.id, ahora);
    return { sala: { id: s.id, nombre: s.nombre }, salas: this.salasDe(c) };
  }
  hay({ sala }) { return { hay: !!this.una('SELECT 1 FROM salas WHERE id = ?', T(sala)) }; }
  /** ¿Puede entrar esta sesion en la sala? Lo pregunta la propia sala. */
  pase({ sesion, sala }) {
    const c = this.de(sesion), s = c && this.una('SELECT * FROM salas WHERE id = ?', T(sala));
    if (!c) return { mal: 'usuario' };
    if (!s) return { mal: 'sala' };
    const m = this.una('SELECT * FROM miembros WHERE sala = ? AND cuenta = ?', s.id, c.id);
    if (!c.admin && (!m || m.fuera)) return { mal: 'expulsado' };
    return { cuenta: c.id, ...this.#ficha(c), mudo: !!m?.mudo, sinchat: !!m?.sinchat, sala: s.nombre };
  }

  // ---------------------------------------------------------------- administrador
  /** Todo lo de aqui abajo, solo con la cuenta de administrador. */
  admin(que, d, ahora = Date.now()) {
    const c = this.de(d.sesion);
    if (!c?.admin) return { mal: 'Solo el administrador puede hacer esto.', fuera: !c };
    const f = DE_ADMIN.get(que);
    return f ? this[f](d, ahora) : { mal: 'Eso no existe.' };
  }
  _panel(d, ahora) {
    const m = this.todas('SELECT * FROM miembros'), en = new Map(this.todas("SELECT s.cuenta, s.en, q.nombre FROM sesiones s JOIN salas q ON q.id = s.en WHERE s.en <> '' AND s.vista > ?", ahora - ACTIVA).map(x => [x.cuenta, x]));
    return {
      cuentas: this.todas('SELECT id, nombre, codigo, admin, bloqueada, creada, vista, version FROM cuentas ORDER BY vista DESC').map(c => ({ ...c, activa: ahora - c.vista < ACTIVA && !c.bloqueada, en: en.has(c.id) ? 'la sala ' + en.get(c.id).nombre : '' })),
      salas: this.todas('SELECT * FROM salas ORDER BY creada').map(s => ({ id: s.id, nombre: s.nombre, codigo: s.codigo, creada: s.creada, dentro: [...en.values()].filter(x => x.en === s.id).length, miembros: m.filter(x => x.sala === s.id).map(({ cuenta, desde, mudo, sinchat, fuera }) => ({ cuenta, desde, mudo: !!mudo, sinchat: !!sinchat, fuera: !!fuera, dentro: en.get(cuenta)?.en === s.id })) })),
      avisos: this.todas('SELECT * FROM avisos ORDER BY cuando')
    };
  }
  _crearSala({ nombre }, ahora) {
    const s = { id: azar(12), nombre: limpio(nombre, 40) || 'Sala', codigo: '' };
    if (this.una('SELECT COUNT(*) AS n FROM salas').n >= SALAS) return { mal: `Ya hay ${SALAS} salas, que es el máximo. Borra alguna antes de crear otra.` };
    do { s.codigo = letras(8); } while (this.una('SELECT 1 FROM salas WHERE codigo = ?', s.codigo));
    this.sql.exec('INSERT INTO salas VALUES (?, ?, ?, ?)', s.id, s.nombre, s.codigo, ahora); return s;
  }
  /** Un codigo nuevo: el viejo deja de valer. Quien ya esta dentro sigue. */
  _codigoSala({ sala }) { let n; do { n = letras(8); } while (this.una('SELECT 1 FROM salas WHERE codigo = ?', n)); this.sql.exec('UPDATE salas SET codigo = ? WHERE id = ?', n, T(sala)); return { codigo: n }; }
  _borrarSala({ sala }) { this.#saca(T(sala)); this.sql.exec('DELETE FROM miembros WHERE sala = ?', T(sala)); this.sql.exec('DELETE FROM salas WHERE id = ?', T(sala)); return { avisa: [{ sala: T(sala), borrada: true }] }; }
  /** Deja de contar como que esta en esa sala, sin esperar a su siguiente señal. */
  #saca(sala, cuenta) { this.sql.exec("UPDATE sesiones SET en = '' WHERE en = ? AND en <> ''" + (cuenta ? ' AND cuenta = ?' : ''), sala, ...(cuenta ? [cuenta] : [])); }
  /** Silenciar, prohibir escribir, sacar o readmitir a alguien en una sala. */
  _miembro({ sala, cuenta, cambio }) {
    const m = this.una('SELECT m.* FROM miembros m JOIN cuentas c ON c.id = m.cuenta WHERE m.sala = ? AND m.cuenta = ? AND c.admin = 0', T(sala), T(cuenta));
    if (!m || !cambio || typeof cambio !== 'object') return { mal: 'Esa persona no está en la sala.' };
    for (const k of ['mudo', 'sinchat', 'fuera']) if (k in cambio) { m[k] = cambio[k] ? 1 : 0; this.sql.exec(`UPDATE miembros SET ${k} = ? WHERE sala = ? AND cuenta = ?`, m[k], m.sala, m.cuenta); }
    if (m.fuera) this.#saca(m.sala, m.cuenta);
    return { avisa: [{ sala: m.sala, cuenta: m.cuenta, mudo: !!m.mudo, sinchat: !!m.sinchat, fuera: !!m.fuera }] };
  }
  #susSalas(cuenta) { return this.todas('SELECT sala FROM miembros WHERE cuenta = ?', cuenta).map(m => ({ sala: m.sala, cuenta, fuera: true })); }
  /** Bloqueada no puede usar el programa en ningun equipo. */
  _bloquear({ cuenta, si }) {
    const c = this.una('SELECT * FROM cuentas WHERE id = ? AND admin = 0', T(cuenta)); if (!c) return { mal: 'Esa cuenta no existe.' };
    this.sql.exec('UPDATE cuentas SET bloqueada = ? WHERE id = ?', si ? 1 : 0, c.id); if (si) this.sql.exec("UPDATE sesiones SET en = '' WHERE cuenta = ?", c.id); return { avisa: si ? this.#susSalas(c.id) : [] };
  }
  _eliminar({ cuenta }) {
    const c = this.una('SELECT * FROM cuentas WHERE id = ? AND admin = 0', T(cuenta)); if (!c) return { mal: 'Esa cuenta no existe.' };
    const avisa = this.#susSalas(c.id);
    for (const t of ['miembros', 'sesiones', 'enlaces', 'avisos', 'listas', 'casas']) this.sql.exec(`DELETE FROM ${t} WHERE cuenta = ?`, c.id);
    this.sql.exec('DELETE FROM cuentas WHERE id = ?', c.id); return { avisa };
  }
  /** Para que alguien ponga una contraseña nueva. Vale un dia y una sola vez. */
  _enlace({ cuenta }, ahora) {
    const c = this.una('SELECT * FROM cuentas WHERE id = ?', T(cuenta)); if (!c) return { mal: 'Esa cuenta no existe.' };
    const t = azar(32);
    this.sql.exec('DELETE FROM enlaces WHERE cuenta = ? OR hasta < ?', c.id, ahora); this.sql.exec('INSERT INTO enlaces VALUES (?, ?, ?)', hash(t), c.id, ahora + DIA); this.sql.exec('DELETE FROM avisos WHERE cuenta = ?', c.id);
    return { enlace: t, nombre: c.nombre };
  }
  _descartar({ cuenta }) { this.sql.exec('DELETE FROM avisos WHERE cuenta = ?', T(cuenta)); return {}; }
}
