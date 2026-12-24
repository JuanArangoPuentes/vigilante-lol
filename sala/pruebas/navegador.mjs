// Participantes de mentira: ventanas de Edge invisibles y mudas, cada una con su "microfono" sacado de un archivo.
import { spawn, execFileSync } from 'node:child_process';
import { mkdirSync, readFileSync, existsSync, rmSync } from 'node:fs';
import { join } from 'node:path';
const EDGE = ['C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe', 'C:/Program Files/Microsoft/Edge/Application/msedge.exe'].find(existsSync);
export const espera = ms => new Promise(r => setTimeout(r, ms));
export async function hasta(que, ms = 15000) {
  for (const t = Date.now(); Date.now() - t < ms; await espera(150)) { const v = await que().catch(() => false); if (v) return v; }
  return false;
}
const abiertos = new Set();
export const cerrarTodos = () => Promise.all([...abiertos].map(p => p.cerrar()));
export class Participante {
  static async abrir(nombre, carpeta, sonido, url, extra = []) {
    const p = new Participante(), d = join(carpeta, 'edge-' + nombre + '-' + process.pid);
    mkdirSync(d, { recursive: true });
    Object.assign(p, { nombre, carpeta: d, n: 0, espera: new Map() });
    p.proceso = spawn(EDGE, ['--headless=new', '--remote-debugging-port=0', '--user-data-dir=' + d, '--no-first-run', '--no-default-browser-check', '--disable-sync', '--disable-extensions', '--disable-background-networking',
      '--mute-audio', '--window-size=980,680', '--autoplay-policy=no-user-gesture-required', '--disable-background-timer-throttling', '--use-fake-ui-for-media-stream', '--use-fake-device-for-media-stream', '--use-file-for-fake-audio-capture=' + sonido, ...extra, 'about:blank'], { stdio: 'ignore' });
    abiertos.add(p);                                            // desde ya: si algo falla, tambien hay que cerrarlo
    const f = join(d, 'DevToolsActivePort');
    if (!await hasta(async () => existsSync(f) && readFileSync(f, 'utf8').includes('\n'))) throw new Error('Edge no arranca: ' + nombre + ' (' + d + ')');
    const puerto = readFileSync(f, 'utf8').split('\n')[0];
    const hoja = await hasta(async () => (await (await fetch(`http://127.0.0.1:${puerto}/json/list`)).json()).find(x => x.type === 'page'));
    p.ws = new WebSocket(hoja.webSocketDebuggerUrl);
    await new Promise((r, x) => { p.ws.onopen = r; p.ws.onerror = x; });
    p.fallos = [];
    p.ws.onmessage = e => {
      const m = JSON.parse(e.data);
      if (m.id) { p.espera.get(m.id)?.(m); p.espera.delete(m.id); }
      else if (m.method === 'Runtime.exceptionThrown') p.fallos.push(m.params.exceptionDetails.exception?.description ?? m.params.exceptionDetails.text);
      else if (m.method === 'Runtime.consoleAPICalled' && ['error', 'warning'].includes(m.params.type)) p.fallos.push(m.params.args.map(a => a.value ?? a.description).join(' '));
      else if (m.method === 'Log.entryAdded' && m.params.entry.level === 'error') p.fallos.push(m.params.entry.text);
    };
    for (const x of ['Runtime.enable', 'Log.enable', 'Page.enable']) await p.orden(x);
    await p.orden('Page.addScriptToEvaluateOnNewDocument', { source: 'window.close = () => {};' });         // que «Salir» no cierre la hoja de la prueba
    if (url) await p.ir(url);
    return p;
  }
  orden(method, params = {}) { return new Promise(r => { const id = ++this.n; this.espera.set(id, r); this.ws.send(JSON.stringify({ id, method, params })); }); }
  /** Ejecuta algo en su pagina, como si lo hiciera la persona. */
  async di(expression) {
    const r = await this.orden('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true, userGesture: true });
    if (r.result?.exceptionDetails) throw new Error(this.nombre + ': ' + (r.result.exceptionDetails.exception?.description ?? r.result.exceptionDetails.text));
    return r.result?.result?.value;
  }
  async foto(f) { const r = await this.orden('Page.captureScreenshot', { format: 'png' }); (await import('node:fs')).writeFileSync(f, Buffer.from(r.result.data, 'base64')); }
  async ir(url) { await this.orden('Page.navigate', { url }); return hasta(() => this.di('!!globalThis.__sala?.red?.unida')); }
  pulsa(id) { return this.di(`document.getElementById(${JSON.stringify(id)}).click()`); }
  /** Cierra solo lo que abrio esta prueba. */
  async cerrar() {
    abiertos.delete(this);
    if (this.ws?.readyState === 1) await Promise.race([this.orden('Browser.close'), espera(1500)]);
    await espera(400);
    if (this.proceso.exitCode === null) try { execFileSync('taskkill', ['/pid', String(this.proceso.pid), '/t', '/f'], { stdio: 'ignore' }); } catch { /* ya se habia cerrado */ }
    await espera(300);
    try { rmSync(this.carpeta, { recursive: true, force: true, maxRetries: 5, retryDelay: 200 }); } catch { /* se queda en la carpeta temporal */ }
  }
}
