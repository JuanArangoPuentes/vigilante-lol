# Sala de voz

Una ventana de Edge que sirve el propio programa desde el equipo (`src/Sala.cs`) y un servidor mínimo que presenta a la
gente. La voz, la pantalla, el chat y los archivos van cifrados de un equipo a otro (WebRTC); por el servidor no pasan. La
clave tampoco: solo llega su resumen, que da nombre a la sala.

- `pagina/`: la ventana. `aparatos.js` elige los audífonos, `puerta.js` deja pasar solo la voz, `red.js` son las llamadas,
  `charla.js` el chat y los archivos, `ritmo.js` a qué velocidad se envían para no subir el ping, `musica.js` lo que suena
  a la vez para todos y `listas.js` las listas.
- `servidor/`: `logica.js` es la sala, `buscador.js` busca en YouTube y `worker.js` es su envoltorio para Cloudflare.
- `pruebas/`: sin micrófono y sin que suene nada.

El código de cada usuario sale de un secreto que solo tiene su programa; el servidor lo comprueba y nadie puede usar el de otro.

La música suena aquí si es del catálogo libre de Audius o un archivo propio. De YouTube y de Spotify no se saca nada: sus
canciones se abren en su sitio, y `src/Sonido.cs` capta el sonido de ese programa para compartirlo con la sala.

## Probar

```
powershell -File sala/pruebas/voces.ps1 -Carpeta <carpeta corta>
node sala/pruebas/<aparatos | servidor-solo | ritmo | buscador>.mjs
node sala/pruebas/puerta.mjs <carpeta>/limpia.wav
node sala/pruebas/tres.mjs <carpeta> <voz | cortes>
node sala/pruebas/<charla | musica | consumo>.mjs <carpeta>
node sala/pruebas/entero.mjs <carpeta> <ruta de prueba.exe>
```

## Publicar

Desde `sala/`, con una cuenta gratuita de Cloudflare: `npx wrangler deploy`. Las claves van en el servidor y nunca en el
repositorio, que es público:

- `TURN_ID` y `TURN_CLAVE` (Cloudflare > Realtime > TURN): para las redes que no dejan conectar de equipo a equipo.
- `YOUTUBE_CLAVE` (Google Cloud > YouTube Data API v3): para buscar canciones por su nombre. Sin ella se busca en su página.

Se guardan con `npx wrangler secret put <nombre>`. Después, poner la dirección en `PUBLICADO`, en `src/Sala.cs`.
