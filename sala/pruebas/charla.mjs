// El chat, en dos partes que no dependen una de otra: los mensajes y las imagenes, y un archivo grande que se corta a mitad, se
// frena durante una partida y llega entero.
//   node charla.mjs <carpeta> mensajes|archivos
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { escribir, ventilador } from './sonidos.mjs';
import { join } from 'node:path';
import { falta } from '../pagina/charla.js';
const dir = process.argv[2], parte = process.argv[3], P = parte === 'archivos' ? 8785 : 8777, MEGAS = 160, CLAVE = 'el chat de prueba';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
const NADA = join(dir, `nada-${parte}.wav`); escribir(NADA, ventilador(48000 * 2, -70));
const s = await arrancar(P), gente = [];
const abre = (q, nombre) => Participante.abrir(q, dir, NADA, `http://127.0.0.1:${P}/${q}/`).then(p => (gente.push(p), p));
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
 if (parte !== 'archivos') {
  await escribe(ana, 'Hola, panas <img src=x onerror=alert(1)>\ncon dos líneas y un enlace: https://ejemplo.com/a?b=1.');
  ver('un mensaje llega, y el código que lleve dentro no se ejecuta', await hasta(async () => (await lee(beto)).length === 1) && (await lee(beto))[0].includes('<img src=x') && await beto.di(`document.querySelectorAll('#mensajes img').length`) === 0);
  ver('los enlaces se pueden abrir', await beto.di(`document.querySelector('#mensajes a')?.href`) === 'https://ejemplo.com/a?b=1');
  await escribe(beto, 'Todo bien'); await hasta(async () => (await lee(ana)).length === 2);
  for (const x of ['null', '7', '{}', '{"t":"m"}', '{"t":"m","m":{"id":{}}}', '{"t":"tengo"}', '{"t":"tengo","ids":5}', 'no es json']) await beto.di(`[...__sala.red.gente.values()][0].charla.send(${JSON.stringify(x)})`);
  await escribe(beto, 'sigo aquí'); ver('aguanta mensajes estropeados', await hasta(async () => (await lee(ana)).at(-1) === 'sigo aquí'));

  await ana.di(`(async () => { const c = new OffscreenCanvas(640, 360), g = c.getContext('2d'); g.fillStyle = '#c33'; g.fillRect(0, 0, 640, 360); __sala.charla.ofrecer([new File([await c.convertToBlob()], 'captura.png', { type: 'image/png' })]); })()`);
  ver('una imagen se ve sola', await hasta(() => beto.di(`(i => i?.naturalWidth === 640)(document.querySelector('#mensajes .foto'))`)));
  await ana.di(`(async () => { const c = new OffscreenCanvas(4000, 3000), g = c.getContext('2d'); for (let i = 0; i < 9000; i++) { g.fillStyle = 'hsl(' + i * 37 % 360 + ' 80% ' + (20 + i % 60) + '%)'; g.fillRect(i * 131 % 4000, i * 97 % 3000, 90, 70); } __sala.charla.ofrecer([new File([await c.convertToBlob()], 'enorme.png', { type: 'image/png' })]); })()`);
  ver('una enorme también, reducida', await hasta(() => beto.di(`(l => l.length === 2 && l[1].naturalWidth > 400 && l[1].naturalWidth <= 1600)([...document.querySelectorAll('#mensajes .foto')])`), 15000), await beto.di(`(i => i && i.naturalWidth + 'x' + i.naturalHeight + ', ' + Math.round(i.src.length / 1024) + ' KB')([...document.querySelectorAll('#mensajes .foto')][1])`));
  const caro = await abre('caro'); await charlan(caro, 2);
  ver('quien llega después ve lo que se había hablado, en orden', await hasta(async () => (await lee(caro)).length === 3) && (await lee(caro)).join('|') === (await lee(ana)).join('|'));
  ver('y también la imagen', await hasta(() => caro.di(`!!document.querySelector('#mensajes .foto')`)));

  await ana.pulsa('salir'); await ana.pulsa('volver');
  ver('el chat sigue ahí al volver', await hasta(async () => (await lee(ana)).length === 3));
  // Se corta justo al enviar, antes de saber que ha llegado. Se borra, y otro corte no lo puede traer de vuelta.
  const volvio = () => hasta(() => ana.di(`!!__sala.red?.unida && __sala.red.ws.readyState === 1`)); await volvio();
  await ana.di(`(() => { const w = WebSocket.prototype, era = w.send; globalThis.__van = []; w.send = function (x) { if (this === __sala.red?.ws) __van.push(x); return era.call(this, x); }; __sala.charla.decir('esto sobra'); __sala.red.ws.close(); })()`);
  await espera(300); await volvio(); await hasta(async () => (await lee(beto)).includes('esto sobra'));
  await ana.di(`__sala.charla.borrar(__sala.charla.lista.find(x => x.texto === 'esto sobra').id)`); await hasta(async () => !(await lee(beto)).includes('esto sobra'));
  await ana.di(`__van.length = 0, __sala.red.ws.close()`); await espera(300); await volvio(); await espera(700);
  ver('lo borrado no vuelve con el siguiente corte', !(await lee(beto)).includes('esto sobra') && await ana.di(`__sala.red.espera.size`) === 0);
  ver('al volver repite si está en silencio: pudo cambiar mientras entraba', /^hola,estado/.test(await ana.di(`__van.filter(x => x[0] === '{').map(x => JSON.parse(x).t).join()`)));
  await beto.di(`(b => { b.closest('li').querySelector('.borra').click(); })([...document.querySelectorAll('#mensajes .dicho')].find(d => d.textContent === 'sigo aquí'))`);
  ver('se puede borrar lo propio, y desaparece para todos', await hasta(async () => (await lee(caro)).length === 2 && (await lee(ana)).length === 2) && await beto.di(`[...document.querySelectorAll('#mensajes li')].filter(l => l.textContent.includes('Hola, panas')).every(l => !l.querySelector('.borra'))`));
  await Promise.all([ana, beto, caro].map(q => q.pulsa('salir'))); await espera(500);
  const otroPc = await abre('beto'); ver('con la cuenta en otro equipo, y sin nadie en la sala, está todo', await hasta(async () => (await lee(otroPc)).length === 2) && await hasta(() => otroPc.di(`document.querySelectorAll('#mensajes .foto').length === 2`)));
 } else {
  ver('dice bien cuánto falta', [0.2, 1, 45, 59.7, 61, 95, 3570, 3600, 3700, 7500].map(falta).join(', ') === 'falta 1 s, falta 1 s, faltan 45 s, falta 1 min, falta 1 min, faltan 2 min, falta 1 h, falta 1 h, falta 1 h 2 min, faltan 2 h 5 min' && falta(Infinity) === '', [0.2, 59.7, 95, 3700].map(falta).join(', '));
  const era = await ana.di(`(async () => { const p = []; for (let i = 0; i < ${MEGAS / 4}; i++) { const b = new Uint8Array(4 << 20); for (let k = 0; k < b.length; k += 65536) crypto.getRandomValues(b.subarray(k, k + 65536)); p.push(new Blob([b])); } const f = globalThis.__f = new File(p, '..\\\\juego: "parte" 1?.rar', { type: 'application/x-rar' }); __sala.charla.ofrecer([f]); return ${huella}(f); })()`);
  ver('un archivo grande se ofrece, pero no se envía a nadie hasta que lo pide', await hasta(() => beto.di(`document.querySelector('.archivo button')?.textContent === 'Descargar'`)) && await ana.di(`__sala.charla.subidas.size`) === 0);
  await beto.di(`document.querySelector('.archivo button').click()`); const t0 = Date.now();
  await hasta(async () => (await bajada(beto))?.hecho > 30 << 20);
  const a = await bajada(beto); ver('dice por dónde va y cuánto falta', /MB de 160 MB · .*\/s · faltan? \d+ (s|min)/.test(a.texto), a.texto);
  ver('quien lo envía también lo ve', /^Beto: .* de 160 MB/m.test(await ana.di(`[...document.querySelectorAll('.archivo .como')].map(e => e.textContent).join('\\n')`)));
  await beto.foto(join(dir, 'sala-chat.png'));
  await ana.di(`[...__sala.red.gente.values()].find(p => p.nombre === 'Beto').pc.close()`);
  ver('si se corta la conexión, se queda en pausa', await hasta(async () => (await bajada(beto)).estado === 'espera', 20000), (await bajada(beto)).texto);
  const cortado = (await bajada(beto)).hecho;
  ver('y sigue sola desde donde iba', await hasta(async () => (await bajada(beto)).hecho > cortado, 25000), 'se cortó con ' + (cortado / 1048576).toFixed(0) + ' MB');
  s.programa('beto', { t: 'juego', si: true }); await espera(3500); const j = await bajada(beto); await espera(3000); const v = ((await bajada(beto)).hecho - j.hecho) / 3 / 1048576;
  ver('con una partida en marcha, el archivo se aparta', v < 1.8 || (await bajada(beto)).estado === 'hecho', v.toFixed(1) + ' MB/s');
  s.programa('beto', { t: 'juego', si: false });
  // En un equipo cargado puede tardar: solo se deja de esperar si pasan veinte segundos sin que avance.
  let z = await bajada(beto); for (let t = Date.now(), va = z.hecho; z.estado !== 'hecho' && z.estado !== 'error' && Date.now() - t < 20_000; await espera(300)) { z = await bajada(beto); if (z.hecho > va) { va = z.hecho; t = Date.now(); } }
  const igual = z.estado === 'hecho' && await beto.di(`(async () => ${huella}(await __h.getFile()))()`) === era;
  ver('llega entero', igual, ((Date.now() - t0) / 1000).toFixed(0) + ' s en total' + (igual ? '' : z.estado === 'hecho' ? ', pero no es igual' : `, y se ha quedado en ${(z.hecho / 1048576).toFixed(0)} MB (${z.estado})`));
  ver('con un nombre que Windows admite', await beto.di('__guardo') === '_juego_ _parte_ 1_.rar', await beto.di('__guardo'));

  const caro = await abre('caro'); await charlan(caro, 2); await caro.di(DISCO);
  await hasta(() => caro.di(`document.querySelector('.archivo button')?.textContent === 'Descargar'`)); await caro.di(`document.querySelector('.archivo button').click()`); await hasta(async () => (await bajada(caro))?.hecho > 5 << 20);
  await ana.pulsa('salir'); ver('si quien lo envía se va, queda en pausa y se dice', await hasta(async () => /en pausa hasta que vuelva Ana/.test((await bajada(caro)).texto), 20000), (await bajada(caro)).texto);
  await ana.pulsa('volver'); ver('y si vuelve sin él, se avisa de que ya no está', await hasta(async () => /ya no está disponible/.test((await bajada(caro)).texto), 20000));
 }
  const f = gente.flatMap(q => q.fallos.filter(x => !/chat de|WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x));
  ver('sin errores en las páginas', f.length === 0, f.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
