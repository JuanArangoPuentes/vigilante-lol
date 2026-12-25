// Que elige con aparatos de verdad: los de un portatil HP y los de otros equipos corrientes, en español y en inglés.
import * as aparatos from '../pagina/aparatos.js';
const { elegir, corto } = aparatos;
let mal = 0;
const d = (kind, label, groupId = label) => ({ kind, label, groupId, deviceId: kind + label });
const e = (l, g) => d('audioinput', l, g), s = (l, g) => d('audiooutput', l, g);
const caso = (que, lista, micro, sonido, fijos) => {
  const r = elegir(lista, fijos), ok = (r.micro?.label ?? null) === micro && (r.sonido?.label ?? null) === sonido;
  console.log((ok ? '  ok     ' : '  FALLO  ') + que + (ok ? '' : `\n           micro: ${r.micro?.label}\n           sonido: ${r.sonido?.label}`));
  if (!ok) mal++;
};
const MIC = 'Varios micrófonos (Intel® Smart Sound Technology (Intel® SST))', ALT = 'Altavoces (Realtek(R) Audio)', AUR = 'Auriculares (Realtek(R) Audio)', EXT = 'Micrófono externo (Realtek(R) Audio)';
const portatil = [{ ...e('Predeterminado - ' + MIC), deviceId: 'default' }, { ...e('Comunicaciones - ' + MIC), deviceId: 'communications' }, e(MIC, 'intel'), s(ALT, 'rt')];
caso('portátil sin nada enchufado: lo del equipo', portatil, MIC, ALT);
caso('auriculares con micro por el conector redondo', [...portatil, s(AUR, 'rt'), e(EXT, 'rt')], EXT, AUR);
caso('auriculares sin micro: sonido en ellos y micro del equipo', [...portatil, s(AUR, 'rt')], MIC, AUR);
caso('auriculares USB', [...portatil, s('Altavoces (HyperX Cloud II Wireless)', 'hx'), e('Micrófono (HyperX Cloud II Wireless)', 'hx')], 'Micrófono (HyperX Cloud II Wireless)', 'Altavoces (HyperX Cloud II Wireless)');
caso('auriculares Bluetooth', [...portatil, s('Auriculares (WH-1000XM4)', 'bt'), e('Auriculares con micrófono (WH-1000XM4)', 'bt')], 'Auriculares con micrófono (WH-1000XM4)', 'Auriculares (WH-1000XM4)');
// El navegador lo pone en el nombre. Con su microfono abierto todo suena peor, asi que habiendo uno de mesa se usa ese.
const BT = 'Auriculares (WH-1000XM4) (Bluetooth)', MBT = 'Auriculares con micrófono (WH-1000XM4) (Bluetooth)', bt = [s(BT, 'bt'), e(MBT, 'bt')], YETI = 'Micrófono (Yeti Stereo Microphone)';
caso('auriculares Bluetooth y micro de mesa: el micro de mesa', [...portatil, ...bt, e(YETI, 'y')], YETI, BT);
caso('auriculares Bluetooth y solo el micro del portátil: siguen ganando ellos', [...portatil, ...bt], MBT, BT);
caso('ni el de una cámara les gana', [...portatil, ...bt, e('Micrófono (HD Pro Webcam C920)', 'c')], MBT, BT);
caso('si se fija a mano el de los Bluetooth, ese', [...portatil, ...bt, e(YETI, 'y')], MBT, BT, { micro: MBT });
caso('auriculares con cable y micro de mesa: el de los auriculares, como siempre', [...portatil, s('Altavoces (HyperX Cloud II Wireless)', 'hx'), e('Micrófono (HyperX Cloud II Wireless)', 'hx'), e(YETI, 'y')], 'Micrófono (HyperX Cloud II Wireless)', 'Altavoces (HyperX Cloud II Wireless)');
{ const b = aparatos.bluetooth, ok = !!b && b(e(MBT)) && !b(e(YETI)) && !b(null); console.log((ok ? '  ok     ' : '  FALLO  ') + 'se sabe cuáles son Bluetooth'); if (!ok) mal++; }
caso('en inglés', [e('Microphone Array (Realtek(R) Audio)', 'rt'), s('Speakers (Realtek(R) Audio)', 'rt'), e('Headset Microphone (Logitech G733)', 'g'), s('Headphones (Logitech G733)', 'g')], 'Headset Microphone (Logitech G733)', 'Headphones (Logitech G733)');
caso('micro de mesa y auriculares sin micro', [...portatil, s(AUR, 'rt'), e('Micrófono (Yeti Stereo Microphone)', 'y')], 'Micrófono (Yeti Stereo Microphone)', AUR);
caso('PC de mesa con cámara y altavoces: el sonido que tenga puesto Windows', [{ ...s('Predeterminado - Altavoces (Realtek(R) Audio)'), deviceId: 'default' }, e('Micrófono (HD Pro Webcam C920)', 'c'), s('Altavoces (Realtek(R) Audio)', 'rt'), s('LG ULTRAGEAR (NVIDIA High Definition Audio)', 'nv')], 'Micrófono (HD Pro Webcam C920)', 'Altavoces (Realtek(R) Audio)');
caso('nunca elige solo un aparato virtual', [...portatil, e('CABLE Output (VB-Audio Virtual Cable)', 'vb'), s('CABLE Input (VB-Audio Virtual Cable)', 'vb'), e('Mezcla estéreo (Realtek(R) Audio)', 'rt')], MIC, ALT);
caso('el que se fija a mano manda', [...portatil, s(AUR, 'rt'), e(EXT, 'rt')], MIC, AUR, { micro: MIC });
caso('y si el fijado se desenchufa, vuelve a elegir solo', portatil, MIC, ALT, { micro: EXT, sonido: AUR });
caso('sin micrófono en el equipo', [s(ALT)], null, ALT);
if (corto(e(MIC)) !== 'Varios micrófonos' || corto(s(AUR)) !== 'Auriculares') { mal++; console.log('  FALLO  nombres cortos: ' + corto(e(MIC)) + ' / ' + corto(s(AUR))); } else console.log('  ok     nombres cortos');
process.exit(mal ? 1 : 0);
