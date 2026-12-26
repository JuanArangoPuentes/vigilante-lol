// La ventana de verdad, la que abre el programa con el navegador integrado de Windows. Lo que importa: cerrarla con la X no corta
// nada, se puede volver a ella, y salir es salir. Va fuera de la pantalla, sin quitarle el teclado a nadie.
//   node ventana.mjs <carpeta corta, con las voces> <prueba.exe> sala|oir|caidas|musica|video : no dependen unas de otras
//   node ventana.mjs <carpeta corta, con las voces> <prueba.exe> cuadros : esta si se ve, y saca cuadros de Windows. Se pasa sola en GitHub
import { execFileSync, spawn } from 'node:child_process';
import { copyFileSync, existsSync, readFileSync, rmSync } from 'node:fs';
import { constants, setPriority } from 'node:os';
import { join } from 'node:path';
import { equipo } from './equipo.mjs';
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { REPRODUCTOR } from './mentira.mjs';
import { escribir, leer, nivel, por } from './sonidos.mjs';
const [dir, original, parte] = process.argv.slice(2), exe = join(dir, 'panas-' + parte + '.exe'), P = { sala: 8792, musica: 8793, caidas: 8794, oir: 8796, cuadros: 8797, video: 8798 }[parte], SALA = 'Sala de Panas crew', MUSICA = 'Música de Panas crew', S = JSON.stringify;
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
const hay = ['HKLM\\SOFTWARE\\WOW6432Node', 'HKLM\\SOFTWARE', 'HKCU\\SOFTWARE'].some(r => { try { return /EBWebView/.test(execFileSync('reg', ['query', r + '\\Microsoft\\EdgeUpdate\\ClientState\\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', '/v', 'EBWebView'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] })); } catch { return false; } });
if (!hay) { console.log('  ok     este equipo no tiene el navegador integrado: la sala se abre con Edge, que es lo que miran las demás pruebas'); process.exit(0); }

copyFileSync(original, exe);                                      // cada prueba con el suyo: el programa busca su ventana por el titulo y por el .exe
const s = await arrancar(P), equipos = []; process.env.PANAS_SITIO = P - 8790;          // cada prueba, su sitio: van varias a la vez y una ventana taparia a la otra
let pc; const enciende = async () => { equipos.push(pc = await equipo(exe, dir, 'ventana-' + parte, `ws://127.0.0.1:${P}`)); }; await enciende();
/** El programa se cae, sin despedirse de nadie, y se vuelve a abrir. */
const seCae = async () => { pc.p.kill(); await enciende(); await pc.manda('latir'); await pc.manda('ventana'); };
/** Lo que la persona haria o veria. Lo hace un ayudante que con el procesador lleno se queda sin turno (en GitHub, mas de un minuto): mientras tanto va por encima del juego. */
let jugando = 0; const { PRIORITY_HIGH: ALTA, PRIORITY_NORMAL: NORMAL, PRIORITY_ABOVE_NORMAL: SOBRE } = constants.priority;
const conTurno = async f => { if (jugando) setPriority(pc.p.pid, ALTA); try { return await f(); } finally { if (jugando) setPriority(pc.p.pid, NORMAL); } };
const persona = (...o) => conTurno(() => pc.ventana(...o));
const como = async (titulo, debe) => { let c; await hasta(async () => (c = await persona('como', titulo)) === debe, 6000); return c; };
const quieta = async (titulo, debe, que) => { const c = await como(titulo, debe); ver(que, c === debe, c); };
/** El menu del icono junto al reloj, y lo que dice al pasar por encima. */
const icono = async (tiene, no) => { let t; await hasta(async () => { t = await persona('icono'); return tiene.every(x => t.includes(x)) && !no?.some(x => t.includes(x)); }, 4000); return t; };
const pide = async (que = '') => (await conTurno(() => pc.manda('abre', que))).mal;               // como al pulsar «Entrar»: si no hay ventana, el programa lanza una
// Que pantalla compartir se elige por un trozo de su nombre, que va en el idioma de Windows: «Toda la pantalla», «Entire screen».
const ventanas = [], opciones = parte === 'cuadros' ? '--auto-select-desktop-capture-source=' + (/^es/.test(Intl.DateTimeFormat().resolvedOptions().locale) ? 'pantalla' : 'creen') : '';
const abre = async (nombre, voz, que = '') => { const r = await pide(que); if (r !== 'lanza') ver('el programa abre su ventana', false, r); const p = await Participante.ventana(exe, nombre, dir, join(dir, voz), pc.url.trim() + que, opciones); ventanas.push(p); return p; };
/** Lo que se le atragante a la ventana no sale en ningun cuadro: lo apunta el programa en su registro. */
const sinErrores = () => { const l = ventanas.map(p => join(p.carpeta, 'registro.txt')).filter(existsSync).flatMap(f => readFileSync(f, 'utf8').split('\n')).filter(x => /Error|No se pudo/.test(x)); ver('ni en la ventana', !l.length, l[0]); };

/** Lo que le llega a q del otro: si suena, y cuanto ha habido que inventarse porque no llegaba a tiempo. */
const oye = (q, ms) => q.di(`(async () => {
  const n = async () => { const r = { e: 0, t: 0, c: 0, p: 0 }; for (const p of __sala.red?.gente.values() ?? []) (await p.pc.getStats()).forEach(x => { if (x.type === 'inbound-rtp' && x.kind === 'audio') { r.e += x.totalAudioEnergy; r.t += x.totalSamplesReceived; r.c += x.concealedSamples - x.silentConcealedSamples; r.p += x.packetsLost; } }); return r; };
  let v = 0; const reloj = setInterval(() => v++, 100), a = await n(); await new Promise(r => setTimeout(r, ${ms})); const b = await n(); clearInterval(reloj);
  return { suena: b.e - a.e > 1e-4, cortes: (b.c - a.c) / Math.max(1, b.t - a.t) * 100, perdidos: b.p - a.p, vivo: v / (${ms} / 100), junto: [...__sala.red?.gente.values() ?? []].length };
})()`);
const dice = o => `cortes ${o.cortes.toFixed(1)} %, perdidos ${o.perdidos}, relojes al ${(o.vivo * 100).toFixed(0)} %`;

/** Con que prioridad van los procesos por los que pasa el sonido: todos los del navegador menos el que pinta. */
const turno = q => [...new Set(execFileSync('powershell', ['-NoProfile', '-Command', `$l = Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'"; $n = ($l | ? { $_.ParentProcessId -eq ${q.proceso.pid} }).ProcessId; $l | ? { ($_.ProcessId -eq $n -or $_.ParentProcessId -eq $n) -and $_.CommandLine -notmatch 'crashpad|gpu-process' } | % { (Get-Process -Id $_.ProcessId -ErrorAction SilentlyContinue).PriorityClass }; exit 0`], { encoding: 'utf8' }).trim().split(/\s+/))].join(' y ');
const aLaPar = async (q, que) => { let t; await hasta(async () => (t = turno(q)) === 'AboveNormal', 9000); ver(que, t === 'AboveNormal', t); };
const comoTodos = async (q, que) => { let t; await hasta(async () => !/Above/.test(t = turno(q)), 14000); ver(que, !!t && !/Above/.test(t), t); };

/** Ana, con la ventana de verdad, y Beto con la suya, en la misma sala. */
async function dosEnLaSala() {
  const limpia = leer(join(dir, 'limpia.wav')), voz = por(limpia, -22 - nivel(limpia)); for (const q of ['ana', 'beto']) escribir(join(dir, q + '-' + parte + '.wav'), voz);
  const r = { sala: await s.admin('crearsala', { nombre: 'Los panas' }), suya: await pc.manda('crear', 'Ana', 'cuatro') }; await pc.manda('unirse', r.sala.codigo); await pc.manda('ventana'); await s.usuario('beto', 'Beto', 'Los panas');
  r.beto = await Participante.abrir('beto-' + parte, dir, join(dir, 'beto-' + parte + '.wav'), `http://127.0.0.1:${P}/beto/`); r.solos = () => r.beto.di(`__sala.red.gente.size`);
  /** Abre la ventana y espera a que los dos se vean. En r.pasos queda cuando paso cada cosa. */
  r.entra = async (nombre, ms = 20000) => {
    const t = Date.now(), pasos = [], paso = (que, bien) => { pasos.push(que + ' ' + (bien ? ((Date.now() - t) / 1000).toFixed(1) + ' s' : 'nunca')); r.pasos = pasos.join(', '); return bien; };
    r.ana = await abre(nombre + parte, 'ana-' + parte + '.wav'); paso('ventana', true);
    return paso('dentro', await hasta(() => r.ana.di(`__sala.red?.unida && __sala.red.gente.size === 1 && document.body.className === 'dentro'`), ms)) && paso('se ven', await hasta(async () => await r.solos() === 1, Math.max(8000, ms / 2)));
  };
  r.esconde = async () => { await persona('equis', SALA); return await como(SALA, 'escondida'); };
  r.limpio = () => { const f = r.beto.fallos.filter(x => !/WebSocket connection to/.test(x)); ver('sin errores en las páginas', f.length === 0, f.slice(0, 3).join(' | ') || undefined); sinErrores(); };
  return r;
}

/** Un juego que llena el procesador, menos los nucleos que se diga, con la prioridad que el programa le da en partida. La prueba va por encima de el: si no, mediria su propia espera. */
async function juego(libres = 0) {
  setPriority(0, ALTA);
  const j = spawn(process.execPath, ['-e', `process.on('disconnect', () => process.exit()); setTimeout(() => process.exit(), 120_000); for (let i = require('node:os').availableParallelism() - ${libres}; i-- > 0;) new (require('node:worker_threads').Worker)('for (;;);', { eval: true });`], { stdio: ['ignore', 'ignore', 'ignore', 'ipc'] });
  setPriority(j.pid, SOBRE); jugando++; j.once('exit', () => { jugando--; }); await espera(1500); return j;
}
/** Sola y con el procesador lleno: lo que oye cada uno mientras la ventana se esconde y vuelve, y si se puede entrar en la sala a mitad de partida. */
async function deOir() {
  const c = await dosEnLaSala(); ver('entra en la sala', await c.entra('ana')); ver('se oyen', await hasta(async () => (await oye(c.beto, 800)).suena, 15000) && await hasta(async () => (await oye(c.ana, 800)).suena, 15000)); await aLaPar(c.ana, 'a la par del juego');
  // Beto va en un Edge de prueba, que no tiene quien le de su turno: se le da, para que lo que se mida sea la ventana.
  execFileSync('powershell', ['-NoProfile', '-Command', `$ErrorActionPreference = 'SilentlyContinue'; Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | ? { $_.ProcessId -eq ${c.beto.proceso.pid} -or $_.ParentProcessId -eq ${c.beto.proceso.pid} } | % { (Get-Process -Id $_.ProcessId).PriorityClass = 'AboveNormal' }; exit 0`]);
  const lleno = await juego();
  const mira = async (que, hace) => { const mide = Promise.all([oye(c.beto, 6000), oye(c.ana, 6000)]); await espera(700); await hace(); const [b, a] = await mide; ver(que, [a, b].every(x => x.suena && x.cortes < 3), `a ella se la oye con ${dice(b)}; ella oye con ${dice(a)}`); };
  await mira('con el procesador lleno se oyen sin cortes', () => {}); await mira('también al cerrar la ventana con la X', () => persona('equis', SALA)); await mira('y al volver a verla', () => persona('icono', 'Volver a la sala'));
  await quieta(SALA, 'a la vista', 'que se ve'); const t = Date.now(); await c.ana.sal(); ver('al salir se cierra enseguida', await hasta(async () => c.ana.proceso.exitCode !== null, 3000), Date.now() - t + ' ms'); await como(SALA, 'no está');
  // Aqui se le deja un nucleo, como hace cualquier juego de verdad: para abrir la ventana hacen falta servicios de Windows que, sin ninguno libre, se quedan sin turno. En GitHub, con cuatro, eran mas de treinta segundos.
  lleno.kill(); const casi = await juego(1), otra = await c.entra('otra'); ver('y se puede volver a entrar en plena partida', otra && jugando, c.pasos);
  casi.kill(); c.limpio();
}

async function deSala() {
  const c = await dosEnLaSala(), { sala, suya, beto } = c;
  let t = Date.now(); ver('entra en la sala, con el micrófono y sin preguntar nada', await c.entra('ana') && await c.ana.di(`!__sala.voz.fallo`), Date.now() - t + ' ms'); const ana = c.ana;
  const deja = await ana.di(`navigator.permissions.query({ name: 'microphone' }).then(p => p.state)`); ver('y con el permiso concedido: sin él, el navegador no avisa al enchufar otros audífonos', deja === 'granted', deja);
  ver('se oyen', await hasta(async () => (await oye(beto, 800)).suena, 15000) && await hasta(async () => (await oye(ana, 800)).suena, 15000));
  await quieta(SALA, 'a la vista', 'la ventana se ve'); let r = await pide(); ver('pulsar «Entrar» otra vez no abre otra', r === 'ya está', r); await aLaPar(ana, 'el sonido va a la par del juego, para que con el procesador lleno no salga a trozos');
  await ana.di(`void (globalThis.marca = 'la misma')`);

  // ---------------------------------------------- la X
  const antes = await Promise.all([oye(beto, 4000), oye(ana, 4000)]);
  const mide = Promise.all([oye(beto, 6000), oye(ana, 6000)]); await espera(700); await persona('equis', SALA);
  const [b, a] = await mide; await quieta(SALA, 'escondida', 'al cerrarla con la X se esconde');
  ver('y a ella se la sigue oyendo', b.suena && b.cortes < 25, `${dice(b)}; antes, ${antes[0].cortes.toFixed(1)} %`);
  ver('y ella sigue oyendo a los demás', a.suena && a.cortes < 25 && a.junto === 1, `${dice(a)}; antes, ${antes[1].cortes.toFixed(1)} %`);
  await espera(1500); await aLaPar(ana, 'escondida, el sonido sigue a la par del juego'); const tras = await Promise.all([oye(beto, 5000), oye(ana, 5000)]);
  ver('también un rato después, sin que se frene', tras.every(x => x.suena && x.cortes < 25 && x.vivo > 0.8), tras.map(dice).join(' | '));
  let i = await icono(['En la sala Los panas', 'Volver a la sala', 'Salir de la sala']); ver('el icono junto al reloj dice que sigue en la sala', /En la sala Los panas/.test(i) && /Volver a la sala/.test(i) && /Salir de la sala/.test(i), i);
  await persona('icono', 'Volver a la sala'); await quieta(SALA, 'a la vista', 'desde él se vuelve a la ventana'); ver('que es la misma, sin haber salido', await ana.di(`globalThis.marca === 'la misma' && __sala.red.gente.size === 1`));
  await c.esconde(); await persona('pulsa', 'Música'); await quieta(SALA, 'a la vista', 'y con «Música», en el menú del programa, también'); ver('por la pestaña de la música', await hasta(() => ana.di(`!document.getElementById('musica').hidden && globalThis.marca === 'la misma' && __sala.red.gente.size === 1`), 3000));

  // ---------------------------------------------- la sacan mientras esta escondida
  await c.esconde(); const cuenta = (await s.admin('panel')).cuentas.find(x => x.codigo === suya.codigo).id;
  await s.admin('miembro', { sala: sala.id, cuenta, cambio: { fuera: true } });
  await quieta(SALA, 'minimizada', 'si el administrador la saca, la ventana vuelve a la barra de tareas'); ver('y dice por qué', /ha sacado esta cuenta/.test(await ana.di(`document.getElementById('dice').textContent`)));
  await comoTodos(ana, 'y sin nada que oír, su navegador va como cualquier otro programa');
  i = await icono(['Panas crew'], ['En la sala', 'Volver']); ver('el icono ya no dice que esté en la sala', !/En la sala|Volver/.test(i), i);
  await persona('equis', SALA); await quieta(SALA, 'no está', 'fuera de la sala, la X la cierra del todo');

  // ---------------------------------------------- salir desde el icono
  await s.admin('miembro', { sala: sala.id, cuenta, cambio: { fuera: false } }); await pc.manda('unirse', sala.codigo);
  ver('si el administrador lo permite, vuelve a entrar', await c.entra('otra')); await c.esconde(); await icono(['Salir de la sala']);
  t = Date.now(); await persona('icono', 'Salir de la sala'); const ido = await hasta(async () => await c.solos() === 0, 6000); t = Date.now() - t;
  ver('«Salir de la sala» la saca, y los demás lo ven enseguida', ido && t < 3000, t + ' ms'); await quieta(SALA, 'no está', 'y su ventana se cierra');

  // ---------------------------------------------- entra, sale y vuelve a entrar, todo seguido
  t = Date.now(); const breve = await abre('breve' + parte, 'ana-' + parte + '.wav'); await hasta(() => breve.di(`document.body.className === 'dentro'`), 20000); await breve.sal(); await quieta(SALA, 'no está', 'entra y sale en un momento');
  r = await pide(); ver('y se puede volver a entrar enseguida', r === 'lanza', `${r}, a los ${((Date.now() - t) / 1000).toFixed(1)} s de haberla abierto`); r = await pide(); ver('pero mientras se abre no se abre otra', r === 'ya está', r);
  c.limpio();
}

async function deCaidas() {
  const c = await dosEnLaSala(), { beto } = c;
  // Vuelve tan deprisa que los demas casi no la ven salir: se marca la conexion que hay, y se espera a otra que suene.
  const marca = () => beto.di(`void [...__sala.red.gente.values()].forEach(p => p.pc.vieja = true)`);
  const vuelve = async () => await hasta(() => beto.di(`(l => l.length === 1 && l[0].pc?.connectionState === 'connected' && !l[0].pc.vieja)([...__sala.red.gente.values()])`), 30000) && await hasta(async () => (await oye(beto, 800)).suena, 10000);
  ver('entra en la sala', await c.entra('ana')); await c.esconde();
  await marca(); let t = Date.now(); void c.ana.orden('Page.crash').catch(() => {}); ver('si se cae la página estando escondida, vuelve sola a la sala', await vuelve(), Date.now() - t + ' ms');
  const [suyo, escala, sigue, letras] = execFileSync('powershell', ['-NoProfile', '-Command', `$n = Get-CimInstance Win32_Process -Filter "ParentProcessId=${c.ana.proceso.pid} and Name='msedgewebview2.exe'"; if ($n) { $n.ProcessId; $n.CommandLine -match 'dpi-awareness=2'; $n.CommandLine -match 'disable-renderer-backgrounding'; $n.CommandLine.Length }`], { encoding: 'utf8' }).trim().split(/\s+/).map((x, i) => i ? x : +x);
  ver('su navegador lo abre ella misma', !!suyo, suyo ? 'la orden mide ' + letras + ' letras' : 'no cuelga de ella: con permisos altos, Windows no admite ordenes de mas de 1024 letras');
  ver('su navegador va a la escala de cada pantalla: así se abre aunque otro programa haya hecho que Windows lo marque', escala === 'True', escala);
  ver('y con las opciones que evitan los cortes al esconderse, también con permisos altos', sigue === 'True', sigue);
  await marca(); t = Date.now(); if (suyo) process.kill(suyo); ver('y si se cae el navegador entero, también', !!suyo && await vuelve(), Date.now() - t + ' ms'); await quieta(SALA, 'escondida', 'sin ponerse delante de nada');
  // ---------------------------------------------- solo se cae su parte de red: la pagina sigue, y se vuelve a enganchar a todo
  await c.ana.cerrar(); await hasta(async () => await c.solos() === 0, 15000); ver('entra otra vez', await c.entra('sinred')); await c.esconde(); await c.ana.di(`void (globalThis.marca = 1)`);
  const red = +execFileSync('powershell', ['-NoProfile', '-Command', `$l = Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe'"; $n = ($l | ? { $_.ParentProcessId -eq ${c.ana.proceso.pid} }).ProcessId; ($l | ? { $_.ParentProcessId -eq $n -and $_.CommandLine -match 'network.mojom.NetworkService' }).ProcessId`], { encoding: 'utf8' }).trim();
  t = Date.now(); if (red) process.kill(red); await espera(2500); ver('si se cae solo la red del navegador, se la vuelve a oír', !!red && await hasta(async () => (await oye(beto, 800)).suena && (await oye(c.ana, 800)).suena, 30000), Date.now() - t + ' ms');
  ver('sin decir que el programa se ha cerrado, que no es verdad', await c.ana.di(`globalThis.marca === 1 && document.getElementById('aviso').textContent === ''`)); await quieta(SALA, 'escondida', 'ni asomar la ventana'); const i = await icono(['En la sala Los panas']); ver('y el icono sigue diciendo que está en la sala', /En la sala Los panas/.test(i), i);
  // ---------------------------------------------- se cae el programa: la voz no pasa por el, pero sin el icono no habria manera de volver a una ventana escondida
  await seCae(); await quieta(SALA, 'minimizada', 'si se cae el programa, la ventana vuelve a la barra de tareas'); ver('se siguen oyendo', await hasta(async () => (await oye(beto, 1500)).suena, 5000)); await persona('equis', SALA); await quieta(SALA, 'no está', 'y la X la cierra de verdad'); ver('sin dejar el micrófono abierto', await hasta(async () => await c.solos() === 0, 6000));
  await pc.manda('unirse', c.sala.codigo); ver('con el programa otra vez en marcha, vuelve a entrar', await c.entra('tras'), c.pasos); await c.esconde();
  // ---------------------------------------------- se cierra el programa con ella dentro
  t = Date.now(); await persona('icono', 'Salir'); ver('al salir del programa sale también de la sala, y se ve enseguida', await hasta(async () => await c.solos() === 0, 6000), Date.now() - t + ' ms');
  ver('y no queda ninguna ventana', await hasta(async () => c.ana.proceso.exitCode !== null, 5000));
  c.limpio();
}

/** A la vista, porque los cuadros de Windows lo estan: compartir la pantalla y guardar un archivo, de verdad. */
async function deCuadros() {
  const c = await dosEnLaSala(); ver('entra en la sala', await c.entra('ana')); const { ana, beto } = c;
  const marca = () => { try { return execFileSync('reg', ['query', 'HKCU\\SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion\\AppCompatFlags\\Layers'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] }).split('\n').some(l => /msedgewebview2/i.test(l)); } catch { return false; } }, habia = marca();
  await ana.di(`document.getElementById('compartir').click()`);
  ver('comparte su pantalla', await hasta(() => ana.di(`__sala.red.pantalla?.getVideoTracks()[0]?.getSettings().displaySurface === 'monitor'`), 10000), await ana.di(`document.getElementById('aviso').textContent || undefined`));
  await hasta(() => beto.di(`(b => b ? (b.click(), true) : false)([...document.querySelectorAll('button')].find(b => /Ver su pantalla/.test(b.textContent) && !b.hidden))`), 8000);
  let v; ver('y a los demás les llega', await hasta(async () => (v = await beto.di(`(v => v.videoWidth && v.getVideoPlaybackQuality().totalVideoFrames ? v.videoWidth + 'x' + v.videoHeight : '')(document.getElementById('pantalla'))`)) !== '', 15000), v);
  await ana.di(`document.getElementById('compartir').click()`); ver('la deja de compartir', await hasta(() => ana.di(`!__sala.red.pantalla`), 4000));
  ver('sin que Windows marque el navegador integrado: otro día no dejaría abrirlo', habia || !marca());
  // ---------------------------------------------- guardar. El navegador no deja en las carpetas del sistema, y la temporal lo es
  const f = join(process.env.PUBLIC, `panas-prueba-${process.pid}.txt`), dice = 'Hola desde la sala. '.repeat(5000); rmSync(f, { force: true });
  await beto.di(`__sala.charla.ofrecer([new File([${S(dice)}], 'nota de Beto.txt', { type: 'text/plain' })])`);
  await hasta(() => ana.di(`document.querySelector('.archivo button')?.textContent === 'Descargar'`), 8000); await ana.di(`document.querySelector('.archivo button').click()`);
  let r; await hasta(async () => (r = await persona('guarda', f)) === 'escrito', 10000); ver('al descargar un archivo pregunta dónde', r === 'escrito', r);
  ver('y ahí queda, entero', await hasta(async () => existsSync(f) && readFileSync(f, 'utf8') === dice, 10000), existsSync(f) ? readFileSync(f).length + ' bytes' : 'no está'); rmSync(f, { force: true });
  ver('la ventana sigue como si nada', await ana.di(`__sala.red.gente.size === 1`)); c.limpio();
}

/** Una cancion propia de un minuto, hecha en la misma pagina. */
const PROPIA = `(() => { const hz = 8000, n = hz * 60, b = new DataView(new ArrayBuffer(44 + n * 2)), t = (p, s) => [...s].forEach((c, i) => b.setUint8(p + i, c.charCodeAt(0))), l = (p, v) => b.setUint32(p, v, true), c = (p, v) => b.setUint16(p, v, true);
  t(0, 'RIFF'); l(4, 36 + n * 2); t(8, 'WAVEfmt '); l(16, 16); c(20, 1); c(22, 1); l(24, hz); l(28, hz * 2); c(32, 2); c(34, 16); t(36, 'data'); l(40, n * 2); for (let i = 0; i < n; i++) b.setInt16(44 + i * 2, 6000 * Math.sin(2 * Math.PI * 440 * i / hz), true);
  return __sala.musica.ponerArchivos([new File([b.buffer], 'Quien canta - Canción larga.wav', { type: 'audio/wav' })]); })()`;
const pega = q => q.di(`(e => { const d = new DataTransfer(); d.setData('text', 'https://youtu.be/larga000001'); e.dispatchEvent(new ClipboardEvent('paste', { clipboardData: d, bubbles: true, cancelable: true })); })(document.getElementById('que'))`);
/** Con su ventana solo para la musica. */
async function conMusica() {
  await pc.manda('crear', 'Ana', 'cuatro'); await pc.manda('ventana'); await pc.manda('desvio', `http://127.0.0.1:${P}/fuera/`);
  const pon = async nombre => { const q = await abre(nombre, 'limpia.wav', '#musica'); await hasta(() => q.di(`!!globalThis.__sala?.musica`), 20000); await q.responde('https://www.youtube.com/iframe_api', () => ({ tipo: 'text/javascript', cuerpo: Buffer.from(REPRODUCTOR) })); return q; };
  let cuanto = ''; const va = q => q.di(`(async () => { const m = __sala.musica, donde = () => m.ahora?.tipo === 'youtube' ? m.tele.anda ? m.tele.va : -1 : m.audio.paused ? -1 : m.audio.currentTime, a = donde(); await new Promise(r => setTimeout(r, 1500)); const b = donde(); return { va: a >= 0 && b - a > 1.2 && b - a < 1.8, dato: (a < 0 || b < 0 ? 'parada, ' : '') + (b - a).toFixed(2) + ' s de 1,50' }; })()`).then(r => { cuanto = r.dato; return r.va; });
  return { pon, va, cuanto: () => cuanto };
}
async function deMusica() {
  const { pon, va, cuanto } = await conMusica(), q = await pon('musica'); await q.di(PROPIA); ver('suena una canción', await hasta(() => va(q), 12000)); await quieta(MUSICA, 'a la vista', 'con su ventana');
  await persona('equis', MUSICA); await quieta(MUSICA, 'escondida', 'al cerrarla con la X se esconde'); ver('y la canción sigue, sin saltos', await va(q) && await va(q), cuanto()); await aLaPar(q, 'a la par del juego');
  // Lo mismo con el procesador lleno, que es como lo deja un juego: se esconde, y no se puede notar.
  await persona('icono', 'Ver la música'); await como(MUSICA, 'a la vista'); const lleno = await juego();
  const salto = q.di(`(async () => { const m = __sala.musica.audio, t0 = performance.now(); let salta = 0, a = m.currentTime, t = t0; while (performance.now() - t0 < 5000) { await new Promise(r => setTimeout(r, 50)); const ya = performance.now(), v = m.currentTime; salta = Math.max(salta, Math.abs((v - a) * 1000 - (ya - t))); a = v; t = ya; } return m.paused ? 9999 : Math.round(salta); })()`);
  await espera(1000); await persona('equis', MUSICA); const s1 = await salto; lleno.kill(); await quieta(MUSICA, 'escondida', 'con el procesador lleno también se esconde'); ver('sin que la canción se corte', s1 < 300, s1 + ' ms');
  let i = await icono(['Suena música', 'Ver la música', 'Parar la música']); ver('el icono junto al reloj lo dice', /Suena música/.test(i) && /Ver la música/.test(i), i);
  await persona('icono', 'Ver la música'); await quieta(MUSICA, 'a la vista', 'desde él se vuelve a ver'); await persona('equis', MUSICA); await como(MUSICA, 'escondida'); await persona('pulsa', 'Música'); await quieta(MUSICA, 'a la vista', 'y con «Música», en el menú del programa'); ver('sin que se corte', await va(q), cuanto());
  await persona('equis', MUSICA); await como(MUSICA, 'escondida'); await persona('icono', 'Parar la música'); await quieta(MUSICA, 'no está', '«Parar la música» la quita del todo'); i = await icono(['Panas crew'], ['Suena', 'Parar']); ver('y el icono vuelve a estar como siempre', !/Suena|Parar/.test(i), i);
  // Se entra en una sala con la musica puesta: se abre otra ventana, y la cancion se va con ella.
  const antes = await pon('muda'), sala = await s.admin('crearsala', { nombre: 'Los panas' }); await pega(antes); await hasta(() => va(antes), 12000); await antes.di(`__sala.musica.ir(15)`); await espera(400); await pc.manda('unirse', sala.codigo);
  const nueva = await abre('muda', 'limpia.wav'); await nueva.responde('https://www.youtube.com/iframe_api', () => ({ tipo: 'text/javascript', cuerpo: Buffer.from(REPRODUCTOR) })); ver('al entrar en una sala con la música puesta, la de antes se cierra', await hasta(async () => antes.proceso.exitCode !== null, 10000));
  ver('y la canción sigue en la nueva por donde iba', await hasta(() => va(nueva), 15000) && await nueva.di(`__sala.musica.solo && __sala.musica.donde() > 15 && __sala.musica.donde() < 32`), cuanto() + ', por el segundo ' + await nueva.di(`__sala.musica.donde().toFixed(0)`)); await nueva.sal(); await quieta(SALA, 'no está', 'al salir de la sala se cierra todo');
  // Una ventana que se ha quedado sin programa ya no puede preguntar por ninguna cancion.
  const vieja = await pon('vieja'); await vieja.di(PROPIA); await hasta(() => va(vieja), 12000); await seCae(); const r = await pide('#musica'); ver('si se cayó el programa, «Música» cambia la ventana que quedaba por otra', r === 'lanza' && await hasta(async () => vieja.proceso.exitCode !== null, 3000), r); sinErrores();
}
/** Un video de YouTube: su reproductor no puede sonar escondido del todo. */
async function deVideo() {
  const { pon, va, cuanto } = await conMusica(), q = await pon('video'); let i; await pega(q);
  ver('se pega un enlace de YouTube y suena', await hasta(() => va(q), 12000)); await q.di(PROPIA); await persona('equis', MUSICA); await quieta(MUSICA, 'minimizada', 'con un vídeo, la X la deja en la barra de tareas'); ver('y sigue sonando', await va(q) && await va(q), cuanto()); i = await icono(['Suena música']); ver('también lo dice el icono', /Suena música/.test(i), i);
  // El navegador no carga lo primero que suena en una pagina que no se ve: la ventana le dice que se ve hasta que arranca, y ni un momento mas.
  await q.di(`void (globalThis.visto = [], document.addEventListener('visibilitychange', () => visto.push(document.visibilityState)))`); await q.pulsa('otra'); await quieta(MUSICA, 'escondida', 'si después suena una canción propia, desaparece'); ver('y suena, aunque sea la primera y no se vea la ventana', await hasta(() => va(q), 5000), cuanto()); const visto = await q.di(`visto.join()`); ver('el navegador solo cree que se ve mientras arranca', visto === 'visible,hidden', visto);
  await q.pulsa('anterior'); await quieta(MUSICA, 'minimizada', 'y con otro vídeo vuelve a la barra'); ver('que también suena', await hasta(() => va(q), 5000), cuanto()); await persona('icono', 'Ver la música'); await quieta(MUSICA, 'a la vista', 'desde el icono se vuelve a ver');
  await q.pulsa('otra'); await hasta(() => va(q), 5000); await quieta(MUSICA, 'a la vista', 'y a la vista se queda, suene lo que suene');
  // Un juego a pantalla completa la tapa entera: lo que suena sigue, y lo que no ve nadie no se pinta.
  const oculta = si => hasta(() => q.di(`document.hidden === ${si}`), 5000); await q.pulsa('anterior'); await hasta(() => va(q), 5000); await persona('vela', MUSICA); await espera(2500); ver('un rótulo transparente encima no la tapa', await q.di(`!document.hidden`)); await persona('destapa');
  await persona('tapa', MUSICA); ver('con un juego delante deja de pintar', await oculta(true)); ver('y sigue sonando', await va(q) && await va(q), cuanto()); await quieta(MUSICA, 'a la vista', 'sin esconderse ni minimizarse'); await persona('destapa'); ver('al quitarse el juego vuelve a pintar', await oculta(false));
  await q.di(`document.getElementById('pausa').click()`); ver('en pausa ya no hay nada que oír', await hasta(async () => !/Suena/.test(await persona('icono')), 4000));
  await persona('equis', MUSICA); await quieta(MUSICA, 'no está', 'así que la X la cierra del todo'); sinErrores();
}
try { await { sala: deSala, oir: deOir, caidas: deCaidas, musica: deMusica, video: deVideo, cuadros: deCuadros }[parte](); } catch (e) { ver('sin tropiezos', false, e.stack); }
await cerrarTodos(); for (const e of equipos) await e.cerrar(); s.cerrar();
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
