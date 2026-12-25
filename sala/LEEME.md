# Cuentas y sala de voz

Una ventana de Edge que sirve el propio programa desde el equipo (`src/Sala.cs`) y un servidor pequeño con las cuentas, las
salas y el chat. La voz, la pantalla y los archivos van cifrados de un equipo a otro (WebRTC) y no pasan por el servidor.

- `servidor/`: `central.js` son las cuentas y los permisos, `logica.js` una sala con su chat, `buscador.js` busca en YouTube,
  `puertas.js` lo que se puede pedir y la página para cambiar la contraseña, y `worker.js` su envoltorio para Cloudflare.
- `pagina/`: la ventana. `aparatos.js` elige los audífonos, `puerta.js` deja pasar solo la voz, `red.js` son las llamadas,
  `charla.js` el chat y los archivos, `ritmo.js` a qué velocidad se envían para no subir el ping, `musica.js` lo que suena
  a la vez para todos, `listas.js` las listas y `admin.js` la administración.
- `pruebas/`: sin micrófono y sin que suene nada.
- En el programa: `src/Cuenta.cs` es la sesión, y `src/Acceso.cs`, la pantalla para entrar.

## Quién puede qué

- Hay una sola cuenta de administrador y nace en el servidor: por el programa no se puede crear otra. Solo ella crea salas,
  da sus códigos, silencia, prohíbe escribir, saca de una sala, bloquea y elimina cuentas.
- El resto crea su cuenta con un nombre y una contraseña, y entra en las salas con el código que le den. Dos personas pueden
  llamarse igual: las distingue el código de su cuenta.
- La contraseña no sale del equipo. Al servidor llega el resultado de 600.000 vueltas (PBKDF2 con SHA-256) y guarda un resumen de eso con
  su propia sal. Las sesiones y los enlaces también se guardan resumidos. En el equipo, Windows cifra la sesión.
- Quien olvida la contraseña avisa desde el programa, y el administrador le da un enlace que vale un día y una sola vez.
- El servidor guarda el chat y las fotos. Los archivos no: se bajan del equipo de quien los envió, mientras siga en la sala.

La música suena aquí si es del catálogo libre de Audius o un archivo propio. De YouTube y de Spotify no se saca nada: sus
canciones se abren en su sitio, y `src/Sonido.cs` capta el sonido de ese programa para compartirlo con la sala.

## Probar

```
powershell -File pruebas/compilar-pruebas.ps1
powershell -File sala/pruebas/voces.ps1 -Carpeta <carpeta corta>
node sala/pruebas/todas.mjs <carpeta corta> tmp/prueba.exe 3
```

El último número es cuántas van a la vez. Cada una se puede lanzar suelta: arriba del archivo pone cómo. `consumo.mjs` mide lo
que gasta la ventana y no entra en el conjunto.

## Publicar

Desde `sala/`, con una cuenta gratuita de Cloudflare:

```
npx wrangler login
npx wrangler deploy --secrets-file <archivo.json>
```

Las claves van en el servidor y nunca en el repositorio, que es público: ese archivo se escribe fuera de aquí y se borra
después. Las que no estén en él se quedan como estaban. Son `{"NOMBRE": "valor"}`:

- `ADMIN_ALTA`: 64 cifras hexadecimales al azar. Con ellas nace la cuenta de administrador, y en
  `https://<servidor>/cambiar#<ADMIN_ALTA>` se le pone la contraseña. Vale 30 días y una sola vez; si se pierde la contraseña,
  con un valor nuevo sale otro enlace para la misma cuenta.
- `ADMIN_NOMBRE`: cómo se llama esa cuenta. Hacen falta las dos: con una sola, no nace.
- `TURN_ID` y `TURN_CLAVE` (Cloudflare > Realtime > TURN): para las redes que no dejan conectar de equipo a equipo.
- `YOUTUBE_CLAVE` (Google Cloud > YouTube Data API v3): para buscar canciones por su nombre. Sin ella se busca en su página.

Antes de publicar se puede probar con el motor de Cloudflare en este equipo, sin cuenta:

```
npx wrangler dev --port 8787 --persist-to <carpeta nueva> --var ADMIN_ALTA:<64 cifras> --var ADMIN_NOMBRE:Prueba
node pruebas/nube.mjs http://127.0.0.1:8787 <las mismas 64 cifras>
```

Y ya publicado, `node pruebas/nube.mjs https://<servidor> <ADMIN_ALTA>` mira que todo conteste, sin crear nada ni gastar el enlace.

Después, poner la dirección en `PUBLICADO`, en `src/Sala.cs`. Mientras esté vacía, el programa no pide cuenta ni enseña la sala.
