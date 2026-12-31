# Baut das Spiel.
#   tools\build.ps1                      Zwischenstand nach tests\build\ (mit -Test auch Selbsttest)
#   tools\build.ps1 -Version 0.1.0 -Test Release nach release-0.1.0\, danach werden alte Releases entfernt
param([string]$Version = '', [switch]$Test)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$unity = 'C:\Program Files\Unity\Hub\Editor\6000.7.1f1\Editor\Unity.exe'
if (-not (Test-Path "$root\unity\Assets\ThirdParty\TiltFive\Resources\pluginversion.txt")) { & "$PSScriptRoot\sdk-einsetzen.ps1" }
if ($Version) {
    if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version muss x.y.z sein" }
    $folder = "$root\release-$Version"
    if (Test-Path $folder) { throw "$folder gibt es schon" }
} else { $folder = "$root\tests\build" }
$exe = "$folder\SnakePuzzle.exe"
New-Item -ItemType Directory -Force $folder, "$root\tests\out" | Out-Null
$log = "$root\tests\out\build.log"
$v = if ($Version) { $Version } else { '0.0.0' }
$p = Start-Process $unity -ArgumentList "-batchmode -quit -projectPath `"$root\unity`" -executeMethod SnakePuzzle.EditorTools.Build.Run -out `"$exe`" -spielversion $v -logFile `"$log`"" -PassThru -Wait
if ($p.ExitCode -ne 0 -or -not (Test-Path $exe)) {
    Get-Content $log | Select-String -Pattern 'error CS|Shader error|Exception|License|BUILD ' | Select-Object -First 30
    throw "Build fehlgeschlagen, siehe $log"
}
Write-Host "Gebaut: $exe"

if ($Test) {
    $out = "$root\tests\out\selftest"
    Remove-Item -Recurse -Force $out -ErrorAction SilentlyContinue
    $t = Start-Process $exe -ArgumentList "-selftest `"$out`" -ohnebrille -stumm -screen-width 1280 -screen-height 720 -logFile `"$root\tests\out\selftest.log`"" -PassThru
    # Niedrige Priorität: Nebenher wird gespielt oder getestet. Darum auch die großzügige Frist.
    $t.PriorityClass = 'Idle'
    if (-not $t.WaitForExit(600000)) { $t.Kill(); throw 'Selbsttest hängt' }
    $result = Get-Content "$out\selftest.txt" -Encoding utf8
    $result
    if ($result -match '^FEHLER') { throw 'Selbsttest meldet Fehler' }
}

if ($Version) {
    # Ältere Releases entfernen, außer sie werden gerade gespielt.
    foreach ($old in Get-ChildItem $root -Directory -Filter 'release-*' | Where-Object FullName -ne $folder) {
        $running = Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith($old.FullName + '\') }
        if ($running) { Write-Host "Läuft gerade, bleibt: $($old.Name)"; continue }
        Remove-Item -Recurse -Force $old.FullName
        Write-Host "Entfernt: $($old.Name)"
    }
    # Installer packen; er landet auch im Projektordner.
    & "$PSScriptRoot\veroeffentlichen.ps1" -NurPacken
}
