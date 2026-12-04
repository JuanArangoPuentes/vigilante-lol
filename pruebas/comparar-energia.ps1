# Compara FPS de una partida abierta con distintos ajustes de energia. Devuelve todo al terminar.
param([int]$Segundos = 55, [int]$Rondas = 2)
$prueba = Join-Path $PSScriptRoot '..\tmp\prueba.exe'
$sub = '54533251-82be-4824-96c1-47b60b740d00'; $turbo = 'be337238-0d82-4146-a960-4f3749d470c7'
$actual = (powercfg /qh SCHEME_CURRENT $sub $turbo | Select-String '0x[0-9a-f]{8}' | Select-Object -Last 2 | Select-Object -First 1).Line -replace '.*(0x[0-9a-f]{8}).*', '$1'
$modo = ((& $prueba energia) -replace '.*modo=', '').Trim()
"turbo original=$actual  modo original=$modo"
$csv = Get-ChildItem 'C:\Riot Games\League of Legends\Logs\GameLogs' -Directory | Sort-Object Name -Descending | Select-Object -First 1 | Get-ChildItem -Filter *_netstats.csv
function Leer-Partida {
    $fs = [IO.File]::Open($csv.FullName, 'Open', 'Read', 'ReadWrite,Delete'); $sr = New-Object IO.StreamReader $fs
    $t = $sr.ReadToEnd(); $sr.Close(); @($t | ConvertFrom-Csv | Where-Object { [double]$_.'stats.duration' -lt 90 -and $_.'game.time' })
}
$res = @{}
try {
    foreach ($r in 1..$Rondas) {
        foreach ($c in 'mejor rendimiento', 'equilibrado', 'sin turbo') {
            $m = if ($c -eq 'equilibrado') { '00000000-0000-0000-0000-000000000000' } else { 'ded574b5-45a0-4f42-8737-46345c09c238' }
            $null = & $prueba energia $m
            powercfg /setacvalueindex SCHEME_CURRENT $sub $turbo $(if ($c -eq 'sin turbo') { 0 } else { [int]$actual }); powercfg /setactive SCHEME_CURRENT
            Start-Sleep 12
            $n = (Leer-Partida).Count
            Start-Sleep $Segundos
            $f = Leer-Partida | Select-Object -Skip $n
            $media = ($f | ForEach-Object { [double]$_.'game.frametime_average' } | Measure-Object -Average).Average
            $fps = if ($media) { [math]::Round(1 / $media, 1) } else { 0 }
            "ronda $r  $c : $fps FPS ($(@($f).Count) muestras)"
            $res[$c] += @($fps)
        }
    }
} finally {
    powercfg /setacvalueindex SCHEME_CURRENT $sub $turbo ([int]$actual); powercfg /setactive SCHEME_CURRENT
    & $prueba energia $modo
}
