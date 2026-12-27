<img src="recursos/logo.jpg" width="160" alt="Logo de Panas crew game boost">

# Panas crew game boost

Programa para Windows 10 y 11 que dedica todo el PC al juego que elijas: cierra lo que no hace falta, le da prioridad total y te dice por qué va lento. League of Legends es el juego por defecto.

<img src="recursos/captura.png" width="800" alt="El panel durante una partida, con datos de ejemplo">

## Instalarlo

1. Descarga **[Instalar-PanasCrewGameBoost.exe](https://github.com/JuanArangoPuentes/vigilante-lol/releases/latest/download/Instalar-PanasCrewGameBoost.exe)** y ábrelo.
2. Windows mostrará «Windows protegió su PC», porque el programa no tiene firma de pago: pulsa **Más información** y luego **Ejecutar de todas formas**.
3. Sigue los pasos: dar permiso de administrador, elegir la carpeta e instalar.
4. Crea tu cuenta: un nombre y una contraseña. Se pide una sola vez en cada equipo.
5. Revisa la lista de aplicaciones, desmarca las que quieras conservar y pulsa **Así está bien: empezar**.

Desde entonces se abre solo cada vez que se enciende el PC, sin ventana, y se queda junto al reloj. Si algo lo cierra, vuelve en unos minutos. Mientras no se juega no cierra nada: solo está atento. Se puede quitar en Ajustes, y «Salir», en el icono, lo apaga hasta la próxima vez que se encienda el PC.

Las versiones nuevas se instalan solas, con el juego y su cliente cerrados; se puede apagar en Ajustes. Antes se comprueba que lo descargado es lo que se publicó y, si la versión nueva no funciona, vuelve sola la anterior.

### Si el antivirus lo borra

El programa no tiene firma de pago y lo usa poca gente, así que el antivirus de Windows puede tomar una versión por sospechosa sin que tenga nada malo (el aviso suele llamarse `Bearfoos`, un nombre genérico). Cada versión se instala con el antivirus encendido antes de publicarse. Si aun así la borra:

- No hace falta apagar el antivirus.
- Descarga el instalador con el navegador, desde el enlace de arriba. De lo que baja una orden o un guion desconfía mucho más.

## Qué hace

- **Panel:** FPS, procesador, gráfica y memoria, y qué aplicaciones quitó de segundo plano. Compara además las partidas jugadas con el programa y sin él, y dice si hay diferencia o no.
- **Partidas:** la media, el mínimo, los tirones y lo que más frenó cada una de las últimas, con su curva de FPS.
- **Juego:** encuentra los juegos del PC (Steam, Epic, Xbox, Riot y los que conoce Windows) y tú eliges a cuál darle toda la prioridad.
- **Aplicaciones:** separa las del sistema de las instaladas. Casi todas las instaladas salen marcadas y tú desmarcas las que quieras. Con LoL, lo que está de fondo cede el paso desde que se abre el cliente, y las marcadas se cierran cuando está tranquilo; en plena partida, y con los demás juegos, solo se frenan, porque cerrar una ventana puede sacarte del juego. El botón «Cerrar lo que sobra ya» las cierra cuando quieras, fuera de la partida. La copia en la nube (OneDrive y parecidos) viene sin marcar: no se cierra, pero cede el paso. La voz, la música y la grabación no se frenan nunca.
- **Gráficos:** si vas por debajo de 70 FPS, baja los gráficos para la siguiente partida. Sabe hacerlo en League of Legends, Team Fortress 2, Minecraft (Java), Roblox y los juegos hechos con Unreal o con Unity. Se puede volver atrás en Ajustes.
- **Internet:** mientras juegas, pide a Windows que el Wi-Fi no busque otras redes (cada búsqueda corta la conexión una décima de segundo) y pausa las descargas de Windows.
- **Estado:** busca por qué el juego va lento, arregla lo que puede, explica paso a paso lo que hay que hacer a mano y, si no basta, da un código para pedir ayuda.
- **Sala de voz:** hablar, compartir la pantalla o una sola ventana con su sonido, y chat con imágenes y archivos de cualquier tamaño. Usa los audífonos si hay unos conectados y quita el ruido de fondo. Se entra con el código que da el administrador, y antes de entrar ya se ve quién hay dentro.
- **Música:** se pega un enlace de YouTube o de Spotify, sea de una canción, de un disco o de una lista entera, y suena dentro del programa, a solas o con toda la sala a la vez. También se busca por el nombre y se guarda en listas. Al cerrar la ventana sigue sonando, y con el juego delante se maneja con teclas (Ctrl + Alt + K la pausa, por ejemplo), que se pueden cambiar.

Al terminar de jugar devuelve Windows a como estaba.

## Qué no hace

- No cierra ni frena nada de LoL, Riot o Vanguard, ni el antivirus o los controladores. De Windows no cierra nada: a la barra de juegos y parecidos solo los frena mientras se juega o con LoL abierto.
- No inyecta nada en el juego, no lee su memoria ni pulsa teclas. Solo cambia opciones normales del juego, con el juego cerrado, y en los de Riot le sube un escalón la prioridad en Windows.
- No fuerza el cierre de un programa con una ventana abierta: puede haber algo sin guardar. A los demás les avisa antes, como hace Windows al apagar.
- No corta una llamada en curso.
- No envía a nadie qué programas tienes ni qué haces en el PC. Al servidor de las cuentas van el nombre, un resumen de la contraseña, la versión, en qué sala estás, tus listas de canciones y lo que pones en el chat, con sus imágenes. El administrador puede ver el chat y los datos de la cuenta, y quien tiene el código de una sala ve quién está dentro; la contraseña no la ve nadie.
- El servidor no puede oír la voz ni ver la pantalla o los archivos que se comparten, y no los guarda: van cifrados de un equipo a otro. Van directamente y, solo si las redes de los dos equipos no lo permiten, pasan por el servidor, igual de cifrados. Para encontrarse, los equipos preguntan a un servidor público de Cloudflare y a otro de Google, que ven su dirección IP. Quien está en la misma sala puede llegar a saber la de los demás.
- No baja música. Si se usa ese apartado, lo que se busca y los enlaces que se pegan se preguntan a YouTube y a Spotify, sin cuenta. Las canciones, también las de Spotify, suenan con el reproductor oficial de YouTube, que tiene sus [condiciones](https://www.youtube.com/t/terms) y la [política de privacidad de Google](https://policies.google.com/privacy).
- Pregunta además a GitHub si hay una versión nueva y, mientras juegas, hace ping a tu router y a 1.1.1.1 para medir la conexión.

## Quitarlo

En **Configuración > Aplicaciones instaladas** (en Windows 10, **Aplicaciones y características**), como cualquier otro. Devuelve cada cambio que hizo, salvo lo que se haya quitado a propósito desde la revisión.

## Créditos

Las opciones de bajo consumo de Team Fortress 2 salen de [mastercomfig](https://github.com/mastercomfig/mastercomfig). Cómo se le pregunta a YouTube por una canción o una lista se aprendió de [ytmusicapi](https://github.com/sigma67/ytmusicapi) y de [YouTube.js](https://github.com/LuanRT/YouTube.js). Los tres tienen licencia MIT.

## Compilarlo

Con lo que ya trae Windows, sin instalar nada:

```powershell
.\compilar.ps1
```