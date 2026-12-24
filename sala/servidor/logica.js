// Lo que hace la sala, sin saber donde corre: igual en el servidor de verdad y en el de pruebas.
// El servidor solo presenta a la gente. La voz, la pantalla, el chat y los archivos van cifrados de un equipo a otro y
// nunca pasan por aqui.
//
// Una conexion es { enviar(objeto), cerrar(), datos } y "datos" es lo unico que se recuerda de ella.

export const MAXIMO = 10;               // personas por sala: con mas, cada equipo tendria que enviar demasiadas copias de su voz
export const TOPE = 64 * 1024;          // un mensaje de conexion ronda los 5 KB; mas que esto no es normal
const FICHA = /^[0-9a-f]{64}$/;         // la sala es el resumen de la clave: el servidor no llega a conocer la clave
const LETRAS = '0123456789ABCDEFGHJKMNPQRSTVWXYZ';          // sin I, L, O ni U, que se confunden

export const esSala = s => FICHA.test(s);
export const lee = texto => { try { const m = typeof texto === 'string' && texto.length <= TOPE ? JSON.parse(texto) : null; return m && typeof m === 'object' ? m : null; } catch { return null; } };

/**
 * El codigo de un usuario sale de un secreto que solo tiene su programa. Quien no tenga el secreto no puede usar ese
 * codigo, y del codigo no se puede sacar el secreto. Es la misma cuenta que hace el programa (Sala.cs).
 */
export async function codigo(secreto) {
  if (typeof secreto !== 'string' || !/^[0-9a-f]{32}$/.test(secreto)) return '';
  const b = new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode('panas-usuario:' + secreto)));
  let n = 0n, s = '';
  for (let i = 0; i < 5; i++) n = n << 8n | BigInt(b[i]);
  for (let i = 0; i < 8; i++) { s = LETRAS[Number(n & 31n)] + s; n >>= 5n; }
  return s.slice(0, 4) + '-' + s.slice(4);
}

const limpio = n => String(n ?? '').replace(/[\u0000-\u001f\u200b-\u200f\u2028-\u202e<>]/g, '').trim().slice(0, 24) || 'Alguien';
const estado = e => ({ micro: !!e?.micro, sonido: !!e?.sonido, pantalla: !!e?.pantalla, juego: !!e?.juego, musica: !!e?.musica });
const ficha = c => ({ id: c.datos.id, codigo: c.datos.codigo, nombre: c.datos.nombre, estado: c.datos.estado });
const dentro = todas => todas.filter(c => c.datos?.id);

/**
 * Llega un mensaje de una conexion. "todas" son las que hay ahora en la sala, con ella incluida.
 * "alta" es lo que hace falta al presentarse: { id, codigo, ice }.
 */
export function mensaje(yo, texto, todas, alta) {
  const m = lee(texto);
  if (!m) return;
  const otras = dentro(todas).filter(c => c !== yo);
  if (m.t === 'hola' && !yo.datos?.id) {
    if (!alta?.codigo) { yo.enviar({ t: 'fuera', por: 'usuario' }); return; }
    // El mismo usuario que ya estaba: vuelve de un corte o lo ha abierto en otra ventana. Se queda con el sitio, y a los
    // demas no se les dice que se fue: por el codigo saben que es el mismo y no cortan la llamada.
    const mismo = otras.filter(c => c.datos.codigo === alta.codigo), resto = otras.filter(c => !mismo.includes(c));
    if (resto.length >= MAXIMO) { yo.enviar({ t: 'fuera', por: 'llena' }); return; }
    for (const c of mismo) { c.enviar({ t: 'fuera', por: 'otra' }); c.datos = null; c.cerrar(); }
    yo.datos = { id: alta.id, codigo: alta.codigo, nombre: limpio(m.nombre), estado: estado(m.estado) };
    yo.enviar({ t: 'dentro', id: yo.datos.id, gente: resto.map(ficha), ice: alta.ice });
    for (const c of resto) c.enviar({ t: 'entra', ...ficha(yo) });
    return;
  }
  if (!yo.datos?.id) return;                                    // sin presentarse no se habla con nadie
  if (m.t === 'adios') { for (const c of otras) c.enviar({ t: 'sale', id: yo.datos.id, ya: true }); yo.datos = null; }         // se va a proposito
  else if (m.t === 'a') otras.find(c => c.datos.id === m.para)?.enviar({ t: 'a', de: yo.datos.id, d: m.d });
  else if (m.t === 'estado') {
    yo.datos = { ...yo.datos, estado: estado(m.estado) };
    for (const c of otras) c.enviar({ t: 'estado', id: yo.datos.id, estado: yo.datos.estado });
  }
}

/** Una conexion se ha cerrado. */
export function salida(yo, todas) {
  if (yo.datos?.id) for (const c of dentro(todas)) if (c !== yo) c.enviar({ t: 'sale', id: yo.datos.id });
}
