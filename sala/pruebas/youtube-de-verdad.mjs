// Pregunta de verdad a YouTube y a Spotify, por internet: si un dia el programa deja de encontrar canciones, aqui se ve que ha
// cambiado. No va con las demas, que no salen a internet: se pasa a mano.
//   node youtube-de-verdad.mjs [un enlace o un nombre]
import { Catalogo, enlace } from '../pagina/catalogo.js';
const UA = 'Mozilla/5.0 (compatible; PanasCrewGameBoost)', S = c => `${c.titulo} — ${c.artista} (${c.dura}) ${c.ref || 'sin buscar'}`;
/** Lo mismo que hace el programa (Recado.cs). */
export async function pide(a, con) {
  const [que, ...r] = a.split('/'), u = /^ytm?$/.test(que) ? `https://${que === 'yt' ? 'www' : 'music'}.youtube.com/youtubei/v1/${r[0]}?prettyPrint=false` : que === 'sp' ? 'https://open.spotify.com/embed/' + r.join('/') : que === 'spl' ? 'https://spotify.link/' + r[0] : 'https://www.youtube.com/oembed?format=json&url=https%3A%2F%2Fwww.youtube.com%2Fwatch%3Fv%3D' + r[0];
  try { const x = await fetch(u, { method: con ? 'POST' : 'GET', headers: { 'User-Agent': UA, ...(con && { 'Content-Type': 'application/json' }) }, body: con && JSON.stringify(con), signal: AbortSignal.timeout(15_000) }), d = await x.text(); return { c: x.status, d: que === 'spl' ? /https:\/\/open\.spotify\.com\/[^"'\s<>\\]{5,200}/.exec(x.url.startsWith('https://open.') ? x.url : d)?.[0] ?? '' : d }; }
  catch { return { c: 0, d: '' }; }
}
if (process.argv[1].endsWith('youtube-de-verdad.mjs')) {
  const cat = new Catalogo(pide), q = process.argv[2]; let mal = 0;
  const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; }, prueba = async (que, f, bien) => { const t = performance.now(); try { const x = await f(); ver(que, !!bien(x), `${x.nombre ? `«${x.nombre}», ${x.canciones.length} de ${x.total}: ` : ''}${S(x.canciones?.[x.una ?? 0] ?? x[0] ?? x)}; ${(performance.now() - t).toFixed(0)} ms`); } catch (e) { ver(que, bien(e) === 'así', e.por ?? e.stack); } };
  if (q) { const x = enlace(q); if (x) { console.log(x); const r = await cat.trae(x, (n, de) => console.log(`  van ${n} de ${de}`)); console.log({ ...r, canciones: r.canciones.length }); r.canciones.slice(0, 12).forEach(c => console.log('  ' + S(c))); } else { const r = await cat.busca(q); console.log('CANCIONES'); r.canciones.forEach(c => console.log('  ' + S(c))); console.log('VÍDEOS'); r.videos.forEach(c => console.log('  ' + S(c))); } process.exit(0); }
  const T = e => () => cat.trae(enlace(e));
  // De una en una, y solo tres busquedas: con muchas seguidas YouTube deja de contestar un buen rato, tambien a quien este usando el programa.
  await prueba('un vídeo suelto', T('https://youtu.be/T_FkEw27XJ0?si=x'), r => r.canciones.length === 1 && /Ligera/.test(r.canciones[0].titulo));
  await prueba('una lista de YouTube', T('https://www.youtube.com/playlist?list=PL-2728rI_SBgxzxipCd40uNntpAZOZjJv'), r => r.canciones.length > 60);
  await prueba('un disco de YouTube Music', T('https://music.youtube.com/playlist?list=OLAK5uy_nhHzfeEh8qiJo8EbAoWRfLH6wFcYPSigI'), r => r.canciones.length === 10 && r.canciones[0].artista);
  await prueba('una mezcla', () => cat.lista('RDT_FkEw27XJ0'), r => r.canciones.length > 20);
  await prueba('un disco de Spotify', T('https://open.spotify.com/album/2noRn2Aes5aoNVsU6iWThc'), r => r.canciones.length === 14);
  await prueba('una lista de Spotify', T('https://open.spotify.com/playlist/37i9dQZF1DX10zKzsJ2jva'), r => r.canciones.length === 50);
  await prueba('un enlace corto de Spotify', T('Escucha esto: https://spotify.link/hRkBrwub9xb'), r => r.canciones.length === 1);
  await prueba('una lista que no existe', T('https://open.spotify.com/playlist/0000000000000000000000'), e => e.por === 'nohay' && 'así');
  await prueba('buscar por el nombre: canciones', () => cat.canciones('de musica ligera soda stereo'), l => l.length > 5 && l.every(c => c.titulo && c.artista && c.dura > 20) && /m[uú]sica ligera/i.test(l[0].titulo));
  await prueba('y vídeos', () => cat.videos('de musica ligera soda stereo'), l => l.length > 5 && l.filter(c => c.dura > 20).length > 4);
  await prueba('una canción de Spotify se encuentra en YouTube', async () => cat.resuelve((await T('https://open.spotify.com/intl-es/track/3AhXZa8sUQht0UEdBJgpGc?si=abc')()).canciones[0]), c => /rolling stone/i.test(c.titulo) && Math.abs(c.dura - 370) < 9);
  console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
}
