# Compila el programa de pruebas en tmp\ (no forma parte del .exe que se publica).
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"; $raiz = Split-Path $PSScriptRoot
New-Item -ItemType Directory -Force "$raiz\tmp" | Out-Null
& $csc /nologo /main:VigilanteLoL.Prueba /codepage:65001 /platform:x64 "/out:$raiz\tmp\prueba.exe" "/resource:$raiz\recursos\logo.jpg,logo.jpg" /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll "$raiz\src\*.cs" "$raiz\pruebas\Prueba.cs" "$raiz\pruebas\Completa.cs"
if ($LASTEXITCODE) { throw 'No compilo prueba.exe' }
& $csc /nologo /target:winexe /codepage:65001 /platform:x64 "/out:$raiz\tmp\falso.exe" /r:System.Windows.Forms.dll "$raiz\pruebas\Falso.cs"
if ($LASTEXITCODE) { throw 'No compilo falso.exe' }