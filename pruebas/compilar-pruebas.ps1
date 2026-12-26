# Compila el programa de pruebas en tmp\ (no forma parte del .exe que se publica).
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"; $raiz = Split-Path $PSScriptRoot
New-Item -ItemType Directory -Force "$raiz\tmp" | Out-Null
# La ventana de la sala de voz va dentro del programa, que es quien la sirve.
$sala = Get-ChildItem "$raiz\sala\pagina" -File | Where-Object { $_.Extension -in '.html', '.css', '.js' } | ForEach-Object { "/resource:$($_.FullName),sala/$($_.Name)" }
& $csc /nologo /main:VigilanteLoL.Prueba /codepage:65001 /platform:x64 "/out:$raiz\tmp\prueba.exe" "/win32manifest:$raiz\app.manifest" "/resource:$raiz\recursos\logo.jpg,logo.jpg" "/resource:$raiz\recursos\fondo.jpg,fondo.jpg" "/resource:$raiz\recursos\mano.png,mano.png" $sala /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll /r:System.Security.dll /r:System.Web.Extensions.dll "$raiz\src\*.cs" "$raiz\pruebas\Prueba.cs" "$raiz\pruebas\Completa.cs" "$raiz\pruebas\Motor.cs" "$raiz\pruebas\Revision.cs" "$raiz\pruebas\Actualizar.cs" "$raiz\pruebas\Muestra.cs" "$raiz\pruebas\Paginas.cs" "$raiz\pruebas\Encendido.cs" "$raiz\pruebas\Dedos.cs" "$raiz\pruebas\Mirilla.cs"
if ($LASTEXITCODE) { throw 'No compilo prueba.exe' }
& $csc /nologo /target:winexe /codepage:65001 /platform:x64 "/out:$raiz\tmp\falso.exe" /r:System.Windows.Forms.dll "$raiz\pruebas\Falso.cs"
if ($LASTEXITCODE) { throw 'No compilo falso.exe' }