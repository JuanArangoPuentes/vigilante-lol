// La pestaña de musica: pedir canciones, lo que suena y las listas guardadas.
import { reloj } from './musica.js';
import { enlace, DIRECTO, TOPE } from './catalogo.js';
const $ = id => document.getElementById(id);
const crea = (e, clase, texto) => { const x = document.createElement(e); if (clase) x.className = clase; if (texto != null) x.textContent = texto; return x; };
const mando = (texto, f, clase) => { const b = crea('button', clase, texto); b.type = 'button'; b.onclick = f; return b; };
const cuantas = n => n === 1 ? '1 canción' : n + ' canciones';
/** Renglones que se pintan de una vez. De una lista de quinientas casi nunca se miran todas, y puede haber un juego delante. */
const TANDA = 40;

/** @param x { musica, catalogo, listas, avisa, regula } */
export function monta(x) {
  const { musica, catalogo, listas, avisa, regula } = x, abiertas = new Set(), enteras = new Set();
  /** Lo que se le cuenta a la persona debajo del campo, con lo que puede hacer. */
  const dice = (texto, ...botones) => { $('pista').replaceChildren(...texto ? [crea('span', '', texto), ...botones] : []); };
  const minutos = () => { const m = Math.ceil(catalogo.descansa / 60_000); return m > 1 ? `dentro de unos ${m} minutos` : 'dentro de un momento'; };
  const porque = (e, sitio) => ({
    red: `No se ha podido llegar a ${sitio}. Conviene mirar la conexión y probar otra vez.`,
    mucho: `YouTube no contesta a más búsquedas por ahora. Se puede probar otra vez ${minutos()}; mientras tanto, los enlaces de YouTube sí funcionan.`,
    nohay: 'Ese enlace no lleva a ninguna canción: no existe, es privado o no es de YouTube ni de Spotify.',
    prohibido: 'Su dueño no permite ese vídeo fuera de YouTube y no se ha encontrado otro igual.'
  }[e.por] ?? `${sitio} ha contestado algo que esta versión no entiende. Si pasa siempre, hay que actualizar el programa.`);

  // ---------------------------------------------------------------- una cancion en pantalla
  function fila(c, nota, ...mandos) {
    const l = crea('li', 'cancion'), t = crea('div'); t.append(crea('span', 'titulo', c.titulo), crea('span', 'nota', nota || [c.artista, c.dura >= DIRECTO ? 'en directo' : c.dura > 0 && reloj(c.dura), c.puso && 'la puso ' + c.puso].filter(Boolean).join(' · ')));
    t.title = [...t.children].map(e => e.textContent).filter(Boolean).join('\n'); l.append(t, ...mandos.filter(Boolean)); return l;
  }
  function aLista(c, archivo) {
    const s = crea('select'); s.setAttribute('aria-label', 'Añadir a una lista'); const op = (v, t) => { const o = crea('option', '', t); o.value = v; return o; };
    s.append(op('', 'Añadir a…'), ...listas.l.map(q => op(q.id, q.nombre)), op('nueva', 'Una lista nueva'));
    s.onchange = async () => { const q = s.value === 'nueva' ? listas.crear() : listas.una(s.value); s.value = ''; if (q) dice(await listas.meter(q.id, c, archivo?.()) ? `Guardada en ${q.nombre}.` : `Ya estaba en ${q.nombre}, o no caben más.`); };
    return s;
  }
  /** Los primeros renglones y, si hay mas, un boton para verlos todos. */
  function tanda(clave, l, f) {
    const o = crea('ol'), hay = enteras.has(clave) ? l : l.slice(0, TANDA); o.append(...hay.map(f));
    if (hay.length < l.length) { const m = crea('li', 'mas'); m.append(mando(`Ver las otras ${l.length - hay.length}`, () => { enteras.add(clave); m.parentNode.replaceChildren(...l.map(f)); }, 'suave')); o.append(m); }
    return o;
  }

  // ---------------------------------------------------------------- pedir
  /** Al final de la cola, y se cuenta como ha quedado. */
  function pone(l) {
    musica.ceder(); const delante = musica.ahora ? musica.e.cola.length - musica.e.i : 0, n = musica.poner(l), una = l.length === 1 && l[0];
    return { n, texto: !n ? `No caben más: en la cola hay sitio para ${TOPE} canciones.` : una ? delante ? `Añadida «${una.titulo}». Suena después de ${delante === 1 ? 'la que hay puesta' : `las ${delante} que hay delante`}.` : `Suena «${una.titulo}».` : '' };
  }
  async function poneEnlace(e) {
    const sitio = e.de === 'spotify' ? 'Spotify' : 'YouTube'; dice('Leyendo el enlace…');
    let r; try { r = await catalogo.trae(e, (n, total) => dice(`Leyendo la lista: van ${n}${total ? ' de ' + total : ''}…`)); } catch (f) { return dice(porque(f, sitio)); }
    const l = r.una > 0 ? [...r.canciones.slice(r.una), ...r.canciones.slice(0, r.una)] : r.canciones, { n, texto } = pone(l); if (!n) return dice(texto);
    if (l.length === 1) return dice(texto + (r.cambiada ? ' Su dueño no permite el vídeo del enlace fuera de YouTube: se ha puesto otra versión de la misma canción.' : ''), ...r.mezcla ? [mando('Añadir la mezcla entera', async () => { try { const m = await catalogo.lista(r.mezcla, e.v), c = m.canciones.filter(y => y.ref !== e.v); dice(`Añadidas ${cuantas(musica.poner(c))} de la mezcla.`, guarda(m)); } catch (f) { dice(porque(f, sitio)); } })] : []);
    dice(`Añadidas ${cuantas(n)} de «${r.nombre}».` + (r.justas ? ' Spotify solo enseña las 100 primeras de una lista.' : n < l.length ? ` En la cola caben ${TOPE}.` : r.canciones.length >= TOPE && r.total > TOPE ? ` La lista tiene ${r.total}: se cogen las ${TOPE} primeras.` : r.total > l.length ? ` Las otras ${r.total - l.length} ya no se pueden ver en YouTube.` : ''), guarda(r));
  }
  const guarda = r => mando('Guardar como lista', () => { const q = listas.guardar(r.nombre, r.canciones); if (!q) return dice('No se ha podido guardar: entre todas las listas ya no caben más canciones.'); abiertas.add(q.id); pintaListas(); dice(`Guardada en las listas como «${q.nombre}».`); });
  /** Uno o varios enlaces, vengan solos o en medio de un texto. Devuelve si habia alguno. */
  function enlaces(texto) {
    const l = (texto.match(/\S+/g) ?? []).map(enlace).filter(Boolean), buenos = l.filter(e => !e.no); if (!l.length) return false;
    (async () => { for (const e of buenos.length ? buenos.slice(0, 20) : l.slice(0, 1)) await poneEnlace(e); })(); return true;
  }
  let pregunta = 0;
  const quita = () => { pregunta++; $('que').value = ''; $('halladas').replaceChildren(); };
  /** Un enlace suena sin preguntar mas. Con un nombre se elige entre lo que salga; desde el chat, directamente lo primero. */
  async function pide(texto, primera) {
    if (enlaces(texto)) return quita();
    const q = texto.trim(), h = $('halladas'), mia = ++pregunta; if (!q) return;
    $('que').value = q; dice(''); h.replaceChildren(crea('p', 'nota', 'Buscando…'));
    let r; try { r = await catalogo.busca(q); } catch (e) { if (mia === pregunta) { h.replaceChildren(); dice(porque(e, 'YouTube')); } return; }
    if (mia !== pregunta) return;                               // ya se esta buscando otra cosa
    const c = r.canciones[0] ?? r.videos[0]; if (primera && c) { quita(); return dice(pone([c]).texto); }
    h.replaceChildren(...[['Canciones', r.canciones], ['Vídeos', r.videos]].filter(([, l]) => l.length).map(([titulo, l]) => { const d = crea('section'), o = crea('ol'); o.append(...l.map(c => fila(c, '', mando('Poner', () => dice(pone([c]).texto)), aLista(c)))); d.append(crea('h3', '', titulo), o); return d; }));
    if (!c) h.append(crea('p', 'nota', 'Nada con ese nombre.'));
  }
  $('buscar').onsubmit = e => { e.preventDefault(); pide($('que').value); };
  $('que').onpaste = e => { if (enlaces(e.clipboardData.getData('text'))) { e.preventDefault(); quita(); } };          // con pegarlo basta

  // ---------------------------------------------------------------- lo que suena
  const MAL = { noesta: 'No está en YouTube', noexiste: 'Ya no está en YouTube', prohibida: 'Su dueño no la permite fuera de YouTube', archivo: 'No se puede reproducir en este equipo', video: 'YouTube no la pone en este equipo', atasco: 'No ha llegado a cargar' };
  let pinta = false;
  function cola() {
    if (document.hidden) { pinta = true; return; }              // con un juego delante no hace falta pintar nada: se hace al volver
    pinta = false; const { cola: l, i, rep } = musica.e, c = musica.ahora, va = l.slice(i);
    $('sonando').hidden = !c; $('sin-cola').hidden = va.length > 0; $('sin-cola').textContent = musica.solo ? 'Todavía nada. Con pegar un enlace basta.' : 'Todavía nada. Lo que se ponga aquí lo oyen todos a la vez.';
    if (c) { $('cancion').textContent = c.titulo + (c.artista ? ' — ' + c.artista : ''); $('cancion').title = $('cancion').textContent; $('pausa').textContent = $('pausa').title = musica.sonando ? 'Pausar' : 'Seguir'; $('pausa').classList.toggle('suena', musica.sonando); $('otra').title = 'Siguiente'; }
    $('de-cola').hidden = !l.length; $('repetir').className = 'suave' + (rep === 2 ? ' una' : ''); $('repetir').classList.toggle('activo', rep > 0); $('repetir').textContent = rep === 2 ? 'Se repite esta' : rep === 1 ? 'Se repiten todas' : 'Repetir'; $('mezclar').disabled = $('vaciar').disabled = va.length < 2; $('van').textContent = va.length > 1 ? cuantas(va.length) : '';
    $('cola').replaceChildren(...tanda('cola', va, q => {
      const k = q === c, mal = MAL[q.mal ?? musica.malas.get(q.id)], parada = k && !mal && musica.callada, nota = mal ?? (musica.buscando === q.id ? 'Buscándola en YouTube…' : parada ? 'En pausa solo en este equipo' : '');
      const f = fila(q, nota, parada ? mando('Seguir', () => musica.pausar(false), 'suave') : k && !mal ? null : mando(mal ? 'Probar otra vez' : 'Poner ya', () => musica.saltar(q.id), 'suave'), mando('Quitar', () => musica.quitar(q.id), 'suave'), aLista(q, () => musica.archivoDe(q.ref))); if (k) f.classList.add('suena'); return f;
    }).children);
    for (const r of document.getElementsByName('para')) r.checked = r.value === (musica.solo && !musica.cede ? 'mi' : 'sala'); $('a-todos').hidden = !(musica.red && musica.solo && c);
  }
  let mueve = false;                                            // mientras se arrastra, la barra es de quien la arrastra
  const tiempo = () => {
    const c = musica.ahora; if (!c || document.hidden) return;
    const sin = !c.dura || c.dura >= DIRECTO, va = Math.max(0, sin ? musica.donde() : Math.min(musica.donde(), c.dura)), d = $('donde');          // una emision en directo no tiene final
    $('tiempo').textContent = musica.buscando === c.id ? 'Buscándola…' : c.dura >= DIRECTO ? 'En directo' : sin ? reloj(va) : `${reloj(mueve ? +d.value : va)} / ${reloj(c.dura)}`; d.hidden = sin;
    if (!mueve && !sin) { d.max = Math.max(1, Math.floor(c.dura)); regula(d, Math.floor(va)); }
  };
  $('donde').oninput = () => { mueve = true; tiempo(); }; $('donde').onchange = () => { mueve = false; musica.ir(+$('donde').value); };
  $('pausa').onclick = () => musica.pausar(musica.sonando); $('otra').onclick = () => musica.siguiente(); $('anterior').onclick = () => musica.anterior();
  $('repetir').onclick = () => musica.repetir((musica.e.rep + 1) % 3); $('mezclar').onclick = () => musica.mezclar(); $('vaciar').onclick = () => musica.vaciar();
  for (const r of document.getElementsByName('para')) r.onchange = () => musica.aSolas(r.value === 'mi');
  $('a-todos').onclick = () => { const hay = !!musica.sala.cola[musica.sala.i], n = musica.paraTodos(); dice(!n ? `No caben más: en la cola hay sitio para ${TOPE} canciones.` : hay ? `En la sala ya hay música: ${n === 1 ? 'se ha añadido' : `se han añadido ${cuantas(n)}`} detrás.` : 'Ahora la oyen todos en la sala.'); };
  $('mias').onclick = () => $('canciones').click(); $('canciones').onchange = e => { musica.ponerArchivos([...e.target.files]); e.target.value = ''; };
  document.addEventListener('visibilitychange', () => { if (pinta) cola(); tiempo(); });
  let dicho = 0;
  for (const [que, f] of [
    ['nosirve', e => avisa(`«${e.dato}» no es una canción que se pueda reproducir, o pesa más de 500 MB.`, true)],
    ['saltada', e => { const m = MAL[e.dato.mal]; dice(`«${e.dato.titulo}»: ${m[0].toLowerCase() + m.slice(1)}. Se ha pasado a la siguiente.`); }],
    ['nobusca', e => dice(porque({ por: e.dato }, 'YouTube'))],
    ['sinyoutube', () => { if (performance.now() - dicho > 60_000) { dicho = performance.now(); dice('YouTube no carga en este equipo ahora mismo. Se sigue probando. Si hay conexión y no se arregla, conviene comprobar que la fecha, la hora y la zona horaria de Windows estén bien.'); } }],
    ['cede', () => dice('En la sala hay música, y ahora suena esa. La de antes sigue en «Solo en este equipo».')],
    ['mudo', () => dice('Hay que pulsar una vez en el vídeo para que empiece a sonar.')],
    ['cambio', () => { cola(); tiempo(); }]
  ]) musica.addEventListener(que, f);

  // ---------------------------------------------------------------- listas
  /** Lo que suena de una lista: a las canciones propias hay que ponerles su archivo, y las que ya no lo tienen se quedan fuera. */
  async function deLista(q) {
    const l = []; for (const c of q.canciones) { if (c.tipo === 'archivo') { const f = await listas.archivo(c.ref); if (!f) continue; musica.tengo(c.ref, f); } l.push(c); }
    return l;
  }
  function pintaListas() {
    $('listas').replaceChildren(...listas.l.map(q => {
      const d = crea('details', 'lista'), s = crea('summary'); s.title = q.nombre; s.append(crea('b', '', q.nombre), crea('span', 'nota', cuantas(q.canciones.length)));
      const dentro = () => {
        const nombre = crea('input'); nombre.value = q.nombre; nombre.maxLength = 60; nombre.setAttribute('aria-label', 'Nombre de la lista'); nombre.onchange = () => listas.llamar(q.id, nombre.value);
        let seguro = false; const borra = mando('Borrar lista', () => { if (seguro) listas.borrar(q.id); else { seguro = true; borra.textContent = 'Pulsa otra vez para borrarla'; } }, 'suave');
        const m = crea('div', 'linea'); if (q.canciones.length) m.append(mando('Reproducir', async () => musica.ponerLista(await deLista(q)), 'principal'), mando('Añadir a la cola', async () => dice(`Añadidas ${cuantas(musica.poner(await deLista(q)))} de «${q.nombre}».`))); m.append(nombre, borra);
        return [m, q.canciones.length ? tanda(q.id, q.canciones, c => fila(c, '', mando('Poner', async () => { const [y] = await deLista({ canciones: [c] }); dice(y ? pone([y]).texto : 'Esa canción ya no está en este equipo.'); }, 'suave'), mando('Quitar', () => listas.sacar(q.id, c), 'suave'))) : crea('p', 'nota', 'Está vacía. Se llena con «Añadir a…», al lado de cada canción, o pegando arriba el enlace de una lista y guardándola.')];
      };
      d.append(s); d.open = abiertas.has(q.id); if (d.open) d.append(...dentro());          // lo de dentro, solo si se abre
      d.ontoggle = () => { if (d.open) { abiertas.add(q.id); if (!s.nextSibling) d.append(...dentro()); } else abiertas.delete(q.id); }; return d;
    }));
  }
  $('nueva-lista').onclick = () => { const q = listas.crear(); abiertas.add(q.id); pintaListas(); };
  listas.addEventListener('cambio', () => { pintaListas(); cola(); });
  cola(); pintaListas();
  return { pide, enlaces, dice, tiempo };
}
