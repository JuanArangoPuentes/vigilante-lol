// Buscar canciones en YouTube por su nombre, con su servicio oficial. Es la reserva: normalmente busca cada equipo (catalogo.js) y
// solo se viene aqui si YouTube no le contesta. Google da 100 busquedas gratis al dia para todos: se recuerda lo ya buscado y nadie
// puede gastarlas todas.
export const POR_DIA = 95, POR_PERSONA = 30, DIAS = 30;
const LETRA = { amp: '&', lt: '<', gt: '>', quot: '"', apos: "'" };
const sinCodigo = t => String(t ?? '').replace(/&(?:#(\d+)|(\w+));/g, (x, n, w) => n ? String.fromCodePoint(+n) : LETRA[w] ?? x);

/** Lo que dura, como lo escribe YouTube: PT3M33S. Una emision en directo no lo trae. */
const segundos = t => { const m = /^PT(?:(\d+)H)?(?:(\d+)M)?(?:(\d+)S)?$/.exec(t ?? ''); return m ? (+m[1] || 0) * 3600 + (+m[2] || 0) * 60 + (+m[3] || 0) : 0; };

export async function enYoutube(q, clave, pide = fetch) {
  const trae = async (que, d) => { const r = await pide(`https://www.googleapis.com/youtube/v3/${que}?${new URLSearchParams({ ...d, key: clave })}`); if (!r.ok) throw new Error('YouTube ' + r.status); return (await r.json()).items ?? []; };
  const l = (await trae('search', { part: 'snippet', type: 'video', videoCategoryId: '10', videoEmbeddable: 'true', maxResults: '15', q })).filter(i => i.id?.videoId), dura = new Map();
  if (l.length) try { for (const v of await trae('videos', { part: 'contentDetails', id: l.map(i => i.id.videoId).join() })) dura.set(v.id, segundos(v.contentDetails?.duration)); } catch { /* se queda sin saber lo que duran */ }
  return l.map(i => ({ ref: i.id.videoId, titulo: sinCodigo(i.snippet.title).slice(0, 140), artista: sinCodigo(i.snippet.channelTitle).replace(/ - Topic$/, '').slice(0, 80), dura: dura.get(i.id.videoId) ?? 0 }));
}

/** @param sql la memoria de la sala: exec(orden, ...valores).toArray() */
export async function buscar(sql, codigo, texto, clave, ahora = Date.now(), pide = fetch) {
  const q = String(texto ?? '').toLowerCase().replace(/\s+/g, ' ').trim().slice(0, 100), dia = new Date(ahora - 8 * 3600_000).toISOString().slice(0, 10);          // el dia de Google empieza a medianoche en California
  if (q.length < 2) return { l: [] };
  if (!clave) return { por: 'sinclave' };
  sql.exec('CREATE TABLE IF NOT EXISTS visto (q TEXT PRIMARY KEY, l TEXT, cuando INTEGER)');
  sql.exec('CREATE TABLE IF NOT EXISTS gasto (dia TEXT, codigo TEXT, n INTEGER, PRIMARY KEY (dia, codigo))');
  const ya = sql.exec('SELECT l FROM visto WHERE q = ? AND cuando > ?', q, ahora - DIAS * 86_400_000).toArray()[0];
  if (ya) return { l: JSON.parse(ya.l) };
  const total = sql.exec('SELECT COALESCE(SUM(n), 0) AS n FROM gasto WHERE dia = ?', dia).toArray()[0].n, suyo = sql.exec('SELECT COALESCE(SUM(n), 0) AS n FROM gasto WHERE dia = ? AND codigo = ?', dia, codigo).toArray()[0].n;
  if (total >= POR_DIA || suyo >= POR_PERSONA) return { por: 'gastadas' };
  sql.exec('INSERT INTO gasto VALUES (?, ?, 1) ON CONFLICT (dia, codigo) DO UPDATE SET n = n + 1', dia, codigo);
  sql.exec('DELETE FROM gasto WHERE dia < ?', dia); sql.exec('DELETE FROM visto WHERE cuando < ?', ahora - DIAS * 86_400_000);
  try { const l = await enYoutube(q, clave, pide); sql.exec('INSERT OR REPLACE INTO visto VALUES (?, ?, ?)', q, JSON.stringify(l), ahora); return { l }; }
  catch { return { por: 'fallo' }; }
}
