// Lo que hace el administrador, con sus botones: la sala, moderar, la contraseña olvidada y las cuentas.
import { arrancar, estira } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { escribir, ventilador } from './sonidos.mjs';
import { join } from 'node:path';
const dir = process.argv[2], P = 8783, U = `http://127.0.0.1:${P}`;
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
escribir(join(dir, 'nada4.wav'), ventilador(96000, -70));
const s = await arrancar(P), gente = [];
const abre = async (q, ruta = q + '/') => { const p = await Participante.abrir(q, dir, join(dir, 'nada4.wav'), `${U}/${ruta}`); gente.push(p); return p; };
const boton = (q, donde, texto) => q.di(`(b => { if (!b) throw new Error('no hay boton ' + ${JSON.stringify(texto)}); b.click(); })([...document.querySelectorAll(${JSON.stringify(donde)} + ' button')].find(b => b.textContent === ${JSON.stringify(texto)}))`);
const dice = (q, donde) => q.di(`document.querySelector(${JSON.stringify(donde)})?.textContent ?? ''`);
const api = (que, d) => fetch(`${U}/api/${que}`, { method: 'POST', body: JSON.stringify(d) }).then(r => r.json());
try {
  await s.usuario('ana', 'Ana', ''); await s.usuario('beto', 'Beto', ''); await s.comoJefe('jefe', '');
  const gh = p => p.responde('https://api.github.com/*', () => ({ tipo: 'application/json', cuerpo: Buffer.from(JSON.stringify([{ assets: [{ download_count: 1200 }, { download_count: 30 }] }, { assets: [{ download_count: 4 }] }])) }));
  const panel = await Participante.abrir('jefe', dir, join(dir, 'nada4.wav'), `${U}/jefe/#admin`, [], gh); gente.push(panel);
  ver('el panel enseña las cuentas y cuáles están activas', await hasta(async () => /Cuentas: 3, \d activas? ahora/.test(await dice(panel, '#admin'))) && (await dice(panel, '#admin')).includes('Beto'));
  ver('y cuántas veces se ha descargado', await hasta(async () => /descargado 1.?234 veces/.test(await dice(panel, '#admin'))));
  await panel.di(`(f => { f.querySelector('input').value = 'Los panas'; f.requestSubmit(); })(document.querySelector('#admin form'))`);
  ver('crea una sala y sale su código', await hasta(async () => /^[0-9A-Z]{4}-[0-9A-Z]{4}$/.test(await dice(panel, '#admin .codigo')))); const cod = await dice(panel, '#admin .codigo');
  for (const q of ['ana', 'beto']) await s.usuario(q, q[0].toUpperCase() + q.slice(1), 'Los panas');
  await s.comoJefe('mando', 'Los panas'); const [ana, beto, jefe] = await Promise.all([abre('ana'), abre('beto'), abre('mando')]);
  ver('entran con el código, y se ve quién es el administrador', await hasta(() => ana.di(`__sala.red.gente.size === 2 && [...document.querySelectorAll('#gente .jefe')].map(x => x.textContent).join() === 'Jefe'`), 15000), cod);
  ver('solo él ve los botones de moderar', await jefe.di(`[...document.querySelectorAll('.ajusta')].filter(b => !b.hidden).length`) === 2 && await ana.di(`[...document.querySelectorAll('.ajusta')].filter(b => !b.hidden).length`) === 0);
  const modera = async (quien, que) => { await jefe.di(`[...document.querySelectorAll('#gente li')].find(l => l.textContent.startsWith(${JSON.stringify(quien)})).querySelector('.ajusta').click()`); await hasta(() => jefe.di(`document.getElementById('moderar').open`)); await boton(jefe, '#opciones', que); };
  await jefe.di(`[...document.querySelectorAll('#gente li')].find(l => l.textContent.startsWith('Beto')).querySelector('.ajusta').click()`); await hasta(() => jefe.di(`document.getElementById('moderar').open`)); await jefe.foto(join(dir, 'sala-jefe.png')); await jefe.di(`document.getElementById('moderar').close()`);
  await modera('Ana', 'Silenciar para todos');
  ver('al silenciar, ni puede hablar ni se le oye', await hasta(() => ana.di(`document.getElementById('micro').disabled && !__sala.voz.flujo.getAudioTracks()[0].enabled`)) && await hasta(() => beto.di(`[...__sala.caras].find(([p]) => p.nombre === 'Ana')[1].audio.muted`)) && (await dice(ana, '#yo')).includes('Silenciado por el administrador'));
  await hasta(() => jefe.di(`!document.getElementById('moderar').open`)); await modera('Ana', 'No dejar que escriba en el chat');
  ver('al prohibirle escribir, no puede', await hasta(() => ana.di(`document.getElementById('texto').disabled`))); await ana.di(`__sala.red.pedir({ t: 'm', id: crypto.randomUUID(), texto: 'por detrás' })`); await espera(400); ver('ni saltándose la ventana', !(await dice(beto, '#mensajes')).includes('por detrás'));
  await hasta(() => jefe.di(`!document.getElementById('moderar').open`)); await modera('Ana', 'Dejar que hable'); ver('y se le puede devolver', await hasta(() => ana.di(`!document.getElementById('micro').disabled && __sala.voz.flujo.getAudioTracks()[0].enabled`)));
  await beto.di(`__sala.charla.decir('algo feo')`); await hasta(async () => (await dice(jefe, '#mensajes')).includes('algo feo')); await jefe.di(`document.querySelector('#mensajes .borra').click()`); ver('borra mensajes de cualquiera', await hasta(async () => !(await dice(ana, '#mensajes')).includes('algo feo')));
  await hasta(() => jefe.di(`!document.getElementById('moderar').open`)); await modera('Ana', 'Sacar de la sala'); ver('la saca, y se le dice', await hasta(async () => (await dice(ana, '#dice')).includes('ha sacado esta cuenta')) && await hasta(() => beto.di(`__sala.red.gente.size === 1`)));

  await api('olvido', { nombre: 'beto' }); await panel.ir(`${U}/jefe/?2#admin`);
  ver('le avisa de quien ha olvidado la contraseña', await hasta(async () => (await dice(panel, '#admin')).includes('Beto (') && (await dice(panel, '#admin')).includes('quiere cambiar su contraseña')));
  await panel.di(`[...document.querySelectorAll('#admin .tarjeta')].find(d => d.textContent.includes('quiere cambiar')).querySelector('button').click()`); await hasta(() => panel.di(`!!document.querySelector('#admin input[readonly]')`)); const enlace = await panel.di(`document.querySelector('#admin input[readonly]').value`);
  await panel.foto(join(dir, 'admin.png')); ver('y le da un enlace para enviárselo', enlace.startsWith(U + '/cambiar#'));
  const web = await Participante.abrir('web', dir, join(dir, 'nada4.wav'), ''); gente.push(web); await web.orden('Page.navigate', { url: enlace });
  const listo = () => hasta(() => web.di(`document.getElementById('n')?.value === 'Beto' && !document.getElementById('f').hidden && location.hash === ''`)); ver('el enlace sale con su nombre puesto', await listo());
  await web.di(`document.getElementById('n').value = ''`); await web.orden('Page.reload'); ver('y si se recarga la página, sigue ahí', await listo());
  const cambia = (a, b) => web.di(`(() => { document.getElementById('a').value = ${JSON.stringify(a)}; document.getElementById('b').value = ${JSON.stringify(b)}; document.getElementById('f').requestSubmit(); })()`);
  await cambia('mi clave nueva', 'otra'); ver('comprueba que las dos sean iguales', await hasta(async () => (await dice(web, '#mal')).includes('no son iguales'))); await web.foto(join(dir, 'cambiar.png'));
  await cambia('mi clave nueva', 'mi clave nueva'); ver('la cambia', await hasta(async () => (await dice(web, '#dice')).startsWith('Listo.'))); const r = await api('entrar', { nombre: 'BETO', clave: estira('BETO', 'mi clave nueva') }); ver('y ya se entra con ella', !!r.sesion);
  await web.orden('Page.reload'); ver('después de usarlo no queda en esa ventana', await hasta(async () => (await dice(web, '#dice')).startsWith('Falta el enlace.')));
  await web.orden('Page.navigate', { url: 'about:blank' }); await web.orden('Page.navigate', { url: enlace }); ver('el enlace no vale dos veces', await hasta(async () => (await dice(web, '#dice')).includes('ya se ha usado')));

  await panel.ir(`${U}/jefe/?3#admin`); const fila = (quien, que) => panel.di(`[...[...document.querySelectorAll('#admin section:last-child tr')].find(r => r.textContent.startsWith(${JSON.stringify(quien)})).querySelectorAll('button')].find(b => b.textContent === ${JSON.stringify(que)}).click()`);
  ver('una cuenta sin estrenar no sale como vista hace siglos', await hasta(async () => (await dice(panel, '#admin')).includes('Sin usar todavía')));
  await panel.di(`document.querySelector('#admin section:last-child').scrollIntoView()`); await panel.foto(join(dir, 'admin-cuentas.png'));
  await fila('Jefe', 'Cambiar contraseña'); ver('también puede cambiar la suya', await hasta(async () => (await dice(panel, '#admin')).includes('Enlace para Jefe. Se abre y se escribe la contraseña nueva')));
  await fila('Beto', 'Bloquear'); ver('bloquea una cuenta: no puede usar el programa', await hasta(async () => (await api('latido', { sesion: r.sesion })).bloqueada === true));
  await hasta(async () => (await dice(panel, '#admin')).includes('Desbloquear')); await fila('Ana', 'Eliminar'); await espera(300); const sigue = (await s.admin('panel')).cuentas.length === 3; await fila('Ana', '¿Seguro? Pulsa otra vez'); ver('eliminar pide confirmarlo', sigue && await hasta(async () => (await s.admin('panel')).cuentas.length === 2));
  const nadie = await Participante.abrir('nadie', dir, join(dir, 'nada4.wav'), ''); gente.push(nadie); await s.usuario('caro', 'Caro', 'Los panas'); await nadie.orden('Page.navigate', { url: `${U}/caro/#admin` }); await espera(2500);
  ver('quien no es administrador no ve el panel', await nadie.di(`!document.querySelector('#admin h1') && document.body.className !== 'admin'`));
  const f = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x)); ver('sin errores en las páginas', f.length === 0, f.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
