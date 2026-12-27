// Todas las pruebas de la sala. Cada una usa su puerto y su carpeta, asi que pueden ir varias a la vez si el equipo da para ello.
//   node todas.mjs <carpeta corta, con las voces> <prueba.exe> [cuantas a la vez, 1 si no se dice]
// «ventana cuadros» enseña ventanas: en el equipo de alguien solo se pasa a mano; en GitHub, siempre.
import { spawn } from 'node:child_process';
import { join, dirname } from 'node:path';
import { fileURLToPath } from 'node:url';
const [dir, exe, veces = '1'] = process.argv.slice(2), aqui = dirname(fileURLToPath(import.meta.url));
const cola = [['charla', dir, 'archivos'], ['tres', dir, 'voz'], ['tres', dir, 'cortes'], ['charla', dir, 'mensajes'], ['musica', dir, 'enlaces'], ['musica', dir, 'propias'], ['musica', dir, 'solo'], ['musica', dir, 'teclas'], ['admin', dir], ['percances', dir], ['callado', dir], ['entero', dir, exe], ['acceso', dir, exe], ['ventana', dir, exe, 'sala'], ['ventana', dir, exe, 'caidas'], ['ventana', dir, exe, 'video'], ['paso', dir, exe], ...(process.env.CI ? [['ventana', dir, exe, 'cuadros']] : []), ['prisa', dir], ['servidor-solo'], ['central'], ['nube'], ['buscador'], ['catalogo'], ['ritmo'], ['aparatos'], ['aspecto', join(dir, 'asp', '1'), '-', 'sala,clave'], ['aspecto', join(dir, 'asp', '2'), '-', 'musica,admin,color']];
const solas = [['ventana', dir, exe, 'musica'], ['ventana', dir, exe, 'oir'], ['paso', dir, exe, 'lleno'], ['tres', dir, 'fluida'], ['puerta', join(dir, 'limpia.wav')]];             // miden velocidad y gasto, o llenan el procesador: con otras al lado saldrian mal
let bien = 0; const malas = [], empieza = Date.now(), segundos = t => ((Date.now() - t) / 1000).toFixed(0) + ' s';
const fila = async cola => {
  for (let p; (p = cola.shift());) {
    const t = Date.now(), [cual, ...con] = p, nombre = [cual, con.length > 1 && con.at(-1) !== exe && con.at(-1)].filter(Boolean).join(' ');
    const { codigo, texto } = await new Promise(r => {
      let texto = ''; const acaba = codigo => { clearTimeout(reloj); r({ codigo, texto }); }, h = spawn(process.execPath, ['--no-warnings', join(aqui, cual + '.mjs'), ...con], { stdio: ['ignore', 'pipe', 'pipe', 'ipc'] }), reloj = setTimeout(() => { texto += '\n  FALLO  no termina'; if (h.connected) h.disconnect(); setTimeout(() => h.kill(), 10_000); }, 240_000);
      for (const s of [h.stdout, h.stderr]) s.setEncoding('utf8').on('data', x => texto += x);
      h.on('close', acaba); h.on('exit', codigo => setTimeout(acaba, 2000, codigo ?? 1));        // a la que se corta, Node no le da «close»: sin esto se acababa todo ahi, sin decir por que
    });
    bien += (texto.match(/^ {2}ok /gm) ?? []).length; if (codigo !== 0) malas.push(nombre);
    console.log(`== ${nombre} (${segundos(t)})${codigo === 0 ? '' : '  CON FALLOS'}\n${texto.trimEnd()}`);
  }
};
await Promise.all(Array.from({ length: +veces }, () => fila(cola))); await fila(solas);
console.log(`\n${bien} comprobaciones bien en ${segundos(empieza)}. ${malas.length ? 'CON FALLOS: ' + malas.join(', ') : 'TODO BIEN'}`);
process.exit(malas.length ? 1 : 0);
