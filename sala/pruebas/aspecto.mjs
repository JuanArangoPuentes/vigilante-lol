// Abre cada pantalla de la sala, de la musica, de la administracion y de cambiar la contraseña, con datos de mentira y en
// varios tamaños, y mira lo que se ve: textos cortados, cosas que se pisan o se salen, letras que no se leen sobre su fondo y
// botones sin nombre o demasiado pequeños. Sin servidor, sin microfono y sin internet.
//   node aspecto.mjs <carpeta corta> [carpeta para las fotos, o -] [solo las que empiecen por esto, separado por comas]
import { createServer } from 'node:http';
import { mkdirSync, writeFileSync } from 'node:fs';
import { readFile } from 'node:fs/promises';
import { join } from 'node:path';
import { Participante, cerrarTodos, espera, hasta } from './navegador.mjs';
import { pagina } from '../servidor/puertas.js';
import { contesta, REPRODUCTOR } from './mentira.mjs';
const [dir, fotos = '-', solo = ''] = process.argv.slice(2); let U;
const TIPO = { html: 'text/html; charset=utf-8', css: 'text/css; charset=utf-8', js: 'text/javascript; charset=utf-8', jpg: 'image/jpeg', json: 'application/json' };

// ---------------------------------------------------------------- con que se llenan
const HOY = Date.now(), MIN = 60_000, HORA = 60 * MIN, DIA = 24 * HORA;
let n = 0; const m = (de, hace, texto, archivo) => ({ n: ++n, id: 'm' + n, de, nombre: { a: 'Ana', b: 'Beto', c: 'Caro', l: 'Leo', x: 'NombreDeVeinticuatroLetr' }[de] ?? 'Mando', hora: HOY - hace, texto, archivo });
const f = (id, nombre, tam, foto) => ({ id, nombre, tam, tipo: foto ? 'image/png' : 'application/octet-stream', foto: !!foto }), MB = 1 << 20;
const CHAT = [m('b', 26 * HORA, 'Mañana a las nueve, ¿no?'), m('c', 25.9 * HORA, 'dale'), m('b', 9 * MIN, '¿una más y a dormir?'), m('mando', 8 * MIN, 'dale, entro ya'), m('mando', 7.9 * MIN, 'les dejo la repetición de la anterior'), m('mando', 7.8 * MIN, '', f('f1', 'repeticion.rofl', 212 * MB)), m('l', 2 * MIN, 'Comparto la pantalla para que vean la jugada del minuto 23: https://ejemplo.com/repeticion?id=823&minuto=23')];
const LARGO = [...Array.from({ length: 14 }, (_, i) => m('abcl'[i % 4], (90 - i) * MIN, ['jajaja', 'el que pierda paga', 'no no no, eso no fue así, revisen la repetición con calma y me cuentan', 'gg'][i % 4])),
  m('x', 70 * MIN, 'Un mensaje largo de alguien con un nombre largo. ' + 'Con bastante texto para que ocupe varios renglones. '.repeat(4) + 'supercalifragilistico'.repeat(9)), m('b', 60 * MIN, '', f('g1', 'captura de la partida.png', 3 * MB, true)), m('a', 50 * MIN, 'primera línea\nsegunda línea\n\ncuarta'),
  m('b', 40 * MIN, '', f('g2', 'una carpeta entera con un nombre larguísimo que no cabe en un renglón, de las vacaciones de diciembre.zip', 48 * 1024 * MB)), m('b', 39 * MIN, '', f('g3', 'video.mkv', 1400 * MB)), m('c', 38 * MIN, '', f('g4', 'notas.txt', 812)), m('c', 37 * MIN, '', f('g5', 'mapa.zip', 90 * MB)), m('a', 36 * MIN, '', f('g6', 'mio.rar', 350 * MB))];
const GENTE = [{ nombre: 'Beto', habla: true }, { nombre: 'Caro', micro: false }, { nombre: 'Leo', pantalla: true }];
const DIEZ = [{ nombre: 'Beto', habla: true }, { nombre: 'Caro', micro: false }, { nombre: 'Leo', pantalla: true }, { nombre: 'NombreDeVeinticuatroLetr', juego: true }, { nombre: 'Nico', sonido: false }, { nombre: 'Rafa', musica: true }, { nombre: 'Santiago_2009', va: 'connecting' }, { nombre: 'WWWWWWWWWWWWWWWWWWWWWWWW', mudo: true }, { nombre: 'Ñandú', va: 'failed' }];
const cancion = (id, ref, titulo, artista, dura, puso, mas) => ({ id, tipo: 'youtube', ref, titulo, artista, dura, de: 'b', puso, ...mas });
const COLA = [cancion('k1', 'perro000003', 'Noche de clasificatorias', 'Los del Barrio', 200, 'Beto'), cancion('k2', 'larga000001', 'Un título larguísimo que tampoco cabe entero en su renglón por mucho que se quiera, remezcla de medianoche', 'Un artista de nombre también muy largo', 301, 'Caro'), cancion('k3', 'corta000001', 'Corta', '', 61, 'Ana')];
/** De todo lo que puede pasarle a una cancion, y tantas que no se pintan de una vez. */
const RARAS = [cancion('r1', '', 'Una de Spotify que se está buscando', 'Los Ejemplos', 0, 'Beto', { sp: 'z'.repeat(22) }), cancion('r2', '', 'No está', 'Nadie', 99, 'Caro', { mal: 'noesta' }), cancion('r3', 'duena000001', 'Con dueño', 'Los Ejemplos', 30, 'Ana', { mal: 'prohibida' }), cancion('r4', 'directo0001', 'Radio en directo', 'Emisora', 21600, 'Ana'), ...Array.from({ length: 60 }, (_, i) => cancion('s' + i, 'larga000001', 'Pista ' + (i + 1), 'Varios', 150 + i, 'Beto'))];
const LISTAS = [{ id: 'l1', nombre: 'Para jugar', canciones: [{ tipo: 'youtube', ref: 'video1abcde', titulo: 'Una de YouTube', artista: 'Canal', dura: 0 }, { tipo: 'youtube', ref: '', sp: 'x'.repeat(22), titulo: 'Una de Spotify con un nombre de los que no caben en un renglón, ni de lejos', artista: 'Quien sea', dura: 200 }, { tipo: 'archivo', ref: '00000000-0000-4000-8000-000000000000', titulo: 'Una propia', artista: '', dura: 61, tam: 5, mime: 'audio/mpeg' }] }, { id: 'l2', nombre: 'Vacía', canciones: [] }, { id: 'l3', nombre: 'Un nombre de lista de los más largos que se admiten aquí, 60', canciones: [] }];
const cuenta = (i, nombre, x = {}) => ({ id: 'c' + i, nombre, codigo: 'R3V' + (i % 10) + '-8HT' + (i % 7), creada: HOY - (40 - i) * DIA, version: '2.8', vista: HOY - i * 7 * HORA, activa: false, ...x });
const CUENTAS = [cuenta(1, 'Mando', { admin: true, activa: true, en: 'la sala Los panas' }), cuenta(2, 'Beto', { activa: true, en: 'la sala Los panas' }), cuenta(3, 'Caro', { activa: true }), cuenta(4, 'Leo', { version: '2.7' }), cuenta(5, 'Rafa', { bloqueada: true, version: '2.7' }), cuenta(6, 'NombreDeVeinticuatroLetr', { vista: 0, version: '' }), cuenta(7, 'WWWWWWWWWWWWWWWWWWWWWWWW', { activa: true, en: 'la sala Una sala con un nombre de los más largos' })];
const SALAS = [{ id: 's1', nombre: 'Los panas', codigo: 'H7KMQ2XT', dentro: 2, miembros: [{ cuenta: 'c1', desde: HOY - 40 * MIN, dentro: true }, { cuenta: 'c2', desde: HOY - 30 * MIN, mudo: true, dentro: true }, { cuenta: 'c7', desde: HOY - 3 * DIA, sinchat: true }, { cuenta: 'c5', desde: HOY - 9 * DIA, fuera: true }] }, { id: 's2', nombre: 'Una sala con un nombre de los más largos', codigo: 'WWWWMMMM', miembros: [] }];
const PANEL = { cuentas: CUENTAS, salas: SALAS, avisos: [{ cuenta: 'c4', cuando: HOY - 12 * MIN }] }, MUCHAS = { cuentas: [...CUENTAS, ...Array.from({ length: 33 }, (_, i) => cuenta(i + 8, 'Jugador' + (i + 8), i % 5 ? {} : { activa: true }))], salas: SALAS.slice(0, 1), avisos: [] };

// ---------------------------------------------------------------- las pantallas
const TECLAS = `document.getElementById('atajos').open = true; setTimeout(() => document.getElementById('atajos').scrollIntoView({ block: 'center' }), 60)`;
const JEFE = { yo: 'Mando', admin: true }, VER = `document.querySelector('.ver:not([hidden])').click()`, MUSICA = `document.getElementById('ver-musica').click()`;
const busca = t => `(q => { q.value = ${JSON.stringify(t)}; document.getElementById('buscar').requestSubmit(); })(document.getElementById('que'))`;
const BAJA = `(() => { const c = __sala.charla, pon = (id, x) => { const m = c.lista.find(m => m.archivo?.id === id); if (m) c.bajadas.set(id, { m, id, tam: m.archivo.tam, hecho: 0, ritmo: 0, estado: 'baja', enDisco: true, escrito: Promise.resolve(), ...x }); c.dispatchEvent(Object.assign(new Event('avance'), { dato: { id } })); };
  pon('f1', { hecho: 84 * 1048576, ritmo: 9.1 * 1048576 }); pon('g2', { hecho: 9e9, ritmo: 5e6 }); pon('g3', { hecho: 7e8, estado: 'espera' }); pon('g4', { estado: 'hecho' }); pon('g5', { estado: 'error', fallo: new DOMException('x', 'QuotaExceededError') }); })()`;
const BASE = { gente: GENTE, chat: CHAT, cola: COLA }, TAMANOS = ['1026x686', '860x560', '1280x672'];
const PANTALLAS = {
  'sala': { ...JEFE, ...BASE, haz: VER + ';' + BAJA, tam: TAMANOS },
  'sala-sin-pantalla': { ...BASE, haz: BAJA },
  'sala-sola': { yo: 'Ana', sala: 'La sala de los que juegan los jueves', tam: ['1026x686', '466x384'] },
  'sala-diez': { ...JEFE, ...BASE, gente: DIEZ, sala: 'Madrugadores & amigos', tam: ['1026x686', '860x560'] },
  'sala-diez-invitado': { ...BASE, gente: DIEZ },
  'sala-callada': { ...BASE, bluetooth: true, haz: `document.getElementById('sonido').click(); __sala.red.compartir({ getTracks: () => [] }); document.getElementById('compartir').textContent = 'Dejar de compartir'; document.getElementById('compartir').classList.add('activo')` },
  'sala-prohibido': { ...BASE, mudo: true, sinchat: true, bajo: true },
  'sala-avisos': { ...BASE, sinMicro: true, conectando: true, espera: 200 },
  'sala-entrando': { entrando: true },
  'sala-fuera': { ...BASE, haz: `document.getElementById('salir').click()`, tam: ['1026x686', '420x640'] },
  'sala-sin-programa': { sinVentana: true },
  'sala-chat': { ...BASE, chat: LARGO, mas: true, fotos: [['g1', 1280, 720, 200]], haz: BAJA, tam: TAMANOS },
  'sala-chat-arriba': { ...BASE, chat: LARGO, mas: true, fotos: [['g1', 1280, 720, 200]], haz: BAJA + `;document.getElementById('mensajes').scrollTop = 0` },
  'sala-foto': { ...BASE, chat: LARGO, fotos: [['g1', 1280, 720, 200]], haz: `setTimeout(() => document.querySelector('.foto').click(), 100)` },
  'sala-arrastra': { ...BASE, haz: `document.body.classList.add('arrastra')`, encima: true },
  'sala-moderar': { ...JEFE, ...BASE, api: { 'admin/panel': { cuentas: [{ id: 'c1', codigo: 'C0D0-X0Y2' }], salas: [{ id: 's1', miembros: [{ cuenta: 'c1' }] }] } }, haz: `document.querySelector('.ajusta:not([hidden])').click()` },
  'sala-estrecha': { ...JEFE, ...BASE, haz: VER, tam: ['600x760', '430x700'] },
  'sala-minima': { ...BASE, tam: ['466x384', '760x480'] },
  'sala-minima-sin-musica': { ...BASE, cola: null, tam: ['466x384', '640x470'] },
  'sala-diez-minima': { ...BASE, gente: DIEZ, tam: ['860x480', '466x384'] },
  'sala-config': { ...BASE, haz: `document.getElementById('configurar').click()`, tam: TAMANOS },
  'sala-config-abajo': { ...BASE, ajustes: { modo: 'tecla', vk: 77, tecla: 'M' }, haz: `document.getElementById('configurar').click(); document.getElementById('config').scrollTop = 1e9` },
  'musica-buscada': { ...BASE, haz: MUSICA + ';' + busca('perro andaluz'), tam: TAMANOS },
  'musica-cola': { ...BASE, listas: LISTAS, haz: MUSICA + `;document.querySelector('.lista').open = true` , tam: ['1026x686', '860x560', '466x384'] },
  'musica-raras': { ...BASE, cola: RARAS, rep: 2, haz: MUSICA, espera: 600, tam: ['1026x686', '860x560'] },
  'musica-pista': { ...BASE, haz: MUSICA + `;const q = document.getElementById('que'), d = new DataTransfer(); d.setData('text', 'https://www.youtube.com/playlist?list=PLcien'); q.dispatchEvent(new ClipboardEvent('paste', { clipboardData: d, bubbles: true, cancelable: true }))`, espera: 500, tam: ['1026x686', '466x384'] },
  'musica-cola-abajo': { ...BASE, listas: LISTAS, haz: MUSICA + `;document.querySelector('.lista').open = true; setTimeout(() => document.getElementById('musica').scrollTop = 1e9, 60)` },
  'musica-nada': { ...BASE, cola: null, haz: MUSICA },
  'musica-traida': { ...BASE, cola: null, haz: MUSICA + `;localStorage.setItem('lo que sonaba', JSON.stringify({ cola: ${JSON.stringify(COLA.slice(0, 3).map((c, i) => ({ ...c, id: 'traida' + i })))}, i: 0, t: 30, suena: true, rep: 0, cuando: Date.now() })); dispatchEvent(new StorageEvent('storage', { key: 'lo que sonaba', newValue: 'x' }))`, espera: 500, tam: ['1026x686', '640x470', '466x384'] },
  'musica-programas': { ...BASE, suenan: [{ pid: 1, nombre: 'Spotify' }, { pid: 2, nombre: 'Un navegador con nombre largo' }, { pid: 3, nombre: 'Brave' }], haz: MUSICA + `;document.getElementById('compartir-sonido').click()` },
  'musica-teclas': { ...BASE, cogidas: '3', ajustes: { atajos: { pausa: null } }, haz: MUSICA + ';' + TECLAS, tam: [...TAMANOS, '466x384'] },
  'musica-teclas-mal': { ...BASE, haz: MUSICA + ';' + TECLAS + `;document.querySelector('[data-que=sigue]').click(); dispatchEvent(new KeyboardEvent('keydown', { key: 'm', keyCode: 77 }))`, tam: ['1026x686', '466x384'] },
  'musica-sola-teclas': { hash: '#musica', haz: `__sala.musica.poner(${JSON.stringify(COLA.slice(0, 2))});` + TECLAS, espera: 400, tam: ['1026x686', '430x700'] },
  'musica-sola': { hash: '#musica', listas: LISTAS, haz: busca('perro andaluz') + `;__sala.musica.poner(${JSON.stringify(COLA.slice(0, 2))})`, espera: 500, tam: [...TAMANOS, '430x700', '466x384'] },
  'musica-sola-nada': { hash: '#musica' },
  'admin': { ...JEFE, hash: '#admin', api: { 'admin/panel': PANEL }, tam: ['1086x686', '860x640', '1280x672'] },
  'admin-enlace': { ...JEFE, hash: '#admin', api: { 'admin/panel': PANEL, 'admin/enlace': { nombre: 'Leo', enlace: 'Q'.repeat(43) } }, haz: `document.querySelector('.tarjeta button').click()` },
  'admin-muchas': { ...JEFE, hash: '#admin', api: { 'admin/panel': MUCHAS }, haz: `document.querySelector('#admin section:last-child').scrollIntoView()`, tam: ['1086x686', '860x640'] },
  'admin-nada': { ...JEFE, hash: '#admin', api: { 'admin/panel': { cuentas: CUENTAS.slice(0, 1), salas: [], avisos: [] } } },
  'admin-fallo': { ...JEFE, hash: '#admin', api: { 'admin/panel': { mal: 'El servidor no puede atender ahora mismo. Prueba más tarde.' } } },
  'admin-estrecha': { ...JEFE, hash: '#admin', api: { 'admin/panel': PANEL }, tam: ['600x760'] },
  'clave': { web: '/cambiar#x', tam: ['390x780', '1026x686', '320x560'] },
  'clave-mal': { web: '/cambiar#x', haz: `document.getElementById('a').value = '1234'; document.getElementById('b').value = '4321'; document.getElementById('f').requestSubmit()`, tam: ['390x780'] },
  'clave-hecha': { web: '/cambiar#x', haz: `document.getElementById('a').value = document.getElementById('b').value = '1234'; document.getElementById('f').requestSubmit()`, espera: 2600, tam: ['390x780'] },
  'clave-usada': { web: '/cambiar#x', api: { quien: { mal: 'Este enlace ya se ha usado o ha caducado. Hay que pedir otro al administrador.' } }, tam: ['390x780'] }
};
for (const c of ['#6fa8ff', '#35cfea', '#ff7ac6', '#f0f0f0']) { PANTALLAS['color-' + c.slice(1)] = { ...JEFE, ...BASE, color: c, haz: VER + ';' + BAJA }; PANTALLAS['color-musica-' + c.slice(1)] = { ...BASE, color: c, haz: MUSICA + ';' + busca('perro andaluz') }; }

// ---------------------------------------------------------------- lo que se mira (se ejecuta en la pagina)
/** @param fondo la foto de la ventana sin las letras, para saber de verdad sobre que cae cada una */
async function mira(fondo, encima) {
  const mal = [], W = innerWidth, H = innerHeight, raiz = document.querySelector('dialog[open]') ?? document.body;
  const nombre = e => (e.id ? '#' + e.id : e.localName + (e.className ? '.' + String(e.className).replaceAll(' ', '.') : '')) + (e.parentElement?.id && !e.id ? ' en #' + e.parentElement.id : ''), corta = t => t.trim().replace(/\s+/g, ' ').slice(0, 46);
  const seVe = e => e.checkVisibility({ opacityProperty: true, visibilityProperty: true, contentVisibilityAuto: true });
  /** El trozo de ventana donde se puede ver un elemento, y si lo que se sale por ahi se puede desplazar. */
  const hueco = e => {
    let x0 = 0, y0 = 0, x1 = W, y1 = H, baja = false, ancho = false;
    for (let p = e; p && p !== document.documentElement; p = p.parentElement) {
      const s = getComputedStyle(p); if (s.overflowX === 'visible' && s.overflowY === 'visible') continue;
      const r = p.getBoundingClientRect(); if (/auto|scroll/.test(s.overflowY)) baja = true; if (/auto|scroll/.test(s.overflowX) && p.scrollWidth > p.clientWidth + 1) ancho = true;
      x0 = Math.max(x0, r.left); y0 = Math.max(y0, r.top); x1 = Math.min(x1, r.left + p.clientLeft + p.clientWidth || r.right); y1 = Math.min(y1, r.bottom);
    }
    return { x0, y0, x1, y1, baja, ancho };
  };
  // Los textos, uno a uno, donde caen de verdad.
  const textos = [], pasea = document.createTreeWalker(raiz, NodeFilter.SHOW_TEXT);
  for (let t; (t = pasea.nextNode());) {
    const e = t.parentElement; if (!t.data.trim() || /^(SCRIPT|STYLE|OPTION)$/.test(e.tagName) || !seVe(e)) continue;
    const d = document.createRange(); d.selectNodeContents(t); const h = hueco(e), s = getComputedStyle(e);
    if (e.scrollWidth > e.clientWidth + 1 && e.clientWidth && s.textOverflow === 'ellipsis' && !e.closest('[title]')?.title) mal.push(`cortado con puntos y sin letrero: ${nombre(e)} «${corta(t.data)}»`);
    for (const r of d.getClientRects()) {
      if (r.width < 1 || r.height < 1) continue;
      const puntos = s.textOverflow === 'ellipsis' || e.parentElement && getComputedStyle(e.parentElement).textOverflow === 'ellipsis';
      if (!puntos && !h.ancho && (r.right > h.x1 + 1 || r.left < h.x0 - 1)) mal.push(`se sale a lo ancho: ${nombre(e)} «${corta(t.data)}» ${Math.round(r.left)}..${Math.round(r.right)} en ${Math.round(h.x0)}..${Math.round(h.x1)}`);
      if (!h.baja && (r.bottom > h.y1 + 3 || r.top < h.y0 - 3)) mal.push(`se sale a lo alto: ${nombre(e)} «${corta(t.data)}»`);
      const x = { e, t: t.data, s, x0: Math.max(r.left, h.x0), y0: Math.max(r.top, h.y0), x1: Math.min(r.right, h.x1), y1: Math.min(r.bottom, h.y1) };
      if (x.x1 - x.x0 > 2 && x.y1 - x.y0 > 4) textos.push(x);
    }
  }
  if (!encima) for (let i = 0; i < textos.length; i++) for (let k = i + 1; k < textos.length; k++) {
    const a = textos[i], b = textos[k]; if (a.e === b.e) continue;
    if (Math.min(a.x1, b.x1) - Math.max(a.x0, b.x0) > 2 && Math.min(a.y1, b.y1) - Math.max(a.y0, b.y0) > 5) mal.push(`se pisan: «${corta(a.t)}» y «${corta(b.t)}»`);
  }
  // Los mandos: con nombre, de un tamaño que se pueda pulsar y sin taparse.
  const mandos = [...raiz.querySelectorAll('button, input, select, textarea, summary, a[href]')].filter(seVe).map(e => ({ e, r: e.getBoundingClientRect(), h: hueco(e.parentElement) }));
  for (const { e, r, h } of mandos) {
    if (!(e.textContent.trim() && e.tagName !== 'SELECT' || e.getAttribute('aria-label') || e.labels?.length || e.title)) mal.push('sin nombre: ' + nombre(e));
    if (e.tagName !== 'A' && !/radio|checkbox/.test(e.type) && (r.height < 24 || r.width < 24) && !(e.type === 'range' && r.height >= 16)) mal.push(`demasiado pequeño: ${nombre(e)} ${Math.round(r.width)}x${Math.round(r.height)}`);
    if (!h.ancho && (r.right > h.x1 + 1 || r.left < h.x0 - 1)) mal.push('mando que se sale a lo ancho: ' + nombre(e)); if (!h.baja && (r.bottom > h.y1 + 1 || r.top < h.y0 - 1)) mal.push('mando que se sale a lo alto: ' + nombre(e) + ' «' + corta(e.textContent) + '»');
    if (/^(BUTTON|SELECT)$/.test(e.tagName) && e.scrollWidth > e.clientWidth + 1) mal.push(`no cabe su texto: ${nombre(e)} «${corta(e.textContent)}»`);
  }
  if (!encima) for (let i = 0; i < mandos.length; i++) for (let k = i + 1; k < mandos.length; k++) {
    const a = mandos[i], b = mandos[k]; if (a.e.contains(b.e) || b.e.contains(a.e)) continue;
    const corte = (r, h) => ({ x0: Math.max(r.left, h.x0), y0: Math.max(r.top, h.y0), x1: Math.min(r.right, h.x1), y1: Math.min(r.bottom, h.y1) }), p = corte(a.r, a.h), q = corte(b.r, b.h);
    if (Math.min(p.x1, q.x1) - Math.max(p.x0, q.x0) > 1 && Math.min(p.y1, q.y1) - Math.max(p.y0, q.y0) > 1) mal.push(`mandos que se pisan: ${nombre(a.e)} y ${nombre(b.e)}`);
  }
  if (document.documentElement.scrollWidth > W + 1) mal.push('la ventana entera se sale a lo ancho: ' + document.documentElement.scrollWidth);
  for (const e of raiz.querySelectorAll('*')) if (/auto|scroll/.test(getComputedStyle(e).overflowX) && seVe(e) && e.scrollWidth > e.clientWidth + 1 && !e.dataset.ancha) mal.push(`hay que moverse a los lados: ${nombre(e)} ${e.scrollWidth} en ${e.clientWidth}`);
  // El contraste, sobre el fondo de verdad: la foto es la de esta misma ventana con las letras transparentes. Vale lo que se lee en nueve de cada diez puntos.
  const b = await createImageBitmap(new Blob([Uint8Array.from(atob(fondo), c => c.charCodeAt(0))])), c = new OffscreenCanvas(b.width, b.height), g = c.getContext('2d', { willReadFrequently: true }); g.drawImage(b, 0, 0);
  const luz = ([r, v, a]) => { const f = x => (x /= 255) <= .03928 ? x / 12.92 : ((x + .055) / 1.055) ** 2.4; return .2126 * f(r) + .7152 * f(v) + .0722 * f(a); }, contra = (p, q) => { const a = luz(p), d = luz(q); return (Math.max(a, d) + .05) / (Math.min(a, d) + .05); };
  const seLee = (e, que, color, s, x0, y0, x1, y1) => {
    if (x1 - x0 < 4 || y1 - y0 < 4) return;
    let [r, v, a, o = 1] = color.match(/[\d.]+/g).map(Number); if (color.startsWith('color')) [r, v, a] = [r * 255, v * 255, a * 255]; for (let p = e; p; p = p.parentElement) o *= +getComputedStyle(p).opacity;
    const d = g.getImageData(Math.round(x0), Math.round(y0), Math.max(1, Math.round(x1 - x0)), Math.max(1, Math.round(y1 - y0))).data, l = [];
    for (let i = 0; i < d.length; i += 4) { const f = [d[i], d[i + 1], d[i + 2]]; l.push(contra([r, v, a].map((n, k) => n * o + f[k] * (1 - o)), f)); }
    const px = parseFloat(s.fontSize), pide = px >= 24 || px >= 18.6 && +s.fontWeight >= 600 ? 3 : 4.5, peor = l.sort((x, y) => x - y)[Math.floor(l.length / 10)];
    if (peor < pide) mal.push(`no se lee: ${nombre(e)} «${corta(que)}» ${peor.toFixed(1)} a 1`);
    if (px < 11.5) mal.push(`letra pequeña: ${nombre(e)} ${px} px`);
  };
  if (!encima) {
    for (const x of textos) if (!x.e.closest(':disabled, .pendiente')) seLee(x.e, x.t, x.s.color, x.s, x.x0, x.y0, x.x1, x.y1);
    for (const { e, r, h } of mandos) if (e.placeholder && !e.value && !e.disabled) { const s = getComputedStyle(e, '::placeholder'); seLee(e, e.placeholder, s.color, s, Math.max(h.x0, r.left + 10), Math.max(h.y0, r.top + 6), Math.min(h.x1, r.right - 10), Math.min(h.y1, r.bottom - 6)); }
  }
  // Al llegar con el teclado se tiene que ver donde se esta.
  const antes = document.activeElement; for (const { e } of mandos.slice(0, 60)) { if (e.disabled) continue; e.focus({ focusVisible: true, preventScroll: true }); if (document.activeElement === e) { const s = getComputedStyle(e); if (s.outlineStyle === 'none' || parseFloat(s.outlineWidth) < 2) mal.push('sin marca al llegar con el teclado: ' + nombre(e)); } } antes?.focus?.({ preventScroll: true });
  return [...new Set(mal)];
}

// ---------------------------------------------------------------- a mirar
let ahora = {}; const PAGINA = new URL('../pagina/', import.meta.url), lee = f => readFile(f === 'logo.jpg' ? new URL('../../recursos/logo.jpg', import.meta.url) : /^(programa|voz|red)\.js$/.test(f) ? new URL('falsos.js', import.meta.url) : new URL(f, PAGINA));
const s = createServer(async (q, r) => {
  const ruta = q.url.split('?')[0], di = (tipo, x, cabeceras = {}, codigo = 200) => { r.writeHead(codigo, { 'Content-Type': tipo, 'Cache-Control': 'no-store', ...cabeceras }); r.end(x); };
  if (ruta === '/api/pide') { let t = ''; for await (const x of q) t += x; const { a, con } = JSON.parse(t); return di(TIPO.json, JSON.stringify(contesta(a, con))); }
  if (ruta.startsWith('/api/')) { q.resume(); const que = ruta.slice(5); return di(TIPO.json, JSON.stringify(ahora.api?.[que] ?? { quien: { nombre: 'NombreDeVeinticuatroLetr' }, cambiar: { nombre: 'NombreDeVeinticuatroLetr' } }[que] ?? {})); }
  const h = pagina(ruta); if (h) return di(h[0], h[1], h[2]);
  const f = ruta.split('/').pop() || 'index.html'; if (f === 'datos.json') return di(TIPO.json, JSON.stringify(ahora));
  try { const b = await lee(f); di(TIPO[f.split('.')[1]], f === 'index.html' ? b.toString().replaceAll('https://*.workers.dev', U) : b); } catch { di('text/plain', '', {}, 404); }
}); await new Promise(r => s.listen(0, '127.0.0.1', r)); U = 'http://127.0.0.1:' + s.address().port;      // el puerto que haya libre: se pueden mirar varios trozos a la vez
const fuera = u => /iframe_api/.test(u) ? { tipo: 'text/javascript', cuerpo: Buffer.from(REPRODUCTOR) } : { tipo: 'application/json', cuerpo: Buffer.from(JSON.stringify([{ assets: [{ download_count: 1234 }] }])) };
let mal = 0, vistas = 0;
try {
  mkdirSync(dir, { recursive: true }); if (fotos !== '-') mkdirSync(fotos, { recursive: true });
  const p = await Participante.abrir('aspecto', dir, 'nada', '', [], p => p.responde('https://*', fuera));
  for (const [nombre, { tam = ['1026x686'], haz, hash = '', web, espera: aguarda = 0, encima = false, ...datos }] of Object.entries(PANTALLAS)) {
    if (!solo.split(',').some(x => nombre.startsWith(x))) continue;
    for (const t of tam) {
      const [w, h] = t.split('x').map(Number); ahora = datos; p.fallos.length = 0; vistas++;
      await p.orden('Emulation.setDeviceMetricsOverride', { width: w, height: h, deviceScaleFactor: 1, mobile: false });
      await p.orden('Page.navigate', { url: 'about:blank' }); await p.orden('Page.navigate', { url: web ? U + web : `${U}/x/${hash}` });
      await hasta(() => p.di(web ? `document.getElementById('dice').textContent !== 'Comprobando el enlace…'` : datos.sinVentana || datos.entrando || datos.conectando ? `document.readyState === 'complete' && globalThis.__sala` : hash === '#admin' ? `!!document.querySelector('#admin h1') || !!document.getElementById('aviso').textContent` : hash ? `!!globalThis.__sala?.musica` : `!!globalThis.__sala?.red?.unida`), 8000);
      await espera(180); if (haz) await p.di(`void (() => { ${haz} })()`); await espera(420 + aguarda);
      const r = await p.orden('Page.captureScreenshot', { format: 'png' });
      await p.di(`void (h => { h.replaceSync('*, *::before, *::after { -webkit-text-fill-color: #0000 !important; } ::placeholder { color: #0000 !important; }'); document.adoptedStyleSheets = [h]; })(new CSSStyleSheet())`);
      const sin = await p.orden('Page.captureScreenshot', { format: 'png' }); await p.di('void (document.adoptedStyleSheets = [])');
      for (const type of ['keyDown', 'keyUp']) await p.orden('Input.dispatchKeyEvent', { type, key: 'Shift', code: 'ShiftLeft', windowsVirtualKeyCode: 16 });       // desde aqui se anda con el teclado
      const l = await p.di(`(${mira})(${JSON.stringify(sin.result.data)}, ${encima})`); l.push(...p.fallos.filter(x => !/AudioContext encountered/.test(x)).map(x => 'error en la página: ' + x));       // eso es que el equipo de pruebas no tiene sonido
      if (fotos !== '-') writeFileSync(join(fotos, `${nombre}-${t}.png`), Buffer.from(r.result.data, 'base64'));
      if (l.length) { mal++; console.log(`  FALLO  ${nombre} ${t}\n` + l.map(x => '           ' + x).join('\n')); }
    }
  }
  console.log(`  ${mal ? 'FALLO ' : 'ok    '} ${vistas} pantallas miradas, ${mal} con algo que corregir`);
} catch (e) { console.log(e); mal++; }
finally { await cerrarTodos(); s.close(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
