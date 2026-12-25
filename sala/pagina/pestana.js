// La pestaña de musica: buscar, lo que suena y las listas.
import { busca, reloj } from './musica.js';
const $ = id => document.getElementById(id);
const crea = (e, clase, texto) => { const x = document.createElement(e); if (clase) x.className = clase; if (texto != null) x.textContent = texto; return x; };
const mando = (texto, f, clase) => { const b = crea('button', clase, texto); b.type = 'button'; b.onclick = f; return b; };
const video = t => /^https?:\/\/(?:[\w-]+\.)*(?:youtube\.com\/(?:watch\?(?:.*&)?v=|shorts\/|live\/|embed\/)|youtu\.be\/)([\w-]{11})/i.exec(t)?.[1];
const spotify = t => /^https?:\/\/open\.spotify\.com\/(?:intl-\w+\/)?((?:track|album|playlist|artist)\/\w{22})/i.exec(t)?.[1];

/** @param x { musica, listas, programa, yo, avisa, regula, enSala } */
export function monta(x) {
  const { musica, listas, programa, avisa, regula } = x, abiertas = new Set();
  const abrir = url => { programa.decir({ t: 'abrir', url }); };
  const enYoutube = refs => { abrir(refs.length === 1 ? `https://www.youtube.com/watch?v=${refs[0]}` : `https://www.youtube.com/watch_videos?video_ids=${encodeURIComponent(refs.slice(0, 50).join(','))}`); fuera('YouTube'); };
  const fuera = donde => { $('pista').textContent = `Se abre en ${donde}.` + (x.enSala() ? ' Para que lo oigan todos en la sala, pulsa «Compartir el sonido de un programa» cuando esté sonando.' : ''); };

  /** Una cancion en pantalla. */
  function fila(c, ...mandos) {
    const l = crea('li', 'cancion'), t = crea('div'); t.append(crea('span', 'titulo', c.titulo), crea('span', 'nota', [c.artista, c.dura > 0 && c.tipo !== 'youtube' && reloj(c.dura), c.puso && 'la puso ' + c.puso].filter(Boolean).join(' · ')));
    t.title = [...t.children].map(e => e.textContent).filter(Boolean).join('\n'); l.append(t, ...mandos.filter(Boolean)); return l;
  }
  function aLista(c, archivo) {
    const s = crea('select'); s.setAttribute('aria-label', 'Añadir a una lista'); const op = (v, t) => { const o = crea('option', '', t); o.value = v; return o; };
    s.append(op('', 'Añadir a…'), ...listas.l.map(q => op(q.id, q.nombre)), op('nueva', 'Una lista nueva'));
    s.onchange = async () => { const q = s.value === 'nueva' ? listas.crear() : listas.una(s.value); s.value = ''; if (q) $('pista').textContent = await listas.meter(q.id, c, archivo?.()) ? `Añadida a ${q.nombre}.` : `Ya estaba en ${q.nombre}, o la lista está llena.`; };
    return s;
  }
  const deYoutube = c => fila(c, mando('Abrir en YouTube', () => enYoutube([c.ref])), aLista(c));
  const deSpotify = c => fila(c, mando('Abrir en Spotify', () => { abrir('https://open.spotify.com/' + c.ref); fuera('Spotify'); }), mando('Buscarla en YouTube', () => busqueda(c.titulo), 'suave'), aLista(c));
  const deAqui = c => fila(c, mando('Poner', () => musica.poner(c)), aLista(c));

  // ---------------------------------------------------------------- buscar
  async function busqueda(texto) {
    const q = texto.trim(), h = $('halladas'); if (!q) return;
    $('que').value = q; $('pista').textContent = '';
    const v = video(q), s = spotify(q), seccion = (titulo, ...hijos) => { const d = crea('section'); d.append(crea('h3', '', titulo), ...hijos); return d; }, lista = (l, f) => { const o = crea('ol'); o.append(...l.map(f)); return o; };
    if (v) {
      programa.decir({ t: 'titulo', url: `https://www.youtube.com/watch?v=${v}` });
      const d = await new Promise(r => { const f = e => { if (e.dato.url.endsWith(v)) { programa.removeEventListener('titulo', f); r(e.dato); } }; programa.addEventListener('titulo', f); setTimeout(() => r({}), 6000); });
      return h.replaceChildren(seccion('Enlace de YouTube', lista([{ tipo: 'youtube', ref: v, titulo: d.titulo || 'Vídeo de YouTube', artista: d.autor || '', dura: 0 }], deYoutube)));
    }
    if (s) {
      let titulo = 'Enlace de Spotify'; try { titulo = (await (await fetch('https://open.spotify.com/oembed?url=' + encodeURIComponent('https://open.spotify.com/' + s))).json()).title || titulo; } catch { /* sin titulo */ }
      return h.replaceChildren(seccion('Enlace de Spotify', lista([{ tipo: 'spotify', ref: s, titulo, artista: '', dura: 0 }], deSpotify)));
    }
    h.replaceChildren(crea('p', 'nota', 'Buscando…'));
    const [yt, libre] = await Promise.all([
      fetch(x.yo.servidor.replace(/^ws/, 'http') + '/api/buscar', { method: 'POST', body: JSON.stringify({ sesion: x.yo.sesion, q }), signal: AbortSignal.timeout(12_000) }).then(r => r.json()).catch(() => ({ por: 'fallo' })),
      busca(q).catch(() => null)
    ]);
    if ($('que').value.trim() !== q) return;                    // ya se esta buscando otra cosa
    const web = mando('Buscar en la página de YouTube', () => { abrir('https://www.youtube.com/results?search_query=' + encodeURIComponent(q)); fuera('YouTube'); }, 'suave');
    h.replaceChildren(
      seccion('En YouTube', ...(yt.l?.length ? [lista(yt.l.map(c => ({ ...c, tipo: 'youtube', dura: 0 })), deYoutube)] : [crea('p', 'nota', yt.l ? 'Nada con ese nombre.' : yt.por === 'gastadas' ? 'Por hoy se han acabado las búsquedas gratuitas. Se puede buscar en su página y pegar aquí el enlace.' : 'Se puede buscar en su página y pegar aquí el enlace de la canción.')]), web),
      seccion('Catálogo libre: suena aquí, sin anuncios', libre?.length ? lista(libre, deAqui) : crea('p', 'nota', libre ? 'Nada con ese nombre.' : 'El catálogo no responde ahora mismo.')));
  }
  $('buscar').onsubmit = e => { e.preventDefault(); busqueda($('que').value); };

  // ---------------------------------------------------------------- lo que suena
  function cola() {
    const { cola: l, i } = musica.e, c = musica.ahora;
    $('sonando').hidden = !c; $('sin-cola').hidden = l.length > 0; $('sin-cola').textContent = musica.solo ? 'Todavía nada. Elige una canción.' : 'Todavía nada. Las canciones que se pongan aquí las oyen todos a la vez.';
    if (c) { $('cancion').textContent = c.titulo + (c.artista ? ' — ' + c.artista : ''); $('cancion').title = $('cancion').textContent; $('pausa').textContent = $('pausa').title = musica.e.suena ? 'Pausar' : 'Seguir'; $('pausa').classList.toggle('suena', musica.e.suena); $('otra').title = 'Siguiente'; }
    $('cola').replaceChildren(...l.slice(i).map((q, k) => { const f = fila(q, k ? mando('Poner ya', () => musica.saltar(q.id), 'suave') : null, mando('Quitar', () => musica.quitar(q.id), 'suave'), aLista(q, () => musica.archivoDe(q.ref))); if (!k) f.classList.add('suena'); if (musica.malas.has(q.id)) f.querySelector('.nota').textContent = 'No se puede reproducir en este equipo'; return f; }));
    for (const r of document.getElementsByName('para')) r.checked = r.value === (musica.solo ? 'mi' : 'sala');
  }
  let mueve = false;                                            // mientras se arrastra, la barra es de quien la arrastra
  const tiempo = () => {
    const c = musica.ahora; if (!c || document.hidden) return;
    const va = Math.min(musica.donde(), c.dura), sin = c.dura >= 6 * 3600, d = $('donde');          // una emision en directo no tiene final
    $('tiempo').textContent = sin ? '' : `${reloj(mueve ? +d.value : va)} / ${reloj(c.dura)}`; d.hidden = sin;
    if (!mueve) { d.max = Math.max(1, Math.floor(c.dura)); regula(d, Math.floor(va)); }
  };
  $('donde').oninput = () => { mueve = true; tiempo(); }; $('donde').onchange = () => { mueve = false; musica.ir(+$('donde').value); };
  $('pausa').onclick = () => musica.pausar(musica.e.suena); $('otra').onclick = () => musica.siguiente();
  for (const r of document.getElementsByName('para')) r.onchange = () => musica.aSolas(r.value === 'mi');
  $('mias').onclick = () => $('canciones').click(); $('canciones').onchange = e => { musica.ponerArchivos([...e.target.files]); e.target.value = ''; };
  musica.addEventListener('mala', e => avisa(`«${e.dato}» no es una canción que se pueda reproducir, o pesa más de 500 MB.`, true));
  musica.addEventListener('cambio', () => { cola(); tiempo(); });

  // ---------------------------------------------------------------- listas
  async function reproducir(q) {
    const l = [];
    for (const c of q.canciones) {
      if (c.tipo === 'archivo') { const f = await listas.archivo(c.ref); if (!f) continue; musica.tengo(c.ref, f); }
      if (c.tipo === 'audius' || c.tipo === 'archivo') l.push(c);
    }
    musica.ponerLista(l);
  }
  function pintaListas() {
    $('listas').replaceChildren(...listas.l.map(q => {
      const d = crea('details', 'lista'), s = crea('summary'), yt = q.canciones.filter(c => c.tipo === 'youtube').map(c => c.ref), aqui = q.canciones.filter(c => c.tipo === 'audius' || c.tipo === 'archivo').length;
      d.open = abiertas.has(q.id); d.ontoggle = () => { if (d.open) abiertas.add(q.id); else abiertas.delete(q.id); };
      s.title = q.nombre; s.append(crea('b', '', q.nombre), crea('span', 'nota', q.canciones.length === 1 ? '1 canción' : q.canciones.length + ' canciones'));
      const nombre = crea('input'); nombre.value = q.nombre; nombre.maxLength = 60; nombre.setAttribute('aria-label', 'Nombre de la lista'); nombre.onchange = () => listas.llamar(q.id, nombre.value);
      let seguro = false; const borra = mando('Borrar lista', () => { if (seguro) listas.borrar(q.id); else { seguro = true; borra.textContent = 'Pulsa otra vez para borrarla'; } }, 'suave');
      const m = crea('div', 'linea'); m.append(...[aqui > 0 && mando(yt.length ? `Reproducir aquí (${aqui})` : 'Reproducir', () => reproducir(q)), yt.length > 0 && mando(aqui ? `Abrir en YouTube (${yt.length})` : 'Reproducir en YouTube', () => enYoutube(yt)), nombre, borra].filter(Boolean));
      const o = crea('ol'); o.append(...q.canciones.map(c => fila(c, c.tipo === 'youtube' ? mando('Abrir', () => enYoutube([c.ref]), 'suave') : c.tipo === 'spotify' ? mando('Abrir en Spotify', () => { abrir('https://open.spotify.com/' + c.ref); fuera('Spotify'); }, 'suave') : null, mando('Quitar', () => listas.sacar(q.id, c.ref), 'suave'))));
      d.append(s, m, q.canciones.length ? o : crea('p', 'nota', 'Está vacía: busca una canción y elige esta lista en «Añadir a…».')); return d;
    }));
  }
  $('nueva-lista').onclick = () => { const q = listas.crear(); abiertas.add(q.id); pintaListas(); };
  listas.addEventListener('cambio', () => { pintaListas(); cola(); });
  cola(); pintaListas();
  return { busqueda, tiempo };
}
