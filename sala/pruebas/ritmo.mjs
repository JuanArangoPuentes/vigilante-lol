// Enviar un archivo enorme por una conexion de casa simulada: cuanto se aprovecha y, sobre todo, cuanto sube el ping.
import { Ritmo, CADA } from '../pagina/ritmo.js';
let mal = 0, semilla = 3;
const azar = () => (semilla = semilla * 16807 % 2147483647) / 2147483647;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + '  (' + dato + ')'); if (!ok) mal++; };
/** @param mbps lo que da la subida, en megabits  @param tembleque variacion natural del ping */
function casa(mbps, ping, tembleque, jugando, seg = 90, cambia = 0, ocupado = 0) {
  const r = new Ritmo(), colas = []; let cola = 0, hecho = 0, salido = 0, eco = null, siguiente = 0, puede = 0;
  for (let t = 0; t < seg * 1000; t++) {
    const cap = (cambia && t > seg * 500 ? cambia : mbps) * 125;                        // bytes por milisegundo
    puede += cap; const x = Math.min(r.v / 1000, (3 << 20) - cola); cola += x; salido += x;
    const sale = Math.min(cola, cap); cola -= sale; hecho += sale;
    const espera = cola / cap;
    if (t > 10_000) colas.push(espera);
    if (!eco && t >= siguiente) eco = { vuelve: t + ping + espera + azar() * tembleque + (azar() < ocupado ? 30 + azar() * 90 : 0), llega: Math.ceil(t + ping / 2 + espera), sale: t, salido };
    if (eco && t === eco.llega) eco.hecho = hecho;                                         // lo que el otro llevaba recibido al contestar
    if (eco && t >= eco.vuelve) { r.tarda(t - eco.sale, eco.salido, eco.sale, eco.hecho ?? hecho, eco.llega + 5_000_000, jugando); eco = null; siguiente = t + CADA - (t % CADA); }
  }
  colas.sort((a, b) => a - b);
  return { usa: 100 * hecho / puede, medio: colas[colas.length >> 1], peor: colas[Math.floor(colas.length * 0.99)], v: r.v };
}
/** Por el servidor: todo sale a golpes en los dos equipos, y el canal solo deja en camino lo que le van confirmando. */
function porServidor(mbps, ping, jugando, seg = 40) {
  const r = new Ritmo(true), cap = mbps * 125, colas = [], K = 1024; let bufer = 0, vuelo = 0, ventana = 12 * K, junta = [], cola = [], enCola = 0, van = [], junta2 = [], vuelven = [], hecho = 0, salido = 0, eco = null, pide = false, siguiente = 0, golpe = 0, golpe2 = 20;
  for (let t = 0; t < seg * 1000; t++) {
    const x = Math.max(0, Math.min(r.v / 1000, 256 * K - bufer)); bufer += x; salido += x;
    if (!eco && t >= siguiente) { eco = { sale: t, salido: salido - bufer }; pide = true; }
    if (pide && vuelo < ventana) { junta.push({ n: 60, eco }); pide = false; }
    for (let n; bufer > 0 && vuelo < ventana; bufer -= n, vuelo += n) junta.push({ n: n = Math.min(1150, bufer, ventana - vuelo) });
    if (t >= golpe) { golpe = t + 47 + azar() * 15; let n = 0; while (junta.length && n + junta[0].n < 60_000) { const p = junta.shift(); n += p.n; cola.push(p); } enCola += n; }
    for (let da = cap; da > 0 && cola.length;) { const p = cola[0], n = Math.min(da, p.falta ?? p.n); p.falta = (p.falta ?? p.n) - n; enCola -= n; da -= n; if (!p.falta) { cola.shift(); van.push({ ...p, llega: t + ping / 2 }); } }
    if (t > 5000) colas.push(enCola / cap);
    while (van[0]?.llega <= t) { const p = van.shift(); if (p.eco) Object.assign(p.eco, { hecho, alli: t + 5_000_000 }); else hecho += p.n; junta2.push(p); }
    if (t >= golpe2) { golpe2 = t + 47 + azar() * 15; for (const p of junta2.splice(0)) vuelven.push({ ...p, llega: t + ping / 2 + azar() * 6 }); }
    while (vuelven[0]?.llega <= t) { const p = vuelven.shift(); if (p.eco) { r.tarda(t - eco.sale, eco.salido, eco.sale, eco.hecho, eco.alli, jugando); eco = null; siguiente = t + CADA - (t % CADA); } else { if (vuelo > ventana - 1200) ventana += p.n; vuelo -= p.n; } }
  }
  colas.sort((a, b) => a - b); return { megas: hecho / seg / 1048576, medio: colas[colas.length >> 1], peor: colas[Math.floor(colas.length * 0.99)] };
}
const di = r => `usa el ${r.usa.toFixed(0)}% de la subida; el ping sube ${r.medio.toFixed(0)} ms de normal y ${r.peor.toFixed(0)} en el peor 1%`;
let r = casa(20, 30, 4, false); ver('fibra de 20 megas de subida', r.usa > 65 && r.peor < 130, di(r));
r = casa(5, 45, 8, false); ver('subida lenta, de 5 megas', r.usa > 55 && r.peor < 200, di(r));
r = casa(300, 12, 2, false); ver('fibra de 300 megas', r.usa > 55 && r.peor < 100, di(r));
r = casa(30, 35, 15, false); ver('por wifi, con el ping inquieto', r.usa > 45 && r.peor < 130, di(r));
r = casa(10, 40, 5, true); ver('con una partida en marcha', r.medio < 12 && r.peor < 45, di(r));
r = casa(5, 45, 8, true); ver('partida y subida lenta', r.medio < 15 && r.peor < 70, di(r));
r = casa(100, 5, 3, false, 90, 0, 0.3); ver('con el procesador muy ocupado, no se frena sin motivo', r.usa > 45 && r.peor < 130, di(r));
r = casa(100, 2, 3, false, 90, 0, 1); ver('y si está ocupado todo el rato, tampoco', r.usa > 45 && r.peor < 130, di(r));
r = casa(20, 30, 4, false, 90, 0, 0.15); ver('fibra de 20 megas y el equipo algo ocupado', r.usa > 45 && r.peor < 200, di(r));
r = casa(50, 25, 4, false, 90, 8); ver('si la conexión empeora a mitad, se adapta', r.v < 1.4e6, 'acaba enviando a ' + (r.v * 8 / 1e6).toFixed(1) + ' megas de 8');
const dice = r => `${r.megas.toFixed(2)} MB por segundo; el ping sube ${r.medio.toFixed(0)} ms de normal y ${r.peor.toFixed(0)} en el peor 1%`;
r = porServidor(50, 40, false); ver('por el servidor, con buena subida', r.megas > 0.7 && r.peor < 30, dice(r));
r = porServidor(5, 80, false); ver('por el servidor, con 5 megas de subida', r.megas > 0.3 && r.peor < 90, dice(r));
r = porServidor(20, 60, true); ver('por el servidor y con una partida en marcha', r.megas > 0.2 && r.megas < 0.4 && r.peor < 30, dice(r));
r = porServidor(5, 80, true); ver('partida, servidor y 5 megas de subida', r.megas > 0.08 && r.peor < 45, dice(r));
process.exit(mal ? 1 : 0);
