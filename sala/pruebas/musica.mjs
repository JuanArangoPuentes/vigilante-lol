// La musica: lo que pone una persona lo oyen todos, a la vez y sin que nadie abra nada; y las listas se guardan. YouTube y Spotify
// son de mentira (mentira.mjs).
//   node musica.mjs <carpeta> <enlaces | propias | solo>
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { escribir, ventilador, HZ } from './sonidos.mjs';
import { REPRODUCTOR } from './mentira.mjs';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
const [dir, parte = 'enlaces'] = process.argv.slice(2), P = { enlaces: 8779, propias: 8780, solo: 8781 }[parte], CLAVE = 'la musica de prueba', API = 'https://www.youtube.com/iframe_api';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; return ok; };
const tono = (hz, seg) => { const x = new Float32Array(HZ * seg); for (let i = 0; i < x.length; i++) x[i] = 0.2 * Math.sin(2 * Math.PI * hz * i / HZ); return x; };
const NADA = join(dir, `nada-${parte}.wav`), CORTA = join(dir, `corta-${parte}.wav`); escribir(NADA, ventilador(96000, -70)); escribir(CORTA, tono(660, 6)); const PROPIA = readFileSync(CORTA).toString('base64');
const s = await arrancar(P), gente = [], suyo = {};
const abre = async (q, fin = '') => { const p = await Participante.abrir(q + parte, dir, NADA, `http://127.0.0.1:${P}/${q}/${fin}`, [], p => p.responde(API, () => ({ tipo: 'text/javascript', cuerpo: Buffer.from(REPRODUCTOR) }))); gente.push(p); return p; };
/** Lo que se esta oyendo de verdad: se le pregunta al reproductor, no a la pagina. */
const suena = q => q.di(`(m => { const y = document.querySelector('#video iframe')?.contentWindow?.__yt, c = m.ahora, a = m.audio, yt = c?.tipo === 'youtube'; return { titulo: c?.titulo, va: yt ? y?.estado === 1 && !y.quieto && y.ref === c.ref : !a.paused && a.readyState > 2, t: yt ? y?.getCurrentTime() : a.currentTime, debe: m.donde(m.e), cola: m.e.cola.length, i: m.e.i, ya: (performance.timeOrigin + performance.now()) / 1000 }; })(__sala.musica)`);
const aLaVez = async (...l) => { const r = await Promise.all(l.map(suena)), en = r.map(x => x.t - x.ya); return { r, entre: Math.max(...en) - Math.min(...en), va: r.every(x => x.va), titulos: new Set(r.map(x => x.titulo)).size, titulo: r[0].titulo }; };
const juntos = async (l, titulo, ms = 9000, desde = 0) => { let x; const t = Date.now(), ok = await hasta(async () => (x = await aLaVez(...l)).va && x.titulos === 1 && (!titulo || x.titulo === titulo) && x.r.every(y => y.t >= desde) && x.entre < 0.1, ms); return { ok, dato: `${(x.entre * 1000).toFixed(0)} ms entre ellos, a los ${((Date.now() - t) / 1000).toFixed(1)} s${ok ? '' : ' ' + JSON.stringify(x.r)}` }; };
const boton = (q, donde, texto) => q.di(`(b => { if (!b) throw new Error('no hay botón «' + ${JSON.stringify(texto)} + '»: ' + [...document.querySelectorAll(${JSON.stringify(donde + ' button')})].map(b => b.textContent).join(', ')); b.click(); })([...document.querySelectorAll(${JSON.stringify(donde + ' button')})].find(b => b.textContent === ${JSON.stringify(texto)}))`);
const pega = (q, t) => q.di(`(e => { const d = new DataTransfer(); d.setData('text', ${JSON.stringify(t)}); if (e.dispatchEvent(new ClipboardEvent('paste', { clipboardData: d, bubbles: true, cancelable: true }))) e.value += ${JSON.stringify(t)}; })(document.getElementById('que'))`);
const busca = (q, t) => q.di(`(() => { document.getElementById('que').value = ${JSON.stringify(t)}; document.getElementById('buscar').requestSubmit(); })()`);
const pista = q => q.di(`document.getElementById('pista').textContent`), buscadas = q => suyo[q].pedidas.filter(a => /search/.test(a)).length;
async function enlaces() {
  const [ana, beto] = await Promise.all([abre('ana'), abre('beto')]); let x;
  await hasta(() => ana.di(`[...__sala.red.gente.values()][0]?.charla?.readyState === 'open'`));

  // -------------------------------------------------------------- pegar un enlace y que suene
  await ana.pulsa('ver-musica'); await pega(ana, 'https://www.youtube.com/watch?v=larga000001&list=RDlarga000001');
  x = await juntos([ana, beto], 'Canción <b>larga</b>'); ver('con pegar un enlace de YouTube suena para todos, a la vez', x.ok, x.dato);
  ver('sin tocar nada más, y sin ejecutar lo que traiga el nombre', await ana.di(`document.getElementById('que').value === '' && document.getElementById('cancion').textContent === 'Canción <b>larga</b> — Artista'`) && (await pista(ana)).startsWith('Suena «Canción <b>larga</b>».') && !suyo.ana.dicho.some(m => m.t === 'abrir'));
  ver('desde el principio para los dos', (x = await suena(ana)).t < 9 && Math.abs(x.t - x.debe) < 0.1, `${x.t.toFixed(2)} y toca ${x.debe.toFixed(2)}`); await ana.foto(join(dir, 'sala-musica.png'));
  await beto.pulsa('pausa'); ver('cualquiera la pausa para todos', await hasta(async () => (await Promise.all([ana, beto].map(suena))).every(r => !r.va), 4000));
  const paro = (await suena(ana)).t; await espera(800); await ana.pulsa('pausa'); x = await juntos([ana, beto], '', 5000); ver('y cualquiera la sigue por donde iba', x.ok && (await suena(beto)).t - paro < 6, x.dato);
  ver('la barra sale en cuanto se sabe lo que dura', await hasta(() => beto.di(`(d => !d.hidden && d.max === '40')(document.getElementById('donde'))`), 3000));
  await beto.di(`(d => { d.value = 20; d.dispatchEvent(new Event('input')); d.dispatchEvent(new Event('change')); })(document.getElementById('donde'))`); x = await juntos([ana, beto], '', 5000, 20); ver('al saltar uno, saltan todos', x.ok, x.dato);
  const caro = await abre('caro'); x = await juntos([ana, beto, caro], 'Canción <b>larga</b>', 12000); ver('quien llega a mitad la oye por donde va', x.ok, x.dato);
  await caro.di(`(t => { t.value = '/m canción corta'; document.getElementById('escribir').requestSubmit(); })(document.getElementById('texto'))`);
  ver('desde el chat, con /m, se pone lo primero que sale', await hasta(async () => (await suena(ana)).cola === 2) && (await pista(caro)).startsWith('Añadida «Canción corta»'));
  await busca(beto, 'gato montés'); ver('por su nombre salen canciones y vídeos', await hasta(() => beto.di(`[...document.querySelectorAll('#halladas h3')].map(e => e.textContent).join() === 'Canciones,Vídeos'`)));
  await busca(beto, 'la última'); await hasta(() => beto.di(`document.querySelector('#halladas .titulo')?.textContent === 'La última'`)); await boton(beto, '#halladas', 'Poner');
  await hasta(async () => (await suena(caro)).cola === 3, 3000); await beto.pulsa('otra'); x = await juntos([ana, beto, caro], 'Canción corta', 6000); await espera(4500);
  x = await juntos([ana, beto, caro], 'La última', 8000); ver('al acabar una, todos pasan a la siguiente a la vez', x.ok, x.dato); ver('sin perderse el principio', (await suena(ana)).t < 6, (await suena(ana)).t.toFixed(1) + ' s');

  // -------------------------------------------------------------- listas y enlaces de Spotify
  const antes = { ana: buscadas('ana'), beto: buscadas('beto'), caro: buscadas('caro') };
  await pega(ana, 'Oigan esto https://open.spotify.com/playlist/' + 'Lista'.padEnd(22, '0') + '?si=1'); ver('una lista de Spotify entra entera', await hasta(async () => (await suena(beto)).cola === 6, 5000) && /^Añadidas 3 canciones de «Lista & ejemplo»/.test(await pista(ana)));
  await ana.di(`__sala.musica.saltar(__sala.musica.e.cola[3].id)`); x = await juntos([ana, beto, caro], 'Gato montés', 12000); ver('suenan desde YouTube, y la que no está allí se salta', x.ok, x.dato); ver('y se dice', /Esta no existe en ninguna parte.*no está en youtube/i.test(await pista(ana)), await pista(ana));
  ver('las busca solo quien las puso, y solo las que van a sonar', buscadas('ana') > antes.ana && buscadas('beto') === antes.beto && buscadas('caro') === antes.caro, `${buscadas('ana') - antes.ana} búsquedas`);
  await pega(beto, 'https://www.youtube.com/playlist?list=PLcien'); ver('una lista de YouTube de más de doscientas, también', await hasta(async () => (await suena(caro)).cola === 236, 8000) && /^Añadidas 230 canciones de «Para jugar <i>rápido<\/i>». Las otras 3 ya no se pueden ver/.test(await pista(beto)), await pista(beto));
  ver('todos tienen la misma cola', new Set(await Promise.all([ana, beto, caro].map(q => q.di(`__sala.musica.e.cola.map(c => c.id + c.ref).join()`)))).size === 1 && await caro.di(`document.querySelectorAll('#cola .cancion').length`) === 40);
  await Promise.all([ana.di(`__sala.musica.poner({ tipo: 'youtube', ref: 'sola0000001', titulo: 'De Ana', artista: '', dura: 40 })`), beto.di(`__sala.musica.poner({ tipo: 'youtube', ref: 'larga000001', titulo: 'De Beto', artista: '', dura: 40 })`)]);
  ver('si dos ponen algo a la vez, no se pierde nada', await hasta(async () => { const l = await Promise.all([ana, beto, caro].map(q => q.di(`__sala.musica.e.cola.slice(-2).map(c => c.titulo).sort().join()`))); return l.every(t => t === 'De Ana,De Beto'); }, 5000));
  await boton(beto, '#pista', 'Guardar como lista'); await espera(200); ver('la lista del enlace se guarda con un botón', suyo.beto.listas?.length === 1 && suyo.beto.listas[0].canciones.length === 230 && suyo.beto.listas[0].nombre === 'Para jugar <i>rápido</i>');
  await caro.di(`document.getElementById('repetir').click()`); await caro.di(`document.getElementById('vaciar').click()`); ver('se puede repetir y vaciar', await hasta(async () => ana.di(`__sala.musica.e.rep === 1 && __sala.musica.e.cola.length === __sala.musica.e.i + 1 && document.getElementById('repetir').textContent === 'Se repiten todas'`), 4000)); await caro.di(`__sala.musica.repetir(0)`);

  // -------------------------------------------------------------- lo que no se deja poner
  await pega(caro, 'https://youtu.be/anuncio0001'); await hasta(async () => (await suena(ana)).titulo === 'Con anuncio' || (await ana.di(`__sala.musica.e.cola.at(-1).titulo`)) === 'Con anuncio', 4000); await caro.di(`__sala.musica.saltar(__sala.musica.e.cola.at(-1).id)`);
  x = await juntos([ana, beto, caro], 'Con anuncio', 9000); ver('tras un anuncio se alcanza a los demás', x.ok, x.dato);
  await ana.di(`(m => { m.poner({ tipo: 'youtube', ref: 'duena000001', titulo: 'Con dueño', artista: 'Los Ejemplos', dura: 30 }); m.saltar(m.e.cola.at(-1).id); })(__sala.musica)`);
  x = await juntos([ana, beto, caro], 'Con dueño', 9000); ver('si el dueño del vídeo no lo permite, suena otra versión para todos', x.ok && await caro.di(`__sala.musica.ahora.ref`) === 'duena000002', x.dato);

}
async function propias() {
  const [ana, beto, caro] = await Promise.all([abre('ana'), abre('beto'), abre('caro')]); let x;
  await hasta(() => ana.di(`(l => l.length === 2 && l.every(p => p.charla?.readyState === 'open'))([...__sala.red.gente.values()])`)); await ana.di(`__sala.musica.poner({ tipo: 'youtube', ref: 'larga000001', titulo: 'La de todos', artista: 'A', dura: 40 })`); await juntos([ana, beto, caro], 'La de todos');
  // -------------------------------------------------------------- a solas, y canciones propias
  await beto.di(`document.querySelector('[name=para][value=mi]').click()`); await pega(beto, 'https://youtu.be/sola0000001');
  ver('se puede escuchar otra cosa a solas sin cambiársela a nadie', await hasta(async () => (await suena(beto)).va && (await suena(beto)).titulo === 'Solo mía', 5000) && (await suena(ana)).titulo === 'La de todos'); await beto.di(`document.querySelector('[name=para][value=sala]').click()`); x = await juntos([ana, beto], 'La de todos', 6000); ver('y al volver se sigue con los demás', x.ok, x.dato);
  await ana.di(`__sala.musica.ponerArchivos([new File([Uint8Array.from(atob(${JSON.stringify(PROPIA)}), c => c.charCodeAt(0))], 'Mi grupo - Mi canción.wav', { type: 'audio/wav' })])`); await hasta(() => ana.di(`__sala.musica.e.cola.at(-1).titulo === 'Mi canción'`), 4000); await ana.di(`__sala.musica.saltar(__sala.musica.e.cola.at(-1).id)`);
  ver('una canción propia también la oyen los demás', await hasta(async () => (x = await suena(caro)).titulo === 'Mi canción' && x.va, 9000));
  await ana.di(`(async () => { const l = __sala.listas, q = l.crear(), c = __sala.musica.e.cola.at(-1); await l.meter(q.id, c, __sala.musica.archivoDe(c.ref)); await l.meter(q.id, { tipo: 'youtube', ref: 'larga000001', titulo: 'Canción larga', artista: 'A', dura: 40 }); await l.meter(q.id, { tipo: 'youtube', ref: '', sp: 'x'.repeat(22), titulo: 'Gato montés', artista: 'Los Ejemplos', dura: 181 }); l.llamar(q.id, 'Mis favoritas'); l.crear(); })()`); await espera(400);
  ver('las listas las guarda el programa', suyo.ana.listas?.length === 2 && suyo.ana.listas[0].nombre === 'Mis favoritas' && suyo.ana.listas[0].canciones.length === 3 && suyo.ana.listas[0].canciones[2].sp && suyo.ana.listas[1].nombre === 'Lista 1');
  await ana.ir(`http://127.0.0.1:${P}/ana/`); await hasta(() => ana.di(`[...__sala.red.gente.values()].length === 2 && [...__sala.red.gente.values()].every(p => p.charla?.readyState === 'open')`)); await ana.pulsa('ver-musica'); await ana.di(`document.querySelector('.lista summary').click()`); await espera(100); await boton(ana, '.lista', 'Reproducir');
  ver('al volver siguen ahí, y se reproducen para toda la sala', await hasta(async () => (x = await aLaVez(ana, beto, caro)).va && x.titulos === 1 && x.titulo === 'Mi canción', 12000), `${x.r[1].cola} canciones en cola`);
  await ana.sal(); await ana.cerrar(); x = await juntos([beto, caro], 'Canción larga', 12000); ver('si quien la puso se va, sigue sonando', x.ok, x.dato);
  await beto.di(`__sala.musica.siguiente()`); x = await juntos([beto, caro], 'Gato montés', 20000); ver('y las que faltaban por buscar las busca otro', x.ok, x.dato);

  // -------------------------------------------------------------- lo que ya se oia al entrar
  const nada = () => beto.di(`(m => { m.vaciar(); m.quitar(m.ahora?.id); })(__sala.musica)`), sigue = t => beto.di(`__sala.musica.seguir({ cola: [{ id: crypto.randomUUID(), tipo: 'youtube', ref: 'larga000001', titulo: 'La de antes', artista: '', dura: 40, de: __sala.musica.yo.codigo, puso: 'Beto' }], i: 0, t: ${t}, suena: true, rep: 0 })`), ofrece = () => beto.di(`!document.getElementById('a-todos').hidden`);
  await nada(); await hasta(async () => !(await suena(caro)).titulo, 4000); ver('sin nada puesto no se ofrece ponerlo para todos', !await ofrece()); await sigue(10); ver('lo que se oía a solas sigue al entrar, sin que lo oigan los demás', await hasta(async () => (x = await suena(beto)).va && x.titulo === 'La de antes' && x.t >= 10, 8000) && !(await suena(caro)).titulo && await ofrece() && await beto.di(`document.querySelector('[name=para][value=sala]').checked`));
  await beto.pulsa('a-todos'); x = await juntos([beto, caro], 'La de antes', 12000, 10); ver('y con un botón la oye toda la sala, por donde iba', x.ok && !await ofrece() && /oyen todos/.test(await pista(beto)), x.dato);
  await nada(); await hasta(async () => !(await suena(caro)).titulo, 4000); await sigue(5); await hasta(async () => (await suena(beto)).va, 6000); await pega(caro, 'https://youtu.be/sola0000001'); x = await juntos([beto, caro], 'Solo mía', 12000); ver('si en la sala ponen otra cosa, se oye la de la sala', x.ok && /En la sala hay música/.test(await pista(beto)), x.dato);
  await nada(); await hasta(async () => !(await suena(caro)).titulo, 4000); await sigue(5); await hasta(async () => (await suena(beto)).va, 6000); await pega(beto, 'https://youtu.be/sola0000001'); x = await juntos([beto, caro], 'Solo mía', 12000); ver('y lo que se añade es para todos', x.ok && await pista(beto) === 'Suena «Solo mía».', x.dato);
  await sigue(5); await hasta(async () => (await suena(beto)).va, 6000); await beto.pulsa('a-todos'); ver('si ya hay algo puesto, la de antes va detrás', await hasta(async () => (x = await suena(caro)).cola === 2 && x.titulo === 'Solo mía', 4000) && /detrás/.test(await pista(beto)), await pista(beto)); await nada();

  // -------------------------------------------------------------- el sonido de un programa
  await caro.pulsa('compartir-sonido');
  ver('se ve qué programas están sonando', await hasta(() => caro.di(`[...document.querySelectorAll('#suenan button')].map(b => b.textContent).join() === 'Spotify,Brave'`)));
  await boton(caro, '#suenan', 'Spotify');
  const oye = q => q.di(`(async () => { const p = [...__sala.red.gente.values()].find(p => p.nombre === 'Caro'), c = __sala.caras.get(p), x = new AudioContext(), a = new AnalyserNode(x, { fftSize: 2048 }); new MediaStreamAudioSourceNode(x, { mediaStream: p.otro }).connect(a); await new Promise(r => setTimeout(r, 900)); const d = new Float32Array(2048); a.getFloatTimeDomainData(d); x.close(); return { nivel: 10 * Math.log10(d.reduce((e, v) => e + v * v, 0) / 2048 + 1e-12), mudo: c.otro.muted, para: c.otro.paused }; })()`);
  ver('el sonido de un programa lo oyen todos sin pedirlo', await hasta(async () => { const r = await oye(beto); return r.nivel > -30 && !r.mudo && !r.para; }, 9000)); ver('y se le ha pedido solo ese', suyo.caro.dicho.findLast(m => m.t === 'capta')?.pid === 41);
  await caro.di(`void (__sala.voz.rato = 200, __sala.voz.envia = false)`); await caro.pulsa('micro'); await espera(1500); ver('aunque quien lo comparte se silencie un buen rato', await hasta(async () => { const r = await oye(beto); return r.nivel > -30 && !r.mudo && !r.para; }, 4000)); await caro.pulsa('micro');
  await caro.pulsa('compartir-sonido'); ver('y se deja de oír al pararlo', await hasta(async () => (await oye(beto)).mudo, 4000) && suyo.caro.dicho.at(-1).pid === 0);

  // -------------------------------------------------------------- mensajes raros
  const manda = m => caro.di(`[...__sala.red.gente.values()][0].charla.send(${JSON.stringify(typeof m === 'string' ? m : JSON.stringify(m))})`), era = await beto.di(`JSON.stringify([__sala.musica.sala.cv, __sala.musica.sala.v])`);
  for (const m of ['{"t":"musica"}', { t: 'musica', e: { v: 1e99, cv: 'x' } }, { t: 'cola', cv: 'mala', de: '', k: 0, n: 1e9, c: [] }, { t: 'cola', cv: 'mala', de: '', k: 0, n: 1, c: 'x' }, { t: 'cola', cv: 'mala', de: '', k: 0, n: 1, c: [null, { id: 'a', ref: '../x', titulo: 'x' }, { id: 'b', tipo: 'audius', ref: 'javascript:1', titulo: 'x' }, { id: 'c', tipo: 'archivo', ref: '0'.repeat(36), tam: 1e12, dura: 3 }, { id: 'd', tipo: 'youtube', ref: 'larga000001', titulo: '<img src=x onerror=alert(1)>', dura: 'x' }] }, { t: 'cancion', id: null }, { t: 'quecola' }, { t: 'hora', x: 'x', y: {} }]) await manda(m);
  await espera(400); ver('no acepta canciones que no lo son', await beto.di(`JSON.stringify([__sala.musica.sala.cv, __sala.musica.sala.v])`) === era && await beto.di(`(c => c?.length === 1 && c[0].titulo.startsWith('<img') && c[0].dura === 0)(__sala.musica.colas.get('mala'))`));
  await caro.di(`(() => { const m = __sala.musica, id = crypto.randomUUID(); m.tengo(id, new File([new Uint8Array(3e6)], 'x')); m.poner({ tipo: 'archivo', ref: id, titulo: 'Miente', artista: '', dura: 30, tam: 1000, mime: 'audio/wav' }); m.saltar(m.e.cola.at(-1).id); })()`);
  ver('ni se traga una que pesa más de lo que dice', await hasta(() => beto.di(`[...__sala.charla.bajadas.values()].some(b => b.tam === 1000 && b.estado === 'error' && b.hecho <= 1000 && /más de lo/.test(b.fallo.message))`), 8000));
}
async function solo() {
  const ana = await abre('ana', '#musica'), yt = que => ana.di(`(y => ${que})(document.querySelector('#video iframe')?.contentWindow?.__yt)`), va = (t, ms = 6000) => hasta(async () => { const r = await suena(ana); return r.va && r.titulo === t; }, ms); let x;
  ver('sin sala: solo música, sin micrófono', await ana.di(`!__sala.red && !__sala.voz && getComputedStyle(document.getElementById('escribir')).display === 'none' && document.getElementById('video').hidden`));
  await pega(ana, 'https://youtu.be/corta000001 https://youtu.be/larga000001'); ver('con pegar los enlaces basta, aunque sean varios', await va('Canción corta') && (await suena(ana)).cola === 2);
  ver('el vídeo se ve, y no más pequeño de lo que pide YouTube', await ana.di(`(r => r.width >= 200 && r.height >= 200)(document.querySelector('#video iframe').getBoundingClientRect())`)); ver('y el programa sabe que suena', suyo.ana.dicho.findLast(m => m.t === 'vive')?.que === 'musica');
  await ana.di(`(e => { e.value = 30; e.dispatchEvent(new Event('input')); })(document.getElementById('volumen-musica'))`); ver('con su volumen', await hasta(() => yt('y.vol === 30'), 2000)); ver('al acabar una sigue la otra', await va('Canción <b>larga</b>', 9000)); ver('sin volver a cargar el reproductor', (await yt('y.ordenes.join()')).endsWith('pon larga000001'));
  await espera(1300); await yt('y.pauseVideo()'); ver('parada desde el propio vídeo, se queda parada', await hasta(() => ana.di(`!__sala.musica.e.suena && document.getElementById('pausa').textContent === 'Seguir'`), 3000)); await ana.pulsa('pausa'); ver('y se sigue desde la ventana', await va('Canción <b>larga</b>', 2000));
  const barra = n => ana.di(`(d => { d.value = ${n}; d.dispatchEvent(new Event('input')); d.dispatchEvent(new Event('change')); })(document.getElementById('donde'))`), por = n => hasta(async () => (r => r.va && r.t >= n && r.t < n + 2.5)(await suena(ana)), 3000);
  await barra(25); ver('la barra lleva a donde se suelte', await por(25)); await ana.pulsa('pausa'); await barra(12); await espera(300); await ana.pulsa('pausa'); ver('también en pausa', await por(12)); await barra(0); await por(0);
  await espera(300); await ana.pulsa('anterior'); ver('«Anterior», recién empezada, vuelve a la de antes', await va('Canción corta', 3000)); await ana.di(`__sala.musica.repetir(2)`); await espera(6500); ver('repetir una la repite', await va('Canción corta', 3000) && (await suena(ana)).i === 0); await ana.di(`__sala.musica.repetir(0)`); await ana.pulsa('otra'); await va('Canción <b>larga</b>', 3000);
  await ana.di(`(m => { m.pausar(true); m.tele.orden = -1e9; })(__sala.musica)`); ver('tras un buen rato en pausa el reproductor se quita', await hasta(() => ana.di(`!document.querySelector('#video iframe') && document.getElementById('video').hidden`), 3000)); const iba = await ana.di(`__sala.musica.e.t`); await ana.pulsa('pausa'); ver('y al seguir vuelve por donde iba', await va('Canción <b>larga</b>', 5000) && Math.abs((await suena(ana)).t - iba) < 3, `${iba.toFixed(1)} s`);
  await pega(ana, 'https://youtu.be/directo0001'); await hasta(async () => (await suena(ana)).cola === 3, 3000); await ana.pulsa('otra'); await va('Radio en directo'); await espera(1300); ver('una emisión en directo no tiene final ni barra', await ana.di(`document.getElementById('tiempo').textContent === 'En directo' && document.getElementById('donde').hidden`) && await va('Radio en directo'));
  await ana.di(`(m => { m.tele.constructor.paciencia = { anuncio: 2, carga: 2 }; m.poner([{ tipo: 'youtube', ref: 'traba000001', titulo: 'Se atasca', artista: '', dura: 30 }, { tipo: 'youtube', ref: 'sola0000001', titulo: 'Tras el atasco', artista: '', dura: 40 }]); m.siguiente(); })(__sala.musica)`); ver('si una no carga se prueba otra vez y, si no hay manera, se pasa a la siguiente', await va('Tras el atasco', 20_000) && await ana.di(`__sala.musica.malas.size === 1`));
  await ana.di(`__sala.musica.tele.constructor.paciencia = { anuncio: 45, carga: 12 }`);

  // -------------------------------------------------------------- cuando no contestan
  s.fuera.frena = true; s.youtube.clave = ''; const pedidas = buscadas('ana'); await ana.di(`__sala.musica.ponerLista([{ tipo: 'youtube', ref: '', sp: 'a'.repeat(22), titulo: 'Perro andaluz', artista: 'Los Ejemplos', dura: 200 }, { tipo: 'youtube', ref: '', sp: 'b'.repeat(22), titulo: 'Gato montés', artista: 'Los Ejemplos', dura: 181 }, { tipo: 'youtube', ref: 'larga000001', titulo: 'La que sí', artista: '', dura: 40 }])`);
  ver('si YouTube no contesta a las búsquedas pasa delante la que ya se sabe cuál es', await va('La que sí', 5000) && (await suena(ana)).cola === 3); ver('y se dice', /YouTube no contesta a más búsquedas.*dentro de unos 5 minutos/.test(await pista(ana)), await pista(ana));
  await busca(ana, 'algo'); await espera(400); ver('sin insistirle', buscadas('ana') - pedidas <= 2 && /no contesta a más búsquedas/.test(await pista(ana)), `${buscadas('ana') - pedidas} búsquedas`);
  s.youtube.clave = 'de mentira'; await ana.di(`(m => { m.espera = 0; m.siguiente(); })(__sala.musica)`); ver('y con la búsqueda oficial de reserva se encuentran igual', await va('Perro andaluz', 5000) && await ana.di(`__sala.musica.ahora.ref`) === 'video1abcde'); s.fuera.frena = false;
  s.fuera.caido = true; await pega(ana, 'https://youtu.be/ultima00001'); ver('sin conexión se dice', await hasta(async () => /No se ha podido llegar a YouTube/.test(await pista(ana)), 3000)); s.fuera.caido = false; await pega(ana, 'https://ejemplo.com/x'); ver('y un enlace que no es de música, también', await hasta(async () => /no lleva a ninguna canción/.test(await pista(ana)), 3000));
  await ana.di(`(m => { m.tele.quita(); m.puesta = ''; })(__sala.musica)`); await ana.di(`__sala.musica.vaciar()`); await ana.di(`__sala.musica.quitar(__sala.musica.ahora.id)`); ver('sin nada que poner, el reproductor se quita', await hasta(() => ana.di(`!document.querySelector('#video iframe') && document.getElementById('sonando').hidden`), 3000) && await hasta(async () => suyo.ana.dicho.findLast(m => m.t === 'vive')?.que === '', 3000));
}
try {
  for (const q of ['ana', 'beto', 'caro']) suyo[q] = await s.usuario(q, q[0].toUpperCase() + q.slice(1), CLAVE);
  await { enlaces, propias, solo }[parte]();
  const f = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to|chat de/.test(x)).map(x => q.nombre + ': ' + x)); ver('sin errores en las páginas', f.length === 0, f.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
