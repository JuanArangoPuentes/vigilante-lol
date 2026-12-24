// Cuanto gasta la sala en el equipo de una persona, con la ventana a la vista y tapada (como al jugar).
//   node consumo.mjs <carpeta> [opciones de Edge a comparar, entre comillas]
import { execFileSync } from 'node:child_process';
import { join } from 'node:path';
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { leer, escribir, nivel, por, suma, ventilador, teclado } from './sonidos.mjs';
const dir = process.argv[2], extra = (process.argv[3] ?? '').split(' ').filter(Boolean), P = 8774, SEG = 9, NOMBRES = ['ana', 'beto', 'caro'];
const l = leer(join(dir, 'limpia.wav')), voz = por(l, -22 - nivel(l));
escribir(join(dir, 'gasto.wav'), suma(voz, ventilador(voz.length, -48), teclado(voz.length, -14)));
const s = await arrancar(P);
const mira = () => {
  const t = execFileSync('powershell.exe', ['-NoProfile', '-Command', `$w=@{}; Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "Name like 'msedge%'" | ForEach-Object { $w[[int]$_.IDProcess] = $_.WorkingSetPrivate }; Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | ForEach-Object { if ($_.CommandLine -match 'edge-(\\w+)-${process.pid}') { '{0} {1} {2}' -f $matches[1], ($_.KernelModeTime + $_.UserModeTime), $w[[int]$_.ProcessId] } }`], { encoding: 'utf8' }), r = { t: performance.now() };
  for (const x of t.trim().split(/\r?\n/)) { const [q, c, m] = x.split(' '); r[q] ??= [0, 0, 0]; r[q][0] += +c; r[q][1] += +m; r[q][2]++; }
  return r;
};
async function mide(que, quienes) {
  const a = mira(); await espera(SEG * 1000); const b = mira(), seg = (b.t - a.t) / 1000;
  for (const [q, como] of quienes) console.log(`  ${que}${como ? ', ' + como : ''}: ${(100 * (b[q][0] - a[q][0]) / 1e7 / seg / navigator.hardwareConcurrency).toFixed(1)} % del procesador, ${(b[q][1] / 1048576).toFixed(0)} MB, ${b[q][2]} procesos`);
}
const tapa = async (q, si) => { const { result: { windowId } } = await q.orden('Browser.getWindowForTarget'); await q.orden('Browser.setWindowBounds', { windowId, bounds: { windowState: si ? 'minimized' : 'normal' } }); return hasta(() => q.di(`document.hidden === ${si}`), 3000); };
try {
  for (const q of NOMBRES) await s.usuario(q, q, 'medir el gasto');
  const [ana, beto, caro] = await Promise.all(NOMBRES.map(q => Participante.abrir(q, dir, join(dir, 'gasto.wav'), `http://127.0.0.1:${P}/${q}/`, q === 'ana' ? extra : [])));
  await hasta(() => ana.di(`[...__sala.red.gente.values()].filter(p => p.pc?.connectionState === 'connected').length === 2`)); await espera(4000);
  await mide('tres hablando, ventana a la vista', extra.length ? [['ana', 'recortado'], ['beto', 'sin recortar']] : [['ana', '']]);
  console.log('  tapada: ' + (await Promise.all([ana, beto, caro].map(q => tapa(q, true)))).join()); await espera(1500);
  await mide('tres hablando, tapada por un juego', extra.length ? [['ana', 'recortado'], ['beto', 'sin recortar']] : [['ana', '']]);
  await tapa(beto, false); await ana.pulsa('compartir'); await hasta(() => beto.di(`[...document.querySelectorAll('.ver')].some(b => !b.hidden)`));
  await beto.di(`[...document.querySelectorAll('.ver')].find(b => !b.hidden).click()`); await hasta(() => beto.di(`document.getElementById('pantalla').videoWidth > 0`)); await espera(2500);
  await mide('con pantalla compartida', [['ana', 'quien la comparte, tapada'], ['beto', 'quien la mira'], ['caro', 'quien no la mira, tapada']]);
} finally { await cerrarTodos(); s.cerrar(); }
