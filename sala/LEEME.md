# Cuentas y sala de voz

Una ventana de Edge que sirve el propio programa desde el equipo (`src/Sala.cs`) y un servidor pequeño con las cuentas, las
salas y el chat. La voz, la pantalla y los archivos van cifrados de un equipo a otro (WebRTC). Van directamente y, solo cuando no
se puede, por el servidor.

- `servidor/`: `central.js` son las cuentas y los permisos, `logica.js` una sala con su chat, `buscador.js` la búsqueda de reserva en
  YouTube, `puertas.js` lo que se puede pedir y sus dos páginas (cambiar la contraseña y el marco del reproductor), y `worker.js` su
  envoltorio para Cloudflare.
- `pagina/`: la ventana. `aparatos.js` elige los audífonos, `puerta.js` deja pasar solo la voz, `red.js` son las llamadas,
  `charla.js` el chat y los archivos, `ritmo.js` a qué velocidad se envían para no subir el ping, `musica.js` lo que suena
  a la vez para todos, `tele.js` el reproductor de YouTube, `catalogo.js` qué canciones hay en un enlace o con un nombre,
  `pestana.js` la pestaña de la música, `listas.js` las listas y `admin.js` la administración.
- `pruebas/`: sin micrófono y sin que suene nada.
- En el programa: `src/Cuenta.cs` es la sesión, `src/Acceso.cs`, la pantalla para entrar, y `src/Paso.cs`, el paso por el servidor.

## Quién puede qué

- Hay una sola cuenta de administrador y nace en el servidor: por el programa no se puede crear otra. Solo ella crea salas,
  da sus códigos, silencia, prohíbe escribir, saca de una sala, bloquea y elimina cuentas.
- El resto crea su cuenta con un nombre y una contraseña, y entra en las salas con el código que le den. Dos personas pueden
  llamarse igual: las distingue el código de su cuenta.
- La contraseña no sale del equipo. Al servidor llega el resultado de 600.000 vueltas (PBKDF2 con SHA-256) y guarda un resumen de eso con
  su propia sal. Las sesiones y los enlaces también se guardan resumidos. En el equipo, Windows cifra la sesión.
- Quien olvida la contraseña avisa desde el programa, y el administrador le da un enlace que vale un día y una sola vez.
- El servidor guarda el chat y las fotos. Los archivos no: se bajan del equipo de quien los envió, mientras siga en la sala.
- Quien tiene el código de una sala ve quién está dentro antes de entrar. Lo cuenta cada programa en su señal, al entrar, al salir y
  cada cinco minutos: si un equipo se apaga de golpe, a los siete minutos deja de contar.
- Hay topes para que nadie llene el servidor, que es uno para todos: cada cuenta puede poner 100 MB al día en el chat, y una sala
  guarda 350 MB; al llegar ahí se van las fotos más antiguas y los mensajes se quedan. Caben doce salas y mil cuentas.
- Las listas de canciones van con la cuenta. Si se cambian en dos equipos a la vez, el servidor las junta: puede volver alguna
  canción que se había quitado, pero no se pierde ninguna.
- Los intentos de entrar se cuentan por nombre, y aparte en las redes desde las que ya se ha entrado: quien falle a propósito desde
  otro sitio no deja a nadie sin poder entrar en su casa.

## Cuando dos equipos no se pueden conectar directamente

Hay redes que no lo permiten: datos móviles, bastantes operadores, residencias. Entonces la llamada va por el servidor de la sala.

- Para la ventana, el programa es un servidor de paso corriente (TURN por TCP, `src/Paso.cs`) que solo atiende a su equipo. Lo que
  recibe lo manda por un WebSocket al servidor de la sala, y este se lo entrega al programa de la otra persona. Va cifrado de punta a
  punta: el servidor solo cambia a quién va por quién lo manda, y no guarda nada.
- El camino lo elige el navegador, y prefiere siempre el directo. Mientras lo haya, por el servidor no pasa nada.
- El plan gratuito de Cloudflare cuenta mensajes, no letras. Por eso cada programa junta lo que tiene y manda uno cada 40 milésimas,
  lleve lo que lleve. También limita el rato que las salas están despiertas, y por la que pasa algo no puede dormirse. El tope de
  cada día (`PASAN`, en `servidor/central.js`) cuenta las dos cosas y deja sitio para entrar y para el chat. Al llegar a él la
  ventana lo dice, y vuelve a las 0:00 UTC. No se cobra nada en ningún caso.
- Solo puede usarlo quien está en la sala: el permiso se lo da el servidor a su ventana al entrar, y deja de valer al salir.
- Hace falta la 3.1 en los dos equipos. Con un programa anterior, o con un servidor sin actualizar, todo sigue como antes.

## De dónde sale la música

- Suena en cada equipo, y entre ellos solo se dicen qué canción es y por dónde va. Son archivos propios o vídeos de YouTube.
- YouTube va con su reproductor oficial, que solo se deja poner en una página con dirección en internet. Como la ventana la sirve cada
  equipo, lo lleva dentro una página del servidor, `/reproductor`. Los programas ya instalados también la usan: lo que se dicen
  esa página y la ventana puede crecer, pero no cambiar.
- A ese reproductor no se le quita ni se le tapa nada, porque lo piden sus normas. Por eso está siempre a la vista, puede salir un
  anuncio y, al cerrar la ventana mientras suena, se queda en la barra de tareas en vez de desaparecer.
- De Spotify solo se lee qué canciones hay en un enlace (de una lista enseña cien). Cada una se busca en YouTube cuando le va a
  tocar: si se buscasen todas de golpe, dejaría de contestar.
- Las preguntas a los dos las hace el programa (`src/Recado.cs`), sin claves ni cuentas. Si un día cambian sus páginas,
  `node sala/pruebas/youtube-de-verdad.mjs` dice qué ha dejado de entenderse. Hace muy pocas preguntas, y no conviene repetirlo
  sin parar: YouTube deja de contestar a las búsquedas durante un rato.
- YouTube corta a los sesenta segundos en un navegador invisible o con depuración remota. No es un fallo de la ventana: así, eso
  no se puede probar.
- De ninguno de los dos se baja nada. `src/Sonido.cs` capta el sonido de otro programa, para compartirlo con la sala.

## Probar

```
powershell -File pruebas/compilar-pruebas.ps1
powershell -File sala/pruebas/voces.ps1 -Carpeta <carpeta corta>
node sala/pruebas/todas.mjs <carpeta corta> tmp/prueba.exe 3
```

El último número es cuántas van a la vez. Cada una se puede lanzar suelta: arriba del archivo pone cómo. `consumo.mjs` mide lo
que gasta la ventana y no entra en el conjunto.

## Publicar

Con una cuenta gratuita de Cloudflare y [wrangler](https://developers.cloudflare.com/workers/wrangler/), su herramienta, instalada en
una carpeta de fuera del repositorio (`npm install wrangler --prefix <carpeta>`). Se entra pidiendo solo los permisos que hacen
falta y, al acabar, se sale: el servidor sigue funcionando sin eso.

```
<carpeta>/node_modules/.bin/wrangler login --device --scopes account:read user:read workers_scripts:write
PANAS_WR=<carpeta> node sala/publicar.mjs primera <nombre del administrador>
<carpeta>/node_modules/.bin/wrangler logout
```

`publicar.mjs` pone las claves, da la dirección y el enlace con el que el administrador pone su contraseña, y mira que todo
conteste sin crear nada. Con `actualizar` se sube el código y lo demás se queda como estaba; con `enlace` sale otro enlace para esa
contraseña. Después de la primera vez hay que poner la dirección en `PUBLICADO`, en `src/Sala.cs`: mientras esté vacía, el
programa no pide cuenta ni enseña la sala. Ese día hay que cambiar también lo que dice el `README.md` sobre los datos que se envían.

Una cuenta nueva de Cloudflare no tiene todavía dirección pública (`<nombre>.workers.dev`). Se elige una sola vez, en el panel, en
Workers, antes de publicar. Queda a la vista en el programa y en este repositorio, así que no debe llevar el nombre ni el correo de
nadie. Si se cambia después, las copias ya instaladas se quedan sin servidor hasta que se actualicen.

Las claves van en el servidor y nunca en el repositorio, que es público. Las dos primeras las pone `publicar.mjs`; las demás son
opcionales y se escriben con `wrangler secret put <NOMBRE> --name sala`:

- `ADMIN_ALTA`: 64 cifras hexadecimales al azar. Con ellas nace la cuenta de administrador, y en
  `https://<servidor>/cambiar#<ADMIN_ALTA>` se le pone la contraseña. Vale 30 días y una sola vez.
- `ADMIN_NOMBRE`: cómo se llama esa cuenta. Hacen falta las dos: con una sola, no nace.
- `TURN_ID` y `TURN_CLAVE` (Cloudflare > Realtime > TURN): otro servidor de paso, más rápido que el de arriba. No hace falta, y a partir
  de 1.000 GB al mes se cobra: no ponerlo sin contar con ello.
- `YOUTUBE_CLAVE` (Google Cloud > YouTube Data API v3): la búsqueda oficial, de reserva para cuando YouTube no contesta a la de
  siempre. Es gratuita y da cien búsquedas al día para todos.

Antes de publicar se puede probar con el motor de Cloudflare en este equipo, sin cuenta:

```
wrangler dev --port 8787 --persist-to <carpeta nueva> --var ADMIN_ALTA:<64 cifras> --var ADMIN_NOMBRE:Prueba
node pruebas/nube.mjs http://127.0.0.1:8787 <las mismas 64 cifras>
```

Los errores del servidor se ven en el panel de Cloudflare, en Workers > sala > Logs. Solo se guardan los que apunta él, sin
las peticiones ni las direcciones de nadie.
