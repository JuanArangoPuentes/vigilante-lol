// La sala entera con tres personas: se oyen, el ruido no pasa, la tecla para hablar, se ve la pantalla y aguanta los cortes.
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { leer, escribir, nivel, por, suma, ventilador, teclado } from './sonidos.mjs';
import { join } from 'node:path';
// node tres.mjs <carpeta> voz | cortes | fluida : partes que no dependen unas de otras. Las dos primeras pueden ir a la vez; la
// ultima mide a que velocidad se ve la pantalla de otro, y para eso no puede haber nada mas en marcha.
const dir = process.argv[2], parte = process.argv[3], P = { voz: 8772, cortes: 8776, fluida: 8787 }[parte];
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
const limpia = leer(join(dir, 'limpia.wav')), voz = por(limpia, -22 - nivel(limpia)), n = voz.length, ruido = suma(ventilador(n, -48), teclado(n, -14));
for (const [f, x] of [['ana', suma(voz, ruido)], ['beto', ruido], ['caro', voz]]) escribir(join(dir, f + parte + '.wav'), x);
const s = await arrancar(P), gente = [];
/** Como oye "quien" a cada persona durante unos segundos: parte del tiempo con sonido, y a que volumen. La voz de prueba tiene pausas: en 5 s cualesquiera habla al menos el 32 %; en 4, a veces el 24; en 3, el 18. */
const oye = (quien, seg) => quien.di(`(async () => {
  const c = new AudioContext(), l = [...__sala.red.gente.values()].map(p => { const a = new AnalyserNode(c, { fftSize: 1024 }); for (const t of p.flujo.getTracks()) new MediaStreamAudioSourceNode(c, { mediaStream: new MediaStream([t]) }).connect(a); return { nombre: p.nombre, a, d: [] }; });
  const x = new Float32Array(1024);
  await new Promise(r => { const t0 = performance.now(), t = setInterval(() => { for (const q of l) { q.a.getFloatTimeDomainData(x); let e = 0; for (const v of x) e += v * v; q.d.push(10 * Math.log10(e / 1024 + 1e-12)); } if (performance.now() - t0 > ${seg * 1000}) { clearInterval(t); r(); } }, 25); });
  c.close();
  return Object.fromEntries(l.map(q => { const s = q.d.filter(v => v > -60).sort((a, b) => a - b); return [q.nombre, { suena: 100 * s.length / q.d.length, nivel: s.length ? s[s.length >> 1] : -99 }]; }));
})()`);
const juntos = async (l, cuantos = l.length - 1) => { for (const q of l) if (!await hasta(() => q.di(`__sala.red.unida && __sala.red.gente.size === ${cuantos} && [...__sala.red.gente.values()].every(p => p.pc?.connectionState === 'connected')`), 20000)) return false; return true; };
const t = x => x.suena.toFixed(0) + '% del tiempo, ' + x.nivel.toFixed(0) + ' dB';
try {
  const CLAVE = 'panas de prueba';
  await s.usuario('ana', 'Ana', CLAVE); await s.usuario('beto', 'Beto', CLAVE); const suyo = await s.usuario('caro', 'Caro', CLAVE);
  const [ana, beto, caro] = await Promise.all((parte === 'fluida' ? ['ana', 'beto'] : ['ana', 'beto', 'caro']).map(q => Participante.abrir(q, dir, join(dir, q + parte + '.wav'), `http://127.0.0.1:${P}/${q}/`)));
  gente.push(...[ana, beto, caro].filter(Boolean));
  ver('se conectan solo con abrir', await juntos(gente));
  let o;
  if (parte === 'voz') {
  o = await oye(caro, 9);
  ver('la voz se oye', o.Ana.suena > 25 && o.Ana.nivel > -45, 'con teclado y ventilador de fondo: ' + t(o.Ana));
  ver('quien solo hace ruido no se oye', o.Beto.suena < 3, t(o.Beto));

  await caro.pulsa('micro'); await espera(600);
  o = await oye(beto, 2.5); ver('al silenciarse no se le oye', o.Caro.suena < 1 && await beto.di(`[...document.querySelectorAll('#gente .nota')].some(x => x.textContent.includes('Silenciado'))`), t(o.Caro));
  await caro.pulsa('micro');
  await caro.di(`(() => { document.querySelector('[name=modo][value=tecla]').click(); document.getElementById('tecla').click(); dispatchEvent(new KeyboardEvent('keydown', { key: 'm', keyCode: 77 })); })()`); await espera(600);
  ver('se elige la tecla, y se le pide al programa que la mire', suyo.dicho.findLast(m => m.t === 'tecla')?.vk === 77 && JSON.parse(suyo.ajustes).tecla === 'M');
  o = await oye(beto, 2.5); ver('con tecla, sin pulsarla no se oye', o.Caro.suena < 1, t(o.Caro));
  s.programa('caro', { t: 'tecla', si: true }); await espera(250); o = await oye(beto, 9); ver('mientras se pulsa, sí', o.Caro.suena > 25, t(o.Caro));
  s.programa('caro', { t: 'tecla', si: false }); await espera(1200); o = await oye(beto, 2); ver('y al soltarla se calla', o.Caro.suena < 1, t(o.Caro));
  await caro.di(`document.querySelector('[name=modo][value=voz]').click()`);
  await caro.di(`(e => { e.value = 200; e.dispatchEvent(new Event('input')); })(document.getElementById('mi-voz'))`); await espera(300); const alta = (await oye(beto, 5)).Caro.nivel;
  await caro.di(`(e => { e.value = 40; e.dispatchEvent(new Event('input')); })(document.getElementById('mi-voz'))`); await espera(300); const baja = (await oye(beto, 5)).Caro.nivel;
  ver('el volumen de la propia voz se nota al otro lado', alta - baja > 9, alta.toFixed(0) + ' dB al 200 % y ' + baja.toFixed(0) + ' al 40 %');

  }
  if (parte !== 'voz') {                                         // la pantalla
  const enviado = q => q.di(`(async () => { let b = 0; for (const p of __sala.red.gente.values()) for (const s of (await p.pc.getStats()).values()) if (s.type === 'outbound-rtp' && s.kind === 'video') b += s.bytesSent; return b; })()`);
  await ana.pulsa('compartir');
  ver('compartir pantalla avisa a los demás', await hasta(() => beto.di(`[...document.querySelectorAll('.ver')].some(b => !b.hidden)`)));
  await espera(1200); ver('si nadie mira, no se envía imagen', await enviado(ana) === 0);
  await beto.di(`[...document.querySelectorAll('.ver')].find(b => !b.hidden).click()`);
  const cuadros = () => beto.di(`(v => v.videoWidth && v.getVideoPlaybackQuality().totalVideoFrames)(document.getElementById('pantalla'))`);
  ver('quien pulsa «Ver su pantalla» la ve', await hasta(async () => await cuadros() > 5, 12000));
  const a = await cuadros(); await espera(2000); const f = (await cuadros() - a) / 2;
  if (parte === 'fluida') ver('y va fluida', f > 15, f.toFixed(0) + ' imágenes por segundo, ' + await beto.di(`(v => v.videoWidth + 'x' + v.videoHeight)(document.getElementById('pantalla'))`));
  }
  if (parte === 'cortes') {
  ver('solo a quien la mira', await ana.di(`(async () => { const r = []; for (const p of __sala.red.gente.values()) { let b = 0; for (const s of (await p.pc.getStats()).values()) if (s.type === 'outbound-rtp' && s.kind === 'video') b += s.bytesSent; r.push(p.nombre + (b > 0)); } return r.sort().join(); })()`) === 'Betotrue,Carofalse');
  await beto.foto(join(dir, 'sala-ver.png'));
  await ana.pulsa('compartir');
  ver('al dejar de compartir se quita sola', await hasta(() => beto.di(`document.getElementById('visor').hidden`)));

  for (const q of gente) await q.di(`(() => { for (const p of __sala.red.gente.values()) p.pc.marca = 1; })()`);
  // A Beto le cuesta volver: los demas ya estan dentro y el sigue llamando a una puerta que no es.
  await beto.di(`(W => { globalThis.WebSocket = class extends W { constructor(u) { super(globalThis.__lejos ? u.replace('/sala/', '/nada/') : u); } }; })(WebSocket); __lejos = true`);
  s.caer(); await espera(1500);
  o = await oye(caro, 5); ver('si se cae el servidor, la voz sigue', o.Ana.suena > 15, t(o.Ana));
  s.levantar();
  const pronto = q => q.di(`dispatchEvent(new Event('online'))`), t2 = Date.now(); await pronto(ana); await pronto(caro);
  ver('al volver internet, entran enseguida sin esperar su turno', await juntos([ana, caro], 2) && Date.now() - t2 < 3000, ((Date.now() - t2) / 1000).toFixed(1) + ' s');
  await espera(12_000); o = await oye(ana, 5); ver('a quien tarda en volver se le sigue oyendo', o.Caro.suena > 10 && await ana.di(`__sala.red.gente.size === 2 && [...__sala.red.gente.values()].every(p => p.pc?.connectionState === 'connected')`), t(o.Caro));
  await beto.di(`__lejos = false`); await pronto(beto);
  ver('y cuando llega no se ha cortado ninguna llamada', await juntos(gente) && (await Promise.all(gente.map(q => q.di(`[...__sala.red.gente.values()].every(p => p.pc.marca === 1)`)))).every(Boolean));
  await caro.di(`[...__sala.red.gente.values()].find(p => p.nombre === 'Ana').pc.close()`);
  const t0 = Date.now(), vuelve = await hasta(() => ana.di(`[...__sala.red.gente.values()].find(p => p.nombre === 'Caro').pc.connectionState !== 'connected'`), 12000) && await juntos([ana, caro, beto]);
  ver('si una llamada se rompe, se rehace sola', vuelve, ((Date.now() - t0) / 1000).toFixed(0) + ' s');
  const t1 = Date.now(); await caro.pulsa('salir');
  ver('quien sale desaparece enseguida', await hasta(async () => await ana.di(`__sala.red.gente.size`) === 1 && await ana.di(`document.querySelectorAll('#gente li').length`) === 2) && Date.now() - t1 < 3000);
  await caro.pulsa('volver'); ver('y puede volver a entrar', await juntos(gente));
  await s.usuario('caro', 'Caro', 'otra clave'); s.ensordecer(1); await caro.ir(`http://127.0.0.1:${P}/caro/`); await espera(800);
  ver('si el servidor abre pero no contesta, lo vuelve a intentar', await hasta(() => caro.di(`__sala.red?.unida`), 12_000));
  ver('y cambiarse a otra sala', await caro.di(`__sala.red.unida && __sala.red.gente.size === 0`) && await ana.di(`__sala.red.gente.size`) === 1);
  }
  const e = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x));
  ver('sin errores en las páginas', e.length === 0, e.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
