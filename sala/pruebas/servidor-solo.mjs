// La sala, sin navegador: presenta, reenvia solo a quien toca, guarda el chat, aplica lo que decide el administrador y aguanta
// mensajes raros. Y las puertas del servidor.
import { arrancar, estira, memoria, ALTA } from './servidor.mjs';
import { Sala } from '../servidor/logica.js';
import { randomUUID } from 'node:crypto';
const P = 8771, s = await arrancar(P), U = `http://127.0.0.1:${P}`;
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (ok || dato === undefined ? '' : '  (' + JSON.stringify(dato) + ')')); if (!ok) mal++; };
const espera = ms => new Promise(r => setTimeout(r, ms));
const entra = async (u, sala = u.sala.id, hola = true) => {
  const w = new WebSocket(`ws://127.0.0.1:${P}/sala/${sala}`), l = [];
  w.onmessage = e => l.push(e.data === 'pong' ? 'pong' : JSON.parse(e.data));
  await new Promise((r, x) => { w.onopen = r; w.onerror = x; });
  const c = { w, l, u, di: o => w.send(typeof o === 'string' ? o : JSON.stringify(o)), ultimo: t => l.findLast(m => m.t === t), cerrada: false };
  w.onclose = () => { c.cerrada = true; };
  if (hola) { c.di({ t: 'hola', sesion: u.sesion, estado: { micro: true, sonido: true } }); await espera(70); }
  return c;
};
const api = async (que, d, cab = {}) => { const r = await fetch(U + '/api/' + que, { method: 'POST', body: typeof d === 'string' ? d : JSON.stringify(d), headers: cab }); return r.ok ? r.json() : r.status; };
const A = 'Sala A', uAna = await s.usuario('ana', 'Ana', A), uBeto = await s.usuario('beto', 'Beto', A), uOtra = await s.usuario('otra', 'Otra', 'Sala B');
const ana = await entra(uAna), beto = await entra(uBeto), otra = await entra(uOtra);
ver('quien llega ve a los que ya estaban', beto.ultimo('dentro').gente.length === 1 && beto.ultimo('dentro').gente[0].nombre === 'Ana' && beto.ultimo('dentro').sala === A);
ver('y a los demás les avisa, sin enseñar su sesión', ana.ultimo('entra')?.codigo === uBeto.codigo && !JSON.stringify(ana.l).includes(uBeto.sesion));
ver('otra sala es otra sala', otra.ultimo('dentro').gente.length === 0 && !otra.ultimo('entra'));
const colado = await entra(uOtra, uAna.sala.id), falso = await entra({ sesion: 'a'.repeat(64) }, uAna.sala.id);
ver('sin haber puesto el código no se entra', colado.ultimo('fuera')?.por === 'expulsado' && falso.ultimo('fuera')?.por === 'usuario' && !colado.ultimo('historia'));
ana.di({ t: 'a', para: beto.ultimo('dentro').id, d: 'solo para Beto' }); await espera(60);
ver('lo que es para uno solo le llega a uno', beto.ultimo('a')?.d === 'solo para Beto' && beto.ultimo('a').de === ana.ultimo('dentro').id);
otra.di({ t: 'a', para: ana.ultimo('dentro').id, d: 'intruso' }); const mudo = await entra(uAna, uAna.sala.id, false); mudo.di({ t: 'a', para: ana.ultimo('dentro').id, d: 'x' }); mudo.di({ t: 'm', id: randomUUID(), texto: 'x' }); await espera(80);
ver('desde otra sala o sin presentarse no se llega a nadie', !ana.ultimo('a') && !ana.ultimo('m')); mudo.w.close();

const id1 = randomUUID(); ana.di({ t: 'm', id: id1, texto: '  Hola, <b>panas</b>  ' }); await espera(60); ana.di({ t: 'm', id: id1, texto: 'repetido' }); await espera(60);
ver('un mensaje llega a todos una sola vez, con quien lo escribe de verdad', beto.l.filter(m => m.t === 'm').length === 1 && beto.ultimo('m').m.texto === 'Hola, <b>panas</b>' && beto.ultimo('m').m.de === uAna.codigo && ana.ultimo('m').m.id === id1);
const idFoto = randomUUID(); beto.di({ t: 'm', id: randomUUID(), archivo: { id: idFoto, nombre: 'foto.png', tam: 5, tipo: 'image/png', foto: true }, foto: 'data:image/webp;base64,AAAA' }); await espera(60);
beto.di({ t: 'm', id: randomUUID(), archivo: { id: randomUUID(), nombre: 'malo', tam: 5, tipo: 'x', foto: true }, foto: 'data:text/html;base64,AAAA' }); ana.di({ t: 'foto', id: idFoto }); await espera(60);
ver('las fotos se guardan, y solo si son fotos', ana.ultimo('foto').datos === 'data:image/webp;base64,AAAA' && ana.l.filter(m => m.t === 'm').length === 2);
ana.di({ t: 'm', id: randomUUID(), archivo: { id: idFoto, nombre: 'otra.png', tam: 5, tipo: 'image/png', foto: true }, foto: 'data:image/webp;base64,BBBB' }); await espera(60); ana.di({ t: 'foto', id: idFoto }); await espera(60);
ver('nadie puede cambiar la foto que ha puesto otra persona', ana.ultimo('foto').datos === 'data:image/webp;base64,AAAA' && ana.l.filter(m => m.t === 'm').length === 2);
for (let i = 0; i < 70; i++) ana.di({ t: 'm', id: randomUUID(), texto: 'mensaje ' + i }); await espera(250);
const uCaro = await s.usuario('caro', 'Caro', A), caro = await entra(uCaro), h = caro.ultimo('historia');
ver('quien entra ve lo que se había hablado, en orden', h.l.length === 60 && h.l.at(-1).texto === 'mensaje 69' && h.l[0].texto === 'mensaje 10' && h.mas === true);
caro.di({ t: 'antes', n: h.l[0].n }); await espera(60); ver('y puede ver lo de antes', caro.ultimo('historia').l[0].texto === 'Hola, <b>panas</b>' && caro.ultimo('historia').mas === false && caro.ultimo('historia').l.length === 12);
caro.di({ t: 'borra', id: id1 }); await espera(60); const sigue = !ana.ultimo('borrado'); ana.di({ t: 'borra', id: id1 }); await espera(60); ver('cada uno borra solo lo suyo', sigue && caro.ultimo('borrado')?.id === id1);
{ // Una cuenta que no para, en una sala aparte y sin red.
  const sql = memoria(), q = new Sala(sql), dice = [], HOY = Date.UTC(2026, 11, 24), yo = { datos: { id: 'x', cuenta: 'c', codigo: 'c', nombre: 'Pesado' }, enviar: o => dice.push(o), cerrar() {} };
  const pon = (cuando, d) => { dice.length = 0; q.mensaje(yo, JSON.stringify({ t: 'm', id: randomUUID(), texto: 'x', ...d }), [yo], null, cuando); return dice[0]; }, foto = { archivo: { id: randomUUID(), nombre: 'f', tam: 1, tipo: 'image/png', foto: true }, foto: 'data:image/webp;base64,' + 'A'.repeat(899_000) };
  let mensajes = 0, fotos = 0; while (mensajes < 9000 && pon(HOY + mensajes).t === 'm') mensajes++; while (fotos < 900 && pon(HOY + 864e5, { ...foto, archivo: { ...foto.archivo, id: randomUUID() } }).t === 'm') fotos++;
  ver('una sola cuenta no puede llenar la memoria del servidor', mensajes === 4000 && fotos === 111 && pon(HOY + 864e5, foto).por === 'tope' && pon(HOY + 2 * 864e5).t === 'm', [mensajes, fotos]);
  const p = new Sala(memoria(), 3_000_000), quedan = () => p.sql.exec('SELECT id FROM fotos ORDER BY rowid').toArray().map(f => f.id), ids = Array.from({ length: 5 }, () => randomUUID()); let ultimo;
  for (const id of ids) p.mensaje(yo, JSON.stringify({ t: 'm', id: ultimo = randomUUID(), ...foto, archivo: { ...foto.archivo, id } }), [yo], null, HOY); const antes = quedan(); p.mensaje(yo, JSON.stringify({ t: 'borra', id: ultimo }), [yo], null, HOY);
  ver('si una sala se llena, se van las fotos más antiguas y los mensajes se quedan', antes.join() === ids.slice(2).join() && p.historia().l.length === 4 && quedan().length === 2 && p.sql.exec('SELECT lleva FROM gasto WHERE cuenta = ?', '').toArray()[0].lleva < 1_900_000, [antes.length, quedan().length]);
  q.sql = { exec: (o, ...v) => { if (/^INSERT/.test(o)) throw new Error('SQLITE_FULL'); return sql.exec(o, ...v); } }; const era = console.error; console.error = () => {}; ver('y si no queda sitio, lo dice', pon(HOY + 2 * 864e5).por === 'lleno'); console.error = era;
}
for (const x of ['', '{', 'null', '[]', '7', '{"t":"a"}', '{"t":"hola"}', '{"t":"estado","estado":null}', '{"t":"m","id":5,"texto":{}}', '{"t":"antes","n":"x"}', '{"t":"foto"}', '{"t":"borra","id":[]}', '{"t":"m","id":"' + randomUUID() + '","archivo":"x"}']) ana.di(x);
await espera(80); ana.di('ping'); await espera(60); ver('aguanta mensajes raros y sigue viva', ana.l.at(-1) === 'pong');
caro.di({ t: 'estado', estado: { micro: false, sonido: true, pantalla: true, juego: 1, veneno: 1 } }); await espera(60);
ver('el estado llega a los demás, solo con lo que toca', JSON.stringify(ana.ultimo('estado').estado) === '{"micro":false,"sonido":true,"pantalla":true,"juego":true,"musica":false}');

// ---------------------------------------------------------------- lo que un equipo no puede mandar directamente a otro
/** El programa de alguien, con el permiso que le dieron a su ventana. */
const tubo = async (c, permiso = c.ultimo('dentro').paso, sala = c.u.sala.id) => {
  const w = new WebSocket(`ws://127.0.0.1:${P}/sala/${sala}/paso`), t = { w, l: [], trozos: [], cerrado: false }; w.binaryType = 'arraybuffer'; w.onclose = () => { t.cerrado = true; };
  w.onmessage = e => typeof e.data === 'string' ? t.l.push(JSON.parse(e.data)) : t.trozos.push(Buffer.from(e.data)); await new Promise((r, x) => { w.onopen = r; w.onerror = x; });
  w.send(JSON.stringify({ t: 'paso', id: c.ultimo('dentro')?.id, clave: permiso })); await espera(60); t.ip = t.l[0]?.ip; return t;
};
const trozo = (ip, suyo, mio, x) => { const b = Buffer.alloc(10 + x.length); ip.split('.').forEach((n, i) => { b[i] = n; }); b.writeUInt16BE(suyo, 4); b.writeUInt16BE(mio, 6); b.writeUInt16BE(x.length, 8); b.write(x, 10, 'latin1'); return b; };
const tAna = await tubo(ana), tBeto = await tubo(beto), tOtra = await tubo(otra), IP = /^10(\.\d{1,3}){3}$/;
ver('cada programa abre su paso y recibe una dirección inventada', [tAna, tBeto, tOtra].every(t => IP.test(t.ip) && !t.cerrado) && new Set([tAna.ip, tBeto.ip, tOtra.ip]).size === 3, [tAna.l, tBeto.l]);
const sinPermiso = [await tubo(ana, 'a'.repeat(36)), await tubo(ana, ''), await tubo(ana, null), await tubo(ana, ana.ultimo('dentro').paso, uOtra.sala.id)];
ver('sin el permiso, o con el de otra sala, no', sinPermiso.every(t => t.cerrado && t.l[0].por === 'permiso') && !tAna.cerrado && !JSON.stringify(beto.l).includes(ana.ultimo('dentro').paso));
tAna.w.send(Buffer.concat([trozo(tBeto.ip, 1100, 1024, 'hola'), trozo('10.0.0.1', 1, 2, 'a nadie'), trozo(tAna.ip, 1, 2, 'a si misma'), trozo(tOtra.ip, 1, 2, 'a otra sala'), trozo(tBeto.ip, 1101, 1025, '')])); await espera(60);
ver('lo que manda uno le llega solo a quien va, junto y diciendo de quién es', tBeto.trozos.length === 1 && tBeto.trozos[0].equals(Buffer.concat([trozo(tAna.ip, 1100, 1024, 'hola'), trozo(tAna.ip, 1101, 1025, '')])) && !tAna.trozos.length && !tOtra.trozos.length, tBeto.trozos.map(String));
const mudoT = new WebSocket(`ws://127.0.0.1:${P}/sala/${uAna.sala.id}/paso`); await new Promise(r => { mudoT.onopen = r; }); mudoT.send(trozo(tBeto.ip, 1, 2, 'intruso')); for (const x of [Buffer.alloc(0), Buffer.alloc(9), Buffer.alloc(10), Buffer.alloc(65, 255), trozo(tBeto.ip, 1, 2, 'cortado').subarray(0, 14)]) tAna.w.send(x); await espera(60);
ver('sin presentarse no se llega a nadie, y aguanta trozos estropeados', tBeto.trozos.length === 1 && !tAna.cerrado && !tBeto.cerrado); mudoT.close();
const tAna2 = await tubo(ana); ver('si vuelve tras un corte, conserva la dirección y se queda con el sitio', tAna2.ip === tAna.ip && tAna.cerrado); tBeto.w.send(trozo(tAna.ip, 5, 6, 'sigo')); await espera(60); ver('y le llega lo que le mandan', String(tAna2.trozos[0]?.subarray(10)) === 'sigo');
s.central.paso({ mas: 2_000_000 }); tAna2.w.send(trozo(tBeto.ip, 1, 2, 'x')); await espera(60); const tarde = await tubo(ana); ver('cuando se acaba lo del día, se dice y se corta', [tAna2, tBeto, tarde].every(t => t.cerrado && t.l.at(-1).por === 'tope')); s.central.sql.exec('DELETE FROM paso');
const tAna3 = await tubo(ana), dora = await entra(await s.usuario('dora', 'Dora', A)), tDora = await tubo(dora); dora.di({ t: 'adios' }); await espera(60); ver('quien sale de la sala se queda sin paso', tDora.cerrado && !tAna3.cerrado); dora.w.close(); await espera(60);

const p = await s.admin('panel'), sala = p.salas.find(x => x.nombre === A), B = p.cuentas.find(c => c.codigo === uBeto.codigo).id, orden = cambio => s.admin('miembro', { sala: sala.id, cuenta: B, cambio });
await orden({ mudo: true, sinchat: true }); await espera(50); const n = ana.l.length; beto.di({ t: 'm', id: randomUUID(), texto: 'no debería' }); await espera(60);
ver('el administrador silencia y prohíbe escribir, y se nota al momento', beto.ultimo('permisos').sinchat === true && ana.ultimo('permisos').mudo === true && !('sinchat' in ana.ultimo('permisos')) && beto.ultimo('nochat') && !ana.l.slice(n).some(m => m.t === 'm'));
await orden({ mudo: false, sinchat: false }); await espera(50); beto.di({ t: 'm', id: randomUUID(), texto: 'ahora sí' }); await espera(60); ver('y lo puede quitar', ana.ultimo('m').m.texto === 'ahora sí');
const tBeto3 = await tubo(beto); await orden({ fuera: true }); await espera(80); ver('al sacarlo, se va en el acto y no puede volver', beto.ultimo('fuera')?.por === 'expulsado' && beto.cerrada && tBeto3.cerrado && (await tubo(beto)).l[0].por === 'permiso' && ana.ultimo('sale')?.ya === true && (await entra(uBeto)).ultimo('fuera')?.por === 'expulsado');
await orden({ fuera: false }); const beto2 = await entra(uBeto), beto3 = await entra(uBeto); await espera(60);
ver('la misma cuenta en otro equipo se queda con el sitio, sin decir que se fue', beto2.ultimo('fuera')?.por === 'otra' && beto2.cerrada && beto3.ultimo('dentro').gente.length === 2 && ana.l.slice(-2).every(m => m.t !== 'sale'));
await s.admin('bloquear', { cuenta: B, si: true }); await espera(80); ver('una cuenta bloqueada sale de sus salas', beto3.ultimo('fuera')?.por === 'expulsado' && (await entra(uBeto)).ultimo('fuera')?.por === 'usuario');
const muchos = []; for (let i = 0; i < 9; i++) muchos.push(await entra(await s.usuario('n' + 'abcdefghi'[i], 'n' + i, A)));
ver('con 10 personas, la siguiente no entra', muchos.at(-1).ultimo('fuera')?.por === 'llena' && muchos.filter(m => m.ultimo('dentro')).length === 8);

const nueva = await api('registrar', { nombre: 'Por la puerta', clave: estira('Por la puerta', 'cualquiera') });
ver('por la puerta se crea la cuenta y se entra', !!nueva.sesion && (await api('entrar', { nombre: 'por la PUERTA', clave: estira('por la PUERTA', 'cualquiera') })).codigo === nueva.codigo);
ver('las del administrador, solo para él', !!(await api('admin/panel', { sesion: nueva.sesion })).mal && !!(await api('admin/panel', {})).mal && !!(await api('pase', { sesion: nueva.sesion, sala: sala.id })).mal && !!(await api('constructor', {})).mal && !!(await api('admin/crearSala', { sesion: nueva.sesion })).mal);
ver('ninguna otra web puede llamar', await api('entrar', {}, { Origin: 'https://malo.example' }) === 403);
ver('ni mandar cualquier cosa', !!(await api('entrar', 'no es json')).mal && !!(await api('registrar', { nombre: { toString: 1 }, clave: [] })).mal);
ver('la búsqueda de canciones pide estar dentro', !!(await api('buscar', { q: 'algo' })).mal && (await api('buscar', { sesion: nueva.sesion, q: 'algo' })).l.length === 3);
ver('la página de la contraseña no deja meter nada de fuera', /default-src 'none'/.test((await fetch(U + '/cambiar')).headers.get('content-security-policy')) && ALTA.length > 0);
await s.admin('borrarsala', { sala: sala.id }); await espera(80); ver('al borrar la sala, todos salen', ana.ultimo('fuera')?.por === 'sala' && ana.cerrada && tAna3.cerrado);
s.cerrar(); process.exit(mal ? 1 : 0);
