// La musica: todos oyen lo mismo a la vez, y las listas se guardan. El catalogo y YouTube son de mentira.
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { escribir, ventilador, HZ } from './sonidos.mjs';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
const dir = process.argv[2], P = 8779, CLAVE = 'la musica de prueba';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
const tono = (hz, seg) => { const x = new Float32Array(HZ * seg); for (let i = 0; i < x.length; i++) x[i] = 0.2 * Math.sin(2 * Math.PI * hz * i / HZ); return x; };
escribir(join(dir, 'nada3.wav'), ventilador(96000, -70)); escribir(join(dir, 'larga.wav'), tono(440, 40)); escribir(join(dir, 'corta.wav'), tono(660, 6));
const wav = { larga: readFileSync(join(dir, 'larga.wav')), corta: readFileSync(join(dir, 'corta.wav')) };
const pistas = [{ id: 'larga', title: 'Canción <b>larga</b>', user: { name: 'Artista' }, duration: 40, is_streamable: true }, { id: 'corta', title: 'Canción corta', user: { name: 'Artista' }, duration: 6, is_streamable: true }, { id: 'depago', title: 'De pago', user: { name: 'X' }, duration: 9, is_stream_gated: true }];
const catalogo = u => /\/stream/.test(u) ? { tipo: 'audio/wav', cuerpo: wav[/tracks\/(\w+)\//.exec(u)[1]] } : { tipo: 'application/json', cuerpo: Buffer.from(JSON.stringify({ data: pistas })) };
const s = await arrancar(P), gente = [], suyo = {};
const abre = async (q, fin = '') => { const p = await Participante.abrir(q + (fin && 'solo'), dir, join(dir, 'nada3.wav'), `http://127.0.0.1:${P}/${q}/${fin}`, [], p => p.responde('https://api.audius.co/*', catalogo)); gente.push(p); return p; };
const suena = q => q.di(`(m => ({ titulo: m.ahora?.titulo, va: !m.audio.paused && m.audio.readyState > 2, t: m.audio.currentTime, debe: m.donde(), cola: m.e.cola.length, ya: (performance.timeOrigin + performance.now()) / 1000 }))(__sala.musica)`);
const aLaVez = async l => { const r = await Promise.all(l.map(suena)); return { r, dif: Math.max(...r.map(x => Math.abs(x.t - x.debe))), entre: Math.max(...r.map(x => x.debe - x.ya)) - Math.min(...r.map(x => x.debe - x.ya)), va: r.every(x => x.va), titulos: new Set(r.map(x => x.titulo)).size }; };
const boton = (q, donde, texto) => q.di(`[...document.querySelectorAll(${JSON.stringify(donde + ' button')})].find(b => b.textContent === ${JSON.stringify(texto)}).click()`);
const busca = (q, t) => q.di(`(() => { document.getElementById('que').value = ${JSON.stringify(t)}; document.getElementById('buscar').requestSubmit(); })()`);
try {
  for (const q of ['ana', 'beto', 'caro']) suyo[q] = await s.usuario(q, q[0].toUpperCase() + q.slice(1), CLAVE);
  const [ana, beto] = await Promise.all([abre('ana'), abre('beto')]);
  await hasta(() => ana.di(`[...__sala.red.gente.values()][0]?.charla?.readyState === 'open'`));
  await ana.di(`(t => { t.value = '/m canción de prueba'; document.getElementById('escribir').requestSubmit(); })(document.getElementById('texto'))`);
  ver('se busca desde el chat con /m, y salen YouTube y el catálogo libre', await hasta(() => ana.di(`document.querySelectorAll('#halladas .cancion').length === 5 && !document.getElementById('musica').hidden`)));
  ver('sin las de pago y sin ejecutar lo que traigan', await ana.di(`(t => !t.includes('De pago') && t.includes('Canción <b>larga</b>') && t.includes('& número 1'))(document.getElementById('halladas').textContent)`));
  const ocupa = (q, ms) => q.di(`void setTimeout(() => { const t = performance.now(); while (performance.now() - t < ${ms}); }, 30)`);       // como un equipo atareado con un juego
  await ocupa(beto, 900); await espera(60); await boton(ana, '#halladas', 'Poner');
  let x; ver('lo que pone una persona lo oyen todos', await hasta(async () => (x = await aLaVez([ana, beto])).va && x.titulos === 1, 9000));
  const t0 = Date.now(); ver('a la vez, aunque a uno le llegue tarde el aviso', await hasta(async () => (x = await aLaVez([ana, beto])).va && x.dif < 0.08 && x.entre < 0.08, 14000), `${(x.entre * 1000).toFixed(0)} ms entre los dos, y cada uno a ${(x.dif * 1000).toFixed(0)} ms de donde toca; en ${((Date.now() - t0) / 1000).toFixed(1)} s`);
  await ana.foto(join(dir, 'sala-musica.png'));
  await beto.pulsa('pausa'); ver('cualquiera la pausa para todos', await hasta(async () => (await Promise.all([ana, beto].map(suena))).every(r => !r.va), 4000));
  await ana.pulsa('pausa'); ver('y cualquiera la sigue', await hasta(async () => (await aLaVez([ana, beto])).va, 5000));
  const caro = await abre('caro'); ver('quien llega a mitad la oye por donde va', await hasta(async () => (x = await aLaVez([ana, caro])).va && x.dif < 0.5 && x.titulos === 1, 12000), `${(x.entre * 1000).toFixed(0)} ms de diferencia`);
  await ana.di(`(() => { const m = __sala.musica; m.poner({ tipo: 'audius', ref: 'corta', titulo: 'Canción corta', artista: 'A', dura: 6 }); m.poner({ tipo: 'audius', ref: 'larga', titulo: 'La última', artista: 'A', dura: 40 }); })()`);
  await beto.pulsa('otra'); await hasta(async () => (await suena(caro)).titulo === 'Canción corta', 4000); await espera(6000);
  ver('al acabar una, todos pasan a la siguiente a la vez', await hasta(async () => (x = await aLaVez([ana, beto, caro])).va && x.titulos === 1 && x.r[0].titulo === 'La última' && x.dif < 0.5, 5000) && x.entre < 0.08, `${(x.entre * 1000).toFixed(0)} ms entre los tres`);
  await beto.di(`document.querySelector('[name=para][value=mi]').click()`); await beto.di(`__sala.musica.poner({ tipo: 'audius', ref: 'corta', titulo: 'Solo mía', artista: 'A', dura: 6 })`); await espera(1500);
  ver('se puede escuchar otra cosa a solas sin cambiársela a nadie', (await suena(beto)).titulo === 'Solo mía' && (await suena(ana)).titulo === 'La última'); await beto.di(`document.querySelector('[name=para][value=sala]').click()`);

  await ana.di(`__sala.musica.ponerArchivos([new File([Uint8Array.from(atob(${JSON.stringify(wav.corta.subarray(0, 44 + HZ * 2 * 5).toString('base64').slice(0, 640000))}), c => c.charCodeAt(0))], 'Mi grupo - Mi canción.wav', { type: 'audio/wav' })])`);
  await hasta(async () => (await suena(ana)).cola === 4, 4000); await ana.di(`__sala.musica.saltar(__sala.musica.e.cola.at(-1).id)`);
  ver('una canción propia también la oyen los demás', await hasta(async () => (x = await suena(beto)).titulo === 'Mi canción' && x.va, 9000));
  await ana.di(`(async () => { const l = __sala.listas, q = l.crear(), c = __sala.musica.e.cola.at(-1); await l.meter(q.id, c, __sala.musica.archivoDe(c.ref)); await l.meter(q.id, { tipo: 'audius', ref: 'larga', titulo: 'Canción larga', artista: 'A', dura: 40 }); await l.meter(q.id, { tipo: 'youtube', ref: 'video1abcde', titulo: 'De YouTube', artista: 'C', dura: 0 }); await l.meter(q.id, { tipo: 'youtube', ref: 'video2abcde', titulo: 'Otra de YouTube', artista: 'C', dura: 0 }); l.llamar(q.id, 'Para jugar'); l.crear(); })()`); await espera(400);
  ver('las listas las guarda el programa', suyo.ana.listas?.length === 2 && suyo.ana.listas[0].nombre === 'Para jugar' && suyo.ana.listas[0].canciones.length === 4 && suyo.ana.listas[1].nombre === 'Lista 1');
  await ana.ir(`http://127.0.0.1:${P}/ana/`); await hasta(() => ana.di(`[...__sala.red.gente.values()].every(p => p.charla?.readyState === 'open')`)); await ana.pulsa('ver-musica');
  await boton(ana, '.lista', 'Reproducir aquí (2)');
  ver('al volver siguen ahí, y se reproducen para toda la sala', await hasta(async () => (x = await aLaVez([ana, beto, caro])).va && x.titulos === 1 && x.r[1].titulo === 'Mi canción', 12000), `${x.r[1].cola} canciones en cola`);
  await boton(ana, '.lista', 'Abrir en YouTube (2)'); await espera(200);
  ver('las de YouTube se abren allí, todas de una vez', suyo.ana.dicho.findLast(m => m.t === 'abrir')?.url === 'https://www.youtube.com/watch_videos?video_ids=video1abcde%2Cvideo2abcde' && await ana.di(`document.getElementById('pista').textContent.includes('Compartir el sonido')`));
  await busca(ana, 'https://youtu.be/video1abcde?si=x'); ver('se puede pegar un enlace de YouTube', await hasta(() => ana.di(`document.getElementById('halladas').textContent.includes('Título de YouTube')`)));

  await caro.pulsa('compartir-sonido');
  ver('se ve qué programas están sonando', await hasta(() => caro.di(`[...document.querySelectorAll('#suenan button')].map(b => b.textContent).join() === 'Spotify,Brave'`)));
  await boton(caro, '#suenan', 'Spotify');
  const oye = q => q.di(`(async () => { const p = [...__sala.red.gente.values()].find(p => p.nombre === 'Caro'), c = __sala.caras.get(p), x = new AudioContext(), a = new AnalyserNode(x, { fftSize: 2048 }); new MediaStreamAudioSourceNode(x, { mediaStream: p.otro }).connect(a); await new Promise(r => setTimeout(r, 900)); const d = new Float32Array(2048); a.getFloatTimeDomainData(d); x.close(); return { nivel: 10 * Math.log10(d.reduce((e, v) => e + v * v, 0) / 2048 + 1e-12), mudo: c.otro.muted, para: c.otro.paused }; })()`);
  ver('el sonido de un programa lo oyen todos sin pedirlo', await hasta(async () => { const r = await oye(beto); return r.nivel > -30 && !r.mudo && !r.para; }, 9000), (await oye(ana)).nivel.toFixed(0) + ' dB'); ver('y se le ha pedido solo ese', suyo.caro.dicho.findLast(m => m.t === 'capta')?.pid === 41);
  await caro.di(`void (__sala.voz.rato = 200, __sala.voz.envia = false)`); await caro.pulsa('micro'); await espera(1500); ver('aunque quien lo comparte se silencie un buen rato', await hasta(async () => { const r = await oye(beto); return r.nivel > -30 && !r.mudo && !r.para; }, 4000)); await caro.pulsa('micro');
  await caro.pulsa('compartir-sonido'); ver('y se deja de oír al pararlo', await hasta(async () => (await oye(beto)).mudo, 4000) && suyo.caro.dicho.at(-1).pid === 0);
  for (const m of ['{"t":"musica"}', '{"t":"musica","e":{"v":1e99,"cola":[]}}', '{"t":"musica","e":{"v":99999,"cola":[null,{"id":"a","ref":"../x"},{"id":"b","tipo":"audius","ref":"javascript:1"},{"id":"c","tipo":"archivo","ref":"00000000-0000-4000-8000-000000000000","tam":1e12}],"i":-4,"t":"x"}}']) await beto.di(`[...__sala.red.gente.values()].find(p => p.nombre === 'Ana').charla.send(${JSON.stringify(m)})`);
  await espera(500); ver('no acepta canciones que no lo son', await ana.di(`__sala.musica.sala.cola.every(c => /^[\\w-]+$/.test(c.ref) && !(c.tam > 1e9))`));
  await ana.di(`(() => { const m = __sala.musica, id = crypto.randomUUID(); m.tengo(id, new File([new Uint8Array(3e6)], 'x')); m.poner({ tipo: 'archivo', ref: id, titulo: 'Miente', artista: '', dura: 30, tam: 1000, mime: 'audio/wav' }); m.saltar(m.e.cola.at(-1).id); })()`);
  ver('ni se traga una que pesa más de lo que dice', await hasta(() => beto.di(`[...__sala.charla.bajadas.values()].some(b => b.tam === 1000 && b.estado === 'error' && b.hecho <= 1000 && /más de lo/.test(b.fallo.message))`), 8000));

  const solo = await abre('beto', '#musica'); await busca(solo, 'algo'); await hasta(() => solo.di(`!!document.querySelector('#halladas button')`)); await boton(solo, '#halladas', 'Poner');
  ver('sin sala: solo música, sin micrófono', await hasta(async () => (await suena(solo)).va, 6000) && await solo.di(`!__sala.red && !__sala.voz && getComputedStyle(document.getElementById('escribir')).display === 'none'`));
  const f = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to|chat de/.test(x)).map(x => q.nombre + ': ' + x)); ver('sin errores en las páginas', f.length === 0, f.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
