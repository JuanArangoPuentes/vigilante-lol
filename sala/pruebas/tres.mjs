// La sala entera con tres personas: se oyen, el ruido no pasa, se ve la pantalla y aguanta los cortes.
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { HZ, leer, escribir, nivel, por, suma, ventilador, teclado } from './sonidos.mjs';
import { join } from 'node:path';
const dir = process.argv[2], fotos = process.argv[3], P = 8772, url = `http://localhost:${P}/`, CLAVE = 'panas de prueba';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
const limpia = leer(join(dir, 'limpia.wav')), voz = por(limpia, -22 - nivel(limpia)), n = voz.length, ruido = suma(ventilador(n, -48), teclado(n, -14));
for (const [f, x] of [['ana', suma(voz, ruido)], ['beto', ruido], ['caro', voz]]) escribir(join(dir, f + '.wav'), x);
const s = await arrancar(P), gente = [];
/** Como oye "quien" a cada persona durante unos segundos: parte del tiempo con sonido, y a que volumen. */
const oye = (quien, seg) => quien.di(`(async () => {
  const c = new AudioContext(), l = [...__sala.red.gente.values()].map(p => { const a = new AnalyserNode(c, { fftSize: 1024 }); new MediaStreamAudioSourceNode(c, { mediaStream: p.flujo }).connect(a); return { nombre: p.nombre, a, d: [] }; });
  const x = new Float32Array(1024);
  await new Promise(r => { const t0 = performance.now(), t = setInterval(() => { for (const q of l) { q.a.getFloatTimeDomainData(x); let e = 0; for (const v of x) e += v * v; q.d.push(10 * Math.log10(e / 1024 + 1e-12)); } if (performance.now() - t0 > ${seg * 1000}) { clearInterval(t); r(); } }, 25); });
  c.close();
  return Object.fromEntries(l.map(q => { const s = q.d.filter(v => v > -60).sort((a, b) => a - b); return [q.nombre, { suena: 100 * s.length / q.d.length, nivel: s.length ? s[s.length >> 1] : -99 }]; }));
})()`);
const juntos = async (l, cuantos = l.length - 1) => { for (const q of l) if (!await hasta(() => q.di(`__sala.red.unida && __sala.red.gente.size === ${cuantos} && [...__sala.red.gente.values()].every(p => p.pc?.connectionState === 'connected')`), 20000)) return false; return true; };
try {
  const [ana, beto, caro] = await Promise.all(['ana', 'beto', 'caro'].map(q => Participante.abrir(q, dir, join(dir, q + '.wav'), url)));
  gente.push(ana, beto, caro);
  await ana.entrar(CLAVE); await espera(300); await beto.entrar(CLAVE); await caro.entrar('  PANAS  de prueba ');
  ver('se conectan los tres, y la clave no distingue mayúsculas ni espacios', await juntos(gente));
  let o = await oye(caro, 9);
  const t = x => x.suena.toFixed(0) + '% del tiempo, ' + x.nivel.toFixed(0) + ' dB';
  ver('la voz se oye', o.ana.suena > 25 && o.ana.nivel > -45, 'con teclado y ventilador de fondo: ' + t(o.ana));
  ver('quien solo hace ruido no se oye', o.beto.suena < 3, t(o.beto));
  o = await oye(beto, 6); ver('y la voz limpia también llega', o.caro.suena > 25 && o.caro.nivel > -45, t(o.caro));
  await caro.di(`document.getElementById('micro').click()`); await espera(700);
  o = await oye(beto, 2.5); ver('al silenciarse no se le oye', o.caro.suena < 1 && await beto.di(`[...__sala.red.gente.values()].some(p => p.nombre === 'caro' && !p.estado.micro)`), t(o.caro));
  await caro.di(`document.getElementById('micro').click()`);

  const enviado = q => q.di(`(async () => { let b = 0; for (const p of __sala.red.gente.values()) for (const s of (await p.pc.getStats()).values()) if (s.type === 'outbound-rtp' && s.kind === 'video') b += s.bytesSent; return b; })()`);
  await ana.di(`document.getElementById('compartir').click()`);
  ver('compartir pantalla avisa a los demás', await hasta(() => beto.di(`[...document.querySelectorAll('.ver')].some(b => !b.hidden)`)));
  await espera(1500); ver('si nadie mira, no se envía imagen', await enviado(ana) === 0);
  await beto.di(`[...document.querySelectorAll('.ver')].find(b => !b.hidden).click()`);
  const cuadros = () => beto.di(`(v => v.videoWidth && v.getVideoPlaybackQuality().totalVideoFrames)(document.getElementById('pantalla'))`);
  ver('quien pulsa «Ver pantalla» la ve', await hasta(async () => await cuadros() > 5, 12000));
  const a = await cuadros(); await espera(2000);
  ver('y va fluida', (await cuadros() - a) / 2 > 15, ((await cuadros() - a) / 2).toFixed(0) + ' imágenes por segundo, ' + await beto.di(`(v => v.videoWidth + 'x' + v.videoHeight)(document.getElementById('pantalla'))`));
  ver('solo a quien la mira', await ana.di(`(async () => { const r = []; for (const p of __sala.red.gente.values()) { let b = 0; for (const s of (await p.pc.getStats()).values()) if (s.type === 'outbound-rtp' && s.kind === 'video') b += s.bytesSent; r.push(p.nombre + (b > 0)); } return r.sort().join(); })()`) === 'betotrue,carofalse');
  if (fotos) { await beto.foto(join(fotos, 'sala-ver.png')); await caro.foto(join(fotos, 'sala.png')); }
  await ana.di(`document.getElementById('compartir').click()`);
  ver('al dejar de compartir se quita sola', await hasta(() => beto.di(`document.getElementById('visor').hidden`)));

  for (const q of gente) await q.di(`(() => { for (const p of __sala.red.gente.values()) p.pc.marca = 1; })()`);
  s.caer(); await espera(1500);
  o = await oye(caro, 6); ver('si se cae el servidor, la voz sigue', o.ana.suena > 15, t(o.ana));
  s.levantar();
  ver('al volver, entran solos y sin cortar las llamadas', await juntos(gente) && (await Promise.all(gente.map(q => q.di(`[...__sala.red.gente.values()].every(p => p.pc.marca === 1)`)))).every(Boolean));
  await caro.di(`[...__sala.red.gente.values()].find(p => p.nombre === 'ana').pc.close()`);
  const t0 = Date.now(), vuelve = await hasta(() => ana.di(`[...__sala.red.gente.values()].find(p => p.nombre === 'caro').pc.connectionState !== 'connected'`), 12000) && await juntos([ana, caro, beto]);
  ver('si una llamada se rompe, se rehace sola', vuelve, ((Date.now() - t0) / 1000).toFixed(0) + ' s');
  await caro.di(`document.getElementById('salir').click()`);
  ver('quien sale desaparece de la lista', await hasta(async () => await ana.di(`__sala.red.gente.size`) === 1 && await ana.di(`document.querySelectorAll('#gente li').length`) === 2));
  await caro.entrar('otra clave'); await espera(1500);
  ver('y con otra clave está en otra sala', await caro.di(`__sala.red.unida && __sala.red.gente.size === 0`) && await ana.di(`__sala.red.gente.size`) === 1);
  const f = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x));
  ver('sin errores en las páginas', f.length === 0, f.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
