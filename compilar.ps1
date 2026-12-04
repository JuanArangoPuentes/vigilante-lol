# Compila VigilanteLoL.exe con el compilador que ya trae Windows. No hay que instalar nada.
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$raiz = $PSScriptRoot
New-Item -ItemType Directory -Force "$raiz\salida" | Out-Null

# Icono: un pulso sobre un escudo, dibujado aqui para no depender de ninguna imagen.
Add-Type -AssemblyName System.Drawing
$png = @()
foreach ($t in 256, 48, 32, 16) {
    $b = New-Object Drawing.Bitmap $t, $t; $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
    $f = { param($x, $y) New-Object Drawing.PointF ($x * $t / 64), ($y * $t / 64) }
    $escudo = [Drawing.PointF[]]@((& $f 32 3), (& $f 58 12), (& $f 56 38), (& $f 32 61), (& $f 8 38), (& $f 6 12))
    $g.FillPolygon((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(30, 92, 72))), $escudo)
    $pluma = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(180, 255, 222)), ([math]::Max(1.6, $t * 5 / 64)); $pluma.LineJoin = 'Round'
    $g.DrawLines($pluma, [Drawing.PointF[]]@((& $f 12 33), (& $f 23 33), (& $f 29 19), (& $f 36 45), (& $f 42 33), (& $f 52 33)))
    $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png); $png += , @($t, $m.ToArray()); $g.Dispose(); $b.Dispose()
}
$w = New-Object IO.BinaryWriter ([IO.File]::Create("$raiz\salida\icono.ico"))
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$png.Count); $pos = 6 + 16 * $png.Count
foreach ($p in $png) { $l = [byte]($p[0] % 256); $w.Write($l); $w.Write($l); $w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]32); $w.Write([int]$p[1].Length); $w.Write([int]$pos); $pos += $p[1].Length }
foreach ($p in $png) { $w.Write([byte[]]$p[1]) }
$w.Close()

& $csc /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /warn:4 /warnaserror+ "/out:$raiz\salida\VigilanteLoL.exe" "/win32icon:$raiz\salida\icono.ico" "/win32manifest:$raiz\app.manifest" /r:System.ServiceProcess.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Management.dll /r:System.Core.dll "$raiz\src\*.cs"
if ($LASTEXITCODE) { throw 'No compilo.' }
Get-Item "$raiz\salida\VigilanteLoL.exe" | Select-Object Name, Length
