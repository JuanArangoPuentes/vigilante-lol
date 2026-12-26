// Donde se encuentran las canciones: lo que hay detras de un enlace de YouTube o de Spotify, y lo que sale al buscar por el
// nombre. Sin claves ni cuentas: se pregunta a las mismas direcciones que usan sus paginas. Lo pide el programa, porque a una
// pagina el navegador no la deja, y aqui solo se entiende lo que contestan.
//
// De Spotify sale que canciones hay; sonar, suenan en YouTube. Cada una se busca alli por su nombre, quien la canta y lo que
// dura, y solo cuando le va a tocar.
export const TOPE = 500, DIRECTO = 6 * 3600;                    // las que caben en una cola; y lo que se dice que dura una emision en directo, que no tiene final
const T = (v, n) => typeof v === 'string' ? v.replace(/[\u0000-\u001f\u200b-\u200f\u202a-\u202e]/g, '').replace(/\s+/g, ' ').trim().slice(0, n) : '';
/** Algo que no ha salido, y por que: «red», no hay conexion o no contestan; «mucho», no contestan porque se les ha preguntado demasiado; «nohay», no existe o es privado; «prohibido», no se deja poner fuera de YouTube; «raro», contestan algo que ya no se entiende. */
const falla = por => Object.assign(new Error('catálogo: ' + por), { por });

// ---------------------------------------------------------------- enlaces
const DE_SPOTIFY = /^(track|album|playlist|artist)$/, DE_VIDEO = /^[\w-]{11}$/, DE_LISTA = /^[\w-]{2,80}$/;
/**
 * Que hay en lo que se ha pegado: puede llevar mas texto alrededor, como al compartir desde el movil. null si no es ningun enlace.
 * De YouTube { de, v, lista }; de Spotify { de, que, id } o { de, corto }. Con «no», un enlace de los que no llevan a ninguna cancion.
 */
export function enlace(texto) {
  const s = /\bspotify:(track|album|playlist|artist):([A-Za-z0-9]{22})\b/.exec(texto); if (s) return { de: 'spotify', que: s[1], id: s[2] };
  const t = /https?:\/\/\S+|(?:^|\s)((?:[\w-]+\.)*(?:youtube\.com|youtu\.be|spotify\.com|spotify\.link)\/\S+)/i.exec(texto); if (!t) return null;
  let u; try { u = new URL((t[1] ? 'https://' + t[1] : t[0]).replace(/[)\]}>.,;:!?"'»]+$/, '')); } catch { return null; }
  const casa = u.hostname.toLowerCase().replace(/^(www|m)\./, ''), l = u.pathname.split('/').filter(Boolean), q = u.searchParams;
  if (/^(open|play)\.spotify\.com$/.test(casa)) {
    const i = l.findIndex(x => DE_SPOTIFY.test(x)), id = l[i + 1] ?? '';
    return i >= 0 && /^[A-Za-z0-9]{22}$/.test(id) ? { de: 'spotify', que: l[i], id } : { de: 'spotify', no: true };
  }
  if (/^spotify\.(app\.)?link$/.test(casa)) return /^[A-Za-z0-9]{4,30}$/.test(l[0] ?? '') ? { de: 'spotify', corto: l[0] } : { de: 'spotify', no: true };
  if (!/^((music|gaming)\.)?youtube(-nocookie)?\.com$|^youtu\.be$/.test(casa)) return { de: '', no: true };
  const v = [casa === 'youtu.be' ? l[0] : /^(shorts|live|embed|v)$/.test(l[0]) ? l[1] : q.get('v')].find(x => DE_VIDEO.test(x ?? '')) ?? '';
  const lista = [q.get('list'), l[0] === 'browse' && (/^VL/.test(l[1]) ? l[1].slice(2) : /^MPREb_/.test(l[1]) && l[1])].find(x => x && DE_LISTA.test(x)) ?? '';
  return v || lista ? { de: 'youtube', v, lista } : { de: 'youtube', no: true };
}

// ---------------------------------------------------------------- lo que contestan
// Sus paginas cambian de sitio las cosas cada poco, pero no como se llaman: se busca por el nombre, este donde este.
const todos = (o, k, l = []) => { if (o && typeof o === 'object') for (const a in o) if (a === k) l.push(o[a]); else todos(o[a], k, l); return l; };
const junta = t => t?.simpleText ?? t?.runs?.map(r => r.text).join('') ?? t?.content ?? '';
const segundos = t => /^\d+(:\d\d)+$/.test(t ?? '') ? t.split(':').reduce((s, x) => s * 60 + +x, 0) : 0;
const quien = t => T(t, 80).replace(/ - (Topic|Tema)$/i, '');
const una = (ref, titulo, artista, dura) => ({ tipo: 'youtube', ref: DE_VIDEO.test(ref ?? '') ? ref : '', titulo: T(titulo, 140), artista: quien(artista), dura });
const utiles = (l, n = TOPE) => { const ya = new Set(); return l.filter(c => c.ref && c.titulo && !ya.has(c.ref) && ya.add(c.ref)).slice(0, n); };
/** Un renglon de YouTube Music. Al buscar va todo junto («Quien • Disco • 3:31»); en una lista, lo que dura va aparte. */
function renglon(f, deQuien = '') {
  const c = (f.flexColumns ?? []).map(x => junta(x.musicResponsiveListItemFlexColumnRenderer?.text)), p = (c[1] ?? '').split(' • ');
  const aparte = (f.fixedColumns ?? []).map(x => segundos(junta(x.musicResponsiveListItemFixedColumnRenderer?.text))).find(Boolean);
  return una(f.playlistItemData?.videoId ?? todos(f, 'watchEndpoint')[0]?.videoId, c[0], segundos(p[0]) ? deQuien : p[0] || deQuien, aparte ?? segundos(p.at(-1)));
}
const deMezcla = f => una(f.videoId, junta(f.title), junta(f.longBylineText ?? f.shortBylineText).split(' • ')[0], segundos(junta(f.lengthText)));
const deBusqueda = f => una(f.videoId, junta(f.title), junta(f.ownerText ?? f.longBylineText), segundos(junta(f.lengthText)));
/** La forma nueva que YouTube le va dando a todo. */
const deFicha = f => { const m = f.metadata?.lockupMetadataViewModel; return una(/VIDEO/.test(f.contentType) ? f.contentId : '', junta(m?.title), junta(todos(m?.metadata, 'metadataParts')[0]?.[0]?.text), todos(f.contentImage, 'text').map(segundos).find(Boolean) ?? 0); };

// ---------------------------------------------------------------- cual de las encontradas es
const llano = t => t.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
const palabras = t => new Set(llano(t).match(/[\p{L}\p{N}]+/gu) ?? []);
const sinParentesis = t => { const x = t.replace(/[([][^)\]]*[)\]]/g, ' ').trim(); return palabras(x).size ? x : t; };
/** Versiones que nadie pide sin decirlo. */
const RARA = /\b(slowed|reverb|sped[ -]?up|speed up|nightcore|daycore|karaoke|instrumental|cover|8d|en vivo|en directo|live|remix|a ?cap+ell?a|acoustic|acustic[oa]|tribute|tributo|ringtone|lo-?fi|bass boosted|mashup|demo|ralentizad[oa]|acelerad[oa]|reaction|reaccion|tutorial|1 hora|1 hour)\b/g;
const raras = t => new Set(llano(t).match(RARA) ?? []);
const parte = (de, en) => { if (!de.size) return 0; let n = 0; for (const x of de) if (en.has(x)) n++; return n / de.size; };
/** La que mas se parece a c, o null si ninguna es ella. Lo que dura es lo que mejor distingue el original de sus versiones. */
export function casa(c, l) {
  const titulo = c.sp ? c.titulo.replace(/\s+-\s+.*$/, '') || c.titulo : c.titulo, t = palabras(sinParentesis(titulo)), artistas = c.artista.split(/,| y | & /).map(palabras).filter(x => x.size), suyas = raras(c.titulo);
  const todo = new Set([...t, ...palabras(c.artista), ...palabras(c.titulo)]);
  let mejor = null, puntos = 0;
  l.forEach((x, i) => {
    const k = palabras(sinParentesis(x.titulo)), a = palabras(x.artista), junto = new Set([...k, ...palabras(x.titulo), ...a]), esta = parte(t, junto), sobra = 1 - parte(k, todo), canta = artistas.some(q => parte(q, junto) === 1) ? 1 : parte(a, todo) > 0.5 ? 0.7 : 0;
    const dif = c.dura > 0 && x.dura > 0 ? Math.abs(c.dura - x.dura) : null, tiempo = dif === null ? 0 : dif <= 3 ? 2 : dif <= 8 ? 1 : dif <= 20 ? 0 : dif <= 60 ? -1.5 : -3;
    const otras = raras(x.titulo), mal = [...otras].filter(r => !suyas.has(r)).length + [...suyas].filter(r => !otras.has(r)).length * 0.5;
    const p = 2 * esta - 1.2 * sobra + 1.5 * canta + tiempo - 1.5 * mal - 0.05 * i;
    if (esta >= 0.5 && (canta || tiempo >= 1) && p >= 2 && p > puntos) { mejor = x; puntos = p; }
  });
  return mejor;
}

// ---------------------------------------------------------------- pedirlo
const SOLO_CANCIONES = 'EgWKAQIIAWoKEAkQBRAKEAMQBA%3D%3D', SOLO_VIDEOS = 'EgIQAQ%3D%3D', MIN = 60_000;
export class Catalogo {
  #hasta = 0; #veces = 0;
  /**
   * @param pide (a, con) => { c, d }: con que codigo contestan (0 si no hay conexion) y el texto. Lo hace el programa.
   * @param oficial (q) => canciones, o null si no puede: el servicio de busqueda oficial de YouTube. Da pocas al dia y son para todos, asi que solo se usa si lo de siempre no contesta
   * @param memoria donde queda apuntado que video es cada cancion, para no volver a buscarla
   */
  constructor(pide, oficial = async () => null, memoria = new Map()) { Object.assign(this, { pide, oficial, memoria }); }

  /** Si se le pregunta demasiado, YouTube deja de contestar a las busquedas durante un rato. No se insiste: se espera, y cada vez mas. Lo que falta, en milisegundos. */
  get descansa() { return Math.max(0, this.#hasta - Date.now()); }
  async #texto(a, con) { const r = await this.pide(a, con); if (!r?.c || r.c >= 500) throw falla('red'); if (r.c === 429) throw falla('mucho'); return r; }
  /** @param sitio «yt», YouTube; «ytm», YouTube Music, que sabe quien canta cada cosa */
  async #yt(sitio, que, d) {
    const busca = que === 'search', hoy = new Date().toISOString().slice(0, 10).replaceAll('-', ''); if (busca && this.descansa) throw falla('mucho');
    let r;
    try {
      r = await this.#texto(sitio + '/' + que, { context: { client: { clientName: sitio === 'ytm' ? 'WEB_REMIX' : 'WEB', clientVersion: `${sitio === 'ytm' ? 1 : 2}.${hoy}.01.00`, hl: 'es' } }, ...d });
      if (r.c === 403) throw falla('mucho');
    } catch (e) { if (busca && e.por === 'mucho' && !this.descansa) this.#hasta = Date.now() + 5 * MIN * 2 ** Math.min(4, this.#veces++); throw e; }
    if (r.c >= 400) throw falla('nohay');
    if (busca) this.#veces = 0;
    try { return JSON.parse(r.d); } catch { throw falla('raro'); }
  }
  async canciones(q) { return utiles(todos(await this.#yt('ytm', 'search', { query: q, params: SOLO_CANCIONES }), 'musicResponsiveListItemRenderer').map(f => renglon(f)), 20); }
  async videos(q) { const j = await this.#yt('yt', 'search', { query: q, params: SOLO_VIDEOS }), l = todos(j, 'videoRenderer').map(deBusqueda); return utiles(l.length ? l : todos(j, 'lockupViewModel').map(deFicha), 20); }
  /** Cuando lo de siempre no contesta o contesta algo que ya no se entiende. Sin conexion no hay nada que hacer. */
  async #reserva(q, e) { const l = e.por === 'red' ? null : await this.oficial(q).catch(() => null); if (!l) throw e; return utiles(l.map(c => una(c.ref, c.titulo, c.artista, +c.dura || 0)), 20); }
  /** Por nombre: las canciones tal como estan en su disco y, aparte, los videos, donde esta todo lo demas. */
  async busca(q) {
    const r = await Promise.allSettled([this.canciones(q), this.videos(q)]); if (r.every(x => x.status === 'rejected')) return { canciones: [], videos: await this.#reserva(q, r[0].reason) };
    const [canciones, videos] = r.map(x => x.value ?? []), ya = new Set(canciones.slice(0, 6).map(c => c.ref));
    return { canciones: canciones.slice(0, 6), videos: videos.filter(c => !ya.has(c.ref)).slice(0, 12) };
  }

  /** Como se llama un video. Con «no», su dueño no deja ponerlo fuera de YouTube. */
  async video(v) {
    const r = await this.#texto('oe/' + v);
    if (r.c === 200) try { const d = JSON.parse(r.d); return una(v, d.title, d.author_name, 0); } catch { throw falla('raro'); }
    if (r.c !== 401 && r.c !== 403) throw falla('nohay');
    const c = todos(await this.#yt('ytm', 'next', { videoId: v, isAudioOnly: true }), 'playlistPanelVideoRenderer').map(deMezcla).find(x => x.ref === v); if (!c?.titulo) throw falla('prohibido');
    return { ...c, no: true };
  }
  /** Una lista, un disco o una mezcla de YouTube. @param sigue se le va diciendo cuantas van */
  async lista(id, v = '', sigue) {
    if (/^RD(?!CLAK)/.test(id)) {
      const de = v || /^RD(?:AMVM)?([\w-]{11})$/.exec(id)?.[1], l = utiles(todos(await this.#yt('ytm', 'next', { playlistId: id, isAudioOnly: true, ...(de && { videoId: de }) }), 'playlistPanelVideoRenderer').map(deMezcla)); if (!l.length) throw falla('nohay');
      return { nombre: T('Mezcla de ' + l[0].titulo, 60), canciones: l, total: l.length };
    }
    let j = await this.#yt('ytm', 'browse', { browseId: /^MPREb_/.test(id) ? id : 'VL' + id });
    const cabeza = todos(j, 'musicResponsiveHeaderRenderer')[0] ?? todos(j, 'musicDetailHeaderRenderer')[0], deQuien = junta(cabeza?.straplineTextOne), total = +(/([\d.,]+)\s*(?:pistas|canciones)/.exec(junta(cabeza?.secondSubtitle))?.[1].replace(/\D/g, '') ?? 0), l = [];
    // Lo suyo va en una sola estanteria; en las demas hay sugerencias.
    let estante = (todos(j, 'musicPlaylistShelfRenderer')[0] ?? todos(j, 'musicShelfRenderer')[0])?.contents ?? [];
    const disco = junta(todos(estante, 'flexColumns')[0]?.[2]?.musicResponsiveListItemFlexColumnRenderer?.text), nombre = T(junta(cabeza?.title) || (/^OLAK/.test(id) && disco), 60);
    for (let vez = 0; vez < 12; vez++) {
      l.push(...todos(estante, 'musicResponsiveListItemRenderer').map(f => renglon(f, deQuien)));
      const mas = todos(estante, 'continuationCommand')[0]?.token; if (!mas || utiles(l).length >= TOPE) break;
      sigue?.(utiles(l).length, total);
      try { j = await this.#yt('ytm', 'browse', { continuation: mas }); } catch { break; }          // con las que ya hay se puede empezar
      estante = todos(j, 'continuationItems')[0] ?? [];
    }
    const buenas = utiles(l); if (!buenas.length) throw falla('nohay');
    return { nombre: nombre || 'Lista de YouTube', canciones: buenas, total: Math.max(total, buenas.length) };
  }

  /** Lo que hay en un enlace de Spotify: una cancion, un disco, una lista o lo mas oido de alguien. Van sin «ref»: aun no se han buscado en YouTube. */
  async spotify(que, id) {
    const { d } = await this.#texto(`sp/${que}/${id}`), m = /<script id="__NEXT_DATA__"[^>]*>(.*?)<\/script>/s.exec(d); let p;
    try { p = JSON.parse(m[1]).props.pageProps; } catch { throw falla('raro'); }
    const e = p.state?.data?.entity; if (!e) throw falla(p.status ? 'nohay' : 'raro');
    const cancion = (uri, titulo, artista, ms) => ({ tipo: 'youtube', ref: '', sp: /track:([A-Za-z0-9]{22})/.exec(uri)?.[1] ?? '', titulo: T(titulo, 140), artista: T(artista, 80), dura: Math.round(ms / 1000) || 0 });
    const l = que === 'track' ? [cancion('track:' + id, e.title ?? e.name, (e.artists ?? []).map(a => a.name).join(', '), e.duration)] : (e.trackList ?? []).filter(t => /:track:/.test(t.uri)).map(t => cancion(t.uri, t.title, t.subtitle, t.duration));
    const buenas = l.filter(c => c.titulo && c.sp).slice(0, TOPE); if (!buenas.length) throw falla('nohay');
    return { nombre: T(que === 'artist' ? 'Lo más oído de ' + e.name : e.title ?? e.name, 60), canciones: buenas, total: buenas.length, justas: que === 'playlist' && buenas.length === 100 };
  }

  /**
   * Todo lo que hay detras de un enlace: { nombre, canciones, total }. Si el enlace es de una cancion que ademas esta en una lista,
   * «una» dice cual. Las mezclas que YouTube añade por su cuenta al abrir un video no cuentan: ahi se queria el video.
   */
  async trae(x, sigue) {
    if (x.corto) { const y = enlace((await this.#texto('spl/' + x.corto)).d); if (y?.de !== 'spotify' || y.no || y.corto) throw falla('nohay'); x = y; }
    if (x.no) throw falla('nohay');
    if (x.de === 'spotify') return this.spotify(x.que, x.id);
    if (x.lista && !(x.v && /^RD(?!CLAK)/.test(x.lista))) try { const r = await this.lista(x.lista, x.v, sigue), i = r.canciones.findIndex(c => c.ref === x.v); return i >= 0 ? { ...r, una: i } : r; } catch (e) { if (!x.v || e.por === 'red') throw e; }          // la lista es privada, pero el video no
    const c = await this.video(x.v); if (!c.no) return { canciones: [c], total: 1, mezcla: x.lista };
    const o = await this.resuelve(c, [x.v]); if (!o) throw falla('prohibido');
    return { canciones: [o], total: 1, cambiada: c.titulo };
  }

  /**
   * Una cancion de la que solo se sabe el nombre, o que no se puede poner: cual poner. Primero entre las canciones y, si ahi no esta,
   * entre los videos. De vez en cuando contestan que no hay nada y a la segunda si lo hay. null: no esta en YouTube.
   * @param no videos que ya se sabe que no valen
   */
  async resuelve(c, no = []) {
    const clave = c.sp || llano([c.titulo, c.artista, c.dura].join('|')), ya = this.memoria.get(clave); if (ya && !no.includes(ya.ref)) return { ...una(ya.ref, c.titulo, c.artista, ya.dura) };
    const q = `${c.titulo} ${c.artista}`.trim(), elige = l => casa(c, l.filter(y => !no.includes(y.ref))); let x;
    try { let l = await this.canciones(q); if (!l.length) l = await this.canciones(q); x = elige(l) ?? elige(await this.videos(q)); }
    catch (e) { x = elige(await this.#reserva(q, e)); }
    if (x) this.memoria.set(clave, { ref: x.ref, dura: x.dura });
    return x;
  }
}
