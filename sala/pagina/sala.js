// La ventana de la sala.
import { Programa } from './programa.js';
import { Voz } from './voz.js';
import { Red, CALIDAD } from './red.js';
import { api, panel } from './admin.js';
import { Charla, pesa, avance } from './charla.js';
import { reales, corto, bluetooth } from './aparatos.js';
import { Musica } from './musica.js';
import { Tele } from './tele.js';
import { Catalogo, enlace } from './catalogo.js';
import { Listas } from './listas.js';
import { monta } from './pestana.js';
import { atajos, DE_FABRICA } from './atajos.js';

const $ = id => document.getElementById(id);
const crea = (e, clase, texto) => { const x = document.createElement(e); if (clase) x.className = clase; if (texto != null) x.textContent = texto; return x; };
const CERRADO = 'El programa se ha cerrado o se ha actualizado. Lo que se cambie aquí no se guarda: cierra esta ventana y vuelve a entrar desde el programa.', REPETIDA = 'Se ha abierto en otra ventana.';

// Arriba sale lo ultimo que haya que decir y, detras, lo que siga pasando: eso no lo borra lo siguiente que se diga, y se quita solo cuando se arregla.
const pasa = { programa: '', sala: '', gente: '', paso: '', micro: '' };
let dicho = '', grave = false;
function cartel() { const l = Object.values(pasa).filter(Boolean); $('aviso').textContent = [dicho, ...l].filter(Boolean).join(' '); $('aviso').className = grave || l.length ? 'mal' : ''; }
const desliza = e => e.style.setProperty('--v', (e.value - e.min) / (e.max - e.min || 1));       // hasta donde se pinta lleno un regulador
const regula = (e, v) => { e.value = v; desliza(e); };
addEventListener('input', e => { if (e.target.type === 'range') desliza(e.target); }, true);
const avisa = (t, mal) => { dicho = t; grave = !!mal; cartel(); };
const sigue = (que, t) => { if (pasa[que] !== t) { pasa[que] = t; cartel(); } };

// Lo de fabrica: se entra y se habla. Lo demas lo cambia cada uno en Configuracion.
const aj = { modo: 'voz', vk: 0, tecla: '', ruido: 'alta', miVoz: 100, otros: 100, micro: '', sonido: '', calidad: 'fluida', musica: 50, volumenes: {}, atajos: { ...DE_FABRICA } };
let guardando, cambiado = false;
const guarda = () => { cambiado = true; clearTimeout(guardando); guardando = setTimeout(() => programa.decir({ t: 'ajustes', ajustes: aj }), 400); };

const programa = new Programa(), caras = new Map(), estado = { micro: true, sonido: true, pantalla: false, juego: false, musica: false };
let yo, voz, red, charla, musica, catalogo, listas, pestana, mandos, reloj, ultima = 0, mirando = null, tarde = 0, repetida = false;

// ---------------------------------------------------------------- la ventana
// La del programa (VentanaWeb.cs) no se cierra con la X si se esta en una sala o suena musica: se esconde, y todo sigue. Si es de Edge no hay nada de esto, y cerrar es salir.
const propia = globalThis.chrome?.webview;
let viva = '', proceso = 0;
/** Lo que se cortaria al cerrar: lo saben la ventana y el programa. */
function vive() {
  const q = red ? 'sala' : musica?.ahora && musica.e.suena ? 'musica' : '', v = (q && musica ? (musica.tele.marco ? ' video' : '') + (musica.arrancando ? ' abre' : '') : '') + (programa.abierto ? '' : ' sola');
  if (q + v !== viva) { viva = q + v; propia?.postMessage('vive ' + viva); programa.decir({ t: 'vive', que: q }); }
}
/** Hay algo que la persona tiene que ver: si la ventana esta escondida vuelve a la barra de tareas, sin ponerse delante de un juego. */
const ensena = () => propia?.postMessage('ensena');
propia?.addEventListener('message', e => {
  const [que, n] = String(e.data).split(' ');
  if (que === 'proceso') proceso = +n;
  else if (que === 'oculta') { if (document.fullscreenElement) document.exitFullscreen(); programa.decir({ t: 'oculta' }); }
  else if (que === 'adios') { fuera(); window.close(); }
});
propia?.postMessage('hola');
if (propia) addEventListener('contextmenu', e => { if (!e.target.closest('input, textarea, a, img') && getSelection().isCollapsed) e.preventDefault(); });     // el menu de un navegador, solo donde sirve

// ---------------------------------------------------------------- entrar y salir
const porque = e => e?.name === 'NotAllowedError' ? 'No hay permiso para usar el micrófono: se puede escuchar, pero no hablar. Se permite en ' + (propia ? 'Configuración de Windows > Privacidad y seguridad > Micrófono.' : 'el candado de la barra de esta ventana.')
  : e?.name === 'NotFoundError' ? 'No hay ningún micrófono conectado: se puede escuchar, pero no hablar.'
  : e?.name === 'NotReadableError' ? 'Otro programa tiene ocupado el micrófono.' : 'No se pudo usar el micrófono: ' + (e?.message ?? e);

/** No se puede entrar: se dice por que y se deja probar otra vez. Sin el programa detras no se puede, falle lo que falle. */
function noentra(texto) { voz?.cerrar(); if (!programa.abierto) { sigue('programa', ''); texto = CERRADO; } $('dice').textContent = texto; $('volver').hidden = false; ensena(); }
async function entrar() {
  avisa(''); if (!programa.abierto) return noentra();
  // La primera llamada espera, con la pagina parada, a que la tarjeta grafica diga que video sabe codificar. Se le pregunta ya: mientras se prepara el microfono, eso que se adelanta.
  globalThis.VideoEncoder?.isConfigSupported({ codec: 'avc1.42e01f', width: 1280, height: 720, hardwareAcceleration: 'prefer-hardware' }).catch(() => {});
  $('volver').hidden = true; $('dice').textContent = 'Entrando en la sala…';
  voz = new Voz({ fijos: { micro: aj.micro, sonido: aj.sonido }, limpieza: aj.ruido, volumen: aj.miVoz / 100, conTecla: aj.modo === 'tecla' });
  try { await voz.abrir(); } catch (e) { voz.fallo = e; }
  if (repetida) return;                                         // mientras tanto se ha abierto otra ventana, y es la que vale
  if (!voz.destino) { console.warn('al preparar el sonido', voz.fallo); return noentra('No se ha podido preparar el sonido de la sala. Prueba a entrar otra vez.'); }
  Object.assign(estado, { micro: true, sonido: true, pantalla: false, musica: false });
  const quien = { nombre: yo.usuario, codigo: yo.codigo, sesion: yo.sesion };
  red = new Red(`${yo.servidor}/sala/${yo.sala.id}`, quien, voz.pista, estado);
  if (yo.paso) red.puente = { urls: `turn:127.0.0.1:${yo.paso.puerto}?transport=tcp`, username: 'panas', credential: yo.paso.clave };
  red.addEventListener('paso', permiso); red.addEventListener('camino', e => apunta(e.dato));
  red.calidadPantalla = aj.calidad; red.hablar(voz.envia); voz.addEventListener('envia', () => red?.hablar(voz.envia));
  charla = new Charla(red, quien); charla.jugando = estado.juego;
  conMusica(red, quien);
  red.addEventListener('sonido', e => { const c = cara(e.dato); c.otro.srcObject = e.dato.otro; alSonido(c.otro); otros(); });
  red.addEventListener('cambio', () => { if (red?.unida) estoy(yo.sala.id); if (red) voz.aSolas(!red.gente.size); pinta(); tarda(); });
  red.addEventListener('voz', e => suena(e.dato));
  red.addEventListener('seva', e => { const c = caras.get(e.dato); c?.caja.remove(); c?.audio.pause(); c?.otro.pause(); caras.delete(e.dato); if (mirando === e.dato) cierraVisor(); pita(330); });
  red.addEventListener('fuera', e => echado({ llena: 'La sala está llena: caben 10 personas a la vez.', otra: 'Se ha entrado en la sala con esta cuenta desde otra ventana u otro equipo.', usuario: 'Hay que volver a entrar con la cuenta en el programa.', expulsado: 'El administrador ha sacado esta cuenta de la sala.', sala: 'Esta sala ya no existe.' }[e.dato]));
  red.addEventListener('permisos', permisos);
  charla.addEventListener('historia', e => historial(e.dato.primera)); charla.addEventListener('nochat', e => avisa({ tope: 'Esta cuenta ya ha puesto en el chat todo lo que cabe en un día. Mañana se puede seguir.', lleno: 'El servidor no ha podido guardar el mensaje: hoy no admite más o no le queda sitio. La voz sigue funcionando.' }[e.dato] ?? 'El administrador no permite a esta cuenta escribir en el chat.', true)); charla.addEventListener('foto', e => tarjeta(e.dato.id));
  charla.addEventListener('mensaje', e => llega(e.dato.m, e.dato.mueve, e.dato.mio)); charla.addEventListener('avance', e => progresa(e.dato));
  voz.addEventListener('cambio', alMicro); voz.addEventListener('bajo', usando); voz.addEventListener('sonido', () => { rotas = 0; sonidos(); }); voz.addEventListener('nivel', nivel);
  voz.addEventListener('hablando', () => $('yo')?.classList.toggle('habla', voz.hablando && estado.micro));
  document.body.className = 'dentro';
  boton('micro', true, 'Silenciar', 'Volver a hablar'); boton('sonido', true, 'Dejar de oír', 'Volver a oír');
  sonidos(); alMicro(); historial(true); pinta(); tecla();
  red.entrar(); reloj = setInterval(mira, 200); tarda(); vive();
}
/** Quince segundos sin conseguirlo ya no son «un momento»: se dice, y se quita al entrar. */
function tarda() {
  if (!red || red.unida) { clearTimeout(tarde); tarde = 0; sigue('sala', ''); }
  else tarde ||= setTimeout(() => sigue('sala', 'No se consigue entrar en la sala. Puede ser la conexión, el servidor o que esta red no lo permita. Se sigue intentando.'), 15_000);
}
/** Con lo que ha dado el servidor al entrar, el programa abre el paso para las llamadas que no puedan ir directas. */
function permiso() { if (red?.permiso) programa.decir({ t: 'paso', sala: yo.sala.id, id: red.id, clave: red.permiso }); }
/** Una llamada va por el servidor, o no hay manera de que conecte: el programa lo apunta en su registro, sin decir con quien. */
function apunta(p) { programa.decir({ t: 'camino', va: !!p.paso, aqui: [...p.aqui].sort().join(' '), alli: [...p.alli].sort().join(' ') }); }
/** Con quien no se consigue conectar, y que se puede hacer. */
function atascos() {
  const l = [...red?.gente.values() ?? []].filter(p => p.atasco), viejo = l.find(p => red.permiso && !p.alli.has('relay'));
  sigue('gente', !l.length ? '' : `No se consigue conectar con ${(viejo ?? l[0]).nombre}. ${viejo ? 'Puede que su programa sea anterior al 3.1: desde esa versión, lo que no puede ir directamente de un equipo a otro pasa por el servidor. ' : ''}Se sigue intentando.`);
}
programa.addEventListener('sinpaso', e => sigue('paso', e.dato.si ? `El servidor ya no deja pasar más voz por hoy: solo funciona con quien se pueda conectar directamente. Vuelve a las ${HORA.format(Math.ceil(Date.now() / 86_400_000) * 86_400_000)}.` : ''));
/** El programa se lo cuenta a los demas: quien mira la lista de salas ve quien hay dentro. En un corte se sigue estando. */
let donde = '';
function estoy(sala) { if (donde !== sala) programa.decir({ t: 'dentro', sala: donde = sala }); }
function fuera(texto) {
  if (!red) return;
  estoy('');
  clearInterval(reloj); parar(); callaPrograma(); musica.cerrar(); cierraVisor(); red.salir(); voz.cerrar(); mandos.hay(false); programa.decir({ t: 'tecla', vk: 0 });
  for (const c of caras.values()) { c.audio.pause(); c.otro.pause(); }
  caras.clear(); $('gente').replaceChildren(); red = null;
  document.body.className = 'fuera'; avisa(''); sigue('micro', ''); sigue('paso', ''); atascos(); tarda(); $('dice').textContent = texto ?? 'Se ha salido de la sala.'; $('volver').hidden = false; vive();
}
/** Sin haberlo pedido esta persona: que se entere aunque la ventana este escondida. */
function echado(texto) { fuera(texto); ensena(); }
$('volver').onclick = entrar;
$('salir').onclick = () => { fuera(); window.close(); };
addEventListener('pagehide', () => red?.salir());

let pitos = null, calla;
/** Un pitido corto: alguien entra, sale o escribe. Con un motor aparte, que solo esta abierto mientras suena: el de la voz no tiene salida (voz.js). */
function pita(hz) {
  try {
    const c = pitos ??= new AudioContext({ sinkId: voz?.sonido?.deviceId ?? '' }), t = c.currentTime;
    const o = new OscillatorNode(c, { frequency: hz }), g = new GainNode(c, { gain: 0.04 * aj.otros / 100 });
    g.gain.exponentialRampToValueAtTime(0.0001, t + 0.16);
    o.connect(g).connect(c.destination); o.start(); o.stop(t + 0.18);
  } catch { /* sin pitido */ }
  clearTimeout(calla); calla = setTimeout(() => { pitos?.close(); pitos = null; }, 1000);
}

// ---------------------------------------------------------------- sonido
/** Al quedarse sin salida (audifonos desenchufados, el sonido de Windows que se reinicia), el navegador da el <audio> por roto, y pedirle otra vez el mismo aparato no hace nada: hay que pasar antes por otro. Sin microfono no hay permiso para saber que aparatos hay y suena por el de Windows, que tiene dos nombres: '' y 'default'. */
const alSonido = async a => { const id = voz.sonido?.deviceId ?? ''; if (!a.setSinkId) return; try { if (a.error) await a.setSinkId(id ? '' : 'default'); await a.setSinkId(id); } catch { /* ese aparato ya no esta: se elegira otro */ } };
function sonidos() { for (const c of caras.values()) { alSonido(c.audio); alSonido(c.otro); } alSonido(musica.audio); prefiere?.(voz.sonido?.deviceId ?? '').catch(() => {}); }      // si hay audífonos, por los altavoces del equipo no sale nada
/** El reproductor de YouTube es de otra pagina y a el no se le puede decir por donde sonar, pero al navegador si: por aqui, todo lo que no diga otra cosa. Uno viejo no sabe, y suena por el aparato de Windows: al menos que se sepa. */
const prefiere = navigator.mediaDevices?.setPreferredSinkId?.bind(navigator.mediaDevices);
function porOtro() {
  const de = voz?.lista?.find(d => d.kind === 'audiooutput' && d.deviceId === 'default'); if (prefiere || !red || !musica.tele.marco || !voz.sonido || !de || de.groupId === voz.sonido.groupId) return;
  avisa(`Las canciones de YouTube no suenan por ${corto(voz.sonido)}, sino por el aparato que tiene elegido Windows. Se cambia en la configuración de sonido de Windows.`, true);
}
let rotas = 0, rompio = 0, arregla;
/** Se ha roto, y a lo mejor el aparato vuelve a ser el mismo: se le pide otra vez, esperando cada vez mas, hasta cada diez segundos. */
function rota() {
  const ya = performance.now(); if (ya - rompio > 60_000) rotas = 0; rompio = ya;
  clearTimeout(arregla); arregla = setTimeout(() => { rotas++; if (red) sonidos(); }, Math.min(10_000, 1500 * (rotas + 1)));
}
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
  boton('micro', si, 'Silenciar', 'Volver a hablar'); pinta();
};
$('sonido').onclick = () => {
  const si = !estado.sonido; red.decir({ sonido: si });
  for (const [p, c] of caras) c.audio.muted = !si || p.mudo;
  otros();
  if (!si && estado.micro) $('micro').click();                  // quien no oye tampoco habla
  boton('sonido', si, 'Dejar de oír', 'Volver a oír'); pinta();
};

// ---------------------------------------------------------------- configuracion
/** Con que se habla y por donde suena, y lo que convenga saber de eso. */
function usando() {
  $('usando').textContent = voz.fallo ? '' : `Micrófono: ${corto(voz.micro)}.${voz.bajo ? ' Se oye muy bajo: sube su volumen en Windows o pon la supresión de ruido en «Normal».' : ''} Sonido: ${corto(voz.sonido)}.${bluetooth(voz.micro) ? ' Con el micrófono de unos audífonos Bluetooth, todo el sonido baja de calidad. Se cambia en Configuración.' : ''}`;
  $('usando').title = `${voz.micro?.label ?? ''}\n${voz.sonido?.label ?? ''}`;
}
/** El microfono ha cambiado, ha dejado de ir o ha vuelto. */
function alMicro() { sigue('micro', voz.fallo ? porque(voz.fallo) : ''); aparatos(); pinta(); }
function aparatos() {
  usando();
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
  for (const [id, k] of [['mi-voz', 'miVoz'], ['los-demas', 'otros']]) { regula($(id), aj[k]); $(id).parentNode.querySelector('output').textContent = aj[k] + ' %'; }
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
// La nueva se queda con el programa, y a esta se le corta: aqui ya no se puede hacer nada.
programa.addEventListener('otra', () => { repetida = true; empaca(); if (red) fuera(REPETIDA); else { voz?.cerrar(); musica?.cerrar(); document.body.className = 'fuera'; $('dice').textContent = REPETIDA; } $('volver').hidden = true; if (propia) window.close(); });
programa.addEventListener('corte', () => voz?.pulsar(false));      // ya no se sabria cuando se suelta la tecla
/** Era solo un corte. El programa ha olvidado lo de esta ventana: se le cuenta otra vez. */
programa.addEventListener('vuelta', ({ dato: d }) => {
  if (d.sesion !== yo.sesion || d.sala?.id !== yo.sala?.id) { empaca(); return location.reload(); }
  if (cambiado && d.ajustes !== JSON.stringify(aj)) programa.decir({ t: 'ajustes', ajustes: aj }); programa.cumple();          // lo que se cambio justo entonces no le habia llegado
  const sala = donde; viva = donde = ''; vive(); if (sala) estoy(sala);
  mandos?.otraVez(); if (red) { tecla(); permiso(); if (red.programa) callaPrograma(); }
  if (d.juego !== estado.juego) programa.dispatchEvent(Object.assign(new Event('juego'), { dato: { si: d.juego } }));
});
programa.addEventListener('cerrado', () => { if (!yo || repetida) return; sigue('programa', CERRADO + (red && aj.modo === 'tecla' ? ' La tecla para hablar tampoco funciona: en Configuración se puede hablar sin ella.' : '')); ensena(); });

// ---------------------------------------------------------------- pantalla
function parar() { for (const t of red?.pantalla?.getTracks() ?? []) t.stop(); $('compartir').textContent = 'Compartir pantalla o ventana'; $('compartir').classList.remove('activo'); }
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
    await red.compartir(f); $('compartir').textContent = 'Dejar de compartir'; $('compartir').classList.add('activo');
  } catch (e) { if (e.name !== 'NotAllowedError') avisa('No se pudo compartir: ' + e.message, true); }
};
function cierraVisor() { mirando = null; $('pantalla').srcObject = null; $('visor').hidden = true; otros(); }
function mirar(p) {
  const antes = mirando;
  if (antes) { red.mirar(antes, false); cierraVisor(); }
  if (antes !== p) { mirando = p; $('de').title = $('de').title = $('de').textContent = 'Pantalla de ' + p.nombre; $('visor').hidden = false; pide(p); }
  pinta();
}
function pide(p) { red.mirar(p, true); $('pantalla').srcObject = p.video; $('pantalla').muted = true; $('pantalla').play().catch(() => {}); otros(); }
$('grande').onclick = () => $('pantalla').requestFullscreen();
$('suena').oninput = otros;
// Con la ventana tapada o minimizada no se ve nada: se deja de pedir la imagen y nadie gasta en enviarla.
document.addEventListener('visibilitychange', () => { if (mirando) { if (document.hidden) red.mirar(mirando, false); else pide(mirando); } if (!document.hidden && red) pinta(); });

// ---------------------------------------------------------------- musica
function conMusica(r, quien) {
  const web = yo.servidor.replace(/^ws/, 'http');
  catalogo ??= new Catalogo((a, con) => programa.pide(a, con), async q => (await (await fetch(web + '/api/buscar', { method: 'POST', body: JSON.stringify({ sesion: yo.sesion, q }), signal: AbortSignal.timeout(12_000) })).json()).l ?? null, new Memoria());
  musica = new Musica({ red: r, charla: r && charla, yo: quien, tele: new Tele($('video'), web + '/reproductor'), catalogo }); musica.volumen = aj.musica / 100; musica.tele.addEventListener('marco', () => { vive(); porOtro(); });
  listas ??= new Listas(programa, yo.listas);
  pestana = monta({ musica, catalogo, listas, avisa, regula });
  mandos ??= atajos({ aj, guarda, pide: l => programa.decir({ t: 'teclas', l }) }); musica.addEventListener('cambio', () => { vive(); teclado(); });
  regula($('volumen-musica'), aj.musica); desempaca();
}
/** Al entrar en una sala con la musica puesta, o al cambiar de sala, se abre otra hoja: lo que se oia a solas se va con ella. */
const MUDANZA = 'lo que sonaba';
function empaca() { const m = musica?.equipaje; if (m) try { localStorage.setItem(MUDANZA, JSON.stringify({ ...m, cuando: Date.now() })); } catch { /* no cabe: habra que ponerla otra vez */ } }
async function desempaca() {
  let m; try { m = JSON.parse(localStorage.getItem(MUDANZA)); localStorage.removeItem(MUDANZA); } catch { /* como si no hubiera nada */ }
  if (!m || Math.abs(Date.now() - m.cuando) > 60_000) return;
  const aqui = musica, l = []; let { i, t } = m;
  for (const [k, c] of m.cola.entries()) {                    // de las canciones propias, solo se pueden llevar las que esten guardadas en una lista
    const f = c.tipo === 'archivo' && await listas.archivo(c.ref); if (f) aqui.tengo(c.ref, f);
    if (c.tipo !== 'archivo' || f) l.push(c); else if (k < m.i) i--; else if (k === m.i) t = 0;
  }
  if (aqui !== musica || !l[i] || aqui.mia.cola.length) return;          // mientras tanto se ha salido, o ya se ha puesto otra cosa
  aqui.seguir({ ...m, cola: l, i, t }); if (red) pestana.dice((m.suena ? 'Sigue lo que estaba sonando' : 'Aquí está lo que se quedó en pausa') + ', solo en este equipo. Lo que se añada lo oirá toda la sala.');
}
addEventListener('storage', e => { if (e.key === MUDANZA && e.newValue && musica) desempaca(); });          // la ventana de antes ha tardado mas en irse que esta en llegar
/** Que video es cada cancion que ya se ha buscado, para no volver a preguntarlo. Se queda en este equipo; las mas viejas se olvidan. */
class Memoria extends Map {
  constructor() { let l; try { l = JSON.parse(localStorage.encontradas); } catch { /* todavia no hay */ } super(Array.isArray(l) ? l : []); this.lista = true; }
  set(k, v) { if (!this.lista) return super.set(k, v); this.delete(k); super.set(k, v); while (this.size > 3000) this.delete(this.keys().next().value); try { localStorage.encontradas = JSON.stringify([...this]); } catch { /* no cabe: se vuelve a buscar */ } return this; }
}
/** Las teclas de musica del teclado y el cuadro del volumen de Windows: con la ventana escondida, es lo que hay a mano. Y las elegidas aqui, que valen tambien con un juego delante. */
function teclado() {
  const s = navigator.mediaSession, c = musica.ahora, m = musica; mandos.hay(!!c); if (!s) return;
  s.metadata = c ? new MediaMetadata({ title: c.titulo, artist: c.artista }) : null; s.playbackState = !c ? 'none' : m.sonando ? 'playing' : 'paused';
  for (const [que, f] of [['play', () => m.pausar(false)], ['pause', () => m.pausar(true)], ['nexttrack', () => m.siguiente()], ['previoustrack', () => m.anterior()]]) s.setActionHandler(que, c ? f : null);
}
function suben(v) { aj.musica = v; musica.volumen = v / 100; otros(); guarda(); }
$('volumen-musica').oninput = e => suben(+e.target.value);
programa.addEventListener('mando', e => {
  const que = mandos?.cual(e.dato.n), m = musica; if (!m?.ahora) return;
  if (que === 'pausa') m.pausar(m.sonando); else if (que === 'sigue') m.siguiente();
  else { suben(Math.max(0, Math.min(100, aj.musica + (que === 'sube' ? 10 : -10)))); regula($('volumen-musica'), aj.musica); }
});
programa.addEventListener('cogidas', e => mandos?.cogidas(e.dato.l));
setInterval(() => { pestana?.tiempo(); vive(); }, 1000);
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
  $('suenan').hidden = true; $('compartir-sonido').textContent = 'Compartir el sonido de un programa'; $('compartir-sonido').classList.remove('activo');
  if (!red?.programa) return;
  programa.alSonar = null; programa.decir({ t: 'capta', pid: 0 }); red.sonar(null); grifo?.disconnect(); grifo = null; voz.prestar(false); pestana.dice('');
}
$('compartir-sonido').onclick = () => { if (red.programa) return callaPrograma(); if ($('suenan').hidden) programa.decir({ t: 'suenan', pid: proceso }); else $('suenan').hidden = true; };
programa.addEventListener('suenan', e => {
  const l = e.dato.l, d = $('suenan'); d.hidden = false;
  d.replaceChildren(crea('span', '', l.length ? '¿Cuál?' : 'Ahora mismo no suena ningún programa. Pon la canción y vuelve a pulsar.'), ...l.map(p => { const b = crea('button', '', p.nombre); b.type = 'button'; b.onclick = () => captar(p); return b; }));
});
async function captar(p) {
  $('suenan').hidden = true; voz.prestar(true);
  await voz.ctx.audioWorklet.addModule('grifo.js');
  const sale = new MediaStreamAudioDestinationNode(voz.ctx, { channelCount: 2 });
  grifo = new AudioWorkletNode(voz.ctx, 'grifo', { numberOfInputs: 0, outputChannelCount: [2] }); grifo.connect(sale);
  sale.stream.getAudioTracks()[0].contentHint = 'music';
  programa.alSonar = d => grifo?.port.postMessage(d, [d]);
  programa.decir({ t: 'capta', pid: p.pid }); await red.sonar(sale.stream);
  $('compartir-sonido').textContent = 'Dejar de compartir el sonido'; $('compartir-sonido').classList.add('activo'); pestana.dice(`La sala está oyendo ${p.nombre}.`);
}
programa.addEventListener('nocapta', e => { callaPrograma(); avisa(e.dato.por, true); });

// ---------------------------------------------------------------- la gente
function cara(p) {
  let c = caras.get(p);
  if (c) return c;
  c = { caja: crea('li'), nombre: crea('span', 'nombre'), nota: conNota(), ver: crea('button', 'ver'), ajusta: crea('button', 'ajusta suave', 'Moderar'), volumen: crea('input'), audio: new Audio(), otro: new Audio() };
  c.otro.muted = true; c.audio.onerror = c.otro.onerror = rota;
  c.ver.type = 'button'; c.ver.onclick = () => mirar(p);
  Object.assign(c.volumen, { type: 'range', min: 0, max: 100, step: 5, title: 'Volumen de esta persona' }); regula(c.volumen, aj.volumenes[p.codigo] ?? 100);
  c.volumen.setAttribute('aria-label', 'Volumen de ' + p.nombre);
  c.volumen.oninput = () => { aj.volumenes[p.codigo] = +c.volumen.value; volumen(p); guarda(); };
  c.audio.muted = !estado.sonido;
  c.ajusta.type = 'button'; c.ajusta.title = 'Moderar'; c.ajusta.onclick = () => moderar(p);
  c.caja.append(enFila(c.nombre, c.volumen), c.nota, c.ajusta, c.ver); $('gente').append(c.caja);
  caras.set(p, c); pita(520);
  return c;
}
const enFila = (...l) => { const f = crea('div', 'fila'); f.append(...l); return f; };
const conNota = () => { const n = crea('div', 'nota'); n.append(crea('span')); return n; };
/** Quien es y, debajo, que hace: un icono y una palabra. Sin nada que decir, su codigo. Se escribe solo lo que cambia: esto se repasa muy a menudo. */
function rotula(caja, nombre, jefe, nota, codigo, [que, texto, mas] = ['codigo', codigo]) {
  if (nombre.textContent !== caja.dataset.nombre || !caja.dataset.nombre) { caja.dataset.nombre = nombre.textContent; caja.dataset.inicial = [...nombre.textContent.trim()][0]?.toUpperCase() ?? ''; }
  nombre.title = `${nombre.textContent}${jefe ? ', administrador' : ''}\nCódigo: ${codigo}`; nombre.classList.toggle('jefe', jefe);
  if (nota.dataset.que !== que) nota.dataset.que = que;
  if (nota.firstChild.textContent !== texto) nota.firstChild.textContent = texto;
  nota.title = mas ?? texto; caja.classList.toggle('callado', que === 'mudo' || que === 'sordo');
}
const DEL_JEFE = ['mudo', 'Silenciado por el administrador'];
function pinta() {
  if (!red) return;
  let mia = $('yo');
  if (!mia) { mia = crea('li'); mia.id = 'yo'; mia.append(enFila(crea('span', 'nombre', yo.usuario), crea('span', 'tu', 'Tú')), conNota()); $('gente').prepend(mia); }
  rotula(mia, mia.querySelector('.nombre'), !!yo.admin, mia.querySelector('.nota'), yo.codigo, red.mudo ? DEL_JEFE : !estado.sonido ? ['sordo', 'Sin oír ni hablar'] : !estado.micro ? ['mudo', 'Silenciado']
    : aj.modo === 'tecla' ? ['tecla', aj.vk ? 'Habla con ' + aj.tecla : 'Falta elegir la tecla'] : red.pantalla ? ['pantalla', 'Comparte su pantalla'] : undefined);
  titula(red.nombre ?? yo.sala.nombre); $('gente').classList.toggle('muchos', red.gente.size > 6);
  for (const p of red.gente.values()) {
    const c = cara(p), va = p.pc?.connectionState;
    if (c.nombre.textContent !== p.nombre) c.nombre.textContent = p.nombre;
    rotula(c.caja, c.nombre, !!p.admin, c.nota, p.codigo, va !== 'connected' ? p.atasco ? ['mal', 'No conecta'] : ['conecta', va === 'failed' || va === 'disconnected' ? 'Reconectando…' : 'Conectando…'] : p.mudo ? DEL_JEFE : !p.estado.sonido ? ['sordo', 'No oye'] : !p.estado.micro ? ['mudo', 'Silenciado']
      : p.lenta ? ['mal', 'Conexión floja', p.lenta] : p.estado.pantalla ? ['pantalla', 'Comparte su pantalla'] : p.estado.musica ? ['musica', 'Pone música'] : p.estado.juego ? ['juego', 'Jugando'] : p.paso ? ['paso', 'Por el servidor', 'Las redes de los dos equipos no dejan que se conecten directamente: la voz pasa por el servidor, cifrada igual.'] : undefined);
    c.ajusta.hidden = !yo.admin || p.admin; c.audio.muted = !estado.sonido || p.mudo;
    if (c.musica !== p.estado.musica) { c.musica = p.estado.musica; otros(); }
    c.ver.hidden = !p.estado.pantalla; c.ver.textContent = mirando === p ? 'Dejar de ver' : 'Ver su pantalla';
    if (mirando === p && !p.estado.pantalla) cierraVisor();
    else if (mirando === p && !p.viendo && !document.hidden && va === 'connected') pide(p);           // la llamada se rehizo
  }
  atascos();
  $('cuantos').textContent = red.unida ? (red.gente.size ? `${red.gente.size + 1} en la sala` : 'Nadie más en la sala por ahora' + (voz.suelto ? '. El micrófono está apagado hasta que entre alguien.' : '')) : 'Conectando con la sala…';
}
/** El nombre de la sala, en grande; si es largo, mas pequeño y en dos renglones. */
function titula(t) { const e = $('nombre-sala'); if (e.textContent === t && e.title) return; e.textContent = e.title = t; e.className = /\S{22}/.test(t) ? 'larguisima' : t.length > 16 ? 'larga' : ''; }
/** Quien habla y, cada 5 segundos, como va cada llamada. Con la ventana tapada no hace nada. */
async function mira() {
  if (document.hidden || !red) return;
  const ya = performance.now();
  for (const p of red.gente.values()) {
    if (p.oye?.some(r => r.getSynchronizationSources()[0]?.audioLevel > 0.01)) p.sonaba = ya;
    caras.get(p)?.caja.classList.toggle('habla', p.estado.micro && !p.mudo && ya - (p.sonaba ?? -1e9) < 700);         // entre palabra y palabra no se apaga: si no, la fila parpadea
  }
  if (ya - ultima < 5000) return;
  ultima = ya;
  for (const p of red.gente.values()) { const q = await red.calidad(p); p.lenta = q && (q.pierde > 8 || q.ms > (p.paso ? 600 : 250)) ? `La voz tarda ${q.ms.toFixed(0)} ms y se pierde un ${q.pierde.toFixed(0)} %` : undefined; }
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
const HORA = new Intl.DateTimeFormat('es', { hour: '2-digit', minute: '2-digit' }), DIA = new Intl.DateTimeFormat('es', { weekday: 'long', day: 'numeric', month: 'long' }), OTRO = new Intl.DateTimeFormat('es', { day: 'numeric', month: 'long', year: 'numeric' });
const HACE = new Intl.RelativeTimeFormat('es', { numeric: 'auto' });
/** Cuantos dias hace, contando por fechas: a la una de la madrugada, lo de hace dos horas es de ayer. */
const dias = h => Math.round((new Date().setHours(12, 0, 0, 0) - new Date(h).setHours(12, 0, 0, 0)) / 86_400_000);
const fecha = h => { const n = dias(h), t = n < 2 ? HACE.format(-n, 'day') : (n < 300 ? DIA : OTRO).format(h); return t[0].toUpperCase() + t.slice(1); };
const tarjetas = new Map();                                     // id del archivo -> su tarjeta en pantalla
function conEnlaces(e, t) {
  let i = 0;
  for (const m of t.matchAll(/https?:\/\/[^\s<>"]+[^\s<>".,;:!?)\]]/g)) {
    e.append(t.slice(i, m.index)); const a = crea('a', '', m[0]), x = enlace(m[0]); a.href = m[0]; a.target = '_blank'; a.rel = 'noopener noreferrer'; e.append(a); i = m.index + m[0].length;
    if (x && !x.no) { const b = crea('button', 'pon suave', 'Poner'); b.type = 'button'; b.title = 'Que suene en la sala'; b.onclick = () => { verMusica(true); pestana.enlaces(m[0]); }; e.append(' ', b); }
  }
  e.append(t.slice(i));
}
/** Un mensaje y, si es el primero de otro dia, antes la fecha. */
function lineas(m, antes) {
  const l = crea('li'), otroDia = antes ? dias(antes.hora) !== dias(m.hora) : dias(m.hora) > 0, otro = !antes || otroDia || antes.de !== m.de || m.hora - antes.hora > 300_000;
  l.dataset.id = m.id; if (m.pendiente) l.classList.add('pendiente');
  if (otro) { l.classList.add('nuevo'); const q = crea('div', 'quien'); const b = crea('b', '', m.nombre || 'Alguien'); b.title = `${b.textContent}\nCódigo: ${m.de}`; q.append(b, crea('span', 'nota', HORA.format(m.hora))); l.append(q); }
  if (m.texto) { const d = crea('div', 'dicho'); conEnlaces(d, m.texto); l.append(d); }
  if (m.archivo) { const c = crea('div'); tarjetas.set(m.archivo.id, { c, m }); l.append(c); tarjeta(m.archivo.id); }
  if (!m.pendiente && (yo.admin || m.de === yo.codigo)) { const b = crea('button', 'borra suave', 'Borrar'); b.type = 'button'; b.onclick = () => charla.borrar(m.id); l.append(b); }
  return otroDia ? [crea('li', 'dia', fecha(m.hora)), l] : [l];
}
/** @param abajo ir al final: al entrar. Si no, se queda donde se estaba leyendo. */
function historial(abajo) {
  const l = charla.lista, e = $('mensajes'), resto = e.scrollHeight - e.scrollTop;
  tarjetas.clear(); e.replaceChildren(...l.flatMap((m, i) => lineas(m, l[i - 1])));
  if (charla.mas) { const b = crea('button', 'suave', 'Ver mensajes anteriores'), x = crea('li', 'mas'); b.type = 'button'; b.onclick = () => { b.disabled = true; charla.anteriores(); }; x.append(b); e.prepend(x); }
  if (!l.length) e.append(crea('li', 'vacio', 'Aquí se puede escribir y compartir imágenes y archivos de cualquier tamaño, también arrastrándolos o pegándolos. Los mensajes y las imágenes se guardan; los archivos no: van de un equipo a otro.'));
  e.scrollTop = abajo ? 1e9 : e.scrollHeight - resto;
}
// Leyendo lo ultimo se sigue en lo ultimo aunque cambie de tamaño el chat (al abrir una pantalla compartida) o lo que hay en el (una imagen que carga, un archivo que empieza a bajar).
let pegado = true;
const alFinal = () => { if (pegado) $('mensajes').scrollTop = 1e9; };
$('mensajes').addEventListener('scroll', e => { const x = e.target; pegado = x.scrollHeight - x.scrollTop - x.clientHeight < 60; }, { passive: true });
new ResizeObserver(alFinal).observe($('mensajes'));
function llega(m, mueve, mio) {
  const e = $('mensajes'), abajo = e.scrollHeight - e.scrollTop - e.clientHeight < 80 || mio, l = charla.lista;
  if (!mueve && l.at(-1) === m) { e.querySelector('.vacio')?.remove(); e.append(...lineas(m, l.at(-2))); } else historial(abajo);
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
    f.onload = alFinal;
    c.className = 'con-foto'; return c.replaceChildren(f);
  }
  c.className = 'archivo';
  const envios = [...charla.subidas].filter(s => s.id === id);
  // Mientras avanza solo cambian los numeros. Con botones nuevos cuatro veces por segundo, un clic a medias se perderia.
  const forma = [b && b.estado, ...envios.map(s => s.p.codigo + s.canal?.id)].join();
  if (t.forma === forma && c.firstChild) return t.vivos.forEach(f => f());
  t.forma = forma; t.vivos = [];
  const como = crea('span', 'como'), hijos = [crea('span', 'titulo', a.nombre), como];
  const mando = (texto, f, clase) => { const x = crea('button', clase, texto); x.type = 'button'; x.onclick = f; hijos.push(x); };
  const barra = (x, donde = como, dice = avance) => { const p = crea('progress'), f = () => { donde.textContent = dice(x); p.value = x.hecho; }; p.max = Math.max(1, x.tam); p.setAttribute('aria-label', a.nombre); t.vivos.push(f); f(); hijos.push(p); };
  if (m.de === yo.codigo) {
    como.textContent = pesa(a.tam) + (mio ? envios.length ? '' : ' · disponible mientras esta ventana siga abierta' : ' · ya no se puede bajar');
    for (const s of envios) { const d = crea('span', 'como'); hijos.push(d); barra(s, d, s => `${s.p.nombre}: ${avance(s)}`); }
  } else if (!b || b.estado === 'cancelada') { como.textContent = pesa(a.tam); mando('Descargar', () => descargar(m)); }
  else if (b.estado === 'hecho') como.textContent = pesa(a.tam) + ' · guardado';
  else if (b.estado === 'cierra') barra(b, como, () => 'Terminando de guardar…');
  else if (b.estado === 'nohay') como.textContent = pesa(a.tam) + ' · ya no está disponible: quien lo envió cerró la sala o movió el archivo';
  else if (b.estado === 'error') { como.textContent = 'No se pudo guardar: ' + (b.fallo?.name === 'QuotaExceededError' ? 'no queda sitio en el disco' : b.fallo?.message ?? 'error'); mando('Reintentar', () => descargar(m)); }
  else { mando('Cancelar', () => charla.cancelar(b)); barra(b, como, b.estado === 'espera' ? b => `${pesa(b.hecho)} de ${pesa(b.tam)} · en pausa hasta que vuelva ${m.nombre}` : avance); }
  c.replaceChildren(...hijos); alFinal();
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
$('escribir').onsubmit = e => { e.preventDefault(); const m = /^\/(?:m|p|musica|música|play|pon)\s+(.+)$/is.exec($('texto').value.trim()); if (m) { verMusica(true); pestana.pide(m[1], true); } else charla.decir($('texto').value); $('texto').value = ''; alto(); $('texto').focus(); };
$('texto').oninput = alto;
$('texto').onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey && !e.isComposing) { e.preventDefault(); $('escribir').requestSubmit(); } };
$('adjuntar').onclick = () => $('archivos').click();
$('archivos').onchange = e => { charla.ofrecer(e.target.files); e.target.value = ''; };
addEventListener('paste', e => {
  const f = [...e.clipboardData?.files ?? []]; if (red && f.length) { e.preventDefault(); return charla.ofrecer(f); }
  if (musica && (red || document.body.className === 'solo') && !$('musica').hidden && !e.target.closest?.('input, textarea')) pestana.enlaces(e.clipboardData?.getData('text') ?? '');          // con la musica delante, un enlace vale pegado en cualquier sitio
});
let encima = 0;
const conArchivos = e => red && e.dataTransfer?.types.includes('Files');
addEventListener('dragenter', e => { if (conArchivos(e)) { encima++; document.body.classList.add('arrastra'); } });
addEventListener('dragleave', e => { if (conArchivos(e) && --encima <= 0) { encima = 0; document.body.classList.remove('arrastra'); } });
addEventListener('dragover', e => e.preventDefault());
addEventListener('drop', e => { e.preventDefault(); encima = 0; document.body.classList.remove('arrastra'); if (conArchivos(e)) charla.ofrecer([...e.dataTransfer.items].filter(i => i.kind === 'file' && !i.webkitGetAsEntry?.()?.isDirectory).map(i => i.getAsFile())); });

for (const e of document.querySelectorAll('input[type=range]')) desliza(e);

// ---------------------------------------------------------------- empezar
(async () => {
  // La abre el programa, asi que esta ahi: si no contesta a la primera se le llama otra vez.
  for (const ms of [300, 1500, 0]) {
    try { yo = await programa.conectar({ '#musica': 'musica', '#admin': 'panel' }[location.hash] ?? 'programa'); break; } catch { if (repetida) return; }
    if (!ms) { $('dice').textContent = `Esta ventana se abre desde Panas crew game boost, en el apartado «${{ '#musica': 'Música', '#admin': 'Administración' }[location.hash] ?? 'Sala de voz'}».`; return; }
    await new Promise(r => setTimeout(r, ms));
  }
  const tinta = c => { if (/^#[0-9a-f]{6}$/i.test(c)) document.documentElement.style.setProperty('--ac', c); };       // el color del programa, tambien si se cambia con esto abierto
  tinta(yo.color); programa.addEventListener('color', e => tinta(e.dato.color));
  programa.addEventListener('listas', e => listas?.poner(e.dato.listas));
  programa.addEventListener('sala', () => { empaca(); location.reload(); });       // en el programa se ha elegido otra sala
  programa.addEventListener('musica', () => verMusica(true));                      // o «Música», en su menú
  programa.addEventListener('cierra', () => { fuera('Se ha salido desde el programa.'); window.close(); });
  try { const a = JSON.parse(yo.ajustes || '{}'); for (const k in aj) if (typeof a[k] === typeof aj[k] && a[k] !== null) aj[k] = a[k]; aj.atajos = { ...DE_FABRICA, ...aj.atajos }; } catch { /* los de fabrica */ }
  estado.juego = yo.juego;
  await new Promise(r => { programa.addEventListener('listas', e => { yo.listas = e.dato.listas; r(); }, { once: true }); setTimeout(r, 1500); });
  if (repetida) return;
  if (location.hash === '#admin' && yo.admin) { document.body.className = 'admin'; document.title = 'Administración de Panas crew'; return panel(yo, $('admin'), avisa); }
  if (location.hash === '#musica') { document.body.className = 'solo'; titula('Música'); $('cuantos').textContent = 'Lo que se ponga aquí suena solo en este equipo.'; conMusica(null, { nombre: yo.usuario, codigo: yo.codigo }); $('musica').hidden = false; document.title = 'Música de Panas crew'; return; }         // solo para escuchar, sin sala ni micrófono
  if (!yo.sala) { $('dice').textContent = 'La sala se elige en Panas crew game boost, en el apartado «Sala de voz».'; return; }
  await entrar();
})();

// Para las pruebas automaticas: solo cuenta lo que hay.
globalThis.__sala = { get red() { return red; }, get voz() { return voz; }, get charla() { return charla; }, get musica() { return musica; }, get listas() { return listas; }, caras, aj };
