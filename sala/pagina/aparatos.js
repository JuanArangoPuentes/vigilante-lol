// Que microfono y que sonido usar. Manda lo que se lleva puesto (auriculares, manos libres, micro externo) y lo del
// propio equipo queda para cuando no hay otra cosa.

// Aparatos que no son de verdad, o que devolverian a la sala lo que suena en el PC.
const FALSO = /virtual|voicemod|vb-audio|cable (in|out)put|voicemeeter|steam streaming|stereo mix|mezcla est[eé]reo|what u hear|obs|nvidia broadcast.*speak/i;
const PUESTO = /auricular|aud[ií]fono|cascos|diadema|headset|headphone|earphone|earbud|\bbuds\b|airpods|manos libres|hands-?free|cloud (ii|iii|alpha|stinger|flight|core)|arctis|kraken|blackshark|barracuda|g(335|435|432|733|pro x)\b|quantum \d|\bvoid\b|\bhs\d\d\b|evolve|jabra|momentum|\bw[hf]-/i;
const DEL_EQUIPO = /varios micr[oó]fonos|microphone array|matriz de micr|smart sound|\binterno|\binternal|built-?in|integrad/i;
const PANTALLA = /hdmi|displayport|display audio|nvidia high definition|amd high definition|monitor|\btv\b|televis/i;
const CAMARA = /webcam|c[aá]mara|camera|\bcam\b|brio|c9\d\d|facecam/i;
const EXTERNO = /usb|bluetooth|externo|external|yeti|snowball|fifine|\br[oø]de\b|shure|quadcast|solocast|at20\d\d|scarlett|podmic|maono|elgato/i;
const ALTAVOZ = /altavoces|altavoz|speaker|parlante/i;

/** De 0 (nunca solo) a 100 (auriculares puestos). */
export function puntos(nombre, entrada) {
  if (FALSO.test(nombre)) return 0;
  if (PUESTO.test(nombre)) return 100;
  if (DEL_EQUIPO.test(nombre)) return 10;
  if (CAMARA.test(nombre)) return 20;                           // lejos de la boca, pero mejor que el del portatil
  if (PANTALLA.test(nombre)) return 15;
  if (entrada) return EXTERNO.test(nombre) ? 80 : 40;
  if (ALTAVOZ.test(nombre)) return EXTERNO.test(nombre) ? 30 : 12;
  return EXTERNO.test(nombre) ? 60 : 40;
}

/** Los de verdad: el navegador repite el predeterminado con otro nombre. */
export const reales = (lista, tipo) => lista.filter(d => d.kind === tipo && d.deviceId && d.deviceId !== 'default' && d.deviceId !== 'communications');

/** El navegador lo pone en el nombre. Con su microfono abierto, unos audifonos Bluetooth pasan a sonar como un telefono. */
export const bluetooth = d => /\(bluetooth\)/i.test(d?.label ?? '');

/**
 * Elige micro y sonido. Si la persona fijo uno a mano y sigue enchufado, ese manda.
 * Unos auriculares con micro son un solo aparato (mismo grupo): se usan las dos partes del mismo. Si son Bluetooth y hay
 * otro micro bueno, se usa el otro, para que sigan sonando bien; el del portatil no lo es, y entonces ganan ellos.
 */
export function elegir(lista, fijos = {}) {
  const micros = reales(lista, 'audioinput'), sonidos = reales(lista, 'audiooutput');
  const mejor = (l, entrada, grupo) => {
    const deWindows = lista.find(d => d.kind === l[0]?.kind && d.deviceId === 'default')?.label ?? '';
    let m = null, p = 0;
    for (const d of l) {
      let v = puntos(d.label, entrada);
      if (v > 0 && grupo && d.groupId === grupo) v += 50;
      if (v > 0 && v < 50 && deWindows.endsWith(d.label)) v += 30;          // sin nada puesto, lo que tenga elegido Windows
      if (v > p) { m = d; p = v; }
    }
    return m;
  };
  const sonido = sonidos.find(d => d.label === fijos.sonido) ?? mejor(sonidos, false);
  const grupo = sonido && puntos(sonido.label, false) >= 60 ? sonido.groupId : '';
  const conCable = micros.filter(d => !bluetooth(d)), otro = conCable.some(d => puntos(d.label, true) >= 80);
  const micro = micros.find(d => d.label === fijos.micro) ?? mejor(otro ? conCable : micros, true, grupo);
  return { micro, sonido, puesto: !!micro && puntos(micro.label, true) >= 80 };
}

/** Sin el fabricante entre parentesis, que no le dice nada a nadie. */
export const corto = d => d ? d.label.replace(/\s*\((?:\d+- )?[^()]*(\([^()]*\)[^()]*)*\)\s*$/, '') || d.label : 'ninguno';
