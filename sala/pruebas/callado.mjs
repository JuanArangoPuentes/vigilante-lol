// Quien lleva un rato callado no gasta: ningun codificador trabaja y no sale nada hacia los demas. Y al volver a hablar, lo que
// dice llega igual de entero y de pronto que si nunca se hubiera parado. Ana es como todos; Caro, para comparar, no para nunca.
// Y si se queda sola en la sala, ni siquiera tiene el microfono abierto.
//   node callado.mjs <carpeta con las voces>
import { join } from 'node:path';
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { escribir, leer, nivel, por, suma, ventilador, HZ } from './sonidos.mjs';
const dir = process.argv[2], P = 8795, T = HZ / 100;
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };

// Una frase corta y, detras, silencio de sobra para que se pare todo (8 segundos).
const limpia = leer(join(dir, 'limpia.wav')), voz = por(limpia, -22 - nivel(limpia)), habla = i => nivel(voz, i, i + T) > -45;
let a = 0; while (!habla(a)) a += T;
let z = a, c = 0; for (let i = a; i + T < voz.length && c < 60; i += T) if (habla(i)) { z = i + T; c = 0; } else c++;
const frase = voz.slice(Math.max(0, a - T), z + T), vuelta = Math.round((frase.length / HZ + 11) * 100) * T, x = new Float32Array(vuelta); x.set(frase); escribir(join(dir, 'callado.wav'), suma(x, ventilador(vuelta, -58)));
const debe = Array.from({ length: vuelta / T }, (_, i) => nivel(x, i * T, (i + 1) * T) > -45);
escribir(join(dir, 'nadie.wav'), ventilador(HZ * 2, -70));

const s = await arrancar(P), gente = [];
/** Lo que le llega a Beto de cada persona, cada centesima de segundo: el volumen, en dB. */
const graba = seg => gente[1].di(`(async () => {
  const r = {}, t0 = performance.now(), n = ${seg * 100};
  await Promise.all([...__sala.red.gente.values()].flatMap(p => { const l = r[p.nombre] = new Array(n).fill(-99); return p.flujo.getTracks().map(async t => {
    const q = new MediaStreamTrackProcessor({ track: t }).readable.getReader();
    for (let ya; (ya = performance.now() - t0) < n * 10;) { const { value: d } = await q.read(), x = new Float32Array(d.numberOfFrames); d.copyTo(x, { planeIndex: 0, format: 'f32-planar' }); d.close(); let e = 0; for (const v of x) e += v * v; const i = Math.min(n - 1, Math.floor(ya / 10)); l[i] = Math.max(l[i], 10 * Math.log10(e / x.length + 1e-12)); }
    q.cancel();
  }); }));
  return r;
})()`);
/**
 * De cada frase que se dijo, que parte llego: entera, y solo el primer cuarto de segundo. Primero se busca donde encajan todas, y
 * luego cada una por su cuenta: con el equipo cargado una llega unas centesimas despues que otra, y eso es retraso, no voz perdida.
 */
function compara(l) {
  const n = debe.length, largo = debe.lastIndexOf(true) + 1, llega = i => Math.max(l[i] ?? -99, l[i + 1] ?? -99) > -60;            // el reloj con que se graba baila una centesima
  let mejor = -1e9, d = 0; for (let o = 0; o < n; o++) { let k = 0; for (let i = 0; i < l.length; i++) if (l[i] > -60) k += debe[(i + o) % n] ? 1 : -1; if (k > mejor) { mejor = k; d = o; } }
  let t = 0, si = 0, p = 0, psi = 0, frases = 0;
  for (let i = 0; i < l.length; i++) {
    if ((i + d) % n) continue;
    let suya = i, k0 = -1; for (let o = i - 40; o <= i + 40; o++) { let k = 0; for (let j = 0; j < largo; j++) if (debe[j] === llega(o + j)) k++; if (k > k0) { k0 = k; suya = o; } }
    if (suya < 0 || suya + largo >= l.length) continue;          // se empezo o se acabo de grabar a mitad de esta
    frases++; for (let j = 0; j < largo; j++) if (debe[j]) { const ok = llega(suya + j); t++; if (ok) si++; if (j < 26) { p++; if (ok) psi++; } }
  }
  return { todo: 100 * si / t, primero: 100 * psi / p, frases };
}
const salen = q => q.di(`(async () => { let n = 0; for (const p of __sala.red.gente.values()) for (const x of (await p.pc.getStats()).values()) if (x.type === 'outbound-rtp' && x.kind === 'audio') n += x.packetsSent; return n; })()`);
const parada = q => q.di(`[...__sala.red.gente.values()].every(p => p.pc.getTransceivers().every(t => !t.sender.track))`);
/** El retraso con que suena cada persona en el equipo de Beto, y lo que ha habido que inventarse. */
const cuenta = () => gente[1].di(`(async () => { const r = {}; for (const p of __sala.red.gente.values()) { const o = r[p.nombre] = { d: 0, n: 0, c: 0 }; for (const x of (await p.pc.getStats()).values()) if (x.type === 'inbound-rtp' && x.kind === 'audio') { o.d += x.jitterBufferDelay; o.n += x.jitterBufferEmittedCount; o.c += x.concealedSamples - x.silentConcealedSamples; } } return r; })()`);
try {
  for (const q of ['ana', 'beto', 'caro']) await s.usuario(q, q[0].toUpperCase() + q.slice(1), 'Los panas');
  gente.push(...await Promise.all([['ana', 'callado'], ['beto', 'nadie'], ['caro', 'callado']].map(([q, w]) => Participante.abrir(q + '-callado', dir, join(dir, w + '.wav'), `http://127.0.0.1:${P}/${q}/`))));
  const [ana, beto, caro] = gente; await caro.di(`void (__sala.red.hablar(true), __sala.red.hablar = () => {})`);
  ver('se conectan', (await Promise.all(gente.map(q => hasta(() => q.di(`[...__sala.red.gente.values()].filter(p => p.pc?.connectionState === 'connected').length === 2`), 20000)))).every(Boolean));
  ver('quien no dice nada deja de enviar al rato', await hasta(() => parada(beto), 15000));
  ver('y quien habla y se calla, también', await hasta(() => parada(ana), 20000));
  const n0 = await Promise.all([ana, beto, caro].map(salen)); await espera(1000); const n1 = await Promise.all([ana, beto, caro].map(salen));
  ver('mientras tanto no sale ni un paquete de voz', n1[0] === n0[0] && n1[1] === n0[1], `quien no para nunca envía ${n1[2] - n0[2]} por segundo sin decir nada`);
  const v0 = await ana.di(`__sala.red.via`), c0 = await cuenta(), g = await graba(Math.ceil(2 * vuelta / HZ + 1)), c1 = await cuenta(), A = compara(g.Ana), C = compara(g.Caro), t = o => `${o.todo.toFixed(0)} % de ${o.frases} frases, y el ${o.primero.toFixed(0)} % de su primer cuarto de segundo`;
  ver('al volver a hablar llega igual de entero', A.frases >= 1 && A.todo > C.todo - 6 && A.primero > C.primero - 25, `${t(A)}; sin parar nunca, ${t(C)}`);
  const tarda = q => 1000 * (c1[q].d - c0[q].d) / (c1[q].n - c0[q].n);
  ver('y sin acumular retraso', tarda('Ana') < tarda('Caro') + 60, `espera ${tarda('Ana').toFixed(0)} ms; sin parar nunca, ${tarda('Caro').toFixed(0)} ms`);
  ver('cada vez por una vía distinta', await ana.di(`__sala.red.via`) !== v0 || A.frases !== 1);

  // Silenciarse del todo para hasta el motor de sonido, y volver es enseguida. Tambien sin la supresion alta, que deja la puerta siempre abierta, y aunque se acabe de hablar.
  await ana.di(`void (__sala.voz.rato = 300)`);
  for (const como of ['alta', 'normal']) {
    if (como !== 'alta') await ana.di(`__sala.voz.limpiar('${como}')`);
    await ana.di(`void (__sala.voz.hay = true)`); await ana.pulsa('micro'); ver(`silenciada, no envía nada y el motor de sonido se para (supresión ${como})`, await hasta(async () => await ana.di(`__sala.voz.ctx.state === 'suspended'`) && await parada(ana), 4000));
    const v = await ana.di(`(async () => { const c = __sala.voz.ctx, espera = ms => new Promise(r => setTimeout(r, ms)); await espera(200); const a = c.currentTime; await espera(400); const b = c.currentTime, t = performance.now(); document.getElementById('micro').click(); while (c.currentTime < b + 0.05 && performance.now() - t < 5000) await espera(1); return { anda: b - a, tarda: performance.now() - t - 50 }; })()`);
    ver('del todo: ni un instante avanza', v.anda === 0, v.anda + ' s'); ver('y al volver arranca enseguida', v.tarda < 250, v.tarda.toFixed(0) + ' ms');
    const m = await salen(ana); ver('y vuelve a enviar', await hasta(async () => !(await parada(ana)) && await salen(ana) > m + 5, 4000));
  }

  // Sin nadie mas en la sala sobra hasta el microfono: la limpieza que le hace el navegador es lo que mas gasta de todo.
  await ana.di(`(m => { const da = m.getUserMedia.bind(m); globalThis.__abre = 0; globalThis.__era = __sala.voz.flujo.getAudioTracks()[0]; m.getUserMedia = c => (__abre++, da(c)); })(navigator.mediaDevices)`);
  const suelta = () => ana.di(`(v => v.suelto && !v.flujo && v.ctx.state === 'suspended')(__sala.voz)`), abierta = () => ana.di(`(v => v.flujo?.getAudioTracks()[0]?.readyState === 'live' && v.ctx.state === 'running')(__sala.voz)`), cuantos = () => ana.di(`document.getElementById('cuantos').textContent`);
  const oye = q => q.di(`(async () => { const p = [...__sala.red.gente.values()].find(p => p.nombre === 'Ana'); if (!p?.flujo) return false; const x = new AudioContext({ sinkId: { type: 'none' } }), a = new AnalyserNode(x, { fftSize: 8192 }), d = new Float32Array(8192); let m = 0; for (const t of p.flujo.getTracks()) new MediaStreamAudioSourceNode(x, { mediaStream: new MediaStream([t]) }).connect(a); for (let i = 0; i < 8; i++) { await new Promise(r => setTimeout(r, 120)); a.getFloatTimeDomainData(d); for (const v of d) m = Math.max(m, Math.abs(v)); } x.close(); return m > 0.03; })()`);
  await Promise.all([beto.cerrar(), caro.cerrar()]);
  ver('sin nadie más en la sala, suelta el micrófono y para el motor de sonido', await hasta(suelta, 8000) && await ana.di(`__era.readyState === 'ended'`)); ver('y lo dice', await cuantos() === 'Nadie más en la sala por ahora. El micrófono está apagado hasta que entre alguien.', await cuantos());
  await ana.di(`navigator.mediaDevices.dispatchEvent(new Event('devicechange'))`); await espera(1300); ver('no lo abre por enchufar otro aparato, pero sabe cuál usará', await suelta() && await ana.di(`__abre === 0 && !!__sala.voz.micro && !__sala.voz.fallo`));
  await ana.pulsa('configurar'); ver('en Configuración se abre, para poder probarlo', await hasta(async () => await abierta() && await ana.di(`__sala.voz.nivel > -90`), 5000)); await espera(900); ver('y no se duerme mientras se prueba', await abierta()); await ana.pulsa('cerrar-config'); ver('al cerrarla se suelta otra vez', await hasta(suelta, 4000));
  const vuelve = async (q, antes) => { const t = ana.di(`(async () => { const v = __sala.voz, e = () => new Promise(r => setTimeout(r, 4)), t0 = performance.now(), va = () => performance.now() - t0 < 25000; while (va() && !__sala.red.gente.size) await e(); const t = performance.now(); while (va() && !v.flujo) await e(); const abre = performance.now() - t; while (va() && [...__sala.red.gente.values()][0]?.pc?.connectionState !== 'connected') await e(); return { abre, conecta: performance.now() - t }; })()`), p = await Participante.abrir(q + '-vuelve', dir, join(dir, 'nadie.wav'), `http://127.0.0.1:${P}/${q}/`); gente.push(p); return [p, await t]; };
  let [otra, r] = await vuelve('beto'); ver('en cuanto entra alguien se abre, sin esperar a que se conecte', r.abre < 1500 && r.abre < r.conecta + 300, `a los ${r.abre.toFixed(0)} ms; la conexión tarda ${r.conecta.toFixed(0)}`); ver('y se le oye', await hasta(() => oye(otra), 20_000)); ver('sin decir ya que está apagado', await cuantos() === '2 en la sala', await cuantos());
  await ana.pulsa('micro'); await otra.cerrar(); await hasta(suelta, 8000); await ana.di(`__abre = 0`); [otra, r] = await vuelve('caro'); ver('si estaba silenciada, sigue silenciada cuando entra alguien', await hasta(() => ana.di(`__sala.voz.flujo?.getAudioTracks()[0]?.enabled === false`), 4000) && !await oye(otra)); await ana.pulsa('micro'); ver('y al volver a hablar se le oye', await hasta(() => oye(otra), 20_000));
  const e = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x)); ver('sin errores en las páginas', e.length === 0, e.slice(0, 4).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
await cerrarTodos(); s.cerrar();
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
