# Compila el programa con el compilador que ya trae Windows. No hay que instalar nada.
# El mismo .exe es el instalador: si no esta instalado, se instala.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$raiz = $PSScriptRoot; $exe = "$raiz\salida\Instalar-PanasCrewGameBoost.exe"
New-Item -ItemType Directory -Force "$raiz\salida" | Out-Null
# La ventana de la sala de voz va dentro del programa, que es quien la sirve.
$sala = Get-ChildItem "$raiz\sala\pagina" -File | Where-Object { $_.Extension -in '.html', '.css', '.js' } | ForEach-Object { "/resource:$($_.FullName),sala/$($_.Name)" }
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warn:4 /warnaserror+ "/out:$exe" "/win32icon:$raiz\recursos\icono.ico" "/win32manifest:$raiz\app.manifest" "/resource:$raiz\recursos\logo.jpg,logo.jpg" "/resource:$raiz\recursos\fondo.jpg,fondo.jpg" "/resource:$raiz\recursos\mano.png,mano.png" $sala /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll /r:System.Security.dll /r:System.Web.Extensions.dll "$raiz\src\*.cs"
if ($LASTEXITCODE) { throw 'No compilo.' }
Get-Item $exe | Select-Object Name, Length
