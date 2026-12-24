// Cuanto gasta la sala en el equipo de una persona: hablando tres, compartiendo la pantalla y mirando la de otro.
import { execFileSync } from 'node:child_process';
import { join } from 'node:path';
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
const dir = process.argv[2], s = await arrancar(8774), SEG = 12;
/** Procesador (en nucleos) y memoria de cada participante, sumando todos sus procesos. */
const mira = () => {
  const t = execFileSync('powershell.exe', ['-NoProfile', '-Command', `Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | Where-Object { $_.CommandLine -match 'edge-(\\w+)-${process.pid}' } | ForEach-Object { $null = $_.CommandLine -match 'edge-(\\w+)-${process.pid}'; '{0} {1} {2}' -f $matches[1], ($_.KernelModeTime + $_.UserModeTime), $_.PrivatePageCount }`], { encoding: 'utf8' }), r = { t: performance.now() };
  for (const l of t.trim().split(/\r?\n/)) { const [q, c, m] = l.split(' '); r[q] ??= [0, 0]; r[q][0] += +c; r[q][1] += +m; }
  return r;
};
async function mide(que, quienes) {
  const a = mira(); await espera(SEG * 1000); const b = mira(), seg = (b.t - a.t) / 1000;
  for (const [q, como] of quienes) console.log(`  ${que}, ${como}: ${((b[q][0] - a[q][0]) / 1e7 / seg).toFixed(2)} núcleos, ${(b[q][1] / 1048576).toFixed(0)} MB`);
}
try {
  const l = await Promise.all(['ana', 'beto', 'caro'].map(q => Participante.abrir(q, dir, join(dir, q + '.wav'), 'http://localhost:8774/')));
  const [ana, beto, caro] = l;
  for (const q of l) await q.entrar('medir el gasto');
  await hasta(() => ana.di(`[...__sala.red.gente.values()].filter(p => p.pc?.connectionState === 'connected').length === 2`));
  await espera(3000);
  await mide('tres personas en la sala', [['ana', 'hablando con ruido'], ['beto', 'callado']]);
  await ana.di(`document.getElementById('compartir').click()`);
  await hasta(() => beto.di(`[...document.querySelectorAll('.ver')].some(b => !b.hidden)`));
  await beto.di(`[...document.querySelectorAll('.ver')].find(b => !b.hidden).click()`);
  await hasta(() => beto.di(`document.getElementById('pantalla').videoWidth > 0`)); await espera(3000);
  await mide('con pantalla compartida', [['ana', 'compartiéndola'], ['beto', 'mirándola'], ['caro', 'sin mirarla']]);
  console.log('  vídeo: ' + await ana.di(`(async () => { for (const p of __sala.red.gente.values()) { const m = [...(await p.pc.getStats()).values()], s = m.find(x => x.type === 'outbound-rtp' && x.kind === 'video' && x.bytesSent > 0); if (s) return (m.find(x => x.id === s.codecId)?.mimeType) + ', ' + s.encoderImplementation + ', ' + s.frameWidth + 'x' + s.frameHeight + ' a ' + s.framesPerSecond + ' por segundo'; } })()`));
  console.log('  voz: ' + await ana.di(`(async () => { const f = async () => { let b = 0; for (const p of __sala.red.gente.values()) for (const s of (await p.pc.getStats()).values()) if (s.type === 'outbound-rtp' && s.mid === '0') b += s.bytesSent + s.headerBytesSent; return b; }; const a = await f(); await new Promise(r => setTimeout(r, 5000)); return ((await f() - a) * 8 / 5000 / 2).toFixed(0) + ' kbit/s por persona'; })()`));
} finally { await cerrarTodos(); s.cerrar(); }
