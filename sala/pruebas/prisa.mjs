// Entrar y salir muy deprisa, muchas veces, y llamadas que se pierden por el camino: al final todos tienen que estar unidos.
//   node prisa.mjs <carpeta> [veces]
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { escribir, ventilador } from './sonidos.mjs';
import { join } from 'node:path';
const dir = process.argv[2], VECES = +(process.argv[3] ?? 9), P = 8786, U = `http://127.0.0.1:${P}`;
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
escribir(join(dir, 'nada5.wav'), ventilador(96000, -70));
const s = await arrancar(P), gente = [];
const unidos = q => q.di(`!!__sala.red?.unida && __sala.red.gente.size === ${gente.length - 1} && [...__sala.red.gente.values()].every(p => p.pc?.connectionState === 'connected' && p.charla?.readyState === 'open')`);
try {
  for (const q of ['ana', 'beto', 'caro']) await s.usuario(q, q[0].toUpperCase() + q.slice(1), 'Con prisa');
  gente.push(...await Promise.all(['ana', 'beto', 'caro'].map(q => Participante.abrir(q, dir, join(dir, 'nada5.wav'), `${U}/${q}/`))));
  ver('se unen los tres', await hasta(async () => (await Promise.all(gente.map(unidos))).every(Boolean)));
  const tardan = []; let sueltos = 0;
  for (let i = 0; i < VECES; i++) {
    const q = gente[i % 3], otro = gente[(i + 1) % 3], t = Date.now();
    await q.pulsa('salir'); await espera(i * 37 % 120); await q.pulsa('volver');
    if (i % 2) { await espera(i * 53 % 200); await otro.pulsa('salir'); await otro.pulsa('volver'); }       // y otro a la vez, a mitad de la llamada
    if (await hasta(async () => (await Promise.all(gente.map(unidos))).every(Boolean), 20_000)) tardan.push(Date.now() - t); else { sueltos++; for (const g of gente) console.log('         ', g.nombre, await g.di(`JSON.stringify([...__sala.red.gente.values()].map(p => [p.nombre, p.pc?.connectionState, p.pc?.signalingState, p.charla?.readyState]))`)); }
  }
  tardan.sort((a, b) => a - b); ver('siempre acaban todos unidos', !sueltos, `${VECES} veces; ${tardan[tardan.length >> 1]} ms lo normal y ${tardan.at(-1)} la que más`);
  ver('y enseguida', tardan.at(-1) < 6000);
  // Las dos primeras llamadas de Ana no llegan a nadie, como si el servidor se cortara justo entonces.
  await gente[0].pulsa('salir'); await gente[0].di(`(W => { const manda = W.prototype.send; let quita = 2; W.prototype.send = function (x) { if (quita && String(x).includes('"type":"offer"')) { quita--; return; } manda.call(this, x); }; })(WebSocket)`);
  const t0 = Date.now(); await gente[0].pulsa('volver'); ver('si una llamada se pierde por el camino, se repite sola', await hasta(async () => (await Promise.all(gente.map(unidos))).every(Boolean), 25_000), ((Date.now() - t0) / 1000).toFixed(0) + ' s');
  // El servidor tarda seis segundos en pasar cada aviso, como con un equipo ahogado: empezar de nuevo cada poco seria no acabar nunca.
  const todos = ms => hasta(async () => (await Promise.all(gente.map(unidos))).every(Boolean), ms), deja = async q => { await q.pulsa('salir'); await espera(100); const t = Date.now(); await q.pulsa('volver'); return t; };
  s.camino({ tarda: 6000 }); const t1 = await deja(gente[1]); ver('con avisos que tardan 6 segundos, tambien se unen', await todos(45_000), ((Date.now() - t1) / 1000).toFixed(0) + ' s');
  s.camino({ pierde: 0.3 }); const lentas = []; let sin = 0;
  for (let i = 0; i < 5; i++) { const t = await deja(gente[i % 3]); if (await todos(45_000)) lentas.push((Date.now() - t) / 1000); else sin++; }
  ver('y si se pierden tres de cada diez avisos', !sin, `5 veces; la que más, ${Math.max(0, ...lentas).toFixed(0)} s` + (sin ? `; sin unirse ${sin}` : '')); s.camino();
  const f = gente.flatMap(q => q.fallos.filter(x => !/WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x)); ver('sin errores en las páginas', f.length === 0, f.length ? f.length + ': ' + [...new Set(f)].slice(0, 5).join(' | ') : undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
