# Todo lo que se puede probar sin juegos y sin permisos de administrador: la revision, las actualizaciones, las cuentas, el
# motor y la ventana entera, pantalla por pantalla, a varias escalas y tamanos.
#   powershell -ExecutionPolicy Bypass -File pruebas\repaso.ps1 [-ALaVez 3] [-Solo paginas] [-Fotos <carpeta>]
# No toca el programa instalado ni sus datos. Si ya hay permisos altos (en GitHub), lo abre todo con los normales: el programa
# no hace caso a las carpetas de prueba cuando es administrador.
param([int]$ALaVez = 3, [string]$Solo = '', [string]$Fotos = '')
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot; $dir = "$env:TEMP\panas-repaso-$PID"
New-Item -ItemType Directory $dir | Out-Null
Copy-Item "$raiz\tmp\prueba.exe", "$raiz\tmp\falso.exe" $dir
$alto = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
$cola = @(@('actualizar', 'muestra FOTOS 1 morado', 'motor', 'paginas FOTOS 1 1000x660 morado', 'paginas FOTOS 1 860x560 blanco', 'paginas FOTOS 1.25 1000x640 morado', 'paginas FOTOS 1.25 860x510 azul',
    'paginas FOTOS 1.5 900x480 cian', 'paginas FOTOS 2 1000x660 rosa', 'revision', 'graficos', 'cuentas', 'sala', 'reglas', 'encendido', 'dedo') | Where-Object { $_ -like "$Solo*" })
$en = New-Object System.Collections.ArrayList; $mal = 0; $n = 0; $empieza = Get-Date
function Abrir([string]$que) {
    $script:n++; $a = "$dir\$($script:n)"; $f = '-'
    if ($que.StartsWith('muestra')) { $f = "$a-fotos" } elseif ($Fotos) { $f = "$Fotos\$($que -replace ' FOTOS ', '-' -replace ' ', '-')" }
    # Un .cmd por prueba: con runas no hay otra forma de recoger lo que escribe ni como acaba.
    $orden = $que -replace 'FOTOS', ('"' + $f + '"')
    Set-Content "$a.cmd" -Encoding Oem -Value @('@echo off', 'set PANAS_SIMULAR=1', "set PANAS_DATOS=$a-datos", ('"' + $dir + '\prueba.exe" ' + $orden + ' > "' + $a + '.txt" 2>&1'), ('>"' + $a + '.fin" echo %errorlevel%'))
    New-Item -ItemType Directory "$a-datos" | Out-Null
    if ($alto) { runas.exe /trustlevel:0x20000 "cmd.exe /c $a.cmd" | Out-Null; if ($LASTEXITCODE) { throw 'No se puede abrir con permisos normales' } }
    else { Start-Process cmd.exe -ArgumentList '/c', ('"' + $a + '.cmd"') -WindowStyle Hidden }
    [void]$en.Add([pscustomobject]@{ Que = ($que -replace ' FOTOS'); Donde = $a; Desde = Get-Date })
}
$i = 0
while ($i -lt $cola.Count -or $en.Count) {
    while ($i -lt $cola.Count -and $en.Count -lt $ALaVez) { Abrir $cola[$i]; $i++ }
    Start-Sleep -Milliseconds 300
    foreach ($p in @($en)) {
        $seg = [int]((Get-Date) - $p.Desde).TotalSeconds; $acaba = Test-Path "$($p.Donde).fin"
        if (!$acaba -and $seg -lt 240) { continue }
        Start-Sleep -Milliseconds 200; [void]$en.Remove($p)
        $codigo = if ($acaba) { (Get-Content "$($p.Donde).fin" -Raw).Trim() } else { 'no termina' }
        $dice = if (Test-Path "$($p.Donde).txt") { @(Get-Content "$($p.Donde).txt" -Encoding UTF8) } else { @() }
        $bien = @($dice | Where-Object { $_ -match '^\s*ok\b' }).Count
        $ultima = if ($bien) { "$bien comprobaciones bien" } else { $dice | Select-Object -Last 1 }
        if ($codigo -eq '0') { "== $($p.Que) ($seg s): $ultima" }
        else { $mal++; "== $($p.Que) ($seg s)  CON FALLOS ($codigo)"; $dice | Where-Object { $_ -match 'FALLO|Exception|   en |   at ' } | Select-Object -First 40; $dice | Select-Object -Last 3 }
    }
}
Remove-Item $dir -Recurse -Force -ErrorAction SilentlyContinue
$fin = if ($mal) { "CON FALLOS: $mal" } else { 'TODO BIEN' }
"$($cola.Count) pruebas en $([int]((Get-Date) - $empieza).TotalSeconds) s. $fin"
exit $mal
