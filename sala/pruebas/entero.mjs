// Todo junto, con el programa de verdad: crea la cuenta, se une a la sala con el codigo y sirve la ventana a un Edge; al otro
// lado hay otra persona, y ademas un segundo equipo donde se entra con la misma cuenta.
//   node entero.mjs <carpeta> <prueba.exe>
import { execFile } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { promisify } from 'node:util';
import { GUION } from '../servidor/puertas.js';
import { equipo } from './equipo.mjs';
import { arrancar, estira } from './servidor.mjs';
import { Participante, cerrarTodos, hasta } from './navegador.mjs';
import { escribir, ventilador } from './sonidos.mjs';
const dir = process.argv[2], P = 8778, CLAVE = 'Contraseña de Ana ñ 1';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
escribir(join(dir, 'nada2.wav'), ventilador(96000, -70));
const s = await arrancar(P), abiertos = [];
const abre = async nombre => { const e = await equipo(process.argv[3], dir, nombre, `ws://127.0.0.1:${P}`); abiertos.push(e); return e; };
// La cuenta que hace la pagina de verdad, sacada de su propio codigo.
const enPagina = new Function(GUION.split('\n').find(l => l.startsWith('const estira=')) + '\nreturn estira')();
const api = (que, d) => fetch(`http://127.0.0.1:${P}/api/${que}`, { method: 'POST', body: JSON.stringify(d) }).then(r => r.json());
try {
  const sala = await s.admin('crearsala', { nombre: 'Los "panas"' }), pc = await abre('pc1');
  let r = await pc.manda('latir'); ver('sin cuenta, el programa no se puede usar', !r.vale && r.nombre === '');
  r = await pc.manda('entrar', 'Ana', CLAVE); ver('no se entra con una cuenta que no existe', !r.vale && /no son correctos/.test(r.mal), r.mal);
  r = await pc.manda('crear', ' Ána   María ', CLAVE); const codigo = r.codigo; ver('crea la cuenta y ya vale', r.vale && r.nombre === 'Ána María' && /^[0-9A-Z]{4}-[0-9A-Z]{4}$/.test(codigo), `${r.nombre} ${codigo}`);
  ver('la sesión se guarda cifrada por Windows', r.cuenta[0]?.length > 200 && !/[0-9a-f]{64}/.test(Buffer.from(r.cuenta[0], 'base64').toString('latin1')));
  ver('la página para cambiarla y el programa calculan lo mismo', (await api('entrar', { nombre: 'ANA MARIA', clave: estira('ANA MARIA', CLAVE) })).codigo === codigo);
  r = await pc.manda('unirse', 'ABCDEFGH'); ver('con un código inventado no hay sala', /no es de ninguna sala/.test(r.mal) && r.salas === 0);
  r = await pc.manda('unirse', sala.codigo.slice(0, 4).toLowerCase() + '-' + sala.codigo.slice(4)); ver('con el bueno, sí', !r.mal && r.salas === 1);

  const raros = [['MÁRK', 'abcd'], ['𝓜𝓪𝓻𝓴 İẞ', '𝓜😀 ñ€'], ['ΣΑΣ ﬁǄΩ', 'Ω'.repeat(100)], ['Straße 가나다 💀', '"comillas" \\ y barra'], ['Ⅷ ÅÄÖ ｄ', 'k'.repeat(65)]];
  const malos = (await Promise.all(raros.map(async ([n, c]) => (await promisify(execFile)(process.argv[3], ['estira', n, c], { env: { ...process.env, PANAS_DATOS: join(dir, 'datos-estira') } })).stdout.trim() === await enPagina(n, c) ? '' : n))).filter(Boolean);
  ver('también con letras raras en el nombre o en la contraseña', !malos.length, malos.join(' ') || undefined);

  await s.usuario('beto', 'Beto', 'Los "panas"');
  const [ana, beto] = await Promise.all([Participante.abrir('ana', dir, join(dir, 'nada2.wav'), pc.url, pc.ligero.trim().split(' ')), Participante.abrir('beto', dir, join(dir, 'nada2.wav'), `http://127.0.0.1:${P}/beto/`)]);
  ver('la ventana que sirve el programa entra en la sala', await hasta(() => beto.di(`[...__sala.red.gente.values()].some(p => p.nombre === 'Ána María' && p.pc?.connectionState === 'connected')`)) && await ana.di(`document.getElementById('nombre-sala').textContent`) === 'Los "panas"');
  ver('con su nombre y su código', await beto.di(`[...document.querySelectorAll('#gente .nota')].some(x => x.textContent.startsWith(${JSON.stringify(codigo)}))`));
  await ana.di(`__sala.charla.decir('hola desde el programa')`); ver('el chat llega', await hasta(() => beto.di(`document.querySelector('#mensajes .dicho')?.textContent === 'hola desde el programa'`)));
  await ana.di(`(e => { e.value = 150; e.dispatchEvent(new Event('input')); })(document.getElementById('mi-voz'))`);
  ver('los ajustes de la ventana los guarda el programa', await hasta(async () => /"miVoz":150/.test(readFileSync(join(pc.guarda.trim(), 'ajustes.txt'), 'utf8')), 4000));
  // El programa lo cuenta en cuanto la ventana entra, sin esperar a su siguiente señal.
  const suya = await s.usuario('caro', 'Caro', 'Los "panas"'), hay = async () => (await api('latido', { sesion: suya.sesion })).salas[0].dentro.join();
  ver('al entrar, los demás ven que está dentro', await hasta(async () => (await hay()) === 'Ána María', 4000)); ver('y el administrador, en su panel', (await s.admin('panel')).cuentas.find(c => c.codigo === codigo).en === 'la sala Los "panas"');
  await ana.di(`(async () => { const q = __sala.listas.crear(); for (let i = 0; i < 450; i++) q.canciones.push({ tipo: 'youtube', ref: 'x' + i, titulo: 'Una canción con un nombre bastante largo, número ' + i + ' ' + 'ñ'.repeat(80), artista: 'Quien canta', dura: 0 }); await __sala.listas.meter(q.id, { tipo: 'youtube', ref: 'abcdefghijk', titulo: 'La última', artista: '', dura: 0 }); })()`);

  const { sesion } = await api('entrar', { nombre: 'Ana Maria', clave: estira('Ana Maria', CLAVE) }); ver('sus listas suben al servidor', await hasta(async () => (await api('traer', { sesion })).listas.includes('La última'), 20000));
  const va = await api('traer', { sesion }); await api('guardar', { sesion, desde: va.cuando, listas: JSON.stringify([...JSON.parse(va.listas), { id: 'otra', nombre: 'Hecha en otro equipo', canciones: [] }]) });
  await ana.di(`__sala.listas.meter(__sala.listas.l[0].id, { tipo: 'youtube', ref: 'abcdefghijl', titulo: 'Y una más', artista: '', dura: 0 })`);
  ver('si se cambian a la vez en dos equipos, se juntan', await hasta(async () => { const l = await ana.di(`JSON.stringify(__sala.listas.l)`); return l.includes('Hecha en otro equipo') && l.includes('Y una más') && (await api('traer', { sesion })).listas === l; }, 12000));
  const otro = await abre('pc2');
  r = await otro.manda('entrar', 'ana maría', CLAVE); ver('en otro equipo entra con la misma cuenta: su sala y sus listas están', r.vale && r.codigo === codigo && r.salas === 1 && r.listas.includes('La última') && JSON.parse(r.listas).map(q => q.canciones.length).join() === '452,0', Math.round(r.listas.length / 1024) + ' KB de listas');

  const id = (await s.admin('panel')).cuentas.find(c => c.codigo === codigo).id;
  await s.admin('bloquear', { cuenta: id, si: true });
  ver('al bloquear la cuenta, sale de la sala en el acto', await hasta(async () => (await ana.di(`document.getElementById('dice').textContent`)).includes('ha sacado esta cuenta')));
  r = await pc.manda('latir'); ver('y el programa deja de funcionar', !r.vale && r.bloqueada && r.nombre === 'Ána María'); r = await otro.manda('latir'); ver('también en el otro equipo', !r.vale && r.bloqueada);
  await s.admin('bloquear', { cuenta: id, si: false }); r = await pc.manda('latir'); ver('si se desbloquea, vuelve sin pedir nada', r.vale && !r.bloqueada && r.salas === 1);
  r = await otro.manda('salir'); ver('al cerrar sesión en un equipo no queda nada en él', !r.vale && r.nombre === '' && r.listas === '[]' && r.cuenta.join('') === '');
  const torcidos = [];
  for (const n of ['\u3000Ⅷ\u00a0\u2003ß\u0085\ufeffẞ\u180e İ\u0301x\u200b<b> ', 'abcdefghijklmnopqrstuvw💀', 'uno\u2028dos\u205f\u202f\u1680tres']) {
    const q = await otro.manda('crear', n, 'cuatro'); if (!q.vale || (await api('entrar', { nombre: q.nombre, clave: await enPagina(q.nombre, 'cuatro') })).codigo !== q.codigo) torcidos.push(JSON.stringify(n) + ' ' + q.mal); await otro.manda('salir');
  }
  ver('un nombre con espacios y signos raros queda igual en los dos lados', !torcidos.length, torcidos.join(' | ') || undefined);
  s.caer(); s.levantar(); r = await pc.manda('latir'); ver('y en el primero sigue abierta', r.vale);
  ver('mientras está fuera no se la ve dentro', (await hay()) === ''); await ana.pulsa('volver'); await hasta(() => ana.di(`__sala.red?.gente.size === 1`)); ver('y al volver, sí', await hasta(async () => (await hay()) === 'Ána María', 4000)); pc.p.stdin.end(); await hasta(async () => pc.p.exitCode !== null, 4000);
  ver('si se cierra el programa, la sala sigue', await ana.di(`__sala.red.unida && __sala.red.gente.size === 1`));
  await s.admin('eliminar', { cuenta: id }); ver('eliminada, ya no puede entrar', /no son correctos/.test((await api('entrar', { nombre: 'Ana Maria', clave: estira('Ana Maria', CLAVE) })).mal) && await hasta(async () => (await ana.di(`document.getElementById('dice').textContent`)).includes('ha sacado esta cuenta')));
  const f = [ana, beto].flatMap(q => q.fallos.filter(x => !/WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x));
  ver('sin errores en las páginas', f.length === 0, f.slice(0, 3).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); for (const e of abiertos) await e.cerrar(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
