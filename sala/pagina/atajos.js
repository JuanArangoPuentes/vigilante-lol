// Las teclas para manejar la musica sin salir del juego: a pantalla completa, cambiar de ventana lo deja parado uno o dos segundos.
// Las vigila Windows, que avisa al programa (Teclas.cs), y el a esta pagina. Aqui se eligen, y solo se piden mientras hay una cancion.
const $ = id => document.getElementById(id);
const crea = (e, clase, texto) => { const x = document.createElement(e); if (clase) x.className = clase; if (texto != null) x.textContent = texto; return x; };
const ALT = 1, CTRL = 2, MAYUS = 4, UNA_VEZ = 0x4000;                  // como los llama Windows
const QUE = { pausa: 'Pausar o seguir', sigue: 'Siguiente canción', baja: 'Bajar el volumen', sube: 'Subir el volumen' }, ORDEN = Object.keys(QUE);
/** Cuatro teclas juntas que ningun juego usa con Ctrl y Alt. */
export const DE_FABRICA = { pausa: [ALT | CTRL, 75, 'Ctrl + Alt + K'], sigue: [ALT | CTRL, 76, 'Ctrl + Alt + L'], baja: [ALT | CTRL, 188, 'Ctrl + Alt + coma'], sube: [ALT | CTRL, 190, 'Ctrl + Alt + punto'] };

const NOMBRES = { ',': 'coma', '.': 'punto', ' ': 'Espacio', '+': 'más', '-': 'menos', ArrowUp: 'Flecha arriba', ArrowDown: 'Flecha abajo', ArrowLeft: 'Flecha izquierda', ArrowRight: 'Flecha derecha', Tab: 'Tabulador', Enter: 'Intro', Insert: 'Insertar', Home: 'Inicio', End: 'Fin', PageUp: 'Re Pág', PageDown: 'Av Pág', Pause: 'Pausa', ScrollLock: 'Bloq Despl' };
/** Las que no escriben nada: se pueden usar solas sin que ningun programa las eche en falta. F1 a F24, el teclado numerico, las de moverse por un texto y las de musica. */
const suelta = vk => (vk >= 112 && vk <= 135) || (vk >= 96 && vk <= 111) || (vk >= 33 && vk <= 36) || vk === 45 || vk === 19 || vk === 145 || (vk >= 173 && vk <= 183);
/** Lo que se ha pulsado: [con que, tecla, nombre], o { mal } si no vale. Nada si todavia no se ha pulsado la tecla en si. */
export function lee(e) {
  const vk = e.keyCode; if (!vk || vk > 254 || [16, 17, 18, 20, 91, 92, 93, 144].includes(vk) || e.key === 'AltGraph') return null;
  const con = (e.altKey ? ALT : 0) | (e.ctrlKey ? CTRL : 0) | (e.shiftKey ? MAYUS : 0), cuantas = [ALT, CTRL, MAYUS].filter(x => con & x).length;
  if (e.getModifierState?.('AltGraph')) return { mal: `Con esas teclas se escribe «${e.key}»: hay que elegir otras.` };
  if (e.metaKey || (con === ALT && vk === 115)) return { mal: 'Esas teclas las usa Windows: hay que elegir otras.' };
  if (cuantas < 2 && !suelta(vk)) return { mal: 'Hacen falta dos de Ctrl, Alt y Mayús además de la tecla, o una de las de arriba, como F9. Si no, esa tecla dejaría de escribir en los demás programas.' };
  const tecla = (vk >= 48 && vk <= 57) || (vk >= 65 && vk <= 90) ? String.fromCharCode(vk) : vk >= 96 && vk <= 105 ? `${vk - 96} del teclado numérico` : NOMBRES[e.key] ?? (e.key.length === 1 ? e.key.toUpperCase() : e.key);
  return [con, vk, [con & CTRL && 'Ctrl', con & ALT && 'Alt', con & MAYUS && 'Mayús', tecla].filter(Boolean).join(' + ')];
}

/** @param x { aj, guarda, pide(lista): se la dice al programa } */
export function atajos({ aj, guarda, pide }) {
  let hay = false, oye = '', pedido = '', fallo = '', cogidas = new Set();
  /** Mientras se elige una, Windows las suelta: si no, se quedaria con lo que se pulsa y aqui no llegaria. */
  function cuenta(otraVez) {
    const l = !hay || oye ? '' : ORDEN.flatMap((q, i) => { const t = aj.atajos[q]; return t ? [`${i + 1}:${t[0] | (i < 2 ? UNA_VEZ : 0)}:${t[1]}`] : []; }).join();
    if (l !== pedido || otraVez) pide(pedido = l);
  }
  function pinta() {
    $('cuales').replaceChildren(...ORDEN.map(q => {
      const f = crea('div', 'atajo'), b = crea('button', q === oye ? 'oye' : '', q === oye ? 'Pulsa las teclas…' : aj.atajos[q]?.[2] ?? 'Sin tecla'); b.type = 'button'; b.dataset.que = q;
      b.onclick = () => { oye = oye === q ? '' : q; fallo = ''; pinta(); cuenta(); $('cuales').querySelector(`[data-que=${q}]`).focus(); };
      f.append(crea('span', '', QUE[q]), ...cogidas.has(q) && aj.atajos[q] && q !== oye ? [crea('span', 'nota', 'La usa otro programa')] : [], b); return f;
    }));
    $('como-atajos').textContent = fallo || (oye ? 'Se pulsan las teclas nuevas. Supr la deja sin ninguna y Esc no cambia nada.' : 'Valen con el juego delante mientras haya una canción puesta. Para cambiar una se pulsa su botón.');
  }
  addEventListener('keydown', e => {
    if (!oye) return; e.preventDefault(); e.stopPropagation();
    if (e.key === 'Escape') oye = fallo = '';
    else if ((e.key === 'Delete' || e.key === 'Backspace') && !e.ctrlKey && !e.altKey) { aj.atajos[oye] = null; oye = fallo = ''; guarda(); }
    else {
      const t = lee(e); if (!t) return; if (t.mal) { fallo = t.mal; return pinta(); }
      for (const q of ORDEN) if (aj.atajos[q]?.[0] === t[0] && aj.atajos[q]?.[1] === t[1]) aj.atajos[q] = null;          // la misma no puede servir para dos cosas
      aj.atajos[oye] = t; oye = fallo = ''; guarda();
    }
    pinta(); cuenta();
  }, true);
  $('atajos').ontoggle = () => { if (!$('atajos').open && oye) { oye = fallo = ''; pinta(); cuenta(); } };
  pinta();
  return {
    /** Hay una cancion puesta, o ya no. */
    hay(si) { if (si !== hay) { hay = si; cuenta(); } },
    /** El programa ha olvidado lo que se le dijo. */
    otraVez() { cuenta(true); },
    /** Las que tiene cogidas otro programa, por su numero. */
    cogidas(l) { const s = new Set(l.split(',').filter(Boolean).map(n => ORDEN[n - 1])); if ([...s].join() !== [...cogidas].join()) { cogidas = s; pinta(); } },
    /** Que hay que hacer cuando llega ese numero. */
    cual: n => ORDEN[n - 1]
  };
}
