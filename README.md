# Vigilante LoL

Programa para Windows 10 y 11 que deja el PC dedicado a League of Legends mientras juegas, vigila los FPS y te dice por qué va mal.

## Instalarlo

1. Descarga **[VigilanteLoL.exe](https://github.com/JuanArangoPuentes/vigilante-lol/releases/latest/download/VigilanteLoL.exe)**.
2. Ábrelo. Windows mostrará «Windows protegió su PC», porque el programa no tiene firma de pago: pulsa **Más información** y luego **Ejecutar de todas formas**.
3. Windows pide permiso de administrador: pulsa **Sí**.
4. Revisa la lista de programas que se cerrarán al jugar, desmarca los que quieras conservar, marca los de fondo que no uses y pulsa **Así está bien: vigila siempre**.
5. Entra en **Diagnóstico** y pulsa **Revisar el PC**. Empieza por lo que salga en rojo.

Desde ahí trabaja solo. Se queda junto al reloj.

## Qué hace

- **Al abrir LoL:** cierra poco a poco lo que está de fondo.
- **Al empezar la partida:** cierra también lo que tenga ventana y no haga falta, da prioridad a LoL, pone la energía al máximo y pausa el indexador y las descargas de Windows.
- **Durante la partida:** lee los FPS cada 10 segundos. Si caen o la imagen se congela, busca la causa (memoria, otro programa, calor, gráfica, disco, internet), hace lo que se pueda y lo anota.
- **Al terminar:** devuelve Windows a como estaba.
- **Si una partida va mal:** baja los gráficos de LoL para la siguiente. Se puede desactivar o volver atrás.

## Qué no hace

- No cierra ni frena nada de LoL, Riot ni Vanguard. Del juego solo cambia su prioridad en Windows y, con LoL cerrado, las mismas opciones que hay en sus menús. No inyecta nada, no lee su memoria ni pulsa teclas: los FPS salen de los registros que escribe el propio LoL.
- No fuerza el cierre de un programa que tenga una ventana abierta: puede haber algo sin guardar.
- No arregla un PC sin memoria, con disco mecánico o que se calienta. Eso lo dice el diagnóstico.
- No envía nada por internet.

## Quitarlo

**Registro > Deshacer todo y quitar del PC.** Devuelve cada cambio y borra el programa.

## Compilarlo

Con lo que ya trae Windows, sin instalar nada:

```powershell
.\compilar.ps1
```