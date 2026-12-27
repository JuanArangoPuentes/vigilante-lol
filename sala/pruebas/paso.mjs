// Dos equipos a los que su red no deja conectarse, con el programa de verdad: lo que se mandan va por el servidor (Paso.cs). El
// servidor de las pruebas se calla los caminos directos de cada uno, como si no existieran; lo demas es todo como en la calle.
//   node paso.mjs <carpeta corta, con las voces> <prueba.exe>
//   node paso.mjs <carpeta corta, con las voces> <prueba.exe> lleno : con un juego llenando el procesador
import { copyFileSync, existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { equipo } from './equipo.mjs';
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, darTurno, espera, hasta, hayVentana, juego } from './navegador.mjs';
import { escribir, leer, nivel, por } from './sonidos.mjs';
const [dir, original, parte] = process.argv.slice(2), lleno = parte === 'lleno', exe = join(dir, `panas-paso${lleno ? 2 : ''}.exe`), P = lleno ? 8800 : 8799, MEGAS = 6, MARCA = 'esto no se tiene que poder leer por el camino. ';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
copyFileSync(original, exe); process.env.PANAS_SITIO = P - 8790;
const limpia = leer(join(dir, 'limpia.wav')), voz = por(limpia, -22 - nivel(limpia)); for (const q of ['ana', 'beto', 'caro']) escribir(join(dir, q + '-paso.wav'), voz);
const s = await arrancar(P), pcs = [], gente = [];
const prende = async nombre => { const e = await equipo(exe, dir, 'paso-' + nombre, `ws://127.0.0.1:${P}`); pcs.push(e); return e; };
const abre = async (nombre, url, extra = []) => { const p = await Participante.abrir(nombre + '-paso', dir, join(dir, nombre + '-paso.wav'), url, extra); gente.push(p); return p; };

const UNA = `[...__sala.red?.gente.values() ?? []][0]`;
const junto = q => q.di(`!!__sala.red?.unida && __sala.red.gente.size === 1 && ${UNA}.pc?.connectionState === 'connected'`);
const juntos = async (l, ms = 25_000) => (await Promise.all(l.map(q => hasta(() => junto(q), ms)))).every(Boolean);
/** Por donde anda cada uno, para cuando algo sale mal. */
const estan = async l => (await Promise.all(l.map(async q => q.nombre + ' ' + await q.di(`(p => p ? [p.pc?.connectionState, p.pc?.iceGatheringState, 'aqui: ' + [...p.aqui ?? []], 'alli: ' + [...p.alli ?? []], 'fallos ' + p.fallos].join(', ') : 'sin nadie')(${UNA})`).catch(e => e.message)))).join(' | ');
const conPaso = q => q.di(`!!${UNA}?.paso`), porAhi = async l => (await Promise.all(l.map(q => hasta(() => conPaso(q), 8000)))).every(Boolean), dice = q => q.di(`document.getElementById('aviso').textContent`);
/** Lo que le llega a q del otro en ese rato: si suena, cuanto hubo que inventarse porque no llegaba a tiempo y cuanto se guarda antes de sonar. */
const oye = (q, ms) => q.di(`(async () => {
  const n = async () => { const r = { e: 0, t: 0, c: 0, j: 0, k: 0 }; for (const p of __sala.red?.gente.values() ?? []) if (p.pc) (await p.pc.getStats()).forEach(x => { if (x.type === 'inbound-rtp' && x.kind === 'audio') { r.e += x.totalAudioEnergy; r.t += x.totalSamplesReceived; r.c += x.concealedSamples - x.silentConcealedSamples; r.j += x.jitterBufferDelay; r.k += x.jitterBufferEmittedCount; } }); return r; };
  const a = await n(); await new Promise(r => setTimeout(r, ${ms})); const b = await n();
  return { suena: b.e - a.e > 1e-4, cortes: (b.c - a.c) / Math.max(1, b.t - a.t) * 100, espera: (b.j - a.j) / Math.max(1, b.k - a.k) * 1000 };
})()`);
const que = o => `${o.suena ? 'suena' : 'no suena'}, cortes ${o.cortes.toFixed(1)} %, espera ${o.espera.toFixed(0)} ms`;
const registro = pc => { const f = join(pc.guarda.trim(), 'registro.txt'); return existsSync(f) ? readFileSync(f, 'utf8') : ''; };
const otraVez = async l => { for (const q of l) await q.pulsa('salir'); await espera(400); await Promise.all(l.map(q => q.pulsa('volver'))); };

/** La sala, y el programa de cada uno. */
async function empieza() {
  const sala = await s.admin('crearsala', { nombre: 'Sin camino' }), [pcAna, pcBeto] = await Promise.all([prende('ana'), prende('beto')]);
  await Promise.all([pcAna.manda('crear', 'Ana', 'cuatro'), pcBeto.manda('crear', 'Beto', 'cuatro')]); for (const pc of [pcAna, pcBeto]) await pc.manda('unirse', sala.codigo);
  s.camino({ cerrado: true }); return [pcAna, pcBeto];
}
/** Sin nada mas en marcha: todo lo que va de un equipo a otro, y todo lo que se puede torcer. */
async function todo() {
  const [pcAna, pcBeto] = await empieza(), [ana, beto] = await Promise.all([abre('ana', pcAna.url, pcAna.ligero.trim().split(' ')), abre('beto', pcBeto.url, pcBeto.ligero.trim().split(' '))]), dos = [ana, beto], t0 = Date.now();
  ver('sin camino directo, se conectan por el servidor', await juntos(dos) && await porAhi(dos), ((Date.now() - t0) / 1000).toFixed(1) + ' s | ' + await estan(dos));
  ver('y se dice junto a su nombre', (await Promise.all(dos.map(q => hasta(() => q.di(`[...document.querySelectorAll('#gente .nota')].some(x => x.textContent.includes('Por el servidor'))`), 4000)))).every(Boolean));
  await espera(2000); const n0 = s.pasan.mensajes, t1 = Date.now(), o = await Promise.all(dos.map(q => oye(q, 8000))), ritmo = (s.pasan.mensajes - n0) / (Date.now() - t1) * 1000;
  ver('los dos se oyen, sin cortes', o.every(x => x.suena && x.cortes < 5), o.map(que).join(' | '));
  ver('hablando los dos a la vez, el servidor recibe como mucho 25 mensajes por segundo de cada uno', ritmo > 2 && ritmo < 56, ritmo.toFixed(0) + ' por segundo entre los dos');

  // ---------------------------------------------------------------- lo demas que va de un equipo a otro
  await beto.di(`window.showSaveFilePicker = async o => { const d = await navigator.storage.getDirectory(); return globalThis.__h = await d.getFileHandle('prueba.bin', { create: true }); }`);
  const HUELLA = `(async f => { const b = new Uint8Array(await crypto.subtle.digest('SHA-256', await f.arrayBuffer())); return f.size + ':' + Array.from(b.slice(0, 8), x => x.toString(16)).join(''); })`;
  s.pasan.guarda = []; const era = await ana.di(`(async () => { const f = new File([${JSON.stringify(MARCA)}.repeat(${Math.ceil((MEGAS << 20) / MARCA.length)})], 'apuntes.txt', { type: 'text/plain' }); __sala.charla.ofrecer([f]); return ${HUELLA}(f); })()`);
  await hasta(() => beto.di(`document.querySelector('.archivo button')?.textContent === 'Descargar'`)); await beto.di(`document.querySelector('.archivo button').click()`); const t2 = Date.now();
  const llego = await hasta(() => beto.di(`[...__sala.charla.bajadas.values()].at(-1)?.estado === 'hecho'`), 60_000), tardo = (Date.now() - t2) / 1000;
  ver('un archivo llega entero', llego && await beto.di(`(async () => ${HUELLA}(await __h.getFile()))()`) === era, llego ? '' : await beto.di(`document.querySelector('.archivo .como')?.textContent`)); ver('y a buen paso', MEGAS / tardo > 0.3, (MEGAS / tardo).toFixed(2) + ' MB por segundo');
  const todo = Buffer.concat(s.pasan.guarda); s.pasan.guarda = null; ver('y por el camino no se puede leer', todo.length > MEGAS << 19 && !todo.includes(MARCA.slice(0, 20)), (todo.length / 1048576).toFixed(1) + ' MB cifrados');
  await beto.pulsa('compartir'); await hasta(() => ana.di(`[...document.querySelectorAll('.ver')].some(b => !b.hidden)`)); await ana.di(`[...document.querySelectorAll('.ver')].find(b => !b.hidden)?.click()`);
  const cuadros = () => ana.di(`(v => v.videoWidth && v.getVideoPlaybackQuality().totalVideoFrames)(document.getElementById('pantalla'))`); ver('la pantalla se ve', await hasta(async () => await cuadros() > 20, 20_000), await cuadros() + ' imágenes');
  await beto.pulsa('compartir');

  // ---------------------------------------------------------------- cortes
  for (const q of dos) await q.di(`void (${UNA}.pc.marca = 1)`);
  const misma = async () => (await Promise.all(dos.map(q => q.di(`${UNA}?.pc?.marca === 1 && ${UNA}.pc.connectionState === 'connected'`)))).every(Boolean), suenan = async () => (await Promise.all(dos.map(q => oye(q, 1500)))).every(x => x.suena);
  const habia = s.cortarTubos(), t3 = Date.now(); await espera(300); ver('si se corta el paso, vuelve solo y la llamada es la misma', habia === 2 && await hasta(suenan, 12_000) && await misma(), `en ${((Date.now() - t3) / 1000).toFixed(1)} s | ${await estan(dos)}`);
  s.caer(); await espera(2500); s.levantar(); const t4 = Date.now(); ver('si se cae el servidor entero, también se vuelven a oír', await hasta(suenan, 25_000), `en ${((Date.now() - t4) / 1000).toFixed(1)} s, con ${await misma() ? 'la misma llamada' : 'otra llamada'} | ${await estan(dos)}`);          // si tarda, el navegador ya la ha dado por perdida

  // ---------------------------------------------------------------- lo que da el plan gratuito
  s.central.paso({ mas: 1_400_000 }); ver('cuando se acaba lo de hoy, se dice y se dice cuándo vuelve', (await Promise.all(dos.map(q => hasta(async () => /ya no deja pasar más voz por hoy.*\d\d:\d\d/.test(await dice(q)), 8000)))).every(Boolean), await dice(ana));
  s.central.sql.exec('DELETE FROM paso'); await otraVez(dos); ver('y al día siguiente se puede otra vez', await juntos(dos) && await porAhi(dos) && !/por hoy/.test(await dice(ana)), await estan(dos));

  // ---------------------------------------------------------------- con camino directo
  s.camino(); await otraVez(dos); const directo = await juntos(dos); await espera(5000); const sinPasar = !await conPaso(ana) && !await conPaso(beto); const n1 = s.pasan.mensajes, d = await oye(ana, 6000);
  ver('si se puede ir directamente, por el servidor no pasa nada', directo && sinPasar && d.suena && s.pasan.mensajes - n1 < 4, `${s.pasan.mensajes - n1} mensajes en 6 s | ${await estan(dos)}`);
  s.antiguo(true); await otraVez(dos); ver('con un servidor que no sabe hacerlo, todo sigue como antes', await juntos(dos) && await ana.di(`__sala.red.permiso === ''`), await estan(dos)); s.antiguo(false);

  // ---------------------------------------------------------------- alguien con un programa que no sabe hacerlo
  s.camino({ cerrado: true }); await beto.pulsa('salir'); await ana.pulsa('salir'); await s.usuario('caro', 'Caro', 'Sin camino'); const caro = await abre('caro', `http://127.0.0.1:${P}/caro/`); await ana.pulsa('volver');
  ver('si el otro programa es antiguo, se dice', await hasta(async () => /No se consigue conectar con Caro\. Puede que su programa sea anterior al 3\.1/.test(await dice(ana)), 60_000), await dice(ana) + ' | ' + await estan([ana, caro])); await caro.pulsa('salir');
  ver('y se quita en cuanto se va', await hasta(async () => !/No se consigue/.test(await dice(ana)), 5000), await dice(ana));
  const r = registro(pcAna); ver('queda apuntado qué ha pasado, sin direcciones ni nombres', /la conexión con otra persona va por el servidor/.test(r) && /no se consigue conectar con otra persona\. Caminos de este equipo: .*el servidor\. Del otro: ninguno\./.test(r) && !/\d+\.\d+\.\d+\.\d+|Caro|Beto/.test(r.split('\n').filter(l => /Sala: /.test(l)).join('\n')), r.split('\n').filter(l => /Sala: /.test(l)).at(-1)?.trim());

  // ---------------------------------------------------------------- la ventana del programa
  if (hayVentana()) {
    await beto.pulsa('volver'); const v = await Participante.ventana(exe, 'ana-paso', dir, join(dir, 'ana-paso.wav'), pcAna.url.trim()); gente.push(v);
    ver('con la ventana del programa, igual', await juntos([v, beto]) && await porAhi([v]) && await hasta(async () => (await oye(beto, 1500)).suena, 12_000) && (await oye(v, 4000)).suena, await estan([v, beto]));
  }
}
/** Un juego que no deja ni un nucleo libre: lo que lleva la voz al servidor tiene que hacerse a su hora, igual que la ventana. */
async function conJuego() {
  const [pcAna, pcBeto] = await empieza(), ligera = pc => pc.ligero.trim().split(' '), ana = hayVentana() ? await Participante.ventana(exe, 'ana-paso', dir, join(dir, 'ana-paso.wav'), pcAna.url.trim()) : await abre('ana', pcAna.url, ligera(pcAna)), beto = await abre('beto', pcBeto.url, ligera(pcBeto)), dos = [ana, beto];
  if (!gente.includes(ana)) gente.push(ana); else darTurno(ana); darTurno(beto);
  ver('se conectan por el servidor y se oyen', await juntos(dos) && await porAhi(dos) && await hasta(async () => (await Promise.all(dos.map(q => oye(q, 800)))).every(x => x.suena)), await estan(dos)); await espera(3000);
  const mira = async como => { const o = await Promise.all(dos.map(q => oye(q, 7000))); ver(como, o.every(x => x.suena && x.cortes < 3), o.map(que).join(' | ')); };
  const j = await juego(); await mira('con el procesador lleno se oyen sin cortes'); await mira('y siguen igual');
  s.cortarTubos(); const t = Date.now(); await espera(300); ver('si se corta el paso en plena partida, vuelve', await hasta(async () => (await Promise.all(dos.map(q => oye(q, 1000)))).every(x => x.suena), 12_000), ((Date.now() - t) / 1000).toFixed(1) + ' s'); await mira('y otra vez sin cortes'); j.kill();
}

try {
  await (lleno ? conJuego : todo)();
  const f = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x)); ver('sin errores en las páginas', f.length === 0, f.slice(0, 3).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { if (mal) for (const pc of pcs) console.log(registro(pc).split('\n').slice(-6).join('\n')); await cerrarTodos(); for (const e of pcs) await e.cerrar(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
