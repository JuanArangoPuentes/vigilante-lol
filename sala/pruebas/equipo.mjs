// Un equipo con el programa de verdad (prueba.exe sala-viva), que hace lo que se le manda.
import { spawn } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import { createInterface } from 'node:readline';
export async function equipo(exe, dir, nombre, servidor) {
  const datos = join(dir, 'datos-' + nombre + '-' + process.pid); mkdirSync(datos, { recursive: true });
  // La carpeta va aparte: con permisos altos (en GitHub) PANAS_DATOS no cuenta y todos compartirian la misma. Aqui la comparten igual.
  const p = spawn(exe, ['sala-viva', servidor, datos], { env: { ...process.env, PANAS_DATOS: join(dir, 'datos-de-todos') }, stdio: ['pipe', 'pipe', 'inherit'] });
  const l = [], espero = []; createInterface({ input: p.stdout }).on('line', t => { const f = espero.shift(); if (f) f(t); else l.push(t); });
  p.once('close', () => { for (const f of espero.splice(0)) f(''); });                       // si se cae, que la prueba falle y no se quede esperando
  const linea = () => l.length ? Promise.resolve(l.shift()) : p.exitCode !== null ? Promise.resolve('') : new Promise(r => espero.push(r)), pide = (...o) => { p.stdin.write(o.join('\t') + '\n'); return linea(); };
  const url = await linea(), ligero = await linea(), guarda = (await linea())?.trim(); if (guarda !== datos.replaceAll('/', '\\') && guarda !== datos) throw new Error('usa otra carpeta: ' + guarda);
  return {
    p, url, ligero, guarda,
    /** crear, entrar, unirse, latir, olvido, salir, ventana, abre: devuelve como queda la cuenta. */
    async manda(...o) { const [mal, vale, nombre, codigo, bloqueada, salas, listas, ...cuenta] = (await pide(...o)).split('\t'); return { mal, vale: vale === 'True', nombre, codigo, bloqueada: bloqueada === 'True', salas: +salas, listas, cuenta }; },
    /** Su ventana: textos, pulsa <boton>, escribe <campo> <texto>, foto <archivo>. */
    ventana: pide,
    async cerrar() { p.stdin.end(); await new Promise(r => { const t = setTimeout(() => { p.kill(); r(); }, 1500); p.once('exit', () => { clearTimeout(t); r(); }); if (p.exitCode !== null) r(); }); }
  };
}
