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
process.exit(mal ? 1 : 0);
