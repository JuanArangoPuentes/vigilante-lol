// El chat: mensajes, imagenes y un archivo grande que se corta a mitad, se frena durante una partida y llega entero.
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { escribir, ventilador } from './sonidos.mjs';
import { join } from 'node:path';
const dir = process.argv[2], P = 8777, MEGAS = 160, CLAVE = 'el chat de prueba';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
escribir(join(dir, 'nada.wav'), ventilador(48000 * 2, -70));
const s = await arrancar(P), gente = [];
const abre = (q, nombre) => Participante.abrir(q, dir, join(dir, 'nada.wav'), `http://127.0.0.1:${P}/${q}/`).then(p => (gente.push(p), p));
const charlan = (q, n) => hasta(() => q.di(`__sala.red.gente.size === ${n} && [...__sala.red.gente.values()].every(p => p.charla?.readyState === 'open')`));
const lee = q => q.di(`[...document.querySelectorAll('#mensajes .dicho')].map(x => x.textContent)`);
const escribe = (q, t) => q.di(`(() => { const t = document.getElementById('texto'); t.value = ${JSON.stringify(t)}; t.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true })); })()`);
// Donde se guarda: en vez de preguntar a la persona, un archivo de la carpeta privada del navegador.
const DISCO = `window.showSaveFilePicker = async o => { globalThis.__guardo = o.suggestedName; const d = await navigator.storage.getDirectory(); return globalThis.__h = await d.getFileHandle('prueba.bin', { create: true }); }`;
const huella = `(async f => { const b = new Uint8Array(await crypto.subtle.digest('SHA-256', await f.arrayBuffer())); return f.size + ':' + Array.from(b.slice(0, 8), x => x.toString(16)).join(''); })`;
const bajada = q => q.di(`(b => b && { estado: b.estado, hecho: b.hecho, ritmo: b.ritmo, texto: document.querySelector('.archivo .como')?.textContent })([...__sala.charla.bajadas.values()].at(-1))`);
try {
  await s.usuario('ana', 'Ana', CLAVE); await s.usuario('beto', 'Beto', CLAVE); await s.usuario('caro', 'Caro', CLAVE);
  const [ana, beto] = await Promise.all([abre('ana'), abre('beto')]);
  await charlan(ana, 1); await charlan(beto, 1); await beto.di(DISCO);
  await escribe(ana, 'Hola, panas <img src=x onerror=alert(1)>\ncon dos líneas y un enlace: https://ejemplo.com/a?b=1.');
  ver('un mensaje llega, y el código que lleve dentro no se ejecuta', await hasta(async () => (await lee(beto)).length === 1) && (await lee(beto))[0].includes('<img src=x') && await beto.di(`document.querySelectorAll('#mensajes img').length`) === 0);
  ver('los enlaces se pueden abrir', await beto.di(`document.querySelector('#mensajes a')?.href`) === 'https://ejemplo.com/a?b=1');
  await escribe(beto, 'Todo bien'); await hasta(async () => (await lee(ana)).length === 2);
  await beto.di(`[...__sala.red.gente.values()][0].charla.send(JSON.stringify({ t: 'm', m: { id: 'falso-1', de: ${JSON.stringify('0000-0000')}, nombre: 'Otro', hora: Date.now(), texto: 'suplanto' } }))`); await espera(300);
  ver('nadie escribe con el código de otro', await ana.di(`__sala.charla.lista.find(m => m.id === 'falso-1').de === [...__sala.red.gente.values()][0].codigo`));
  for (const x of ['null', '7', '{}', '{"t":"m"}', '{"t":"m","m":{"id":{}}}', '{"t":"tengo"}', '{"t":"tengo","ids":5}', 'no es json']) await beto.di(`[...__sala.red.gente.values()][0].charla.send(${JSON.stringify(x)})`);
  await escribe(beto, 'sigo aquí'); ver('aguanta mensajes estropeados', await hasta(async () => (await lee(ana)).at(-1) === 'sigo aquí'));

  await ana.di(`(async () => { const c = new OffscreenCanvas(640, 360), g = c.getContext('2d'); g.fillStyle = '#c33'; g.fillRect(0, 0, 640, 360); __sala.charla.ofrecer([new File([await c.convertToBlob()], 'captura.png', { type: 'image/png' })]); })()`);
  ver('una imagen se ve sola', await hasta(() => beto.di(`(i => i?.naturalWidth === 640)(document.querySelector('#mensajes .foto'))`)));
  const caro = await abre('caro'); await charlan(caro, 2); await caro.di(DISCO);
  ver('quien llega después ve lo que se había hablado, en orden', await hasta(async () => (await lee(caro)).length === 4) && (await lee(caro)).join('|') === (await lee(ana)).join('|'));
  ver('y también la imagen', await hasta(() => caro.di(`!!document.querySelector('#mensajes .foto')`)));

  const era = await ana.di(`(async () => { const p = []; for (let i = 0; i < ${MEGAS / 4}; i++) { const b = new Uint8Array(4 << 20); for (let k = 0; k < b.length; k += 65536) crypto.getRandomValues(b.subarray(k, k + 65536)); p.push(new Blob([b])); } const f = globalThis.__f = new File(p, '..\\\\juego: "parte" 1?.rar', { type: 'application/x-rar' }); __sala.charla.ofrecer([f]); return ${huella}(f); })()`);
  ver('un archivo grande se ofrece, pero no se envía a nadie hasta que lo pide', await hasta(() => beto.di(`document.querySelector('.archivo button')?.textContent === 'Descargar'`)) && await ana.di(`__sala.charla.subidas.size`) === 0);
  await beto.di(`document.querySelector('.archivo button').click()`); const t0 = Date.now();
  await hasta(async () => (await bajada(beto))?.hecho > 30 << 20);
  const a = await bajada(beto); ver('dice por dónde va y cuánto falta', /MB de 160 MB · .*\/s · faltan \d+ s/.test(a.texto), a.texto);
  ver('quien lo envía también lo ve', /^Beto: .* de 160 MB/m.test(await ana.di(`document.querySelector('.archivo .como').textContent`)));
  await beto.foto(join(dir, 'sala-chat.png'));
  await ana.di(`[...__sala.red.gente.values()].find(p => p.nombre === 'Beto').pc.close()`);
  ver('si se corta la conexión, se queda en pausa', await hasta(async () => (await bajada(beto)).estado === 'espera', 20000), (await bajada(beto)).texto);
  const cortado = (await bajada(beto)).hecho;
  ver('y sigue sola desde donde iba', await hasta(async () => (await bajada(beto)).hecho > cortado, 25000), 'se cortó con ' + (cortado / 1048576).toFixed(0) + ' MB');
  s.programa('beto', { t: 'juego', si: true }); await espera(3500); const j = await bajada(beto); await espera(3000); const v = ((await bajada(beto)).hecho - j.hecho) / 3 / 1048576;
  ver('con una partida en marcha, el archivo se aparta', v < 1.8 || (await bajada(beto)).estado === 'hecho', v.toFixed(1) + ' MB/s');
  s.programa('beto', { t: 'juego', si: false });
  ver('llega entero', await hasta(async () => (await bajada(beto)).estado === 'hecho', 45000) && await beto.di(`(async () => ${huella}(await __h.getFile()))()`) === era, ((Date.now() - t0) / 1000).toFixed(0) + ' s en total');
  ver('con un nombre que Windows admite', await beto.di('__guardo') === '_juego_ _parte_ 1_.rar', await beto.di('__guardo'));

  await caro.di(`document.querySelector('.archivo button').click()`); await hasta(async () => (await bajada(caro))?.hecho > 5 << 20);
  await ana.pulsa('salir'); ver('si quien lo envía se va, queda en pausa y se dice', await hasta(async () => /en pausa hasta que vuelva Ana/.test((await bajada(caro)).texto), 20000), (await bajada(caro)).texto);
  await ana.pulsa('volver'); ver('y si vuelve sin él, se avisa de que ya no está', await hasta(async () => /ya no está disponible/.test((await bajada(caro)).texto), 20000));
  ver('el chat se recuerda al volver', await hasta(async () => (await lee(ana)).length === 4));
  const f = gente.flatMap(q => q.fallos.filter(x => !/chat de|WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x));
  ver('sin errores en las páginas', f.length === 0, f.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
