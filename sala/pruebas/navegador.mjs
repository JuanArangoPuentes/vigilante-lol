// Participantes de mentira: ventanas de Edge invisibles y mudas, cada una con su "microfono" sacado de un archivo.
import { execFileSync, spawn } from 'node:child_process';
import { mkdirSync, readFileSync, existsSync, rmSync } from 'node:fs';
import { constants, setPriority } from 'node:os';
import { join } from 'node:path';
const EDGE = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(existsSync);
// Las pruebas no salen a internet: lo que no se conteste aqui falla siempre, y no solo el dia en que el de fuera no quiera contestar.
const SOLA = 'MAP * ~NOTFOUND , EXCLUDE 127.0.0.1 , EXCLUDE localhost , EXCLUDE *.local';
/** Si este equipo tiene el navegador integrado de Windows, que es el de la ventana de verdad. */
export const hayVentana = () => ['HKLM\\SOFTWARE\\WOW6432Node', 'HKLM\\SOFTWARE', 'HKCU\\SOFTWARE'].some(r => { try { return /EBWebView/.test(execFileSync('reg', ['query', r + '\\Microsoft\\EdgeUpdate\\ClientState\\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}', '/v', 'EBWebView'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] })); } catch { return false; } });
export const espera = ms => new Promise(r => setTimeout(r, ms));
export async function hasta(que, ms = 15000) {
  for (const t = Date.now(); Date.now() - t < ms; await espera(150)) { const v = await que().catch(() => false); if (v) return v; }
  return false;
}
/** Un juego que llena el procesador, menos los nucleos que se diga, con la prioridad que el programa le da en partida. La prueba va por encima de el: si no, mediria su propia espera. */
export async function juego(libres = 0) {
  const { PRIORITY_HIGH: ALTA, PRIORITY_ABOVE_NORMAL: SOBRE } = constants.priority; setPriority(0, ALTA);
  const j = spawn(process.execPath, ['-e', `process.on('disconnect', () => process.exit()); setTimeout(() => process.exit(), 120_000); for (let i = require('node:os').availableParallelism() - ${libres}; i-- > 0;) new (require('node:worker_threads').Worker)('for (;;);', { eval: true });`], { stdio: ['ignore', 'ignore', 'ignore', 'ipc'] });
  setPriority(j.pid, SOBRE); await espera(1500); return j;
}
/** Un Edge de prueba no tiene quien le de su turno, como hace el programa con su ventana. Se le da, para que lo que se mida sea lo demas. */
export const darTurno = p => execFileSync('powershell', ['-NoProfile', '-Command', `$ErrorActionPreference = 'SilentlyContinue'; Get-CimInstance Win32_Process -Filter "Name='msedge.exe'" | ? { $_.ProcessId -eq ${p.proceso.pid} -or $_.ParentProcessId -eq ${p.proceso.pid} } | % { (Get-Process -Id $_.ProcessId).PriorityClass = 'AboveNormal' }; exit 0`]);
const abiertos = new Set();
export const cerrarTodos = () => Promise.all([...abiertos].map(p => p.cerrar()));
// Si quien lanza las pruebas se corta o se cansa de esperar, o algo falla donde nadie lo mira, no se quedan navegadores abiertos.
const acaba = async () => { await Promise.race([cerrarTodos(), espera(8000)]); process.exit(1); };
if (process.channel) { process.once('disconnect', acaba); process.channel.unref(); }
process.once('unhandledRejection', e => { console.log('  FALLO  ' + (e?.stack ?? e)); acaba(); });
export class Participante {
  static async abrir(nombre, carpeta, sonido, url, extra = [], antes = null, otra = '') {
    const p = new Participante(), d = join(carpeta, 'edge-' + nombre + otra + '-' + process.pid);
    mkdirSync(d, { recursive: true });
    Object.assign(p, { nombre, carpeta: d, n: 0, espera: new Map() });
    // Sin esto, cada Edge invisible le deja al Explorador de Windows una ventanita de Alt+Tab que no se va hasta reiniciar. Solo vale la ultima lista que se le da, asi que va en la misma.
    const NO = '--disable-features=', sin = extra.findLast(x => x.startsWith(NO)) ?? NO; extra = [...extra.filter(x => !x.startsWith(NO)), sin + (sin === NO ? '' : ',') + 'msWindowTabManagerPublic'];
    p.proceso = spawn(EDGE, ['--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + d, '--no-first-run', '--no-default-browser-check', '--disable-sync', '--disable-extensions', '--disable-background-networking', '--host-resolver-rules=' + SOLA,
      '--mute-audio', '--window-size=980,680', '--autoplay-policy=no-user-gesture-required', '--disable-background-timer-throttling', '--use-fake-ui-for-media-stream', '--use-fake-device-for-media-stream', '--use-file-for-fake-audio-capture=' + sonido, ...extra, 'about:blank'], { stdio: 'ignore' });
    // Muy de vez en cuando un Edge invisible arranca sin ninguna pagina. No es lo que se prueba: se abre otro, una sola vez.
    try { await p.engancha(join(d, 'DevToolsActivePort')); }
    catch (e) { if (otra) throw e; console.log(`         (${e.message}: se abre otro)`); await p.cerrar(); return Participante.abrir(nombre, carpeta, sonido, url, extra, antes, '-2'); }
    await p.orden('Page.addScriptToEvaluateOnNewDocument', { source: 'window.close = () => {};' });         // que «Salir» no cierre la hoja de la prueba
    await antes?.(p);
    if (url) await p.ir(url);
    return p;
  }
  /** La ventana de verdad, la que abre el programa (VentanaWeb.cs), fuera de la pantalla. Con opciones, a la vista y con ellas. */
  static async ventana(exe, nombre, carpeta, sonido, url, opciones = '') {
    // Con permisos altos, como en GitHub, Windows no admite mas de 1.024 letras en la orden del navegador: la acaba dando el Explorador, y el navegador ya no cuelga de la ventana como en la de verdad. Por eso aqui los nombres y las opciones son cortos.
    const p = new Participante(), d = join(carpeta, 'v-' + nombre + '-' + process.pid), datos = join(d, 'sala', 'ventana');
    mkdirSync(datos, { recursive: true });
    Object.assign(p, { nombre, propia: true, carpeta: d, n: 0, espera: new Map() });
    p.proceso = spawn(exe, ['--sala', url], { stdio: 'ignore', env: { ...process.env, PANAS_DATOS: d, PANAS_LEJOS: opciones ? '0' : process.env.PANAS_SITIO ?? '1', WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: '--host-resolver-rules="MAP * ~NOTFOUND,EXCLUDE 127.0.0.1" --remote-debugging-port=0 --mute-audio --use-fake-device-for-media-stream --use-file-for-fake-audio-capture=' + sonido + ' ' + opciones } });
    try { await p.engancha(join(datos, 'EBWebView', 'DevToolsActivePort'), url); }
    catch (e) { const f = join(d, 'registro.txt'); throw new Error(`${e.message}; ${existsSync(join(datos, 'EBWebView')) ? 'el navegador se abrió' : 'sin navegador'}; la ventana ${p.proceso.exitCode === null ? 'sigue' : 'salió con ' + p.proceso.exitCode}; dice: ${existsSync(f) ? readFileSync(f, 'utf8').trim().slice(-800) : 'nada'}`); }
    return p;
  }
  /** @param url con dos ventanas en el mismo navegador, cual de las dos */
  async engancha(f, url) {
    const p = this;
    abiertos.add(p);                                            // desde ya: si algo falla, tambien hay que cerrarlo
    if (!await hasta(async () => existsSync(f) && readFileSync(f, 'utf8').includes('\n'), 30_000)) throw new Error('no arranca: ' + p.nombre + ' (' + f + ')');
    const puerto = p.puerto = readFileSync(f, 'utf8').split('\n')[0];
    const hoja = await hasta(async () => (await (await fetch(`http://127.0.0.1:${puerto}/json/list`)).json()).find(x => x.type === 'page' && x.webSocketDebuggerUrl && (!url || x.url === url)), 30_000);
    if (!hoja) throw new Error('sin ninguna página: ' + p.nombre);
    p.ws = new WebSocket(hoja.webSocketDebuggerUrl);
    await new Promise((r, x) => { p.ws.onopen = r; p.ws.onerror = x; });
    const suyas = p.espera = new Map();                          // si se cierra la pagina, lo que se le hubiera pedido ya no lo contesta nadie
    p.ws.onclose = () => { for (const { x } of suyas.values()) x(new Error(p.nombre + ': se ha cerrado sin contestar')); suyas.clear(); };
    p.fallos = [];
    p.ws.onmessage = e => {
      const m = JSON.parse(e.data);
      if (m.id) { suyas.get(m.id)?.r(m); suyas.delete(m.id); }
      else if (m.method === 'Fetch.requestPaused') p.alPedir(m).catch(() => {});
      else if (m.method === 'Runtime.exceptionThrown') p.fallos.push(m.params.exceptionDetails.exception?.description ?? m.params.exceptionDetails.text);
      else if (m.method === 'Runtime.consoleAPICalled' && ['error', 'warning'].includes(m.params.type)) p.fallos.push(m.params.args.map(a => a.value ?? a.description).join(' '));
      else if (m.method === 'Log.entryAdded' && m.params.entry.level === 'error') p.fallos.push(m.params.entry.text);
    };
    for (const x of ['Runtime.enable', 'Log.enable', 'Page.enable']) await p.orden(x);
  }
  /** Contesta en lugar de un servicio de fuera. f(url) devuelve { tipo, cuerpo (Buffer) }. */
  async responde(patron, f) {
    this.alPedir = async m => {
      const r = f(m.params.request.url), b = r.cuerpo, t = /bytes=(\d+)-(\d*)/.exec(m.params.request.headers.Range ?? ''), a = t ? +t[1] : 0, z = t && t[2] ? Math.min(+t[2], b.length - 1) : b.length - 1;
      await this.orden('Fetch.fulfillRequest', { requestId: m.params.requestId, responseCode: t ? 206 : 200, responseHeaders: Object.entries({ 'Content-Type': r.tipo, 'Access-Control-Allow-Origin': '*', 'Accept-Ranges': 'bytes', 'Content-Length': String(z - a + 1), ...(t && { 'Content-Range': `bytes ${a}-${z}/${b.length}` }) }).map(([name, value]) => ({ name, value })), body: b.subarray(a, z + 1).toString('base64') });
    };
    await this.orden('Fetch.enable', { patterns: [{ urlPattern: patron }] });
  }
  orden(method, params = {}) { return new Promise((r, x) => { if (this.ws.readyState !== 1) return x(new Error(this.nombre + ': ya está cerrada')); const id = ++this.n; this.espera.set(id, { r, x }); this.ws.send(JSON.stringify({ id, method, params })); }); }
  /** Ejecuta algo en su pagina, como si lo hiciera la persona. */
  async di(expression) {
    const r = await this.orden('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true, userGesture: true });
    if (r.result?.exceptionDetails) throw new Error(this.nombre + ': ' + (r.result.exceptionDetails.exception?.description ?? r.result.exceptionDetails.text));
    return r.result?.result?.value;
  }
  /** Por que aparatos esta saliendo sonido, lo haga la pagina que lo haga: lo cuenta el propio navegador en la suya para programadores. */
  async salidas() {
    const h = await (await fetch(`http://127.0.0.1:${this.puerto}/json/new?edge://media-internals`, { method: 'PUT' })).json(), w = new WebSocket(h.webSocketDebuggerUrl); await new Promise(r => { w.onopen = r; });
    const r = new Promise(r => { w.onmessage = e => { const m = JSON.parse(e.data); if (m.id === 1) r(m.result.result.value ?? []); }; });
    w.send(JSON.stringify({ id: 1, method: 'Runtime.evaluate', params: { awaitPromise: true, returnByValue: true, expression: `(async () => {
      const e = ms => new Promise(r => setTimeout(r, ms)), l = []; await e(600); document.getElementById('audio-tab-button').click(); await e(200);
      for (const x of document.querySelectorAll('#audio-output-stream-list .tree-item-header')) { x.click(); await e(60); const t = document.getElementById('audio-property-table').innerText; if (/status\\s+"started"/.test(t)) l.push(/device_id\\s+"([^"]*)"/.exec(t)?.[1]); } return l; })()` } }));
    const l = await r; await fetch(`http://127.0.0.1:${this.puerto}/json/close/${h.id}`); return l;
  }
  async foto(f) { const r = await this.orden('Page.captureScreenshot', { format: 'png' }); (await import('node:fs')).writeFileSync(f, Buffer.from(r.result.data, 'base64')); }
  async ir(url) {
    await this.orden('Page.navigate', { url });
    const llega = await hasta(() => this.di(`location.hash === '#admin' ? !!document.querySelector('#admin h1') : location.hash === '#musica' ? !!globalThis.__sala?.musica : !!globalThis.__sala?.red?.unida`));
    if (!llega) console.log(`         (${this.nombre} no llega a ${url}: ${this.fallos.slice(-2).join(' | ') || 'sin errores'})`);          // a veces es a proposito; si no, aqui se ve por que
    return llega;
  }
  pulsa(id) { return this.di(`document.getElementById(${JSON.stringify(id)}).click()`); }
  /** «Salir» cierra la ventana, a veces antes de que llegue a contestar. */
  sal() { return this.pulsa('salir').catch(() => {}); }
  /** Cierra solo lo que abrio esta prueba. */
  async cerrar() {
    abiertos.delete(this);
    if (this.ws?.readyState === 1 && !this.propia) await Promise.race([this.orden('Browser.close').catch(() => {}), espera(1500)]);          // la ventana propia volveria a abrir el suyo: se va con ella
    if (!this.propia) await espera(400);
    // Solo su proceso; los demas de ese Edge se van con el. Con «taskkill /t» caeria cualquier programa que tuviera por padre a uno ya cerrado con el mismo numero.
    if (this.proceso.exitCode === null) { const fuera = new Promise(r => this.proceso.once('exit', r)); this.proceso.kill(); await Promise.race([fuera, espera(3000)]); }
    await espera(300);
    try { rmSync(this.carpeta, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); } catch { /* se queda en la carpeta temporal */ }
  }
}
