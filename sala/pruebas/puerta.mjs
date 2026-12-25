// El filtro de voz, por separado: cuanta voz deja pasar y cuanto ruido se le escapa.
import { readFileSync } from 'node:fs';
import { HZ, leer, nivel, por, suma, ventilador, teclado } from './sonidos.mjs';
const limpia = leer(process.argv[2]);
let mal = 0, Clase;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato ? '  (' + dato + ')' : '')); if (!ok) mal++; };
new Function('AudioWorkletProcessor', 'registerProcessor', 'sampleRate', readFileSync(new URL('../pagina/puerta.js', import.meta.url), 'utf8'))(
  class { constructor() { this.port = { postMessage() {} }; } }, (n, c) => { Clase = c; }, HZ);

function pasar(x, dice = () => {}) {
  const p = new Clase(), s = new Float32Array(x.length); let i = 0; p.port.postMessage = m => dice(m, i / HZ);
  for (; i + 128 <= x.length; i += 128) { const b = new Float32Array(128); p.process([[x.subarray(i, i + 128)]], [[b]]); s.set(b, i); }
  return s;
}
const T = HZ / 50, RETRASO = Math.round(HZ * 0.064);                         // trozos de 20 ms
/** De los trozos que cumplen "cuales", que parte sale por el filtro. */
function pasan(ref, sale, cuales) {
  let si = 0, n = 0;
  for (let i = 0; i + T + RETRASO < ref.length; i += T) if (cuales(i)) { n++; if (nivel(sale, i + RETRASO, i + RETRASO + T) > -70) si++; }
  return { parte: n ? 100 * si / n : 0, n };
}
const voz = por(limpia, -22 - nivel(limpia)), n = voz.length;
const habla = i => nivel(voz, i, i + T) > -45;
const callado = i => { for (let k = Math.max(0, i - HZ * 0.6); k < i + HZ * 0.15 && k + T < n; k += T) if (habla(k)) return false; return true; };       // lejos de cualquier palabra
const fondo = ventilador(n, -48), teclas = teclado(n, -14), t = d => d.parte.toFixed(1) + '%';

// La misma voz mas grave y mas aguda, y hablando mas despacio y mas deprisa.
const otra = k => { const x = new Float32Array(Math.floor(n / k)); for (let i = 0; i < x.length; i++) { const p = i * k, a = Math.floor(p); x[i] = voz[a] + (voz[a + 1] - voz[a]) * (p - a || 0); } return x; };
let r = pasan(voz, pasar(voz), habla); ver('voz sola: pasa entera', r.parte > 95, t(r));
for (const [k, que, minimo] of [[0.55, 'muy grave, de unos 60 Hz si la de partida es de hombre', 85], [0.75, 'grave', 95], [1.2, 'aguda y rápida', 95]]) { const x = otra(k), q = pasan(x, pasar(x), i => nivel(x, i, i + T) > -45); ver('voz ' + que + ': también', q.parte > minimo, t(q)); }
r = pasan(fondo, pasar(fondo), () => true); ver('ventilador solo: silencio', r.parte < 1, 'se escapa el ' + t(r));
const ruido = suma(fondo, teclas);
r = pasan(ruido, pasar(ruido), () => true); ver('ventilador y teclado fuerte: silencio', r.parte < 3, 'se escapa el ' + t(r));
const mezcla = suma(voz, ruido), sale = pasar(mezcla);
r = pasan(voz, sale, habla); ver('voz con todo ese ruido: la voz pasa', r.parte > 94, t(r));
r = pasan(voz, sale, callado); ver('y en las pausas se calla el teclado', r.parte < 5, 'se escapa el ' + t(r) + ' de ' + (r.n / 50).toFixed(0) + ' s');
// Otra persona o la tele, al fondo: primero habla quien usa el equipo, y luego solo se oye lo lejano.
const lejos = por(voz, -28), seguido = new Float32Array(n * 2); seguido.set(voz); seguido.set(lejos, n);
const s2 = pasar(seguido);
r = pasan(seguido, s2, i => i > n + HZ && habla(i - n)); ver('otra voz al fondo de la habitación: casi no se oye', r.parte < 15, 'se escapa el ' + t(r));
// Voz floja (microfono lejos o bajo) y voz fuerte: las dos llegan con un volumen parecido.
const media = x => { const l = []; for (let i = HZ * 4; i + T + RETRASO < n; i += T) if (habla(i)) l.push(nivel(x, i + RETRASO, i + RETRASO + T)); return l.sort((a, b) => a - b)[l.length >> 1]; };
const floja = media(pasar(por(voz, -14))), fuerte = media(pasar(por(voz, 8)));
ver('iguala el volumen de quien habla bajo y quien habla alto', Math.abs(floja - fuerte) < 5, floja.toFixed(0) + ' y ' + fuerte.toFixed(0) + ' dB, y entraban con 22 de diferencia');
// Un microfono casi mudo: la puerta no deja pasar nada, y se avisa. El nivel que se dice es el de la voz mientras habla.
const suena = 10 * Math.log10((() => { let e = 0, k = 0; for (let i = 0; i + T < n; i += T) if (habla(i)) { e += 10 ** (nivel(voz, i, i + T) / 10); k++; } return e / k; })()), a = L => suma(por(voz, L - suena), ventilador(n, L - 30));
const avisos = x => { const l = []; pasar(x, (m, seg) => { if ('bajo' in m) l.push([m.bajo, seg]); else if (m.abierta && !l.pasa) l.pasa = seg; }); return l; };
let l = avisos(a(-60)); ver('con el micrófono casi mudo, avisa en los primeros segundos', l.length === 1 && l[0][0] && l[0][1] < 10 && !l.pasa, l.map(x => x[1].toFixed(1) + ' s').join() || 'no avisa');
l = avisos((x => { x.set(a(-60)); x.set(voz, n); return x; })(new Float32Array(n * 2))); ver('y al pasar voz se quita el aviso', l.length === 2 && !l[1][0] && Math.abs(l[1][1] - l.pasa) < 0.1, l.map(x => x[1].toFixed(1) + ' s').join() || 'no avisa');
ver('con una voz normal o floja, con ruido solo o con otra persona al fondo, no', [voz, a(-50), ruido, fondo, suma(ventilador(n, -70), teclado(n, -50)), seguido].every(x => !avisos(x).length));
let ms = 1e9; for (let i = 0; i < 3; i++) { const t0 = performance.now(); pasar(mezcla); ms = Math.min(ms, performance.now() - t0); }       // lo mejor de tres: si el equipo esta ocupado, mediria a los demas
ver('gasta poco', ms / (n / HZ) < 10, (ms / (n / HZ) / 10).toFixed(2) + '% de un núcleo');
process.exit(mal ? 1 : 0);
