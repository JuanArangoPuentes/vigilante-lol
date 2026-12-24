# Sala de voz

Una página que se abre en una ventana de Edge y un servidor mínimo que presenta a la gente. La voz y la pantalla van
cifradas de un equipo a otro (WebRTC); por el servidor no pasan. La clave tampoco: solo llega su resumen, que da nombre a la sala.

- `pagina/`: la ventana. `aparatos.js` elige los audífonos, `puerta.js` deja pasar solo la voz, `red.js` son las llamadas.
- `servidor/`: `logica.js` es la sala; `worker.js`, su envoltorio para Cloudflare (plan gratuito).
- `pruebas/`: sin micrófono y sin que suene nada.

## Probar

```
node sala/pruebas/aparatos.mjs
node sala/pruebas/servidor-solo.mjs
powershell -File sala/pruebas/voces.ps1 -Carpeta <carpeta corta>
node sala/pruebas/puerta.mjs <carpeta>/limpia.wav
node sala/pruebas/tres.mjs <carpeta>        # tres Edge invisibles: un minuto
node sala/pruebas/consumo.mjs <carpeta>
```

## Publicar

Desde `sala/`: `npx wrangler deploy`. Para las redes que no dejan conectar de equipo a equipo, crear una clave TURN en
Cloudflare > Realtime y guardarla con `npx wrangler secret put TURN_ID` y `npx wrangler secret put TURN_CLAVE`: nunca en el
repositorio, que es público. Después, poner la dirección en `PUBLICADA`, en `src/Sala.cs`.
