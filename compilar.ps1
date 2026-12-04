# Compila el programa con el compilador que ya trae Windows. No hay que instalar nada.
# El mismo .exe es el instalador: si no esta instalado, se instala.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$raiz = $PSScriptRoot; $exe = "$raiz\salida\Instalar-PanasCrewGameBoost.exe"
New-Item -ItemType Directory -Force "$raiz\salida" | Out-Null
& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warn:4 /warnaserror+ "/out:$exe" "/win32icon:$raiz\recursos\icono.ico" "/win32manifest:$raiz\app.manifest" "/resource:$raiz\recursos\logo.jpg,logo.jpg" /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll "$raiz\src\*.cs"
if ($LASTEXITCODE) { throw 'No compilo.' }
Get-Item $exe | Select-Object Name, Length
