# Packt das Release als Portable-ZIP und Installer und stellt beides auf GitHub bereit.
#   tools\veroeffentlichen.ps1 [-NurPacken]
# Vorher: bauen und testen (tools\build.ps1 -Version x.y.z -Test), committen und vx.y.z taggen.
param([switch]$NurPacken)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$tools = 'D:\Devel\werkzeuge'
$version = [regex]::Match((Get-Content "$root\unity\ProjectSettings\ProjectSettings.asset" -Raw), 'bundleVersion: (\S+)').Groups[1].Value
$tag = "v$version"
$setup = "SnakePuzzle-$version-Setup.exe"
$zip = "SnakePuzzle-$version-portable.zip"
$build = "$root\release-$version"
if (-not (Test-Path "$build\SnakePuzzle.exe")) { throw "Kein Bau in $build" }

$paket = "$root\tests\out\paket"
if (Test-Path $paket) { Remove-Item -Recurse -Force $paket }
New-Item -ItemType Directory "$paket\SnakePuzzle" | Out-Null
Get-ChildItem $build | Where-Object { $_.Name -notlike '*_BackUpThisFolder_*' -and $_.Name -notlike '*DoNotShip' } |
    Copy-Item -Destination "$paket\SnakePuzzle" -Recurse
Compress-Archive "$paket\SnakePuzzle" "$paket\$zip"
& "$tools\innosetup\ISCC.exe" /Qp "/DVersion=$version" "/DQuelle=$paket\SnakePuzzle" "/DZiel=$paket" "$PSScriptRoot\installer.iss"
if ($LASTEXITCODE -ne 0) { throw 'Installer nicht gebaut' }
# Der aktuelle Installer liegt immer auch im Projektordner.
Get-ChildItem $root -File -Filter 'SnakePuzzle-*-Setup.exe' | Where-Object Name -ne $setup | Remove-Item -Force
Copy-Item "$paket\$setup" "$root\$setup" -Force
if ($NurPacken) { Get-ChildItem $paket -File | Select-Object Name, Length; return }

$gh = "$tools\gh\bin\gh.exe"
git -C $root push origin main $tag
if ($LASTEXITCODE -ne 0) { throw 'Push fehlgeschlagen' }
$notes = "Snake Puzzle $version for Windows (64 bit).`n`n- **$setup**: installer, no administrator rights needed`n- **$zip**: unpack anywhere and run SnakePuzzle.exe"
& $gh release create $tag "$paket\$setup" "$paket\$zip" --repo gthts/snake-puzzle --title "Snake Puzzle $version" --notes $notes --latest
if ($LASTEXITCODE -ne 0) { throw 'Release nicht angelegt' }

# Die Dateinamen tragen die Version: Download-Links der Startseite nachziehen
$readme = "$root\README.md"
$alt = [IO.File]::ReadAllText($readme)
$neu = $alt -replace 'releases/download/v[\d.]+/SnakePuzzle-[\d.]*-?Setup\.exe', "releases/download/$tag/$setup"
$neu = $neu -replace 'releases/download/v[\d.]+/SnakePuzzle-[\d.]*-?portable\.zip', "releases/download/$tag/$zip"
if ($neu -ne $alt) {
    [IO.File]::WriteAllText($readme, $neu, (New-Object Text.UTF8Encoding $false))
    git -C $root commit -m "Download-Links auf $version" -- README.md
    git -C $root push origin main
    if ($LASTEXITCODE -ne 0) { throw 'README nicht gepusht' }
}
