# Hace una voz de prueba con las voces que trae Windows. No usa el microfono ni descarga nada.
param([string]$Carpeta)
Add-Type -AssemblyName System.Speech
$s = New-Object System.Speech.Synthesis.SpeechSynthesizer
$v = $s.GetInstalledVoices() | Where-Object { $_.VoiceInfo.Culture.Name -like 'es*' } | Select-Object -First 1
if ($v) { $s.SelectVoice($v.VoiceInfo.Name) }
$f = New-Object System.Speech.AudioFormat.SpeechAudioFormatInfo(48000, [System.Speech.AudioFormat.AudioBitsPerSample]::Sixteen, [System.Speech.AudioFormat.AudioChannel]::Mono)
$s.SetOutputToWaveFile("$Carpeta\limpia.wav", $f)
$b = New-Object System.Speech.Synthesis.PromptBuilder
foreach ($t in 'Vamos por el dragón, cuidado con el jungla.', 'Se fue arriba, no tiene destello.', 'Espera, espera. Ahora sí, todos juntos.', 'Buena, panas. Quedan dos, terminen la partida.') { $b.AppendText($t); $b.AppendBreak([TimeSpan]::FromMilliseconds(1400)) }
$s.Speak($b); $s.Dispose()
"voz: $($v.VoiceInfo.Name), $((Get-Item "$Carpeta\limpia.wav").Length) bytes"
