<img src="recursos/logo.jpg" width="160" alt="Logo de Panas crew game boost">

# Panas crew game boost

Programa para Windows 10 y 11 que dedica todo el PC al juego que elijas: cierra lo que no hace falta, le da prioridad total y te dice por qué va lento. League of Legends es el juego por defecto.

## Instalarlo

1. Descarga **[Instalar-PanasCrewGameBoost.exe](https://github.com/JuanArangoPuentes/vigilante-lol/releases/latest/download/Instalar-PanasCrewGameBoost.exe)** y ábrelo.
2. Windows mostrará «Windows protegió su PC», porque el programa no tiene firma de pago: pulsa **Más información** y luego **Ejecutar de todas formas**.
3. Sigue los pasos: dar permiso de administrador, elegir la carpeta e instalar.
4. Revisa la lista de aplicaciones, desmarca las que quieras conservar y pulsa **Así está bien: empezar**.

Solo funciona cuando lo abres tú: no arranca con Windows. Ábrelo antes de jugar y se queda junto al reloj.

## Qué hace

- **Panel:** FPS, procesador, gráfica y memoria, y qué aplicaciones quitó de segundo plano. Compara además las partidas jugadas con el programa y sin él, y dice si hay diferencia o no.
- **Juego:** encuentra los juegos del PC (Steam, Epic, Xbox, Riot y los que conoce Windows) y tú eliges a cuál darle toda la prioridad.
- **Aplicaciones:** separa las del sistema de las instaladas. Todas las instaladas salen marcadas y tú desmarcas las que quieras. Con LoL se cierran al abrir el cliente; en plena partida, y con los demás juegos, solo se frenan, porque cerrar una ventana puede sacarte del juego. El botón «Cerrar lo que sobra ya» las cierra cuando quieras. La copia en la nube (OneDrive y parecidos) viene sin marcar.
- **Gráficos:** si vas por debajo de 70 FPS, baja los gráficos para la siguiente partida. Sabe hacerlo en League of Legends, Team Fortress 2, Minecraft (Java), Roblox y los juegos hechos con Unreal o con Unity. Se puede volver atrás en Ajustes.
- **Internet:** mientras juegas, pide a Windows que el Wi-Fi no busque otras redes (cada búsqueda corta la conexión una décima de segundo) y pausa las descargas de Windows.
- **Estado:** busca por qué el juego va lento, arregla lo que puede, explica paso a paso lo que hay que hacer a mano y, si no basta, da un código para pedir ayuda.

Al terminar de jugar devuelve Windows a como estaba.

## Qué no hace

- No cierra ni frena nada de LoL, Riot o Vanguard, ni de Windows, el antivirus o los controladores.
- No inyecta nada en el juego, no lee su memoria ni pulsa teclas. Solo cambia opciones normales del juego, con el juego cerrado, y en los de Riot le sube un escalón la prioridad en Windows.
- No fuerza el cierre de un programa con una ventana abierta: puede haber algo sin guardar. A los demás les avisa antes, como hace Windows al apagar.
- No corta una llamada en curso.
- No envía datos tuyos. Pregunta a GitHub si hay una versión nueva y, mientras juegas, hace ping a tu router y a 1.1.1.1 para medir la conexión.

## Quitarlo

En **Configuración > Aplicaciones instaladas**, como cualquier otro. Devuelve cada cambio que hizo.

## Créditos

Las opciones de bajo consumo de Team Fortress 2 salen de [mastercomfig](https://github.com/mastercomfig/mastercomfig) (licencia MIT).

## Compilarlo

Con lo que ya trae Windows, sin instalar nada:

```powershell
.\compilar.ps1
```