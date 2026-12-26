// Publica el servidor en la cuenta de Cloudflare con la que se haya entrado, y mira que conteste.
//   node publicar.mjs primera <nombre del administrador>   lo crea, con la cuenta de administrador, y da el enlace para su contraseña
//   node publicar.mjs actualizar                           sube el codigo: las cuentas, las salas y las claves se quedan como estan
//   node publicar.mjs enlace https://<servidor>            otro enlace para la contraseña del administrador; el de antes deja de valer
// PANAS_WR es la carpeta donde esta instalado wrangler. Se publica desde una carpeta temporal: aqui no queda nada de la cuenta.
import { spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { Resolver } from 'node:dns/promises';
import { cpSync, existsSync, mkdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
const AQUI = import.meta.dirname, WR = process.env.PANAS_WR, [que, dato] = process.argv.slice(2);
if (!WR || !(que === 'primera' && dato || que === 'actualizar' || que === 'enlace' && /^https:\/\/[a-z0-9.-]+$/.test(dato))) { console.log('Falta algo: arriba de este archivo pone cómo se usa.'); process.exit(2); }

// Si la cuenta aun no tiene nombre publico (<nombre>.workers.dev), la herramienta le pone el de la carpeta. Se ve en el
// programa y en los enlaces, asi que no puede ser el de una persona. Si ya es de alguien, se prueba el siguiente.
const NOMBRES = ['panas-crew', 'panascrew', 'panas-crew-boost', 'panas-crew-' + randomBytes(2).toString('hex')];
const raiz = join(tmpdir(), 'panas-publicar-' + process.pid), sale = join(raiz, 'sale.ndjson'), claves = join(raiz, 'claves.json');
const env = { ...process.env, WRANGLER_SEND_METRICS: 'false', WRANGLER_HIDE_BANNER: 'true', WRANGLER_OUTPUT_FILE_PATH: sale, WRANGLER_LOG_PATH: join(raiz, 'registro'), NO_COLOR: '1' };
const sinCorreos = t => String(t ?? '').replace(/\x1b\[[0-9;]*m/g, '').replace(/[\w.+-]+@[\w-]+\.[\w.]+/g, '<correo>'), espera = ms => new Promise(r => setTimeout(r, ms));
let cwd = '', codigo = 1;
const prepara = nombre => { cwd = join(raiz, nombre); for (const x of ['servidor', 'wrangler.jsonc']) cpSync(join(AQUI, x), join(cwd, x), { recursive: true }); };
const wrangler = (...a) => { const r = spawnSync(process.execPath, [join(WR, 'node_modules/wrangler/bin/wrangler.js'), ...a], { cwd, env, encoding: 'utf8', timeout: 240_000 }); return { bien: r.status === 0, dice: r.stdout ?? '', todo: sinCorreos(r.stdout) + sinCorreos(r.stderr) }; };
try {
  mkdirSync(raiz, { recursive: true }); prepara(NOMBRES[0]);
  const yo = JSON.parse(wrangler('whoami', '--json').dice || '{}');
  if (!yo.loggedIn) throw new Error('no se ha entrado en Cloudflare (wrangler login)');
  if (process.env.PANAS_NUNCA && new RegExp(process.env.PANAS_NUNCA, 'i').test(JSON.stringify(yo))) throw new Error('esta no es la cuenta. Hay que salir (wrangler logout) y entrar con la otra');
  if (yo.accounts?.length > 1 && !process.env.CLOUDFLARE_ACCOUNT_ID) throw new Error('hay ' + yo.accounts.length + ' cuentas: hay que elegir una con CLOUDFLARE_ACCOUNT_ID');
  const alta = que === 'actualizar' ? '' : randomBytes(32).toString('hex');
  if (alta) writeFileSync(claves, JSON.stringify({ ADMIN_ALTA: alta, ...(que === 'primera' && { ADMIN_NOMBRE: dato }) }), { mode: 0o600 });
  const sube = () => que === 'enlace' ? wrangler('secret', 'bulk', claves) : wrangler('deploy', ...(alta ? ['--secrets-file', claves] : []));
  let r = sube(); for (const n of NOMBRES.slice(1)) { if (r.bien || !/Could not automatically register/.test(r.todo)) break; prepara(n); r = sube(); }
  rmSync(claves, { force: true }); console.log(r.todo.trim()); if (!r.bien) throw new Error('la herramienta ha dado un error');
  const subido = existsSync(sale) && readFileSync(sale, 'utf8').trim().split('\n').map(l => JSON.parse(l)).findLast(x => x.type === 'deploy');
  const donde = que === 'enlace' ? dato : subido?.targets?.find(x => /^https:\/\/[a-z0-9.-]+$/.test(x)); if (!donde) throw new Error('está subido, pero no ha dicho en qué dirección');
  console.log('\nDirección: ' + donde); if (alta) console.log('Enlace para la contraseña del administrador (30 días, una sola vez): ' + donde + '/cambiar#' + alta);
  if (!process.env.PANAS_ENSAYO) {
    // Recien estrenada, la direccion aun no existe. Si se pregunta por ella antes de tiempo, el router de casa se aprende que
    // no existe y lo repite media hora: hasta que la sepan los de fuera, a el no se le pregunta.
    const dns = new Resolver(); dns.setServers(['1.1.1.1', '8.8.8.8']); let existe = false;
    for (const t = Date.now(); !existe && Date.now() - t < 240_000; existe || await espera(5000)) existe = await dns.resolve4(new URL(donde).hostname).then(l => l.length > 0, () => false);
    let va = false; for (const t = Date.now(); !va && Date.now() - t < 240_000; va || await espera(5000)) va = await fetch(donde).then(async x => (await x.text()) === 'Panas crew game boost', () => false);
    if (!va) throw new Error('está publicado, pero todavía no contesta: la primera vez puede tardar unos minutos. Después se comprueba con pruebas/nube.mjs');
    const n = spawnSync(process.execPath, ['--no-warnings', join(AQUI, 'pruebas/nube.mjs'), donde, ...(alta ? [alta] : [])], { encoding: 'utf8', timeout: 120_000 }); console.log(n.stdout + n.stderr); if (n.status !== 0) throw new Error('la comprobación no ha salido bien');
  }
  codigo = 0;
} catch (e) { console.log('NO: ' + e.message + '.'); }
finally { rmSync(raiz, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); }
await espera(300); process.exit(codigo);
