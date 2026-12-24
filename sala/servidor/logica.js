// Lo que hace la sala, sin saber donde corre: igual en el servidor de verdad y en el de pruebas.
// El servidor solo presenta a la gente. La voz y la pantalla van cifradas de un equipo a otro y nunca pasan por aqui.
//
// Una conexion es { enviar(objeto), datos } y "datos" es lo unico que se recuerda de ella.

export const MAXIMO = 10;               // personas por sala: con mas, cada equipo tendria que enviar demasiadas copias de su voz
export const TOPE = 64 * 1024;          // un mensaje de conexion ronda los 5 KB; mas que esto no es normal
const FICHA = /^[0-9a-f]{64}$/;         // la sala es el resumen de la clave: el servidor no llega a conocer la clave

export const esSala = s => FICHA.test(s);

const limpio = n => String(n ?? '').replace(/[\u0000-\u001f<>]/g, '').trim().slice(0, 24) || 'Alguien';
const estado = e => ({ micro: !!e?.micro, sonido: !!e?.sonido, pantalla: !!e?.pantalla });
const ficha = c => ({ id: c.datos.id, antes: c.datos.antes, nombre: c.datos.nombre, estado: c.datos.estado });
const dentro = todas => todas.filter(c => c.datos?.id);

/** Llega un mensaje de una conexion. "todas" son las que hay ahora en la sala, con ella incluida. */
export function mensaje(yo, texto, todas, ice, nuevoId) {
  if (typeof texto !== 'string' || texto.length > TOPE) return;
  let m;
  try { m = JSON.parse(texto); } catch { return; }
  if (!m || typeof m !== 'object') return;
  const otras = dentro(todas).filter(c => c !== yo);
  if (m.t === 'hola' && !yo.datos?.id) {
    if (otras.length >= MAXIMO) { yo.enviar({ t: 'llena' }); return; }
    // Quien vuelve tras un corte dice quien era: los demas siguen con la misma llamada en vez de empezar otra.
    const antes = typeof m.antes === 'string' && m.antes.length < 40 && !otras.some(c => c.datos.id === m.antes) ? m.antes : '';
    yo.datos = { id: nuevoId(), antes, nombre: limpio(m.nombre), estado: estado(m.estado) };
    yo.enviar({ t: 'dentro', id: yo.datos.id, gente: otras.map(ficha), ice });
    for (const c of otras) c.enviar({ t: 'entra', ...ficha(yo) });
    return;
  }
  if (!yo.datos?.id) return;                                    // sin presentarse no se habla con nadie
  if (m.t === 'a') otras.find(c => c.datos.id === m.para)?.enviar({ t: 'a', de: yo.datos.id, d: m.d });
  else if (m.t === 'estado') {
    yo.datos = { ...yo.datos, estado: estado(m.estado) };
    for (const c of otras) c.enviar({ t: 'estado', id: yo.datos.id, estado: yo.datos.estado });
  }
}

/** Una conexion se ha cerrado. */
export function salida(yo, todas) {
  if (yo.datos?.id) for (const c of dentro(todas)) if (c !== yo) c.enviar({ t: 'sale', id: yo.datos.id });
}
