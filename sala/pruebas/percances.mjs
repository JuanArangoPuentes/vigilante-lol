// Lo que puede salir mal con la ventana abierta: que se vayan los audifonos, que el microfono no se deje abrir, que no se
// consiga entrar, y que el programa se cierre o abra otra ventana.
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { leer, escribir, por, suma, ventilador } from './sonidos.mjs';
import { execFileSync } from 'node:child_process';
import { basename, join } from 'node:path';
const dir = process.argv[2], P = 8788, U = `http://127.0.0.1:${P}`, SALA = 'los percances';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
const CERRADO = 'El programa se ha cerrado o se ha actualizado. Lo que se cambie aquí no se guarda: cierra esta ventana y vuelve a entrar desde el programa.', OTRA = 'Se ha abierto en otra ventana.';
const voz = leer(join(dir, 'limpia.wav')); escribir(join(dir, 'floja.wav'), suma(por(voz, -42), ventilador(voz.length, -90)));        // hablando, a unos -60

// Lo que pasa dentro de cada pagina y no se ve desde fuera, y con que se le estropea el microfono. Los quince segundos cuentan desde que intenta entrar: con el equipo cargado, abrir la pagina tarda lo suyo.
const DENTRO = `(() => {
  const m = navigator.mediaDevices, lista = m.enumerateDevices.bind(m), da = m.getUserMedia.bind(m), x = globalThis.__x = { motores: [], abiertos: [], veces: 0, falla: {}, tarda: +new URLSearchParams(location.search).get('tarda') || 0, intenta: 0, tarde: 0, lista: l => l };
  globalThis.AudioContext = class extends AudioContext { constructor(...a) { super(...a); x.motores.push(this); } };
  globalThis.WebSocket = class extends WebSocket { constructor(u, ...a) { super(u, ...a); if (u.includes('/sala/')) x.intenta ||= performance.now() / 1000; } };
  m.enumerateDevices = async () => x.lista(await lista());
  m.getUserMedia = async c => {
    x.veces++; if (x.tarda) await new Promise(r => setTimeout(r, x.tarda));
    const id = c.audio.deviceId?.exact, por = x.falla[id] ?? x.falla.todos; if (por) throw new DOMException('de prueba', por);
    const f = await da(/^prueba/.test(id) ? { audio: { ...c.audio, deviceId: undefined } } : c); x.abiertos.push(f); return f;
  };
  addEventListener('DOMContentLoaded', () => { const a = document.getElementById('aviso'); if (a) new MutationObserver(() => { if (!x.tarde && a.textContent.includes('No se consigue entrar')) x.tarde = performance.now() / 1000 - x.intenta; }).observe(a, { childList: true }); });
})()`;
const s = await arrancar(P), gente = [];
const abre = async (q, wav, ruta) => { const p = await Participante.abrir(q, dir, join(dir, wav), ruta && `${U}/${ruta}`, [], async p => { await p.orden('Page.addScriptToEvaluateOnNewDocument', { source: DENTRO }); await p.responde('https://api.github.com/*', () => ({ tipo: 'application/json', cuerpo: Buffer.from('[]') })); }); gente.push(p); return p; };
const texto = (q, id) => q.di(`document.getElementById('${id}').textContent`), dice = (q, id, t, ms = 9000) => hasta(async () => (await texto(q, id)).includes(t), ms);
const cambian = (q, f) => q.di(`(__x.lista = ${f}, navigator.mediaDevices.dispatchEvent(new Event('devicechange')))`);      // se enchufa o se desenchufa algo
const corta = q => q.di(`(t => { t.stop(); t.dispatchEvent(new Event('ended')); })(__sala.voz.flujo.getAudioTracks()[0])`);      // el microfono deja de ir
/** Se queda sin salida de sonido: se para el servicio de sonido de ese Edge y de ningun otro, que se le reconoce por su carpeta. */
const sinSalida = q => execFileSync('powershell', ['-NoProfile', '-Command', `Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | ? { $_.CommandLine -like '*${basename(q.carpeta)}*' -and $_.CommandLine -like '*audio.mojom.AudioService*' } | % { Stop-Process -Id $_.ProcessId -Force; 'parado' }`], { encoding: 'utf8' }).includes('parado');
/** Lo mas fuerte que llega de la otra persona en esos segundos. */
const llega = (q, seg) => q.di(`(async () => { const x = new AudioContext({ sinkId: { type: 'none' } }), a = new AnalyserNode(x, { fftSize: 8192 }), d = new Float32Array(8192); let m = 0; for (const t of [...__sala.red.gente.values()][0].flujo.getTracks()) new MediaStreamAudioSourceNode(x, { mediaStream: new MediaStream([t]) }).connect(a); for (const t = performance.now(); performance.now() - t < ${seg * 1000};) { await new Promise(r => setTimeout(r, 120)); a.getFloatTimeDomainData(d); for (const v of d) m = Math.max(m, Math.abs(v)); } x.close(); return m; })()`);
/** Si lo que llega se esta tocando: las muestras por segundo que saca el navegador, que son 48000 o ninguna. */
const seOye = q => q.di(`(async () => { const n = async () => { let t = 0; for (const x of (await [...__sala.red.gente.values()][0].pc.getStats()).values()) if (x.type === 'inbound-rtp' && x.kind === 'audio') t += x.totalSamplesReceived; return t; }, a = await n(), t = performance.now(); await new Promise(r => setTimeout(r, 1000)); return (await n() - a) / (performance.now() - t) * 1000 > 30000; })()`);
const suena = q => q.di(`(async a => { const t = a.currentTime; await new Promise(r => setTimeout(r, 700)); return !a.paused && a.currentTime - t > 0.4; })(__sala.musica.audio)`);
try {
  // ---------------------------------------------------------------- no se consigue entrar
  Object.assign(await s.usuario('ana', 'Ana', SALA), { color: '#12aB9f' }); Object.assign(await s.usuario('beto', 'Beto', SALA), { color: 'red' });
  s.caer(); const [ana, beto] = await Promise.all([abre('ana', 'floja.wav', 'ana/'), abre('beto', 'limpia.wav', 'beto/')]);
  ver('si no se consigue entrar en la sala, a los quince segundos se dice', await hasta(async () => (await texto(ana, 'aviso')).includes('No se consigue entrar en la sala. Puede ser la conexión, el servidor o que esta red no lo permita. Se sigue intentando.'), 30_000) && await ana.di(`__x.intenta && __x.tarde > 14.9 && __x.tarde < 20`), (await ana.di(`__x.tarde`)).toFixed(1) + ' s');
  ver('el color lo pone el programa, y si no es un color no se toca', await ana.di(`document.documentElement.style.getPropertyValue('--ac')`) === '#12aB9f' && await beto.di(`document.documentElement.style.getPropertyValue('--ac')`) === '');
  s.levantar(); ver('al entrar, el aviso se quita', await hasta(async () => (await Promise.all([ana, beto].map(q => q.di(`__sala.red.unida && __sala.red.gente.size === 1 && [...__sala.red.gente.values()][0].pc?.connectionState === 'connected'`)))).every(Boolean), 25_000) && await texto(ana, 'aviso') === '', await texto(ana, 'aviso') || undefined);
  ver('con el micrófono casi mudo, se dice junto a su nombre', await dice(ana, 'usando', 'Se oye muy bajo: sube su volumen en Windows o pon la supresión de ruido en «Normal».', 20_000), await texto(ana, 'usando')); ver('y a quien se le oye bien, no', !(await texto(beto, 'usando')).includes('muy bajo'));          // con alguien mas: a solas el microfono se apaga

  // ---------------------------------------------------------------- se queda sin salida de sonido
  await beto.di(`(n => { const b = new DataView(new ArrayBuffer(44 + n)), t = (p, x) => { for (let i = 0; i < x.length; i++) b.setUint8(p + i, x.charCodeAt(i)); }; t(0, 'RIFF'); b.setUint32(4, 36 + n, true); t(8, 'WAVEfmt '); b.setUint32(16, 16, true); b.setUint16(20, 1, true); b.setUint16(22, 1, true); b.setUint32(24, 8000, true); b.setUint32(28, 8000, true); b.setUint16(32, 1, true); b.setUint16(34, 8, true); t(36, 'data'); b.setUint32(40, n, true); for (let i = 0; i < n; i++) b.setUint8(44 + i, 128 + 40 * Math.sin(i / 3)); __sala.musica.aSolas(true); return __sala.musica.ponerArchivos([new File([b.buffer], 'Tono.wav', { type: 'audio/wav' })]); })(8000 * 200)`);
  let antes = await llega(ana, 7); ver('antes de nada: se le oye, oye y le suena la música', antes > 0.05 && await hasta(() => seOye(beto)) && await hasta(() => suena(beto)), antes.toFixed(2));
  ver('desaparecen los audífonos de quien habla', sinSalida(beto)); await espera(1500);
  let ya = await llega(ana, 8); ver('los demás le siguen oyendo', ya > antes / 3, ya.toFixed(2));
  ver('él vuelve a oír a los demás', await hasta(() => seOye(beto), 12_000)); ver('y la música sigue', await hasta(() => suena(beto), 12_000));

  // Quien no tiene microfono no ha dado permiso, y no se sabe que aparatos tiene. Se queda otra vez sin salida, y ya no es de las primeras veces: tarda, asi que se mira despues.
  await cambian(beto, 'l => []'); await hasta(() => beto.di(`!__sala.voz.sonido`)); await beto.di(`void (__sala.musica.vueltas = 5)`); const otra = sinSalida(beto), t5 = Date.now();

  // ---------------------------------------------------------------- el microfono
  const M = (n, nombre, grupo = 'g' + n) => `{ kind: 'audioinput', deviceId: 'prueba${n}', groupId: '${grupo}', label: '${nombre}' }`, SIN = `l.filter(d => d.kind !== 'audioinput')`, BT = M(1, 'Auriculares con micrófono (WH-1000XM4) (Bluetooth)'), YETI = M(2, 'Micrófono (Yeti Stereo Microphone)'), CASCOS = M(3, 'Micrófono (HyperX Cloud II Wireless)') + `, { kind: 'audiooutput', deviceId: 'prueba4', groupId: 'g3', label: 'Altavoces (HyperX Cloud II Wireless)' }`;
  const CALIDAD = 'Con el micrófono de unos audífonos Bluetooth, todo el sonido baja de calidad. Se cambia en Configuración.', vivo = q => q.di(`__sala.voz.flujo?.getAudioTracks()[0]?.readyState === 'live'`), con = (q, cual) => hasta(() => q.di(`document.getElementById('usando').title.startsWith('Micrófono (${cual}')`), 9000);
  await cambian(ana, `l => [...${SIN}, ${BT}]`); ver('con el micrófono de unos Bluetooth, se explica por qué todo suena peor', await dice(ana, 'usando', CALIDAD), await texto(ana, 'usando'));
  await cambian(ana, `l => [...${SIN}, ${BT}, ${YETI}]`); ver('si hay uno de mesa, se usa ese y ya no se dice', await con(ana, 'Yeti') && !(await texto(ana, 'usando')).includes('Bluetooth'), await texto(ana, 'usando'));
  await ana.di(`__x.falla = { prueba3: 'NotReadableError' }`); let n = await ana.di(`__x.veces`); await cambian(ana, `l => [...${SIN}, ${YETI}, ${CASCOS}]`); await hasta(() => ana.di(`__x.veces > ${n}`)); await espera(400);
  ver('si el mejor no se deja abrir, se sigue con el que iba, y se ve cuál es', await vivo(ana) && await con(ana, 'Yeti') && await texto(ana, 'aviso') === '', [await texto(ana, 'usando'), await texto(ana, 'aviso')].join(' | '));
  await ana.di(`__x.falla = {}`); ver('y en cuanto se deja, se cambia solo', await con(ana, 'HyperX'));
  await cambian(ana, `l => [...${SIN}, ${YETI}, ${CASCOS}]`); await espera(1200);                // otro aviso de Windows: la cuenta de los intentos empieza de nuevo. Si no, el que toca mas abajo llega a los 12 segundos, justo lo que alli se espera
  await ana.di(`__x.falla = { todos: 'NotReadableError' }`); await corta(ana); ver('si deja de ir a mitad de la llamada, se avisa', await dice(ana, 'aviso', 'Otro programa tiene ocupado el micrófono.'));
  s.programa('ana', { t: 'nocapta', por: 'Ese programa ya no suena.' }); await dice(ana, 'aviso', 'ya no suena'); const juntos = await texto(ana, 'aviso'); await ana.di(`__x.falla = {}`);
  ver('dos avisos a la vez, y se leen los dos', juntos.includes('tiene ocupado'), juntos);
  ver('al volver se quita ese aviso, y solo ese', await hasta(async () => await texto(ana, 'aviso') === 'Ese programa ya no suena.', 12_000) && await vivo(ana), await texto(ana, 'aviso'));
  await cambian(ana, `l => ${SIN}`); await corta(ana); ver('sin ningún micrófono, se dice', await dice(ana, 'aviso', 'No hay ningún micrófono conectado: se puede escuchar, pero no hablar.') && await texto(ana, 'usando') === '');
  await ana.di(`void (__x.lista = l => l)`); ver('y al enchufar uno se habla otra vez, aunque el navegador no avise', await hasta(async () => await vivo(ana) && !(await texto(ana, 'aviso')).includes('micrófono'), 12_000));      // no avisa a quien aun no ha dado permiso, y sin microfono no se puede dar
  await ana.di(`(s => { globalThis.setTimeout = (f, ms, ...a) => s(f, ms >= 3000 ? ms / 30 : ms, ...a); __x.falla = { todos: 'NotReadableError' }; __x.veces = 0; })(setTimeout)`); await corta(ana); await espera(5000); n = await ana.di(`__x.veces`); await espera(3000);
  ver('no insiste para siempre', n > 2 && n < 20 && await ana.di(`__x.veces`) === n, n + ' veces'); await ana.di(`__x.falla = {}`); await cambian(ana, 'l => l'); await hasta(() => vivo(ana));

  ver('sin saber qué aparatos hay, tras quedarse sin salida un rato también vuelven las voces y la música', otra && await hasta(async () => await seOye(beto) && await suena(beto), Math.max(5000, 20_000 - (Date.now() - t5))));
  await cambian(beto, 'l => l'); await hasta(() => vivo(beto));

  // ---------------------------------------------------------------- fuera de la sala, el microfono no se vuelve a abrir
  const cerrados = q => q.di(`__x.abiertos.every(f => f.getTracks().every(t => t.readyState === 'ended'))`), motores = q => q.di(`__x.motores.filter(m => m.state !== 'closed').length`);
  await beto.di(`__x.tarda = 1200; void __sala.voz.limpiar('nada')`); await espera(300); await beto.pulsa('salir'); await espera(1800); ver('al salir mientras se abre el micrófono, no se queda abierto', await cerrados(beto));
  n = await beto.di(`__x.tarda = 0, __x.veces`); await cambian(beto, 'l => l'); await espera(1500); ver('ni se vuelve a abrir al enchufar algo', await beto.di(`__x.veces`) === n && await cerrados(beto));
  await beto.di(`__x.deja = AudioWorklet.prototype.addModule; AudioWorklet.prototype.addModule = () => Promise.reject(new Error('de prueba'))`); await beto.pulsa('volver');
  ver('si no se puede preparar el sonido, se dice y se puede probar otra vez', await dice(beto, 'dice', 'No se ha podido preparar el sonido de la sala. Prueba a entrar otra vez.') && await beto.di(`!document.getElementById('volver').hidden`) && await hasta(async () => await motores(beto) === 0, 3000));
  await beto.di(`AudioWorklet.prototype.addModule = __x.deja`); await beto.pulsa('volver'); ver('y al arreglarse, entra', await hasta(() => beto.di(`!!__sala.red?.unida`)));

  // ---------------------------------------------------------------- se corta con el programa, pero el programa sigue ahi
  const dicho = (await s.usuario('ana', 'Ana', SALA)).dicho; Object.assign(await s.usuario('ana', 'Ana', SALA), { color: '#12aB9f', dicho }); await ana.di(`(() => { Object.assign(__sala.aj, { modo: 'tecla', vk: 77 }); globalThis.marca = 1; })()`); const dice0 = await texto(ana, 'aviso');
  s.cortarPrograma('ana'); ver('si solo se corta la conexión con el programa, se vuelve a enganchar', await hasta(async () => ['vive', 'dentro', 'tecla'].every(t => dicho.some(m => m.t === t)), 6000), dicho.map(m => m.t + ' ' + (m.que ?? m.vk ?? '')).join(', '));
  ver('contándole otra vez que está en la sala y la tecla que hay que mirar', dicho.some(m => m.t === 'vive' && m.que === 'sala') && dicho.some(m => m.t === 'dentro' && m.sala) && dicho.some(m => m.t === 'tecla' && m.vk === 77));
  const dice1 = await texto(ana, 'aviso'); ver('sin decir nada ni salir de la sala', dice1 === dice0 && await ana.di(`globalThis.marca === 1 && __sala.red.unida`), dice1 === dice0 ? undefined : `${dice0} | ${dice1}`); await ana.di(`void (__sala.aj.modo = 'voz')`);

  // ---------------------------------------------------------------- el programa se cierra
  s.cerrarPrograma('ana'); ver('si el programa se cierra, se dice en la sala, y se sigue hablando', await dice(ana, 'aviso', CERRADO) && await vivo(ana) && await ana.di(`__sala.red.unida`));
  await ana.pulsa('salir'); n = await ana.di(`__x.motores.length`); await ana.pulsa('volver'); await espera(800);
  ver('y no se intenta volver a entrar sin él: se dice por qué', await texto(ana, 'dice') === CERRADO && await texto(ana, 'aviso') === '' && await ana.di(`!document.getElementById('volver').hidden && __x.motores.length === ${n}`), await texto(ana, 'dice'));
  await ana.ir(`${U}/ana/?m#musica`); s.cerrarPrograma('ana'); ver('también en la ventana de la música', await dice(ana, 'aviso', CERRADO));
  await s.comoJefe('jefe', ''); await ana.ir(`${U}/jefe/#admin`); s.cerrarPrograma('jefe panel'); ver('y en la del administrador', await dice(ana, 'aviso', CERRADO));

  // ---------------------------------------------------------------- se abre otra ventana, y el programa se queda con ella
  const repite = q => { s.programa(q, { t: 'otra' }); s.cerrarPrograma(q); }, solo = async q => { const l = [await texto(q, 'dice'), await texto(q, 'aviso'), await q.di(`document.body.className + (document.getElementById('volver').hidden ? '' : ' se puede volver')`)]; return { ok: l.join() === [OTRA, '', 'fuera'].join(), dato: l.filter(Boolean).join(' | ') }; };
  repite('beto'); await dice(beto, 'dice', OTRA); await espera(600); let r = await solo(beto); ver('si la sala se abre en otra ventana, esta la deja y no dice que el programa se haya cerrado', r.ok && await beto.di(`!__sala.red`), r.dato);
  await beto.orden('Page.navigate', { url: `${U}/beto/?tarda=2500` }); await hasta(() => beto.di(`__x.veces > 0`)); repite('beto'); await espera(3500); r = await solo(beto);
  ver('y si aún estaba entrando, no entra', r.ok && await beto.di(`!__sala.red`) && await cerrados(beto) && await motores(beto) === 0, r.dato);
  s.negar(2); const entra = await beto.ir(`${U}/beto/?m#musica`); ver('si el programa no contesta a la primera, se le llama otra vez', entra, entra ? undefined : await texto(beto, 'dice')); repite('beto'); await dice(beto, 'dice', OTRA); await espera(600); r = await solo(beto); ver('lo mismo con la de la música', r.ok, r.dato);
  await ana.ir(`${U}/jefe/?2#admin`); repite('jefe panel'); await dice(ana, 'dice', OTRA); await espera(600); r = await solo(ana); ver('y con la del administrador', r.ok, r.dato);
  const f = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to|al preparar el sonido/.test(x)).map(x => q.nombre + ': ' + x)); ver('sin errores en las páginas', f.length === 0, f.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
