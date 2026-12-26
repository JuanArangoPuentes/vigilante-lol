// Lo que se entiende de los enlaces y de lo que contestan YouTube y Spotify, con respuestas de mentira (mentira.mjs). Que las de
// verdad sigan siendo asi se mira a mano, con youtube-de-verdad.mjs.
//   node catalogo.mjs
import { Catalogo, enlace, casa, TOPE } from '../pagina/catalogo.js';
import { contesta, DE_SPOTIFY } from './mentira.mjs';
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
const igual = (a, b) => JSON.stringify(a) === JSON.stringify(b), porque = p => p.then(() => 'no ha fallado', e => e.por ?? e.stack);

// ---------------------------------------------------------------- enlaces
const YT = (v, lista = '') => ({ de: 'youtube', v, lista }), SP = (que, id) => ({ de: 'spotify', que, id }), ID = '3AhXZa8sUQht0UEdBJgpGc', V = 'T_FkEw27XJ0', DE = 'https://open.spotify.com/', id = t => t.padEnd(22, '0');
const casos = [
  [`https://www.youtube.com/watch?v=${V}`, YT(V)], [`https://youtu.be/${V}?si=abc`, YT(V)], [`https://m.youtube.com/watch?v=${V}&t=33s`, YT(V)], [`https://music.youtube.com/watch?v=${V}&list=RDAMVM${V}`, YT(V, 'RDAMVM' + V)], [`https://www.youtube.com/shorts/${V}`, YT(V)],
  [`https://www.youtube.com/live/${V}?feature=share`, YT(V)], [`https://www.youtube.com/embed/${V}`, YT(V)], [`youtu.be/${V}`, YT(V)], [`Mira esto: https://youtu.be/${V}).`, YT(V)], [`(https://www.youtube.com/watch?v=${V}&list=PLabc-_1)`, YT(V, 'PLabc-_1')], [`https://WWW.YouTube.com/watch?v=${V}`, YT(V)],
  ['https://www.youtube.com/playlist?list=PL15B1E77BB5708555', YT('', 'PL15B1E77BB5708555')], ['https://music.youtube.com/browse/VLPLabc', YT('', 'PLabc')], ['https://music.youtube.com/browse/MPREb_ZMGnFMwKuo8', YT('', 'MPREb_ZMGnFMwKuo8')], ['https://www.youtube.com/@quien/videos', { de: 'youtube', no: true }], ['https://www.youtube.com/watch?v=corto', { de: 'youtube', no: true }],
  [`https://open.spotify.com/track/${ID}?si=1`, SP('track', ID)], [`https://open.spotify.com/intl-es/album/${ID}`, SP('album', ID)], [`https://open.spotify.com/embed/playlist/${ID}`, SP('playlist', ID)], [`spotify:artist:${ID}`, SP('artist', ID)], ['https://spotify.link/hRkBrwub9xb', { de: 'spotify', corto: 'hRkBrwub9xb' }], [`https://open.spotify.com/episode/${ID}`, { de: 'spotify', no: true }],
  ['https://ejemplo.com/watch?v=' + V, { de: '', no: true }], ['https://youtube.com.malo.example/watch?v=' + V, { de: '', no: true }], ['de música ligera', null], ['', null], ['youtube', null], ['¿https?', null]
];
const torcidos = casos.filter(([t, r]) => !igual(enlace(t), r)).map(([t]) => `${t} => ${JSON.stringify(enlace(t))}`); ver(`entiende los enlaces (${casos.length})`, !torcidos.length, torcidos.join(' | ') || undefined);

// ---------------------------------------------------------------- lo que contestan
const estado = {}, pedidas = []; let reserva = 0;
const nuevo = (oficial, memoria) => new Catalogo(async (a, con) => { pedidas.push(a); return contesta(a, con, estado); }, oficial, memoria), cat = nuevo(), T = (e, sigue) => cat.trae(enlace(e), sigue);
let r = await cat.busca('perro andaluz'); ver('busca por el nombre: canciones y vídeos, sin repetir', r.canciones.some(c => c.ref === 'perro000003' && c.artista === 'Los Ejemplos' && c.dura === 200) && r.videos.every(v => !r.canciones.some(c => c.ref === v.ref)));
r = await cat.busca('un video que no es cancion'); ver('lo que no es una canción sale en los vídeos', !r.canciones.some(c => c.ref === 'solovideo01') && r.videos[0]?.ref === 'solovideo01' && r.videos[0].dura === 95);
r = await T('https://youtu.be/larga000001'); ver('un vídeo', r.canciones.length === 1 && r.canciones[0].titulo === 'Canción <b>larga</b>' && r.canciones[0].artista === 'Artista' && !r.mezcla);
r = await T('https://www.youtube.com/watch?v=larga000001&list=RDlarga000001&start_radio=1'); ver('la mezcla que añade YouTube no se pone sola, pero se ofrece', r.canciones.length === 1 && r.mezcla === 'RDlarga000001');
r = await cat.lista('RDlarga000001', 'larga000001'); ver('y entera también se lee', r.canciones.length === 25 && r.canciones[0].ref === 'larga000001');
const van = []; r = await T('https://www.youtube.com/playlist?list=PLcien', (n, t) => van.push(n + '/' + t)); ver('una lista larga, a trozos, sin colar las sugerencias', r.nombre === 'Para jugar <i>rápido</i>' && r.canciones.length === 230 && r.total === 233 && r.canciones[229].titulo === 'Pista 230' && !r.canciones.some(c => c.titulo === 'Borrada') && van.join() === '100/233,200/233', van.join());
r = await T('https://www.youtube.com/watch?v=larga000001&list=PLtres'); ver('una canción que está en una lista: la lista, empezando por ella', r.una === 1 && r.canciones.length === 3);
r = await T('https://www.youtube.com/watch?v=larga000001&list=PLprivada'); ver('si la lista es privada, la canción', r.canciones.length === 1 && r.canciones[0].ref === 'larga000001');
r = await T('https://music.youtube.com/playlist?list=OLAK5uy_disco'); ver('un disco, con quien lo canta', r.nombre === 'El disco' && r.canciones.every(c => c.artista === 'Los Ejemplos') && r.canciones[1].dura === 180, JSON.stringify(r.canciones[0]));
ver('una lista que no existe', await porque(T('https://www.youtube.com/playlist?list=PLnohay')) === 'nohay'); ver('un vídeo borrado', await porque(T('https://youtu.be/nada0000001')) === 'nohay');
r = await T('https://youtu.be/duena000001'); ver('un vídeo que su dueño no deja sacar de YouTube: otra versión de la misma', r.canciones[0].ref === 'duena000002' && r.cambiada === 'Con dueño');
r = await T(DE + 'album/' + id('Disco')); ver('un disco de Spotify', r.nombre === 'Disco de ejemplo' && r.canciones.length === 2 && r.canciones.every(c => c.tipo === 'youtube' && c.ref === '' && c.sp.length === 22) && r.canciones[0].dura === 200);
r = await T(DE + 'playlist/' + id('DeCien')); ver('una lista de Spotify de cien: puede tener más', r.canciones.length === 100 && r.justas);
r = await T(DE + 'artist/' + id('Artista')); ver('lo más oído de alguien', r.nombre === 'Lo más oído de Los Ejemplos' && r.canciones.length === 2);
r = await T('https://spotify.link/Corto1'); ver('un enlace corto de Spotify', r.nombre === 'Disco de ejemplo'); ver('una lista privada de Spotify', await porque(T(DE + 'playlist/' + id('0'))) === 'nohay');
const deSp = k => ({ tipo: 'youtube', ref: '', sp: DE_SPOTIFY[k].id, titulo: DE_SPOTIFY[k].titulo, artista: DE_SPOTIFY[k].artista, dura: DE_SPOTIFY[k].dura });
ver('de las versiones se queda con la original', (await cat.resuelve(deSp('perro')))?.ref === 'perro000003'); ver('y conserva el nombre de Spotify', (await cat.resuelve(deSp('gato')))?.titulo === 'Gato montés');
let antes = pedidas.length; await cat.resuelve(deSp('perro')); ver('lo ya encontrado no se vuelve a preguntar', pedidas.length === antes); ver('la que no está, no está', await cat.resuelve(deSp('nadie')) === null);
ver('en vivo solo si se pide en vivo', casa({ titulo: 'Perro andaluz (En vivo)', artista: 'Los Ejemplos', dura: 246 }, (await cat.canciones('perro andaluz'))).ref === 'perro000004');

// ---------------------------------------------------------------- cuando no contestan
estado.frena = true; const con = nuevo(async () => { reserva++; return [{ ref: 'perro000003', titulo: 'Perro andaluz', artista: 'Los Ejemplos', dura: 200 }]; }), sin = nuevo();
antes = pedidas.length; ver('si YouTube no contesta a más búsquedas, se dice', await porque(sin.busca('algo')) === 'mucho'); const hechas = pedidas.length - antes; await porque(sin.busca('otra')); await porque(sin.resuelve(deSp('gato')));
ver('y no se insiste', hechas <= 2 && pedidas.length === antes + hechas && sin.descansa > 4 * 60_000 && sin.descansa <= 5 * 60_000, `${hechas} preguntas; ${Math.round(sin.descansa / 1000)} s de descanso`);
r = await con.busca('perro'); ver('con el servicio oficial de reserva, sigue encontrando', r.videos[0]?.ref === 'perro000003' && (await con.resuelve(deSp('perro')))?.ref === 'perro000003' && reserva === 2);
r = await sin.trae(enlace('https://www.youtube.com/playlist?list=PLtres')); ver('los enlaces siguen funcionando', r.canciones.length === 3); estado.frena = false; estado.caido = true;
const solo = nuevo(async () => { reserva++; return []; }); reserva = 0; ver('sin conexión se dice, y no se gasta la reserva', await porque(solo.busca('algo')) === 'red' && await porque(solo.trae(enlace('https://youtu.be/larga000001'))) === 'red' && reserva === 0 && solo.descansa === 0); estado.caido = false;
const raro = new Catalogo(async () => ({ c: 200, d: '<html>' })); ver('si contestan algo que ya no se entiende, se dice', await porque(raro.busca('algo')) === 'raro' && await porque(raro.trae(enlace('https://open.spotify.com/track/' + ID))) === 'raro');
const enorme = new Catalogo(async (a, d) => { const n = +(d.continuation ?? 0); return { c: 200, d: JSON.stringify({ musicPlaylistShelfRenderer: { contents: [] }, [d.continuation ? 'continuationItems' : 'x']: [], ...(d.continuation ? { continuationItems: filas(n) } : { musicPlaylistShelfRenderer: { contents: filas(0) } }) }) }; });
const filas = n => [...Array.from({ length: 100 }, (_, i) => ({ musicResponsiveListItemRenderer: { playlistItemData: { videoId: String(n + i).padStart(11, 'x') }, flexColumns: [{ musicResponsiveListItemFlexColumnRenderer: { text: { runs: [{ text: 'P' + (n + i) }] } } }] } })), { continuationCommand: { token: String(n + 100) } }];
r = await enorme.lista('PLenorme'); ver('de una lista sin fin, las primeras que caben', r.canciones.length === TOPE, r.canciones.length);
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
