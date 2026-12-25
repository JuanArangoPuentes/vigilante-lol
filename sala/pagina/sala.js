// La ventana de la sala.
import { Programa } from './programa.js';
import { Voz } from './voz.js';
import { Red, CALIDAD } from './red.js';
import { api, panel } from './admin.js';
import { Charla, pesa, avance } from './charla.js';
import { reales, corto } from './aparatos.js';
import { Musica } from './musica.js';
import { Listas } from './listas.js';
import { monta } from './pestana.js';

const $ = id => document.getElementById(id);
const crea = (e, clase, texto) => { const x = document.createElement(e); if (clase) x.className = clase; if (texto != null) x.textContent = texto; return x; };
const avisa = (t, mal) => { $('aviso').textContent = t; $('aviso').className = mal ? 'mal' : ''; };

// Lo de fabrica: se entra y se habla. Lo demas lo cambia cada uno en Configuracion.
const aj = { modo: 'voz', vk: 0, tecla: '', ruido: 'alta', miVoz: 100, otros: 100, micro: '', sonido: '', calidad: 'fluida', musica: 50, volumenes: {} };
let guardando;
const guarda = () => { clearTimeout(guardando); guardando = setTimeout(() => programa.decir({ t: 'ajustes', ajustes: aj }), 400); };

const programa = new Programa(), caras = new Map(), estado = { micro: true, sonido: true, pantalla: false, juego: false, musica: false };
let yo, voz, red, charla, musica, listas, pestana, reloj, ultima = 0, mirando = null;

// ---------------------------------------------------------------- entrar y salir
const porque = e => e?.name === 'NotAllowedError' ? 'No hay permiso para usar el micrófono: se puede escuchar, pero no hablar. Se permite en el candado de la barra de esta ventana.'
  : e?.name === 'NotFoundError' ? 'No hay ningún micrófono conectado: se puede escuchar, pero no hablar.'
  : e?.name === 'NotReadableError' ? 'Otro programa tiene ocupado el micrófono.' : 'No se pudo usar el micrófono: ' + (e?.message ?? e);

async function entrar() {
  $('volver').hidden = true; $('dice').textContent = 'Entrando en la sala…'; avisa('');
  voz = new Voz({ fijos: { micro: aj.micro, sonido: aj.sonido }, limpieza: aj.ruido, volumen: aj.miVoz / 100, conTecla: aj.modo === 'tecla' });
  try { await voz.abrir(); } catch (e) { voz.fallo = e; }
  if (voz.fallo) avisa(porque(voz.fallo), true);
  Object.assign(estado, { micro: true, sonido: true, pantalla: false, musica: false });
  const quien = { nombre: yo.usuario, codigo: yo.codigo, sesion: yo.sesion };
  red = new Red(`${yo.servidor}/sala/${yo.sala.id}`, quien, voz.pista, estado);
  red.calidadPantalla = aj.calidad;
  charla = new Charla(red, quien); charla.jugando = estado.juego;
  conMusica(red, quien);
  red.addEventListener('sonido', e => { const c = cara(e.dato); c.otro.srcObject = e.dato.otro; alSonido(c.otro); otros(); });
  red.addEventListener('cambio', pinta);
  red.addEventListener('voz', e => suena(e.dato));
  red.addEventListener('seva', e => { const c = caras.get(e.dato); c?.caja.remove(); c?.audio.pause(); c?.otro.pause(); caras.delete(e.dato); if (mirando === e.dato) cierraVisor(); pita(330); });
  red.addEventListener('fuera', e => fuera({ llena: 'La sala está llena: caben 10 personas a la vez.', otra: 'Se ha entrado en la sala con esta cuenta desde otra ventana u otro equipo.', usuario: 'Hay que volver a entrar con la cuenta en el programa.', expulsado: 'El administrador ha sacado esta cuenta de la sala.', sala: 'Esta sala ya no existe.' }[e.dato]));
  red.addEventListener('permisos', permisos);
  charla.addEventListener('historia', e => historial(e.dato.primera)); charla.addEventListener('nochat', () => avisa('El administrador no permite a esta cuenta escribir en el chat.', true)); charla.addEventListener('foto', e => tarjeta(e.dato.id));
  charla.addEventListener('mensaje', e => llega(e.dato.m, e.dato.mueve, e.dato.mio)); charla.addEventListener('avance', e => progresa(e.dato));
  voz.addEventListener('cambio', aparatos); voz.addEventListener('sonido', sonidos); voz.addEventListener('nivel', nivel);
  voz.addEventListener('hablando', () => $('yo')?.classList.toggle('habla', voz.hablando && estado.micro));
  document.body.className = 'dentro';
  boton('micro', true, 'Silenciar', 'Activar micrófono'); boton('sonido', true, 'Dejar de oír', 'Volver a oír');
  sonidos(); aparatos(); historial(true); pinta(); tecla();
  red.entrar(); reloj = setInterval(mira, 200);
}
function fuera(texto) {
  if (!red) return;
  clearInterval(reloj); parar(); callaPrograma(); musica.cerrar(); cierraVisor(); red.salir(); voz.cerrar(); programa.decir({ t: 'tecla', vk: 0 });
  for (const c of caras.values()) { c.audio.pause(); c.otro.pause(); }
  caras.clear(); $('gente').replaceChildren(); red = null;
  document.body.className = 'fuera'; avisa(''); $('dice').textContent = texto ?? 'Se ha salido de la sala.'; $('volver').hidden = false;
}
$('volver').onclick = entrar;
$('salir').onclick = () => { fuera(); window.close(); };
addEventListener('pagehide', () => red?.salir());

/** Un pitido corto: alguien entra, sale o escribe. */
function pita(hz) {
  const c = voz?.ctx; if (c?.state !== 'running') return;
  const o = new OscillatorNode(c, { frequency: hz }), g = new GainNode(c, { gain: 0.04 * aj.otros / 100 });
  g.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + 0.16);
  o.connect(g).connect(c.destination); o.start(); o.stop(c.currentTime + 0.18);
}

// ---------------------------------------------------------------- sonido
const alSonido = a => { if (voz.sonido && a.setSinkId) a.setSinkId(voz.sonido.deviceId).catch(() => {}); };
function sonidos() { for (const c of caras.values()) { alSonido(c.audio); alSonido(c.otro); } alSonido(musica.audio); alSonido(voz.ctx); }      // si hay audífonos, por los altavoces del equipo no sale nada
function volumen(p) { const c = caras.get(p); if (c) c.audio.volume = (aj.volumenes[p.codigo] ?? 100) / 100 * aj.otros / 100; }
function suena(p) {
  const c = cara(p); c.audio.srcObject = p.flujo; alSonido(c.audio); volumen(p);
  c.audio.play().catch(() => avisa('Haz clic en la ventana para oír la sala.', true));
}
addEventListener('click', () => { for (const c of caras.values()) if (c.audio.paused && c.audio.srcObject) c.audio.play().then(() => avisa('')).catch(() => {}); });
function boton(id, encendido, si, no) { $(id).textContent = encendido ? si : no; $(id).classList.toggle('apagado', !encendido); }
/** Lo que el administrador deja hacer a esta cuenta. */
function permisos() {
  voz.silenciar(red.mudo || !estado.micro); $('micro').disabled = red.mudo; $('texto').disabled = $('enviar').disabled = $('adjuntar').disabled = red.sinchat;
  $('texto').placeholder = red.sinchat ? 'El administrador no permite escribir a esta cuenta' : 'Escribe un mensaje'; pinta();
}
$('micro').onclick = () => {
  if (red.mudo) return;
  const si = !estado.micro; voz.silenciar(!si); red.decir({ micro: si });
  if (si && !estado.sonido) $('sonido').click();
  boton('micro', si, 'Silenciar', 'Activar micrófono'); pinta();
};
$('sonido').onclick = () => {
  const si = !estado.sonido; red.decir({ sonido: si });
  for (const [p, c] of caras) c.audio.muted = !si || p.mudo;
  otros();
  if (!si && estado.micro) $('micro').click();                  // quien no oye tampoco habla
  boton('sonido', si, 'Dejar de oír', 'Volver a oír'); pinta();
};

// ---------------------------------------------------------------- configuracion
function aparatos() {
  $('usando').textContent = voz.fallo ? '' : `Micrófono: ${corto(voz.micro)}. Sonido: ${corto(voz.sonido)}.`;
  $('usando').title = `${voz.micro?.label ?? ''}\n${voz.sonido?.label ?? ''}`;
  for (const [id, tipo, k] of [['elige-micro', 'audioinput', 'micro'], ['elige-sonido', 'audiooutput', 'sonido']]) {
    const op = (v, t) => { const o = crea('option', '', t); o.value = v; return o; };
    $(id).replaceChildren(op('', 'Automático: los audífonos si hay'), ...reales(voz.lista ?? [], tipo).map(d => op(d.label, d.label)));
    $(id).value = aj[k]; if ($(id).selectedIndex < 0) $(id).value = '';
  }
}
for (const [id, k] of [['elige-micro', 'micro'], ['elige-sonido', 'sonido']]) $(id).onchange = e => { aj[k] = e.target.value; voz.fijos[k] = aj[k]; guarda(); voz.revisar(); };
$('ruido').onchange = e => { aj.ruido = e.target.value; guarda(); voz.limpiar(aj.ruido); };
$('calidad').onchange = e => { aj.calidad = red.calidadPantalla = e.target.value; guarda(); };
const dial = (id, k, alMover) => { $(id).oninput = e => { aj[k] = +e.target.value; e.target.parentNode.querySelector('output').textContent = aj[k] + ' %'; guarda(); alMover(); }; };
dial('mi-voz', 'miVoz', () => voz.subir(aj.miVoz / 100));
dial('los-demas', 'otros', () => { for (const p of caras.keys()) volumen(p); });
function nivel() { $('medidor').firstChild.style.width = Math.max(0, Math.min(100, (voz.nivel + 60) * 1.8)) + '%'; $('medidor').classList.toggle('pasa', !!voz.hablando); }
$('configurar').onclick = () => {
  for (const r of document.getElementsByName('modo')) r.checked = r.value === aj.modo;
  $('ruido').value = aj.ruido; $('calidad').value = aj.calidad;
  for (const [id, k] of [['mi-voz', 'miVoz'], ['los-demas', 'otros']]) { $(id).value = aj[k]; $(id).parentNode.querySelector('output').textContent = aj[k] + ' %'; }
  tecla(); voz.medir(true); $('config').showModal();
};
$('cerrar-config').onclick = () => $('config').close();
$('config').onclose = () => { voz.medir(false); eligiendo = false; tecla(); };

// La tecla la mira el programa, no esta ventana: con un juego delante, la ventana no se entera de lo que se pulsa.
let eligiendo = false;
const RATON = { 1: [4, 'Botón central del ratón'], 3: [5, 'Botón lateral del ratón (atrás)'], 4: [6, 'Botón lateral del ratón (adelante)'] };
const NOMBRES = { ' ': 'Espacio', Control: 'Ctrl', Shift: 'Mayús', CapsLock: 'Bloq Mayús', AltGraph: 'Alt Gr', ArrowUp: 'Flecha arriba', ArrowDown: 'Flecha abajo', ArrowLeft: 'Flecha izquierda', ArrowRight: 'Flecha derecha', Tab: 'Tabulador', Enter: 'Intro' };
function tecla() {
  $('tecla').textContent = eligiendo ? 'Pulsa la tecla…' : aj.vk ? `Tecla: ${aj.tecla}. Cambiar` : 'Elegir la tecla';
  $('tecla').classList.toggle('oye', eligiendo);
  voz?.usarTecla(aj.modo === 'tecla'); programa.decir({ t: 'tecla', vk: aj.modo === 'tecla' ? aj.vk : 0 });
}
function elegida(vk, nombre) { Object.assign(aj, { vk, tecla: nombre, modo: 'tecla' }); eligiendo = false; for (const r of document.getElementsByName('modo')) r.checked = r.value === 'tecla'; guarda(); tecla(); pinta(); }
$('tecla').onclick = () => { eligiendo = true; tecla(); };
for (const r of document.getElementsByName('modo')) r.onchange = () => { aj.modo = r.value; if (aj.modo === 'tecla' && !aj.vk) eligiendo = true; guarda(); tecla(); pinta(); };
addEventListener('keydown', e => { if (!eligiendo) return; e.preventDefault(); e.stopPropagation(); if (e.key === 'Escape') { eligiendo = false; return tecla(); } if (e.keyCode) elegida(e.keyCode, NOMBRES[e.key] ?? (e.key.length === 1 ? e.key.toUpperCase() : e.key)); }, true);
addEventListener('mousedown', e => { if (eligiendo && RATON[e.button]) { e.preventDefault(); elegida(...RATON[e.button]); } }, true);
/** Escribiendo en el chat, la eme es una eme. */
const escribiendo = () => document.hasFocus() && document.activeElement === $('texto') && (aj.vk === 32 || (aj.vk >= 48 && aj.vk <= 90) || aj.vk >= 186);
programa.addEventListener('tecla', e => voz?.pulsar(e.dato.si && !escribiendo()));
programa.addEventListener('juego', e => { estado.juego = e.dato.si; red?.decir({ juego: e.dato.si }); if (charla) charla.jugando = e.dato.si; });
programa.addEventListener('otra', () => { if (!red) { musica?.cerrar(); document.body.className = 'fuera'; $('dice').textContent = 'La música se ha abierto en otra ventana.'; } });
programa.addEventListener('cerrado', () => { voz?.pulsar(false); if (red && aj.modo === 'tecla') avisa('El programa se ha cerrado y la tecla para hablar no funciona. En Configuración se puede hablar sin tecla.', true); });

// ---------------------------------------------------------------- pantalla
function parar() { for (const t of red?.pantalla?.getTracks() ?? []) t.stop(); $('compartir').textContent = 'Compartir pantalla o ventana'; }
$('compartir').onclick = async () => {
  if (red.pantalla) { parar(); return red.compartir(null); }
  const c = CALIDAD[aj.calidad], puede = navigator.mediaDevices.getSupportedConstraints();
  try {
    // Windows ensena todas las ventanas abiertas, cada una con su miniatura, y aparte la pantalla entera.
    const f = await navigator.mediaDevices.getDisplayMedia({
      video: { displaySurface: 'window', width: { max: c.ancho }, height: { max: c.alto }, frameRate: { max: c.maxFramerate } },
      audio: puede.restrictOwnAudio ? { restrictOwnAudio: true, echoCancellation: false, noiseSuppression: false, autoGainControl: false } : false,      // con el sonido del juego, sin devolver a la sala sus propias voces
      windowAudio: 'window', systemAudio: 'include', monitorTypeSurfaces: 'include', selfBrowserSurface: 'exclude', surfaceSwitching: 'exclude'
    });
    const v = f.getVideoTracks()[0];
    v.contentHint = 'motion'; v.onended = () => { parar(); red?.compartir(null); };
    await red.compartir(f); $('compartir').textContent = 'Dejar de compartir';
  } catch (e) { if (e.name !== 'NotAllowedError') avisa('No se pudo compartir: ' + e.message, true); }
};
function cierraVisor() { mirando = null; $('pantalla').srcObject = null; $('visor').hidden = true; otros(); }
function mirar(p) {
  const antes = mirando;
  if (antes) { red.mirar(antes, false); cierraVisor(); }
  if (antes !== p) { mirando = p; $('de').textContent = 'Pantalla de ' + p.nombre; $('visor').hidden = false; pide(p); }
  pinta();
}
function pide(p) { red.mirar(p, true); $('pantalla').srcObject = p.video; $('pantalla').muted = true; $('pantalla').play().catch(() => {}); otros(); }
$('grande').onclick = () => $('pantalla').requestFullscreen();
$('suena').oninput = otros;
// Con la ventana tapada o minimizada no se ve nada: se deja de pedir la imagen y nadie gasta en enviarla.
document.addEventListener('visibilitychange', () => { if (mirando) { if (document.hidden) red.mirar(mirando, false); else pide(mirando); } if (!document.hidden && red) pinta(); });

// ---------------------------------------------------------------- musica
function conMusica(r, quien) {
  musica = new Musica(r, r && charla, quien); musica.volumen = aj.musica / 100;
  listas ??= new Listas(programa, yo.listas);
  pestana = monta({ musica, listas, programa, yo, avisa, enSala: () => !!red });
  $('volumen-musica').value = aj.musica;
}
$('volumen-musica').oninput = e => { aj.musica = +e.target.value; musica.volumen = aj.musica / 100; otros(); guarda(); };
setInterval(() => pestana?.tiempo(), 1000);
function verMusica(si) {
  $('musica').hidden = !si; $('mensajes').hidden = $('escribir').hidden = si;
  $('ver-chat').setAttribute('aria-selected', !si); $('ver-musica').setAttribute('aria-selected', si);
  if (!si) $('mensajes').scrollTop = 1e9;
}
$('ver-chat').onclick = () => verMusica(false); $('ver-musica').onclick = () => verMusica(true);
/** El otro sonido de cada persona: el del programa que comparte con todos, o el de su pantalla si se esta mirando. */
function otros() {
  for (const [p, c] of caras) {
    const musica = p.estado.musica, si = estado.sonido && (musica || mirando === p);
    c.otro.muted = !si; c.otro.volume = musica ? aj.musica / 100 : $('suena').value / 100;
    if (si && c.otro.srcObject && c.otro.paused) c.otro.play().catch(() => {});
  }
}
// El sonido de otro programa lo capta Panas crew game boost, que ve cuales estan sonando, y aqui se manda a todos.
let grifo = null;
function callaPrograma() {
  $('suenan').hidden = true; $('compartir-sonido').textContent = 'Compartir el sonido de un programa';
  if (!red?.programa) return;
  programa.alSonar = null; programa.decir({ t: 'capta', pid: 0 }); red.sonar(null); grifo?.disconnect(); grifo = null; $('pista').textContent = '';
}
$('compartir-sonido').onclick = () => { if (red.programa) return callaPrograma(); if ($('suenan').hidden) programa.decir({ t: 'suenan', pid: 0 }); else $('suenan').hidden = true; };
programa.addEventListener('suenan', e => {
  const l = e.dato.l, d = $('suenan'); d.hidden = false;
  d.replaceChildren(crea('span', '', l.length ? '¿Cuál?' : 'Ahora mismo no suena ningún programa. Pon la canción y vuelve a pulsar.'), ...l.map(p => { const b = crea('button', '', p.nombre); b.type = 'button'; b.onclick = () => captar(p); return b; }));
});
async function captar(p) {
  $('suenan').hidden = true;
  await voz.ctx.audioWorklet.addModule('grifo.js');
  const sale = new MediaStreamAudioDestinationNode(voz.ctx, { channelCount: 2 });
  grifo = new AudioWorkletNode(voz.ctx, 'grifo', { numberOfInputs: 0, outputChannelCount: [2] }); grifo.connect(sale);
  sale.stream.getAudioTracks()[0].contentHint = 'music';
  programa.alSonar = d => grifo?.port.postMessage(d, [d]);
  programa.decir({ t: 'capta', pid: p.pid }); await red.sonar(sale.stream);
  $('compartir-sonido').textContent = 'Dejar de compartir el sonido'; $('pista').textContent = `La sala está oyendo ${p.nombre}.`;
}
programa.addEventListener('nocapta', e => { callaPrograma(); avisa(e.dato.por, true); });

// ---------------------------------------------------------------- la gente
function cara(p) {
  let c = caras.get(p);
  if (c) return c;
  c = { caja: crea('li'), nombre: crea('span', 'nombre'), nota: crea('span', 'nota'), ver: crea('button', 'ver'), ajusta: crea('button', 'ajusta suave', 'Moderar'), volumen: crea('input'), audio: new Audio(), otro: new Audio() };
  c.otro.muted = true;
  c.ver.type = 'button'; c.ver.onclick = () => mirar(p);
  Object.assign(c.volumen, { type: 'range', min: 0, max: 100, step: 5, value: aj.volumenes[p.codigo] ?? 100, title: 'Volumen de esta persona' });
  c.volumen.setAttribute('aria-label', 'Volumen de ' + p.nombre);
  c.volumen.oninput = () => { aj.volumenes[p.codigo] = +c.volumen.value; volumen(p); guarda(); };
  c.audio.muted = !estado.sonido;
  c.ajusta.type = 'button'; c.ajusta.onclick = () => moderar(p);
  c.caja.append(c.nombre, c.nota, c.volumen, c.ver, c.ajusta); $('gente').append(c.caja);
  caras.set(p, c); pita(520);
  return c;
}
const nota = (codigo, ...l) => [codigo, ...l.filter(Boolean)].join(' · ');
function pinta() {
  if (!red) return;
  let mia = $('yo');
  if (!mia) { mia = crea('li'); mia.id = 'yo'; mia.append(crea('span', 'nombre'), crea('span', 'nota')); $('gente').prepend(mia); }
  mia.children[0].textContent = yo.usuario;
  mia.children[1].textContent = nota(yo.codigo, red.pantalla && 'compartiendo', red.mudo ? 'silenciado por el administrador' : !estado.micro ? 'silenciado' : aj.modo === 'tecla' ? (aj.vk ? 'habla con ' + aj.tecla : 'falta elegir la tecla') : '');
  mia.classList.toggle('mudo', !estado.micro || red.mudo); mia.children[0].classList.toggle('jefe', !!yo.admin); $('nombre-sala').textContent = red.nombre ?? yo.sala.nombre;
  for (const p of red.gente.values()) {
    const c = cara(p), va = p.pc?.connectionState;
    c.nombre.textContent = p.nombre;
    c.nota.textContent = nota(p.codigo, va !== 'connected' ? (va === 'failed' || va === 'disconnected' ? 'reconectando…' : 'conectando…') : p.mudo ? 'silenciado por el administrador' : !p.estado.sonido ? 'no oye' : !p.estado.micro ? 'silenciado' : p.lenta ?? (p.estado.musica ? 'pone música' : p.estado.juego && 'jugando'));
    c.nota.title = c.nota.textContent;
    c.caja.classList.toggle('mudo', !p.estado.micro || p.mudo); c.nombre.classList.toggle('jefe', !!p.admin); c.ajusta.hidden = !yo.admin || p.admin; c.audio.muted = !estado.sonido || p.mudo;
    if (c.musica !== p.estado.musica) { c.musica = p.estado.musica; otros(); }
    c.ver.hidden = !p.estado.pantalla; c.ver.textContent = mirando === p ? 'Dejar de ver' : 'Ver su pantalla';
    if (mirando === p && !p.estado.pantalla) cierraVisor();
    else if (mirando === p && !p.viendo && !document.hidden && va === 'connected') pide(p);           // la llamada se rehizo
  }
  $('cuantos').textContent = red.unida ? (red.gente.size ? `${red.gente.size + 1} en la sala` : 'Nadie más en la sala por ahora') : 'Conectando con la sala…';
}
/** Quien habla y, cada 5 segundos, como va cada llamada. Con la ventana tapada no hace nada. */
async function mira() {
  if (document.hidden || !red) return;
  for (const p of red.gente.values()) caras.get(p)?.caja.classList.toggle('habla', p.estado.micro && !p.mudo && (p.oye?.getSynchronizationSources()[0]?.audioLevel ?? 0) > 0.01);
  if (performance.now() - ultima < 5000) return;
  ultima = performance.now();
  for (const p of red.gente.values()) { const q = await red.calidad(p); p.lenta = q && (q.pierde > 8 || q.ms > 250) ? `conexión floja (${q.ms.toFixed(0)} ms, pierde ${q.pierde.toFixed(0)} %)` : undefined; }
  pinta();
}

// ---------------------------------------------------------------- moderar (solo el administrador)
async function moderar(p) {
  const d = await api(yo, 'admin/panel'), s = d.salas?.find(x => x.id === yo.sala.id), c = d.cuentas?.find(x => x.codigo === p.codigo), m = s?.miembros.find(x => x.cuenta === c?.id);
  if (!m) return avisa(d.mal ?? 'Esa persona ya no está en la sala.', true);
  const cambia = async (cambio) => { const r = await api(yo, 'admin/miembro', { sala: s.id, cuenta: c.id, cambio }); $('moderar').close(); if (r.mal) avisa(r.mal, true); };
  $('titulo-moderar').textContent = p.nombre;
  $('opciones').replaceChildren(...[[m.mudo ? 'Dejar que hable' : 'Silenciar para todos', { mudo: !m.mudo }], [m.sinchat ? 'Dejar que escriba en el chat' : 'No dejar que escriba en el chat', { sinchat: !m.sinchat }], ['Sacar de la sala', { fuera: true }]].map(([t, q]) => { const b = crea('button', '', t); b.type = 'button'; b.onclick = () => cambia(q); return b; }));
  $('moderar').showModal();
}
$('cerrar-moderar').onclick = () => $('moderar').close();

// ---------------------------------------------------------------- chat
const HORA = new Intl.DateTimeFormat('es', { hour: '2-digit', minute: '2-digit' }), DIA = new Intl.DateTimeFormat('es', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
const tarjetas = new Map();                                     // id del archivo -> su tarjeta en pantalla
function conEnlaces(e, t) {
  let i = 0;
  for (const m of t.matchAll(/https?:\/\/[^\s<>"]+[^\s<>".,;:!?)\]]/g)) {
    e.append(t.slice(i, m.index)); const a = crea('a', '', m[0]); a.href = m[0]; a.target = '_blank'; a.rel = 'noopener noreferrer'; e.append(a); i = m.index + m[0].length;
  }
  e.append(t.slice(i));
}
function linea(m, antes) {
  const l = crea('li'), otro = !antes || antes.de !== m.de || m.hora - antes.hora > 300_000;
  l.dataset.id = m.id; if (m.pendiente) l.classList.add('pendiente');
  if (otro) { l.classList.add('nuevo'); const q = crea('div', 'quien'); q.append(crea('b', '', m.nombre || 'Alguien'), crea('span', 'nota', (Date.now() - m.hora < 43_200_000 ? HORA : DIA).format(m.hora))); q.title = m.de; l.append(q); }
  if (m.texto) { const d = crea('div', 'dicho'); conEnlaces(d, m.texto); l.append(d); }
  if (m.archivo) { const c = crea('div'); tarjetas.set(m.archivo.id, { c, m }); l.append(c); tarjeta(m.archivo.id); }
  if (!m.pendiente && (yo.admin || m.de === yo.codigo)) { const b = crea('button', 'borra suave', 'Borrar'); b.type = 'button'; b.onclick = () => charla.borrar(m.id); l.append(b); }
  return l;
}
/** @param abajo ir al final: al entrar. Si no, se queda donde se estaba leyendo. */
function historial(abajo) {
  const l = charla.lista, e = $('mensajes'), resto = e.scrollHeight - e.scrollTop;
  tarjetas.clear(); e.replaceChildren(...l.map((m, i) => linea(m, l[i - 1])));
  if (charla.mas) { const b = crea('button', 'suave', 'Ver mensajes anteriores'), x = crea('li', 'mas'); b.type = 'button'; b.onclick = () => { b.disabled = true; charla.anteriores(); }; x.append(b); e.prepend(x); }
  if (!l.length) e.append(crea('li', 'vacio', 'Aquí se puede escribir y compartir imágenes y archivos de cualquier tamaño, también arrastrándolos o pegándolos. Los mensajes y las imágenes se guardan; los archivos van directos de un equipo a otro.'));
  e.scrollTop = abajo ? 1e9 : e.scrollHeight - resto;
}
function llega(m, mueve, mio) {
  const e = $('mensajes'), abajo = e.scrollHeight - e.scrollTop - e.clientHeight < 80 || mio, l = charla.lista;
  if (!mueve && l.at(-1) === m) { e.querySelector('.vacio')?.remove(); e.append(linea(m, l.at(-2))); } else historial(abajo);
  if (abajo) e.scrollTop = 1e9;
  if (m.de !== yo.codigo && document.hidden && !estado.juego) pita(880);
}
function tarjeta(id) {
  const t = tarjetas.get(id); if (!t) return;
  const { c, m } = t, a = m.archivo, b = charla.bajadas.get(id), mio = charla.mios.get(id);
  const foto = a.foto && charla.foto(a);
  if (foto) {
    if (c.className === 'con-foto') return;
    const f = crea('img', 'foto'); f.src = foto; f.alt = a.nombre; f.onclick = () => ampliar(m);
    f.onload = () => { const e = $('mensajes'); if (e.scrollHeight - e.scrollTop - e.clientHeight < 320) e.scrollTop = 1e9; };
    c.className = 'con-foto'; return c.replaceChildren(f);
  }
  c.className = 'archivo';
  const envios = [...charla.subidas].filter(s => s.id === id), como = crea('span', 'como'), hijos = [crea('span', 'titulo', a.nombre), como];
  const mando = (texto, f, clase) => { const x = crea('button', clase, texto); x.type = 'button'; x.onclick = f; hijos.push(x); };
  const barra = (x) => { const p = crea('progress'); p.max = Math.max(1, x.tam); p.value = x.hecho; hijos.push(p); };
  if (m.de === yo.codigo) {
    como.textContent = pesa(a.tam) + (mio ? envios.length ? '' : ' · disponible mientras esta ventana siga abierta' : ' · ya no se puede bajar');
    for (const s of envios) { como.textContent += `\n${s.p.nombre}: ${avance(s)}`; barra(s); }
  } else if (!b || b.estado === 'cancelada') { como.textContent = pesa(a.tam); mando('Descargar', () => descargar(m)); }
  else if (b.estado === 'hecho') como.textContent = pesa(a.tam) + ' · guardado';
  else if (b.estado === 'cierra') { como.textContent = 'Terminando de guardar…'; barra(b); }
  else if (b.estado === 'nohay') como.textContent = pesa(a.tam) + ' · ya no está disponible: quien lo envió cerró la sala o movió el archivo';
  else if (b.estado === 'error') { como.textContent = 'No se pudo guardar: ' + (b.fallo?.name === 'QuotaExceededError' ? 'no queda sitio en el disco' : b.fallo?.message ?? 'error'); mando('Reintentar', () => descargar(m)); }
  else { como.textContent = b.estado === 'espera' ? `${pesa(b.hecho)} de ${pesa(b.tam)} · en pausa hasta que vuelva ${m.nombre}` : avance(b); mando('Cancelar', () => charla.cancelar(b), 'suave'); barra(b); }
  c.replaceChildren(...hijos);
}
const pendientes = new Set();
/** El avance llega muchas veces por segundo; en pantalla basta con unas pocas, y con la ventana tapada con ninguna. */
function progresa(x) {
  if (!pendientes.size) setTimeout(() => { for (const id of pendientes) tarjeta(id); pendientes.clear(); }, document.hidden ? 2000 : 250);
  pendientes.add(x.id);
}
async function descargar(m) {
  try {
    const h = await window.showSaveFilePicker({ suggestedName: m.archivo.nombre });
    charla.bajar(m, await h.createWritable());
  } catch (e) { if (e.name !== 'AbortError') avisa('No se pudo guardar el archivo: ' + e.message, true); }
}
function ampliar(m) {
  const d = $('foto'), a = m.archivo; d.querySelector('img').src = charla.foto(a); d.querySelector('span').textContent = `${a.nombre} (la original, ${pesa(a.tam)})`;
  $('guardar-foto').textContent = charla.quien(m.de) ? 'Guardar la original' : 'Guardar';
  $('guardar-foto').onclick = async () => {
    if (charla.quien(m.de)) { d.close(); return descargar(m); }                    // esta en la sala: la original, directa de su equipo
    try { const h = await window.showSaveFilePicker({ suggestedName: a.nombre.replace(/\.\w+$/, '') + '.webp' }), w = await h.createWritable(); await w.write(await (await fetch(charla.foto(a))).blob()); await w.close(); d.close(); } catch (e) { if (e.name !== 'AbortError') avisa('No se pudo guardar: ' + e.message, true); }
  };
  d.showModal();
}
$('cerrar-foto').onclick = () => $('foto').close(); $('foto').onclick = e => { if (e.target === $('foto')) $('foto').close(); };

const alto = () => { const t = $('texto'); t.style.height = 'auto'; t.style.height = t.scrollHeight + 2 + 'px'; };
$('escribir').onsubmit = e => { e.preventDefault(); const m = /^\/m(?:usica|úsica)?\s+(.+)$/i.exec($('texto').value.trim()); if (m) { verMusica(true); pestana.busqueda(m[1]); } else charla.decir($('texto').value); $('texto').value = ''; alto(); $('texto').focus(); };
$('texto').oninput = alto;
$('texto').onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); $('escribir').requestSubmit(); } };
$('adjuntar').onclick = () => $('archivos').click();
$('archivos').onchange = e => { charla.ofrecer(e.target.files); e.target.value = ''; };
addEventListener('paste', e => { const f = [...e.clipboardData?.files ?? []]; if (red && f.length) { e.preventDefault(); charla.ofrecer(f); } });
let encima = 0;
const conArchivos = e => red && e.dataTransfer?.types.includes('Files');
addEventListener('dragenter', e => { if (conArchivos(e)) { encima++; document.body.classList.add('arrastra'); } });
addEventListener('dragleave', e => { if (conArchivos(e) && --encima <= 0) { encima = 0; document.body.classList.remove('arrastra'); } });
addEventListener('dragover', e => e.preventDefault());
addEventListener('drop', e => { e.preventDefault(); encima = 0; document.body.classList.remove('arrastra'); if (conArchivos(e)) charla.ofrecer([...e.dataTransfer.items].filter(i => i.kind === 'file' && !i.webkitGetAsEntry?.()?.isDirectory).map(i => i.getAsFile())); });

// ---------------------------------------------------------------- empezar
(async () => {
  try { yo = await programa.conectar({ '#musica': 'musica', '#admin': 'panel' }[location.hash] ?? 'programa'); } catch { $('dice').textContent = 'Esta ventana se abre desde Panas crew game boost, en el apartado «Sala de voz».'; return; }
  programa.addEventListener('listas', e => listas?.poner(e.dato.listas));
  programa.addEventListener('sala', () => location.reload());                      // en el programa se ha elegido otra sala
  programa.addEventListener('cierra', () => { fuera('Se ha salido de la cuenta en el programa.'); window.close(); });
  try { const a = JSON.parse(yo.ajustes || '{}'); for (const k in aj) if (typeof a[k] === typeof aj[k] && a[k] !== null) aj[k] = a[k]; } catch { /* los de fabrica */ }
  estado.juego = yo.juego;
  await new Promise(r => { programa.addEventListener('listas', e => { yo.listas = e.dato.listas; r(); }, { once: true }); setTimeout(r, 1500); });
  if (location.hash === '#admin' && yo.admin) { document.body.className = 'admin'; document.title = 'Administración de Panas crew'; return panel(yo, $('admin'), avisa); }
  if (location.hash === '#musica') { document.body.className = 'solo'; conMusica(null, { nombre: yo.usuario, codigo: yo.codigo }); $('musica').hidden = false; document.title = 'Música de Panas crew'; return; }         // solo para escuchar, sin sala ni micrófono
  if (!yo.sala) { $('dice').textContent = 'La sala se elige en Panas crew game boost, en el apartado «Sala de voz».'; return; }
  await entrar();
})();

// Para las pruebas automaticas: solo cuenta lo que hay.
globalThis.__sala = { get red() { return red; }, get voz() { return voz; }, get charla() { return charla; }, get musica() { return musica; }, get listas() { return listas; }, caras, aj };
