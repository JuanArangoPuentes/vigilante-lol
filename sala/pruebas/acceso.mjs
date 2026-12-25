// La pantalla para entrar, pulsando sus botones en la ventana de verdad del programa. Al otro lado, el administrador.
//   node acceso.mjs <carpeta> <prueba.exe>
import { join } from 'node:path';
import { arrancar, estira } from './servidor.mjs';
import { equipo } from './equipo.mjs';
import { espera, hasta } from './navegador.mjs';
const dir = process.argv[2], P = 8784;
let mal = 0;
const ver = (que, ok, dato) => { console.log((ok ? '  ok     ' : '  FALLO  ') + que + (dato != null ? '  (' + dato + ')' : '')); if (!ok) mal++; };
const s = await arrancar(P), pc = await equipo(process.argv[3], dir, 'acceso', `ws://127.0.0.1:${P}`), w = pc.ventana;
const dice = async (...t) => { const x = await w('textos'); return t.every(y => y[0] === '!' ? !x.includes(y.slice(1)) : x.includes(y)); }, sale = (...t) => hasta(() => dice(...t), 8000), foto = n => w('foto', join(dir, `acceso-${n}.png`).replaceAll('/', '\\'));
const cuenta = async nombre => (await s.admin('panel')).cuentas.find(c => c.nombre === nombre);
try {
  const sala = await s.admin('crearsala', { nombre: 'Los panas & amigos' });
  await pc.manda('ventana');
  ver('al abrir, solo se ve la pantalla para crear la cuenta', await sale('Crear una cuenta | ', 'Contraseña | ', '!Aplicaciones | ', '!Ajustes | ', '!olvidado')); await foto('crear');
  await w('pulsa', 'Crear cuenta'); ver('pide el nombre', await sale('Falta el nombre de usuario.'));
  await w('escribe', 'Nombre de usuario', 'Ana'); await w('escribe', 'Contraseña', 'uno dos'); await w('escribe', 'Repetir la contraseña', 'uno tres'); await w('pulsa', 'Crear cuenta'); ver('y que las dos contraseñas sean iguales', await sale('no son iguales'));
  await w('escribe', 'Contraseña', 'uno'); await w('escribe', 'Repetir la contraseña', 'uno'); await w('pulsa', 'Crear cuenta'); ver('y al menos 4 caracteres', await sale('al menos 4 caracteres'));
  s.caer(); await w('escribe', 'Contraseña', 'uno dos'); await w('escribe', 'Repetir la contraseña', 'uno dos'); await w('pulsa', 'Crear cuenta'); s.levantar();
  ver('al crearla se abre el programa', await sale('Aplicaciones | ', 'Ajustes | ', '!Crear una cuenta | ')); const ana = await cuenta('Ana');
  ver('y no se ve la administración', await dice('!Administración'));
  await w('pulsa', 'Sala de voz'); ver('en «Sala de voz» salen su nombre y su código', await sale('Ana   ' + ana.codigo, 'Todavía no hay ninguna sala.')); await w('pulsa', 'Unirse'); ver('pide el código de la sala', await sale('Falta el código.'));
  await pc.manda('unirse', sala.codigo); ver('con el código, la sala se queda en la lista', await sale('Los panas & amigos: No hay nadie dentro ahora | ', 'Entrar | ')); await foto('sala');
  const beto = await s.usuario('beto', 'Beto', 'Los panas & amigos'), señal = (sala = '') => fetch(`http://127.0.0.1:${P}/api/latido`, { method: 'POST', body: JSON.stringify({ sesion: beto.sesion, sala }) });
  await señal(sala.id); await pc.manda('latir'); ver('y se ve quién hay dentro antes de entrar', await sale('Los panas & amigos: Beto | ')); await foto('sala-gente'); await señal(); await pc.manda('latir'); ver('hasta que sale', await sale('Los panas & amigos: No hay nadie dentro ahora | '));
  await w('pulsa', 'Ajustes'); ver('en Ajustes está la cuenta', await sale('Cuenta: Ana   ' + ana.codigo, 'Cerrar sesión | ')); await foto('ajustes');

  await s.admin('bloquear', { cuenta: ana.id, si: true }); await pc.manda('latir'); ver('bloqueada: el programa se tapa y lo explica', await sale('Cuenta bloqueada | ', 'Ana (' + ana.codigo + ')', '!Ajustes | ', '!Crear')); await foto('bloqueada');
  await w('pulsa', 'Comprobar otra vez'); ver('comprobarlo otra vez no la salta', await sale('La cuenta sigue bloqueada.'));
  await s.admin('bloquear', { cuenta: ana.id, si: false }); await hasta(async () => (await w('pulsa', 'Comprobar otra vez')) !== 'APAGADO'); ver('desbloqueada, vuelve sin pedir la contraseña', await sale('Ajustes | ', '!Cuenta bloqueada'));

  await pc.manda('salir'); ver('al cerrar sesión se pide entrar, con el nombre ya puesto', await sale('Entrar | ', 'Ana | ', '¿Has olvidado tu contraseña? | ', '!Ajustes | ')); await foto('entrar');
  await w('escribe', 'Contraseña', 'no me acuerdo'); await w('pulsa', 'Entrar'); ver('con otra contraseña no se entra', await sale('no son correctos'));
  await w('pulsa', '¿Has olvidado tu contraseña?'); await sale('Contraseña olvidada | '); await w('pulsa', 'Avisar al administrador'); ver('avisa al administrador', await sale('el administrador recibirá el aviso') && (await s.admin('panel')).avisos[0]?.cuenta === ana.id); await foto('olvido');
  const e = await s.admin('enlace', { cuenta: ana.id }); await fetch(`http://127.0.0.1:${P}/api/cambiar`, { method: 'POST', body: JSON.stringify({ enlace: e.enlace, clave: estira('Ana', 'la nueva') }) });
  await w('pulsa', 'Volver'); await sale('Entrar | '); await w('escribe', 'Contraseña', 'la nueva'); await w('pulsa', 'Entrar'); ver('y con la nueva entra, con su sala', await sale('Ajustes | ', '!Entrar con') && (await pc.manda('latir')).salas === 1);

  await pc.manda('salir'); await fetch(`http://127.0.0.1:${P}/api/olvido`, { method: 'POST', body: JSON.stringify({ nombre: 'Ana' }) }); await sale('Entrar | '); await w('escribe', 'Nombre de usuario', 'jefe'); await w('escribe', 'Contraseña', 'la del jefe'); await w('pulsa', 'Entrar');
  ver('el administrador sí ve la administración, y cuántos esperan un enlace', await sale('Administración (1) | ')); await w('pulsa', 'Sala de voz'); ver('y entra en todas las salas', await sale('Los panas & amigos: No hay nadie dentro ahora | ', 'Entrar | ')); await foto('jefe');
} catch (x) { console.log(x); mal++; }
finally { await pc.cerrar(); s.cerrar(); }
console.log(mal ? mal + ' FALLOS' : 'TODO BIEN'); process.exit(mal ? 1 : 0);
