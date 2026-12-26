# Que el antivirus de Windows no tome el programa por algo malo. Sin firma de pago, la nube de Microsoft duda a ratos de un .exe que
# casi nadie tiene, y si lo rechaza lo borra a mitad de la instalacion. Aqui se abre y se instala de verdad, con Defender encendido
# como en cualquier casa, el mismo archivo que se va a publicar.
#   pruebas\antivirus.ps1 -Exe salida\Instalar-PanasCrewGameBoost.exe
# Solo en las maquinas de GitHub, que se tiran al acabar: enciende el antivirus e instala el programa.
param([Parameter(Mandatory = $true)][string]$Exe)
$ErrorActionPreference = 'Continue'; $ProgressPreference = 'SilentlyContinue'
if ($env:GITHUB_ACTIONS -ne 'true') { 'Esta prueba solo se hace en GitHub.'; exit 2 }
$mal = 0
function Ver([string]$que, [bool]$bien) { if (!$bien) { $script:mal++ }; "  $(if ($bien) { 'ok   ' } else { 'FALLO' })  $((Get-Date).ToString('HH:mm:ss'))  $que" }
# Al encenderse, el antivirus deja de contestar unos segundos.
function Insistir([scriptblock]$que) {
    for ($i = 0; $i -lt 20; $i++) {
        try { return & $que } catch { $fallo = $_.Exception.Message; if ((Get-Service WinDefend).Status -ne 'Running') { Start-Service WinDefend -ErrorAction SilentlyContinue }; Start-Sleep 2 }
    }
    Write-Host "  el antivirus no contesta: $fallo"
}
# Lo abre Windows y no este guion: al rechazar un programa se cierra tambien a quien lo abrio.
function Abrir([string]$orden) {
    $r = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = $orden } -ErrorAction Stop
    if ($r.ReturnValue -ne 0) { throw "Windows no lo abre (codigo $($r.ReturnValue))" }
    $r.ProcessId
}
function Avisos { @(Get-MpThreatDetection -ErrorAction SilentlyContinue | ForEach-Object { $_.Resources } | Select-Object -Unique) }

# El agente de la propia maquina (provjobd) tambien le parece un troyano en cuanto un programa lo lee, y al cerrarlo la maquina
# enmudece. El programa mira de quien es cada proceso: que ese no lo pueda leer nadie.
foreach ($g in @(Get-CimInstance Win32_Process | Where-Object { $_.Name -like 'provjobd*' })) { icacls.exe $g.ExecutablePath /deny '*S-1-1-0:(R)' | Out-Null }
Insistir { Set-MpPreference -DisableRealtimeMonitoring $false -DisableBehaviorMonitoring $false -DisableIOAVProtection $false -DisableBlockAtFirstSeen $false -DisableScriptScanning $false -MAPSReporting 2 -SubmitSamplesConsent 2 -PUAProtection 1 -ErrorAction Stop } | Out-Null
foreach ($e in @((Insistir { Get-MpPreference -ErrorAction Stop }).ExclusionPath)) { if ($e) { Insistir { Remove-MpPreference -ExclusionPath $e -ErrorAction Stop } | Out-Null } }
for ($i = 0; $i -lt 20; $i++) { $s = Insistir { Get-MpComputerStatus -ErrorAction Stop }; if ($s.RealTimeProtectionEnabled -and $s.BehaviorMonitorEnabled) { break }; Start-Sleep 2 }
$nube = ((& "$env:ProgramFiles\Windows Defender\MpCmdRun.exe" -ValidateMapsConnection) -join ' ') -match 'successfully established'
Ver "el antivirus esta encendido y habla con la nube (firmas $($s.AntivirusSignatureVersion))" ($s.RealTimeProtectionEnabled -and $s.BehaviorMonitorEnabled -and $nube -and !(Insistir { Get-MpPreference -ErrorAction Stop }).ExclusionPath)

$bajado = "$env:USERPROFILE\Downloads\Instalar-PanasCrewGameBoost.exe"; $puesto = 'C:\Program Files\Panas crew game boost\PanasCrewGameBoost.exe'
New-Item -ItemType Directory -Force (Split-Path $bajado) | Out-Null; $huella = (Get-FileHash $Exe).Hash; Copy-Item $Exe $bajado
Set-Content $bajado -Stream Zone.Identifier -Value '[ZoneTransfer]', 'ZoneId=3', 'HostUrl=https://github.com/JuanArangoPuentes/vigilante-lol/releases/latest/download/Instalar-PanasCrewGameBoost.exe'          # como lo deja el navegador
"         $((Get-Item $Exe).VersionInfo.FileVersion)  $huella"
try { $a = Abrir "`"$bajado`""; Start-Sleep 15; Ver 'se deja abrir, y a los quince segundos sigue abierto' ([bool](Get-Process -Id $a -ErrorAction SilentlyContinue)); Stop-Process -Id $a -Force -ErrorAction SilentlyContinue }
catch { Ver "se deja abrir: $($_.Exception.Message)" $false }
if (Test-Path $bajado) {
    try {
        Abrir "`"$bajado`" --instalar --abrir" | Out-Null
        for ($i = 0; $i -lt 15 -and !(Avisos); $i++) { Start-Sleep 4 }
        Ver 'un minuto despues sigue instalado y abierto' ((Test-Path $puesto) -and (Get-FileHash $puesto -ErrorAction SilentlyContinue).Hash -eq $huella -and [bool](Get-Process PanasCrewGameBoost -ErrorAction SilentlyContinue))
    }
    catch { Ver "se deja instalar: $($_.Exception.Message)" $false }
}
$que = @(Avisos); Ver "el antivirus no senala nada del programa $($que -join ' | ')" ($que.Count -eq 0 -and (Test-Path $bajado))
if ($mal) { "CON FALLOS: $mal"; exit 1 }
'TODO BIEN'; exit 0
