// La ventana de la sala.
import { Voz } from './voz.js';
import { Red, sala } from './red.js';
import { reales, corto } from './aparatos.js';

const $ = id => document.getElementById(id), guarda = localStorage;
const lee = (k, d) => { try { return JSON.parse(guarda.getItem(k)) ?? d; } catch { return d; } };
const pon = (k, v) => guarda.setItem(k, JSON.stringify(v));
const crea = (e, clase, texto) => { const x = document.createElement(e); if (clase) x.className = clase; if (texto != null) x.textContent = texto; return x; };

// El programa abre la ventana con el nombre y la clave ya puestos, detras de #: eso no sale del equipo.
const [suNombre, suClave] = (() => {
  const d = new URLSearchParams(location.hash.slice(1)).get('d');
  if (location.hash) history.replaceState(null, '', location.pathname);
  try { return new TextDecoder().decode(Uint8Array.from(atob(d.replace(/-/g, '+').replace(/_/g, '/')), c => c.charCodeAt(0))).split('\n'); } catch { return []; }
})();
$('nombre').value = suNombre ?? lee('nombre', '');
$('clave').value = suClave ?? lee('clave', '');

let voz, red, reloj, ultimaVoz = 0;
const caras = new Map();                                        // id de la persona -> lo que se ve y se oye de ella
const volumenes = lee('volumenes', {});

const avisa = (t, mal) => { $('aviso').textContent = t; $('aviso').className = mal ? 'mal' : ''; };
const porque = e => e?.name === 'NotAllowedError' ? 'El navegador no tiene permiso para usar el micrófono. Pulsa el candado de arriba y permítelo.'
  : e?.name === 'NotFoundError' ? 'No hay ningún micrófono conectado. Se puede escuchar, pero no hablar.'
  : e?.name === 'NotReadableError' ? 'Otro programa tiene ocupado el micrófono.' : 'No se pudo usar el micrófono: ' + (e?.message ?? e);

/** Un pitido corto cuando alguien entra o sale. */
function pita(hz) {
  const c = voz.ctx, o = new OscillatorNode(c, { frequency: hz }), g = new GainNode(c, { gain: 0.05 });
  g.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + 0.18);
  o.connect(g).connect(c.destination); o.start(); o.stop(c.currentTime + 0.2);
}

$('entrar').onsubmit = async e => {
  e.preventDefault();
  const nombre = $('nombre').value.trim(), clave = $('clave').value.trim();
  if (clave.length < 6) return avisa('La clave de la sala tiene que tener al menos 6 caracteres.', true);
  pon('nombre', nombre); pon('clave', clave);
  $('boton').disabled = true; avisa('Preparando el micrófono…');
  voz = new Voz(lee('fijos', {}), lee('limpieza', 'alta'));
  try { await voz.abrir(); if (voz.fallo) avisa(porque(voz.fallo), true); else avisa(''); }
  catch (x) { $('boton').disabled = false; return avisa(porque(x), true); }
  const estado = { micro: true, sonido: true, pantalla: false };
  red = new Red(`${location.protocol === 'http:' ? 'ws' : 'wss'}://${location.host}/sala/${await sala(clave)}`, nombre, voz.pista, estado);
  red.addEventListener('cambio', pinta);
  red.addEventListener('voz', x => suena(x.dato));
  red.addEventListener('seva', x => { caras.get(x.dato)?.caja.remove(); caras.get(x.dato)?.audio.remove(); caras.delete(x.dato); pita(330); });
  red.addEventListener('llena', () => { avisa('La sala está llena.', true); fuera(); });
  voz.addEventListener('cambio', aparatos); voz.addEventListener('sonido', () => { for (const c of caras.values()) alSonido(c.audio); alSonido($('pantalla')); alSonido(voz.ctx); });
  voz.addEventListener('hablando', () => $('yo')?.classList.toggle('habla', voz.hablando && estado.micro));
  alSonido(voz.ctx);                                            // tampoco los avisos: por los altavoces del equipo no sale nada si hay audífonos
  document.body.className = 'dentro'; aparatos(); pinta();
  red.entrar();
  reloj = setInterval(mira, 200);
};

function fuera() {
  clearInterval(reloj); red?.compartir(null); parar(); red?.salir(); voz?.cerrar();
  for (const c of caras.values()) { c.caja.remove(); c.audio.remove(); }
  caras.clear(); $('gente').replaceChildren(); $('visor').hidden = true; $('pantalla').srcObject = null;
  document.body.className = ''; $('boton').disabled = false;
}
$('salir').onclick = fuera;
addEventListener('pagehide', () => red?.salir());

// ---------------------------------------------------------------- sonido
const alSonido = a => { if (voz.sonido && a.setSinkId) a.setSinkId(voz.sonido.deviceId).catch(() => {}); };
function suena(p) {
  const c = cara(p);
  c.audio.srcObject = p.flujo; alSonido(c.audio);
  c.audio.play().catch(() => avisa('Haz clic en la ventana para oír la sala.', true));
}
addEventListener('click', () => { for (const c of caras.values()) if (c.audio.paused && c.audio.srcObject) c.audio.play().then(() => avisa('')).catch(() => {}); });

function aparatos() {
  $('usando').textContent = voz.fallo ? porque(voz.fallo) : `Micrófono: ${corto(voz.micro)}. Sonido: ${corto(voz.sonido)}.`;
  $('usando').title = `${voz.micro?.label ?? ''}\n${voz.sonido?.label ?? ''}`;
  for (const [id, tipo, k] of [['elige-micro', 'audioinput', 'micro'], ['elige-sonido', 'audiooutput', 'sonido']]) {
    const auto = crea('option', '', 'Automático (primero los audífonos)'); auto.value = '';
    $(id).replaceChildren(auto, ...reales(voz.lista ?? [], tipo).map(d => { const o = crea('option', '', d.label); o.value = d.label; return o; }));
    $(id).value = voz.fijos[k] ?? '';
  }
  $('limpieza').value = voz.limpieza;
}
for (const [id, k] of [['elige-micro', 'micro'], ['elige-sonido', 'sonido']]) $(id).onchange = e => { voz.fijos[k] = e.target.value || undefined; pon('fijos', voz.fijos); voz.revisar(); };
$('limpieza').onchange = e => { pon('limpieza', e.target.value); voz.limpiar(e.target.value); };

function boton(id, encendido, si, no) { $(id).textContent = encendido ? si : no; $(id).classList.toggle('apagado', !encendido); }
$('micro').onclick = () => {
  const si = !red.estado.micro; voz.silenciar(!si); red.decir({ micro: si });
  if (si && !red.estado.sonido) $('sonido').click();
  boton('micro', si, 'Silenciar', 'Activar micrófono'); pinta();
};
$('sonido').onclick = () => {
  const si = !red.estado.sonido; red.decir({ sonido: si });
  for (const c of caras.values()) c.audio.muted = !si;
  if (!si && red.estado.micro) $('micro').click();              // quien no oye tampoco habla, como en cualquier sala
  boton('sonido', si, 'Dejar de oír', 'Volver a oír'); pinta();
};

// ---------------------------------------------------------------- pantalla
function parar() { for (const t of red?.pantalla?.getTracks() ?? []) t.stop(); boton('compartir', true, 'Compartir pantalla', ''); }
$('compartir').onclick = async () => {
  if (red.pantalla) { parar(); return red.compartir(null); }
  const puede = navigator.mediaDevices.getSupportedConstraints();
  try {
    const f = await navigator.mediaDevices.getDisplayMedia({
      video: { width: { max: 1280 }, height: { max: 720 }, frameRate: { max: 30 } },
      audio: puede.restrictOwnAudio ? { restrictOwnAudio: true, echoCancellation: false, noiseSuppression: false, autoGainControl: false } : false      // el sonido del juego, sin devolver a la sala sus propias voces
    });
    const v = f.getVideoTracks()[0];
    v.contentHint = 'motion'; v.onended = () => { parar(); red.compartir(null); };
    await red.compartir(f);
    $('compartir').textContent = 'Dejar de compartir';
  } catch (e) { if (e.name !== 'NotAllowedError') avisa('No se pudo compartir la pantalla: ' + e.message, true); }
};
let mirando = null;
function mirar(p) {
  if (mirando) red.mirar(mirando, false);
  mirando = mirando === p ? null : p;
  if (mirando) { red.mirar(p, true); $('pantalla').srcObject = p.video; alSonido($('pantalla')); $('pantalla').play().catch(() => {}); }
  else $('pantalla').srcObject = null;
  $('visor').hidden = !mirando; pinta();
}
$('grande').onclick = () => $('visor').requestFullscreen();
// Con la ventana tapada o minimizada no se ve nada: se deja de pedir la imagen, y nadie gasta en enviarla.
document.addEventListener('visibilitychange', () => { if (mirando) red.mirar(mirando, !document.hidden); });

// ---------------------------------------------------------------- la gente
function cara(p) {
  let c = caras.get(p);
  if (c) return c;
  c = { caja: crea('li'), nombre: crea('span', 'nombre'), nota: crea('span', 'nota'), ver: crea('button', 'ver', 'Ver pantalla'), volumen: crea('input'), audio: new Audio() };
  c.ver.onclick = () => mirar(p);
  Object.assign(c.volumen, { type: 'range', min: 0, max: 1, step: 0.05, value: volumenes[p.nombre] ?? 1, title: 'Volumen de esta persona' });
  c.audio.volume = +c.volumen.value;
  c.volumen.oninput = () => { c.audio.volume = +c.volumen.value; volumenes[p.nombre] = +c.volumen.value; pon('volumenes', volumenes); };
  c.audio.muted = !red.estado.sonido; c.audio.autoplay = true;
  c.caja.append(c.nombre, c.nota, c.ver, c.volumen); $('gente').append(c.caja);
  caras.set(p, c); pita(520);
  return c;
}
function pinta() {
  if (!red) return;
  let yo = $('yo');
  if (!yo) { yo = crea('li'); yo.id = 'yo'; yo.append(crea('span', 'nombre'), crea('span', 'nota')); $('gente').prepend(yo); }
  yo.children[0].textContent = (red.nombre || 'Alguien') + ' (este equipo)';
  yo.children[1].textContent = !red.unida ? 'conectando…' : red.pantalla ? 'compartiendo pantalla' : !red.estado.micro ? 'silenciado' : '';
  yo.classList.toggle('mudo', !red.estado.micro);
  for (const p of red.gente.values()) {
    const c = cara(p), va = p.pc?.connectionState;
    c.nombre.textContent = p.nombre;
    c.nota.textContent = va !== 'connected' ? (va === 'failed' || va === 'disconnected' ? 'reconectando…' : 'conectando…') : !p.estado.sonido ? 'no oye' : !p.estado.micro ? 'silenciado' : p.lenta ?? '';
    c.caja.classList.toggle('mudo', !p.estado.micro);
    c.ver.hidden = !p.estado.pantalla; c.ver.textContent = mirando === p ? 'Dejar de ver' : 'Ver pantalla';
    if (mirando === p && p.estado.pantalla && !p.viendo && !document.hidden && va === 'connected') { red.mirar(p, true); $('pantalla').srcObject = p.video; }      // la llamada se rehizo
    if (mirando === p && !p.estado.pantalla) { mirando = null; $('visor').hidden = true; $('pantalla').srcObject = null; }
  }
  $('cuantos').textContent = red.unida ? `${red.gente.size + 1} en la sala` : 'Conectando con la sala…';
}
/** Quien habla (si la ventana se ve) y, cada 4 segundos, como va cada llamada. */
async function mira() {
  if (!document.hidden) for (const p of red.gente.values()) caras.get(p)?.caja.classList.toggle('habla', p.estado.micro && (p.oye?.getSynchronizationSources()[0]?.audioLevel ?? 0) > 0.01);
  if (performance.now() - ultimaVoz < 4000) return;
  ultimaVoz = performance.now();
  for (const p of red.gente.values()) {
    const q = await red.calidad(p);
    p.lenta = q && (q.pierde > 8 || q.ms > 250) ? `conexión floja (${q.ms.toFixed(0)} ms, pierde ${q.pierde.toFixed(0)}%)` : undefined;
  }
  pinta();
}

// Para las pruebas automaticas: solo cuenta lo que hay, no cambia nada.
globalThis.__sala = { get red() { return red; }, get voz() { return voz; }, caras };
