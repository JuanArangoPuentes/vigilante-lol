// Todo junto: el programa de verdad sirve la ventana a un Edge, y al otro lado hay otra persona.
//   node entero.mjs <carpeta> <prueba.exe>
import { spawn } from 'node:child_process';
import { mkdirSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { arrancar } from './servidor.mjs';
import { Participante, cerrarTodos, hasta } from './navegador.mjs';
import { escribir, ventilador } from './sonidos.mjs';
const dir = process.argv[2], P = 8778, datos = join(dir, 'datos-' + process.pid);
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
mkdirSync(datos, { recursive: true }); escribir(join(dir, 'nada2.wav'), ventilador(96000, -70));
const s = await arrancar(P), prog = spawn(process.argv[3], ['sala-viva', 'Ana', 'todo junto 1234'], { env: { ...process.env, PANAS_DATOS: datos, PANAS_SALA: `ws://127.0.0.1:${P}` }, stdio: ['pipe', 'pipe', 'inherit'] });
try {
  let dicho = ''; prog.stdout.on('data', d => { dicho += d; });
  await hasta(async () => dicho.split('\n').length > 3);
  const [url, codigo, ligero] = dicho.split(/\r?\n/);
  await s.usuario('beto', 'Beto', 'todo junto 1234');
  const [ana, beto] = await Promise.all([Participante.abrir('ana', dir, join(dir, 'nada2.wav'), url, ligero.trim().split(' ')), Participante.abrir('beto', dir, join(dir, 'nada2.wav'), `http://127.0.0.1:${P}/beto/`)]);
  ver('la ventana que sirve el programa entra en la sala', await hasta(() => beto.di(`[...__sala.red.gente.values()].some(p => p.nombre === 'Ana' && p.pc?.connectionState === 'connected')`)));
  ver('con su nombre y su código', await beto.di(`[...document.querySelectorAll('#gente .nota')].some(x => x.textContent.startsWith(${JSON.stringify(codigo.trim())}))`), codigo.trim());
  await hasta(() => ana.di(`[...__sala.red.gente.values()][0].charla?.readyState === 'open'`));
  await ana.di(`__sala.charla.decir('hola desde el programa')`); ver('el chat llega', await hasta(() => beto.di(`document.querySelector('#mensajes .dicho')?.textContent === 'hola desde el programa'`)));
  await ana.di(`(e => { e.value = 150; e.dispatchEvent(new Event('input')); })(document.getElementById('mi-voz'))`);
  ver('los ajustes de la ventana los guarda el programa', await hasta(async () => /"miVoz":150/.test(readFileSync(join(datos, 'ajustes.txt'), 'utf8')), 4000));
  prog.stdin.end(); await hasta(async () => prog.exitCode !== null, 4000);
  ver('si se cierra el programa, la sala sigue', await ana.di(`__sala.red.unida && __sala.red.gente.size === 1`));
  const f = [ana, beto].flatMap(q => q.fallos.filter(x => !/WebSocket connection to/.test(x)).map(x => q.nombre + ': ' + x));
  ver('sin errores en las páginas', f.length === 0, f.slice(0, 3).join(' | ') || undefined);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); prog.stdin.end(); if (prog.exitCode === null) prog.kill(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
