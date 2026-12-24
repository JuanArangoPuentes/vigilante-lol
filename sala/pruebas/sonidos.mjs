// Sonidos de prueba: leer y escribir WAV, ventilador, teclado y mezclas. Siempre los mismos, para poder comparar.
import { readFileSync, writeFileSync } from 'node:fs';
export const HZ = 48000;
let semilla = 7;
const azar = () => (semilla = (semilla * 16807) % 2147483647) / 2147483647;

export function leer(f) {
  const b = readFileSync(f);
  let p = 12;
  while (b.toString('latin1', p, p + 4) !== 'data') p += 8 + b.readUInt32LE(p + 4);
  const n = Math.min(b.readUInt32LE(p + 4), b.length - p - 8) >> 1, x = new Float32Array(n);
  for (let i = 0; i < n; i++) x[i] = b.readInt16LE(p + 8 + i * 2) / 32768;
  return x;
}
export function escribir(f, x) {
  const b = Buffer.alloc(44 + x.length * 2);
  b.write('RIFF', 0); b.writeUInt32LE(36 + x.length * 2, 4); b.write('WAVEfmt ', 8); b.writeUInt32LE(16, 16); b.writeUInt16LE(1, 20); b.writeUInt16LE(1, 22);
  b.writeUInt32LE(HZ, 24); b.writeUInt32LE(HZ * 2, 28); b.writeUInt16LE(2, 32); b.writeUInt16LE(16, 34); b.write('data', 36); b.writeUInt32LE(x.length * 2, 40);
  for (let i = 0; i < x.length; i++) b.writeInt16LE(Math.max(-32767, Math.min(32767, Math.round(x[i] * 32767))), 44 + i * 2);
  writeFileSync(f, b);
}
export const db = x => 10 * Math.log10(x + 1e-12);
export const nivel = (x, a = 0, b = x.length) => { let e = 0; for (let i = a; i < b; i++) e += x[i] * x[i]; return db(e / (b - a)); };
export const por = (x, d) => { const g = 10 ** (d / 20); return x.map(v => v * g); };
export const suma = (...l) => { const r = new Float32Array(Math.max(...l.map(x => x.length))); for (const x of l) for (let i = 0; i < x.length; i++) r[i] += x[i]; return r; };

/** Ventilador: ruido grave y continuo. */
export function ventilador(n, d) {
  const x = new Float32Array(n);
  let a = 0;
  for (let i = 0; i < n; i++) { a = a * 0.97 + (azar() * 2 - 1) * 0.03; x[i] = a; }
  return por(x, d - nivel(x));
}
/** Teclado mecanico y raton: golpes secos, unos siete por segundo. */
export function teclado(n, pico) {
  const x = new Float32Array(n);
  for (let t = 2000; t < n - 4000; t += Math.round(HZ * (0.06 + azar() * 0.18))) {
    const f1 = 1800 + azar() * 2500, f2 = 140 + azar() * 160, fuerza = 0.5 + azar() * 0.5;
    for (let i = 0; i < 3000; i++) {
      const s = i / HZ;
      x[t + i] += fuerza * (0.6 * (azar() * 2 - 1) * Math.exp(-s / 0.004) + 0.5 * Math.sin(2 * Math.PI * f1 * s) * Math.exp(-s / 0.006) + 0.45 * Math.sin(2 * Math.PI * f2 * s) * Math.exp(-s / 0.012));
    }
  }
  let m = 0;
  for (const v of x) m = Math.max(m, Math.abs(v));
  const g = 10 ** (pico / 20) / m;
  return x.map(v => v * g);
}
