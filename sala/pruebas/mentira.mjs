// YouTube y Spotify de mentira, para probar la musica sin salir a internet. Contestan con la misma forma que los de verdad (que
// siga siendo la suya se mira a mano, con youtube-de-verdad.mjs), y el reproductor hace lo que hace el suyo, con sus tardanzas.
const c = (ref, titulo, artista, dura, mas = {}) => ({ ref, titulo, artista, dura, ...mas });
export const FONDO = [
  c('larga000001', 'Canción <b>larga</b>', 'Artista', 40), c('corta000001', 'Canción corta', 'Artista', 6), c('ultima00001', 'La última', 'Artista', 40), c('sola0000001', 'Solo mía', 'Artista', 40),
  c('video1abcde', 'De la reserva', 'Cantante', 200),          // lo que da el servicio oficial, el de servidor.mjs
  // Lo que sale al buscar una de Spotify: primero lo que no es, y la buena despues.
  c('perro000001', 'Perro andaluz (Karaoke)', 'Karaokes del Sur', 201), c('perro000002', 'Perro andaluz (slowed + reverb)', 'Lento FM', 260), c('perro000003', 'Perro andaluz', 'Los Ejemplos', 200), c('perro000004', 'Perro andaluz (En vivo)', 'Los Ejemplos', 246),
  c('gato0000001', 'Gato montés', 'Los Ejemplos', 180), c('gato0000002', 'Los Ejemplos - Gato montés (Video Oficial)', 'LosEjemplosVEVO', 183, { video: true }),
  c('duena000001', 'Con dueño', 'Los Ejemplos', 30, { mal: 150 }), c('duena000002', 'Con dueño', 'Los Ejemplos', 31), c('nada0000001', 'Borrada', 'Nadie', 30, { mal: 100 }), c('traba000001', 'Se atasca', 'Nadie', 30, { mal: 'atasco' }),
  c('anuncio0001', 'Con anuncio', 'Los Ejemplos', 30, { anuncio: 3 }), c('directo0001', 'Radio en directo', 'Emisora', 0, { vivo: true }), c('solovideo01', 'Un vídeo que no es canción', 'Alguien', 95, { video: true }), c('titulazo001', 'Perro andaluz: vídeo oficial con un título de esos que no terminan nunca (letra, en vivo, 4K, remasterizado)', 'Un canal de nombre también muy largo', 4215, { video: true }),
  ...Array.from({ length: 240 }, (_, i) => c('lista' + String(i).padStart(6, '0'), 'Pista ' + (i + 1), 'Varios', 150 + i % 90))
];
const de = ref => FONDO.find(x => x.ref === ref);
/** Las de YouTube, por su identificador. */
export const LISTAS = {
  PLcien: { nombre: 'Para jugar <i>rápido</i>', refs: FONDO.filter(x => /^lista/.test(x.ref)).slice(0, 230).map(x => x.ref), total: 233 },
  PLtres: { nombre: 'Tres cortas', refs: ['corta000001', 'larga000001', 'ultima00001'] },
  OLAK5uy_disco: { nombre: '', disco: 'El disco', artista: 'Los Ejemplos', refs: ['perro000003', 'gato0000001'] }
};
const s = (id, titulo, artista, dura) => ({ id: id.padEnd(22, '0'), titulo, artista, dura });
export const DE_SPOTIFY = { perro: s('Perro', 'Perro andaluz - Remastered 2011', 'Los Ejemplos', 200), gato: s('Gato', 'Gato montés', 'Los Ejemplos', 181), nadie: s('Nadie', 'Esta no existe en ninguna parte', 'Desconocidos', 99) };
/** Discos, listas y artistas de Spotify. Alli todo se llama con 22 letras y numeros. */
export const SPOTIFY = Object.fromEntries([['album', 'Disco', { nombre: 'Disco de ejemplo', de: ['perro', 'gato'] }], ['playlist', 'Lista', { nombre: 'Lista & ejemplo', de: ['nadie', 'gato', 'perro'] }], ['playlist', 'DeCien', { nombre: 'De cien', cien: true }], ['artist', 'Artista', { nombre: 'Los Ejemplos', de: ['gato', 'perro'] }]].map(([que, id, x]) => [que + '/' + id.padEnd(22, '0'), x]));

const run = (...t) => ({ runs: t.map(text => ({ text })) }), dice = n => n >= 3600 ? `${Math.floor(n / 3600)}:${String(Math.floor(n / 60) % 60).padStart(2, '0')}:${String(n % 60).padStart(2, '0')}` : `${Math.floor(n / 60)}:${String(n % 60).padStart(2, '0')}`;
const columna = t => ({ musicResponsiveListItemFlexColumnRenderer: { text: t } });
const renglon = (x, enLista) => ({ musicResponsiveListItemRenderer: {
  flexColumns: [columna({ runs: [{ text: x.titulo, navigationEndpoint: { watchEndpoint: { videoId: x.ref } } }] }), columna(enLista ? run(x.artista) : run(x.artista, ' • ', 'Un disco', ' • ', dice(x.dura))), columna(enLista ? {} : run('608 M reproducciones'))],
  ...(enLista && { fixedColumns: [{ musicResponsiveListItemFixedColumnRenderer: { text: run(dice(x.dura)) } }] }), playlistItemData: { videoId: x.ref } } });
const video = x => ({ videoRenderer: { videoId: x.ref, title: run(x.titulo), longBylineText: run(x.artista), lengthText: x.vivo ? undefined : { simpleText: dice(x.dura) }, ownerText: run(x.artista) } });
const enMezcla = x => ({ playlistPanelVideoRenderer: { videoId: x.ref, title: run(x.titulo), longBylineText: run(x.artista, ' • ', '317 M de visualizaciones'), lengthText: run(dice(x.dura)) } });
const llano = t => t.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase().match(/[\p{L}\p{N}]+/gu) ?? [];
const halla = (q, l) => { const p = llano(q); return l.map(x => [x, p.filter(w => llano(x.titulo + ' ' + x.artista).includes(w)).length / p.length]).filter(([, n]) => n >= 0.5).sort((a, b) => b[1] - a[1]).map(([x]) => x).slice(0, 20); };
const sigue = (id, n) => ({ continuationItemRenderer: { continuationEndpoint: { continuationCommand: { token: `${id}|${n}`, request: 'CONTINUATION_REQUEST_TYPE_BROWSE' } } } });
const trozo = (id, n) => { const l = LISTAS[id].refs; return [...l.slice(n, n + 100).map(r => renglon(de(r), true)), ...(l.length > n + 100 ? [sigue(id, n + 100)] : [])]; };
const JSON200 = o => ({ c: 200, d: JSON.stringify(o) }), pagina = p => ({ c: 200, d: `<!DOCTYPE html><html><body><script id="__NEXT_DATA__" type="application/json">${JSON.stringify({ props: { pageProps: p } })}</script></body></html>` });
const deSpotify = x => ({ uri: 'spotify:track:' + x.id, title: x.titulo, subtitle: x.artista, duration: x.dura * 1000, entityType: 'track' });

/**
 * Lo que contestan a lo que les pide el programa (Recado.cs).
 * @param a a que sitio y que @param con lo que se manda @param estado { frena: no contesta a mas busquedas; caido: no hay conexion }
 */
export function contesta(a, con, estado = {}) {
  const [sitio, que, id] = a.split('/'); if (estado.caido) return { c: 0, d: '' };
  if (sitio === 'oe') { const x = de(que); return !x || x.mal === 100 ? { c: 404, d: '' } : x.mal === 150 ? { c: 401, d: '' } : JSON200({ title: x.titulo, author_name: x.artista, type: 'video' }); }
  if (sitio === 'spl') return que === 'Corto1' ? { c: 200, d: 'https://open.spotify.com/album/' + 'Disco'.padEnd(22, '0') + '?si=x' } : { c: 404, d: '' };
  if (sitio === 'sp') {
    if (que === 'track') { const x = Object.values(DE_SPOTIFY).find(x => x.id === id); return x ? pagina({ state: { data: { entity: { type: 'track', name: x.titulo, title: x.titulo, uri: 'spotify:track:' + x.id, artists: [{ name: x.artista }], duration: x.dura * 1000 } } } }) : pagina({ status: 404, title: 'Page not found' }); }
    const l = SPOTIFY[que + '/' + id]; if (!l) return pagina({ status: 404, title: 'Page not found' });
    return pagina({ state: { data: { entity: { type: que, name: l.nombre, title: l.nombre, trackList: l.cien ? Array.from({ length: 100 }, (_, i) => deSpotify(s('Cien' + i, 'Pista ' + (i + 1), 'Varios', 150 + i % 90))) : l.de.map(k => deSpotify(DE_SPOTIFY[k])) } } } });
  }
  if (que === 'search') {
    if (estado.frena) return { c: 403, d: '<html>Sorry...</html>' };
    return sitio === 'yt' ? JSON200({ contents: { twoColumnSearchResultsRenderer: { primaryContents: { sectionListRenderer: { contents: [{ itemSectionRenderer: { contents: halla(con.query, FONDO).map(video) } }] } } } } })
      : JSON200({ contents: { tabbedSearchResultsRenderer: { tabs: [{ tabRenderer: { content: { sectionListRenderer: { contents: [{ musicShelfRenderer: { contents: halla(con.query, FONDO.filter(x => !x.video && !x.vivo)).map(x => renglon(x)) } }] } } } }] } } });
  }
  if (que === 'next') {
    const x = de(con.videoId); if (!x) return JSON200({ contents: {} });
    return JSON200({ contents: { x: { playlistPanelRenderer: { contents: con.playlistId ? [x, ...FONDO.filter(y => /^lista/.test(y.ref)).slice(0, 24)].map(enMezcla) : [enMezcla(x)] } } } });
  }
  if (con.continuation) { const [l, n] = con.continuation.split('|'); return JSON200({ onResponseReceivedActions: [{ appendContinuationItemsAction: { continuationItems: trozo(l, +n) } }] }); }
  const k = con.browseId.replace(/^VL/, ''), l = LISTAS[k]; if (!l) return JSON200({ responseContext: {} });
  if (l.disco) return JSON200({ contents: { x: { musicResponsiveHeaderRenderer: { title: { runs: [] }, straplineTextOne: run(l.artista), secondSubtitle: run('2 canciones', ' • ', '6 minutos') }, musicShelfRenderer: { contents: l.refs.map(r => { const f = renglon(de(r), true); f.musicResponsiveListItemRenderer.flexColumns.splice(1, 2, columna(run('1:00')), columna(run(l.disco))); return f; }) } } } });
  return JSON200({ contents: { cabeza: { musicResponsiveHeaderRenderer: { title: run(l.nombre), secondSubtitle: run('31 M de visualizaciones', ' • ', `${l.total ?? l.refs.length} pistas`, ' • ', 'más de 7 horas') } }, lista: { musicPlaylistShelfRenderer: { playlistId: k, contents: trozo(k, 0) } }, otras: { musicCarouselShelfRenderer: { contents: [renglon(de('nada0000001'), true)] } } } });
}

/** Lo que contestarian a una direccion suya, para el programa de verdad (Recado.Desvio): { c, d } o, si manda a otro sitio, { c, a }. */
export function deFuera(u, con, estado) {
  const x = new URL(u), que = /^\/youtubei\/v1\/(\w+)$/.exec(x.pathname)?.[1];
  if (x.host === 'spotify.link') return x.pathname === '/Corto1' ? { c: 307, a: 'https://spotify.app.link/Corto1' } : x.pathname === '/Malo1' ? { c: 307, a: 'https://malo.example/' } : { c: 404, d: '' };
  if (x.host === 'spotify.app.link') return { c: 200, d: `<html><script>window.va = "${contesta('spl/Corto1').d}";</script></html>` };
  return contesta(que ? (x.host === 'www.youtube.com' ? 'yt/' : 'ytm/') + que : x.host === 'www.youtube.com' ? 'oe/' + new URL(x.searchParams.get('url')).searchParams.get('v') : 'sp' + x.pathname.replace('/embed', ''), con, estado);
}

/**
 * Lo que hay en https://www.youtube.com/iframe_api, pero de mentira. Tarda en arrancar, en cargar y en saltar; por «anuncio» segundos
 * dice que suena y no avanza; y si no se deja poner, da el mismo codigo. Lo que «suena» se sabe preguntandole a __yt.
 */
export const REPRODUCTOR = `(() => {
const FONDO = ${JSON.stringify(Object.fromEntries(FONDO.map(({ ref, titulo, artista, dura, mal, anuncio, vivo }) => [ref, { titulo, artista, dura, mal, anuncio, vivo }])))};
class Player {
  constructor(id, o) {
    globalThis.__yt = this; this.o = o; this.estado = -1; this.base = 0; this.v = 1; this.vol = 100; this.ordenes = []; this.caja = document.getElementById(id);
    this.caja.style.cssText = 'background:linear-gradient(#24303a,#0d1116);color:#dfe7ee;font:13px/1.4 sans-serif;padding:10px;box-sizing:border-box';
    setTimeout(() => { o.events.onReady({ target: this }); if (!this.ref && o.playerVars.autoplay) this.carga(o.videoId, o.playerVars.start ?? 0, 260); }, Player.tarda.abrir);
  }
  #di(e) { if (e === this.estado) return; if (this.estado === 1) this.base = this.getCurrentTime(); this.estado = e; this.t0 = performance.now(); this.o.events.onStateChange({ target: this, data: e }); }
  carga(ref, seg, ms) {
    clearTimeout(this.luego); clearTimeout(this.final); this.ref = ref; this.f = FONDO[ref] ?? { titulo: '', dura: 0, mal: 100 }; this.base = this.f.vivo ? 7200 : seg; this.v = 1; this.caja.textContent = this.f.titulo; this.estado = -2; this.#di(-1);
    this.luego = setTimeout(() => {
      if (typeof this.f.mal === 'number') return this.o.events.onError({ target: this, data: this.f.mal });
      this.#di(3); if (this.f.mal) return; this.luego = setTimeout(() => this.f.anuncio ? this.#anuncio() : this.#suena(), 60);
    }, ms);
  }
  #anuncio() { this.quieto = true; this.#di(1); this.luego = setTimeout(() => { this.quieto = false; this.t0 = performance.now(); this.#suena(); }, this.f.anuncio * 1000); }
  #suena() { this.#di(1); this.#final(); }
  #final() { clearTimeout(this.final); if (this.f.dura) this.final = setTimeout(() => { if (this.estado === 1) { this.#di(0); this.base = this.f.dura; } }, Math.max(0, (this.f.dura - this.getCurrentTime()) / this.v * 1000)); }
  getCurrentTime() { return this.estado === 1 && !this.quieto ? Math.min(this.f.dura || 1e9, this.base + (performance.now() - this.t0) / 1000 * this.v) : this.base; }
  getDuration() { return this.estado < 1 && this.estado !== 0 ? 0 : this.f.vivo ? this.getCurrentTime() + 5 : this.f.dura; }
  getPlayerState() { return this.estado; }
  getVideoData() { return { video_id: this.ref, title: this.f?.titulo ?? '', isLive: !!this.f?.vivo }; }
  loadVideoById({ videoId, startSeconds = 0 }) { this.ordenes.push('pon ' + videoId); this.carga(videoId, startSeconds, Player.tarda.poner - 60); }
  playVideo() { this.ordenes.push('sigue'); if (this.estado === 2 || this.estado === 5) { clearTimeout(this.luego); this.luego = setTimeout(() => this.#suena(), 110); } else if (this.estado === 0) this.carga(this.ref, 0, 100); }
  pauseVideo() { this.ordenes.push('para'); clearTimeout(this.luego); clearTimeout(this.final); if (this.estado === 1 || this.estado === 3) this.#di(2); }
  seekTo(seg) {
    this.ordenes.push('ir'); const era = this.estado; if (this.estado === 1) this.base = this.getCurrentTime(); clearTimeout(this.luego); clearTimeout(this.final);
    if (era === 2) { this.base = seg; return; } this.#di(3); this.base = seg; this.luego = setTimeout(() => this.#suena(), Player.tarda.ir);
  }
  setPlaybackRate(v) { this.ordenes.push('ritmo ' + v); if (this.estado === 1) { this.base = this.getCurrentTime(); this.t0 = performance.now(); } this.v = v; if (this.estado === 1) this.#final(); }
  setVolume(v) { this.vol = v; } unMute() { this.mudo = false; }
}
Player.tarda = { abrir: 700, poner: 300, ir: 250 };
window.YT = { Player, PlayerState: { UNSTARTED: -1, ENDED: 0, PLAYING: 1, PAUSED: 2, BUFFERING: 3, CUED: 5 } };
setTimeout(() => window.onYouTubeIframeAPIReady?.(), 40);
})();`;
