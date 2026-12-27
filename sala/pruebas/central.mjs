// Cuentas, salas y permisos: lo que se puede, lo que no, y quien.
import { createHash } from 'node:crypto';
import { Central, ACTIVA, SALAS, PASAN } from '../servidor/central.js';
import { redDe } from '../servidor/puertas.js';
import { memoria } from './servidor.mjs';
let mal = 0, t = Date.UTC(2026, 11, 24, 20);
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (ok ? '' : '  (' + JSON.stringify(dato) + ')')); if (!ok) mal++; };
const k = q => createHash('sha256').update(q).digest('hex'); const sql = memoria(), ENLACE = k('enlace del administrador'), c = new Central(sql, { alta: ENLACE, jefe: 'Mando' }, t);
const alta = (nombre, clave, x = {}) => c.registrar({ nombre, clave: k(clave), ip: '1.' + nombre, ...x }, t), entra = (nombre, clave, ip = '9') => c.entrar({ nombre, clave: k(clave), ip }, t), jefe = (que, d = {}) => c.admin(que, { sesion: mando.sesion, ...d }, t);
ver('por el programa nadie se hace administrador', alta('Ana', 'uno', { alta: ENLACE, admin: 1 }).admin === false);
ver('la cuenta del administrador ya está, y sin su enlace no se entra', !!entra('Mando', '').mal && c.quien({ enlace: ENLACE }, t).nombre === 'Mando' && !!c.quien({ enlace: k('otro') }, t).mal);
c.cambiar({ enlace: ENLACE, clave: k('larga y secreta') }, t); const mando = entra('mando', 'larga y secreta');
ver('con el enlace pone su contraseña, y ya es el administrador', mando.admin === true && /^[0-9A-Z]{4}-[0-9A-Z]{4}$/.test(mando.codigo));
const aMedias = memoria(), jefes = d => new Central(aMedias, d, t).todas('SELECT nombre FROM cuentas WHERE admin = 1').map(x => x.nombre).join();
ver('si las claves llegan de una en una, espera al nombre para crearla', jefes({}) === '' && jefes({ alta: ENLACE }) === '' && jefes({ alta: ENLACE, jefe: ' ' }) === '' && jefes({ alta: ENLACE, jefe: 'Mando' }) === 'Mando');
new Central(sql, { alta: ENLACE, jefe: 'Mando' }, t); ver('el enlace no vale dos veces, aunque se reinicie el servidor', !!c.quien({ enlace: ENLACE }, t).mal && c.todas('SELECT * FROM cuentas WHERE admin = 1').length === 1);
new Central(sql, { alta: k('otro enlace'), jefe: 'Otro' }, t); ver('si la pierde, con un valor nuevo sale otro enlace para la misma cuenta', c.quien({ enlace: k('otro enlace') }, t).codigo === mando.codigo && !!entra('Mando', 'larga y secreta').sesion && !!c.quien({ enlace: k('otro enlace') }, t + 31 * 86_400_000).mal);
ver('nadie puede llamarse como el administrador', !!alta('mándo', 'z').mal && !!alta('ＭＡＮＤＯ', 'z').mal);
ver('y si es él, se le dice cómo entrar', alta('Mando', 'z').mal === 'Ese nombre es del administrador. Si es tu cuenta, pulsa «Entrar con una cuenta que ya existe»; si no, elige otro.', alta('Mando', 'z'));
const beto = alta('Beto', 'dos'), beto2 = alta('BETO', 'tres');
ver('dos personas pueden llamarse igual, con códigos distintos', beto2.sesion && beto.codigo !== beto2.codigo && !!alta('beto', 'dos').mal);
ver('cada una entra en la suya', entra('beto', 'dos').codigo === beto.codigo && entra('Beto', 'tres').codigo === beto2.codigo);
ver('con otra contraseña no', !!entra('Beto', 'cuatro').mal && !!c.entrar({ nombre: 'Beto', ip: '9' }, t).mal);
ver('la contraseña no se guarda', !JSON.stringify(c.todas('SELECT * FROM cuentas')).includes(k('dos')) && !JSON.stringify(c.todas('SELECT * FROM sesiones')).includes(beto.sesion));
for (let i = 0; i < 14; i++) entra('Ana', 'prueba ' + i, 'malo'); ver('no se pueden probar contraseñas sin parar', /intentos/.test(entra('Ana', 'uno', 'otra').mal)); ver('pero quien falla a propósito desde otro sitio no la deja sin entrar en su casa', !!entra('Ana', 'uno', '1.Ana').sesion); t += 16 * 60_000; ver('y pasado un rato se puede entrar', !!entra('Ana', 'uno').sesion);
for (let i = 0; i < 14; i++) entra('Ana', 'de cerca ' + i, '1.Ana'); ver('en su casa también hay un tope, y no afecta a los demás sitios', /intentos/.test(entra('Ana', 'uno', '1.Ana').mal) && !!entra('Ana', 'uno', 'otra').sesion);
for (let i = 0; i < 14; i++) entra('Beto', 'del otro ' + i, '1.BETO'); ver('llamarse igual que alguien no da más intentos con su cuenta', /intentos/.test(entra('Beto', 'dos', 'otra').mal)); t += 16 * 60_000;
let colados = 0; for (let r = 0; r < 20; r++) { for (let i = 0; i < 12; i++) colados += /no son correctos/.test(entra('Ana', `poco a poco ${r} ${i}`, 'malo' + r).mal); t += 16 * 60_000; }
ver('ni poco a poco: 40 al día como mucho', colados === 40 && /en un día/.test(entra('Ana', 'uno', 'casa').mal), colados);
c.cambiar({ enlace: jefe('enlace', { cuenta: jefe('panel').cuentas.find(x => x.nombre === 'Ana').id }).enlace, clave: k('uno') }, t); ver('y con un enlace del administrador se entra sin esperar', !!entra('Ana', 'uno', 'casa').sesion);

ver('cuentan como la misma conexión todas las direcciones de una casa', redDe('2800:e2:1:2:a:b:c:d') === '2800:e2:1:2' && redDe('2800:E2:1:2::9') === '2800:e2:1:2' && redDe('2800:e2::9') === '2800:e2:0:0' && redDe('::1') === '0:0:0:0' && redDe('190.1.2.3') === '190.1.2.3' && redDe('') === '');

const sala = jefe('crearsala', { nombre: 'Los <panas>' });
ver('el administrador crea una sala y le da un código', sala.nombre === 'Los panas' && /^[0-9A-Z]{8}$/.test(sala.codigo));
ver('los demás no pueden', !!c.admin('crearsala', { sesion: beto.sesion, nombre: 'x' }, t).mal && !!c.admin('panel', { sesion: beto.sesion }, t).mal && !!c.admin('panel', {}, t).mal && !!c.admin('constructor', { sesion: mando.sesion }, t).mal);
ver('se sabe qué salas existen', c.hay({ sala: sala.id }).hay && !c.hay({ sala: 'f'.repeat(24) }).hay && !c.hay({}).hay);
ver('sin código no se entra', c.pase({ sesion: beto.sesion, sala: sala.id }).mal === 'expulsado' && !!c.unirse({ sesion: beto.sesion, codigo: 'XXXXXXXX' }, t).mal);
ver('con él sí, y la sala se queda en su lista', c.unirse({ sesion: beto.sesion, codigo: sala.codigo.slice(0, 4).toLowerCase() + ' - ' + sala.codigo.slice(4) }, t).sala?.id === sala.id && c.latido({ sesion: beto.sesion, version: '2.8' }, t).salas.length === 1 && c.pase({ sesion: beto.sesion, sala: sala.id }).nombre === 'Beto');
ver('desde otro equipo, con su cuenta, también', c.latido({ sesion: entra('Beto', 'dos').sesion }, t).salas[0]?.nombre === 'Los panas');
{ // Quien hay en cada sala lo dice cada equipo con su señal.
  const S = sala.id, otra = jefe('crearsala', { nombre: 'Otra' }), pc2 = entra('Beto', 'dos'), señal = (quien, en, mas = 0) => c.latido({ sesion: quien.sesion, version: '2.9', sala: en }, t + mas);
  const hay = (mas = 0, id = S, quien = mando) => señal(quien, '', mas).salas.find(x => x.id === id)?.dentro.join(), cuenta = (mas = 0) => jefeEn(mas, 'panel').cuentas.find(x => x.codigo === beto.codigo).en;
  ver('en una sala vacía no hay nadie', hay() === '' && hay(0, otra.id) === '' && cuenta() === '');
  const suya = señal(beto, S).salas[0]; ver('al entrar, los demás lo ven, y solo en esa sala', hay() === 'Beto' && hay(0, otra.id) === '' && suya.dentro.length === 0, suya);
  const q = jefe('panel').salas.find(x => x.id === S); ver('y el administrador, en su panel', cuenta() === 'la sala Los panas' && q.dentro === 1 && q.miembros.find(m => m.dentro)?.cuenta === jefe('panel').cuentas.find(x => x.codigo === beto.codigo).id);
  señal(pc2, ''); ver('su otro equipo, que no está en la sala, no lo cambia', hay() === 'Beto');
  señal(pc2, S); ver('con los dos dentro cuenta una vez', hay() === 'Beto' && jefe('panel').salas.find(x => x.id === S).dentro === 1); señal(beto, ''); ver('y sigue dentro hasta que sale el último', hay() === 'Beto' && (señal(pc2, ''), hay()) === '');
  const ajeno = señal(beto2, S); ver('quien no tiene el código ni la ve ni puede decir que está', ajeno.salas.length === 0 && hay() === '');
  for (const x of [null, 5, {}, [S], S + "' OR 1=1", 'f'.repeat(24)]) señal(beto, x); ver('ni vale decir cualquier cosa', hay() === '' && cuenta() === '');
  señal(beto, S); ver('si su equipo se apaga de golpe, deja de contar a los siete minutos', hay(ACTIVA - 1) === 'Beto' && hay(ACTIVA + 1) === '' && cuenta(ACTIVA + 1) === '');
  c.salir({ sesion: pc2.sesion }); señal(beto, S); c.salir({ sesion: beto.sesion }); ver('y al cerrar la sesión, en el acto', hay() === ''); beto.sesion = entra('Beto', 'dos').sesion;
  jefe('borrarsala', { sala: otra.id });
}
const p = jefe('panel'), B = p.cuentas.find(x => x.codigo === beto.codigo), dentro = () => c.latido({ sesion: mando.sesion }, t).salas[0].dentro.join(), entraEn = () => c.latido({ sesion: beto.sesion, sala: sala.id }, t);
ver('ve todas las cuentas y cuáles están activas', p.cuentas.length === 4 && B.activa && !jefeEn(ACTIVA + 1, 'panel').cuentas.find(x => x.id === B.id).activa && !('clave' in B) && !('sal' in B));
function jefeEn(mas, que, d = {}) { return c.admin(que, { sesion: mando.sesion, ...d }, t + mas); }
let r = jefe('miembro', { sala: sala.id, cuenta: B.id, cambio: { mudo: true, sinchat: true } }); ver('puede silenciar y prohibir escribir', r.avisa[0].mudo && r.avisa[0].sinchat && c.pase({ sesion: beto.sesion, sala: sala.id }).mudo);
entraEn(); jefe('miembro', { sala: sala.id, cuenta: B.id, cambio: { mudo: true } }); ver('silenciado, sigue dentro', dentro() === 'Beto');
jefe('miembro', { sala: sala.id, cuenta: B.id, cambio: { fuera: true } }); ver('al sacarlo se deja de ver enseguida, aunque su equipo diga que sigue', dentro() === '' && (entraEn(), dentro()) === '');
ver('y sacar de la sala: con el código tampoco vuelve', c.pase({ sesion: beto.sesion, sala: sala.id }).mal === 'expulsado' && /sacado/.test(c.unirse({ sesion: beto.sesion, codigo: sala.codigo }, t).mal) && c.latido({ sesion: beto.sesion }, t).salas.length === 0);
jefe('miembro', { sala: sala.id, cuenta: B.id, cambio: { fuera: false, mudo: false } }); ver('o readmitir', !c.pase({ sesion: beto.sesion, sala: sala.id }).mal && !c.pase({ sesion: beto.sesion, sala: sala.id }).mudo);
const nuevo = jefe('codigosala', { sala: sala.id }).codigo; ver('puede cambiar el código', nuevo !== sala.codigo && !!c.unirse({ sesion: beto2.sesion, codigo: sala.codigo }, t).mal && !!c.unirse({ sesion: beto2.sesion, codigo: nuevo }, t).sala && !c.pase({ sesion: beto.sesion, sala: sala.id }).mal);

const L = '[{"id":"1","nombre":"Mía","canciones":[]}]'; ver('sus listas de canciones van con la cuenta', c.traer({ sesion: beto.sesion }).listas === '[]' && c.guardar({ sesion: beto.sesion, listas: L }, t).cuando === t && c.traer({ sesion: entra('Beto', 'dos').sesion }).listas === L && c.latido({ sesion: beto.sesion }, t).listas === t && c.traer({ sesion: beto2.sesion }).cuando === 0);
{
  const s = beto.sesion, de = (...x) => JSON.stringify(x.map(([id, ...r]) => ({ id, nombre: id, canciones: r.map(ref => ({ ref })) }))), son = () => JSON.parse(c.traer({ sesion: s }).listas).map(q => q.id + ':' + q.canciones.map(x => x.ref)).join(' ');
  const base = c.guardar({ sesion: s, listas: de(['a', 1, 2]), desde: c.traer({ sesion: s }).cuando }, t), uno = c.guardar({ sesion: s, listas: de(['a', 1], ['b', 5]), desde: base.cuando }, t);
  ver('quien tiene lo último lo cambia como quiera, y también puede quitar', !uno.listas && uno.cuando > base.cuando && son() === 'a:1 b:5', son());
  const dos = c.guardar({ sesion: s, listas: de(['a', 1, 2, 3], ['c', 7]), desde: base.cuando }, t); ver('si se cambian en dos equipos a la vez, se juntan y no se pierde ninguna', dos.listas === c.traer({ sesion: s }).listas && son() === 'a:1,2,3 c:7 b:5', son());
  ver('en un equipo nuevo, tampoco si se añade algo antes de que lleguen', !!c.guardar({ sesion: s, listas: de(['d', 9]), desde: 0 }, t).listas && son() === 'd:9 a:1,2,3 c:7 b:5', son());
  c.sql.exec('INSERT OR REPLACE INTO listas VALUES (?, ?, ?)', c.de(s).id, '[1,null,{"canciones":5},{"id":"z","canciones":[null,{"ref":1}]}]', t); ver('y aguanta listas raras', c.guardar({ sesion: s, listas: '[{"id":"z","canciones":[null]}]', desde: 1 }, t).cuando > 0 && c.guardar({ sesion: s, listas: '[roto]', desde: 1 }, t).cuando > 0);
  c.guardar({ sesion: s, listas: L, desde: c.traer({ sesion: s }).cuando }, t);
}
ver('y no se puede guardar otra cosa, ni sin cuenta', [null, '{}', 'x', '[' + ' '.repeat(600_000) + ']', { toString: 1 }].every(x => !!c.guardar({ sesion: beto.sesion, listas: x }, t).mal) && !!c.guardar({ listas: L }, t).mal && !!c.traer({}).mal && c.traer({ sesion: beto.sesion }).listas === L);
c.olvido({ nombre: 'ANA', ip: '5' }, t); const A = p.cuentas.find(x => x.nombre === 'Ana');
ver('quien olvida la contraseña avisa al administrador', c.latido({ sesion: mando.sesion }, t).avisos === 1 && jefe('panel').avisos[0].cuenta === A.id && !('avisos' in c.latido({ sesion: beto.sesion }, t)));
ver('y a quien pregunta no se le dice si la cuenta existe', JSON.stringify(c.olvido({ nombre: 'Nadie', ip: '5' }, t)) === '{}');
const vieja = entra('Ana', 'uno').sesion, e = jefe('enlace', { cuenta: A.id });
ver('el enlace enseña de quién es', c.quien({ enlace: e.enlace }, t).nombre === 'Ana' && !!c.quien({ enlace: k('inventado') }, t).mal);
ver('con él se pone otra contraseña y se entra con ella', c.cambiar({ enlace: e.enlace, clave: k('nueva') }, t).nombre === 'Ana' && !!entra('Ana', 'nueva').sesion && !!entra('Ana', 'uno').mal);
ver('vale una sola vez, y donde estaba abierta se cierra', !!c.cambiar({ enlace: e.enlace, clave: k('otra') }, t).mal && c.de(vieja) === null && jefe('panel').avisos.length === 0);
const e2 = jefe('enlace', { cuenta: A.id }); ver('y solo un día', !!c.quien({ enlace: e2.enlace }, t + 86_400_001).mal);

entraEn(); r = jefe('bloquear', { cuenta: B.id, si: true }); ver('al bloquearla deja de estar en la sala', dentro() === ''); ver('una cuenta bloqueada no puede usar el programa', r.avisa.length === 1 && c.latido({ sesion: beto.sesion }, t).bloqueada === true && entra('Beto', 'dos').bloqueada === true && c.pase({ sesion: beto.sesion, sala: sala.id }).mal === 'usuario');
jefe('bloquear', { cuenta: B.id, si: false }); ver('y al desbloquearla sigue como estaba', c.latido({ sesion: beto.sesion }, t).salas.length === 1);
ver('al desbloquearla no aparece dentro hasta que entre', dentro() === '' && (entraEn(), dentro()) === 'Beto'); jefe('eliminar', { cuenta: B.id }); ver('al eliminarla tampoco queda dentro', dentro() === ''); ver('eliminada, desaparece', c.latido({ sesion: beto.sesion }, t).fuera === true && !!entra('Beto', 'dos').mal && !!entra('Beto', 'tres').sesion);
const yo = jefe('panel').cuentas.find(x => x.admin); ver('el administrador no se puede borrar ni bloquear a sí mismo', !!jefe('eliminar', { cuenta: yo.id }).mal && !!jefe('bloquear', { cuenta: yo.id, si: true }).mal);
for (const x of [null, 5, [], {}, { toString: 1 }]) { c.registrar({ nombre: x, clave: x, alta: undefined, ip: 'raro' }, t); c.entrar({ nombre: x, clave: x, ip: 'raro' }, t); c.latido({ sesion: x }, t); c.unirse({ sesion: mando.sesion, codigo: x }, t); jefe('miembro', { sala: x, cuenta: x, cambio: x }); jefe('enlace', { cuenta: x }); c.quien({ enlace: x }, t); }
ver('aguanta datos raros', jefe('panel').cuentas.length === 3);
c.latido({ sesion: beto2.sesion, sala: sala.id }, t); jefe('borrarsala', { sala: sala.id }); ver('y puede borrar la sala', jefe('panel').salas.length === 0 && c.todas("SELECT * FROM sesiones WHERE en <> ''").length === 0 && c.latido({ sesion: beto2.sesion }, t).salas.length === 0);
{ // Lo que puede pasar en un dia de un equipo a otro por el servidor, entre todas las salas.
  const HOY = Date.UTC(2026, 11, 25, 23, 59), MANANA = HOY + 2 * 60_000; c.paso({ mas: PASAN - 1 }, HOY); const justo = c.paso({}, HOY).queda; c.paso({ mas: 1 }, HOY);
  ver('lo que pasa por el servidor se acaba, y al día siguiente vuelve', justo && !c.paso({}, HOY).queda && !new Central(sql, { alta: ENLACE, jefe: 'Mando' }, t).paso({ mas: 5 }, HOY).queda && c.paso({ mas: 1 }, MANANA).queda && c.todas('SELECT * FROM paso').length === 1);
  ver('y siempre deja sitio para entrar y para el chat: el plan gratuito da cien mil peticiones y cuenta veinte mensajes como una', PASAN / 20 <= 70_000);
}
for (let i = 1; i <= SALAS; i++) jefe('crearsala', { nombre: 'Sala ' + i });
r = jefe('crearsala', { nombre: 'una más' }); ver('caben doce salas, y al llegar se dice qué hacer', jefe('panel').salas.length === 12 && r.mal === 'Ya hay 12 salas, que es el máximo. Borra alguna antes de crear otra.', r);
jefe('borrarsala', { sala: jefe('panel').salas[0].id }); ver('al borrar una, cabe otra', !!jefe('crearsala', { nombre: 'una más' }).codigo && jefe('panel').salas.length === 12);
process.exit(mal ? 1 : 0);
