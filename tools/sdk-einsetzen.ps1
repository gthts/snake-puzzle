# Holt die Tilt-Five-SDK-DLLs (passend zum installierten Treiber 1.4.x) in das Unity-Projekt.
# Das SDK 1.5-beta aus SDK\UnityPlugin wird vom Treiber 1.4.2 abgewiesen ("Incompatible client").
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$demo = 'C:\Program Files\TiltFive\Demos\Marbles\mARbles_Data'
$ziel = Join-Path $root 'unity\Assets\ThirdParty\TiltFive'
New-Item -ItemType Directory -Force "$ziel\x86_64" | Out-Null
Copy-Item "$demo\Managed\TiltFive.dll" $ziel -Force
Copy-Item "$demo\Plugins\x86_64\TiltFiveUnity.dll" "$ziel\x86_64" -Force

# Vom SDK zur Laufzeit geladene Dateien: Versionsangabe (passend zur DLL) und die Shader aus dem SDK-Paket.
$res = "$ziel\Resources\Shaders"
New-Item -ItemType Directory -Force $res | Out-Null
[IO.File]::WriteAllText("$ziel\Resources\pluginversion.txt", '1.4.2-rc.1')
$tmp = Join-Path ([IO.Path]::GetTempPath()) "snakepuzzle-sdk-$PID"
New-Item -ItemType Directory -Force $tmp | Out-Null
& "$env:SystemRoot\System32\tar.exe" -xzf 'C:\Program Files\TiltFive\SDK\UnityPlugin\TiltFive-Plugin.unitypackage' -C $tmp
foreach ($p in Get-ChildItem "$tmp\*\pathname") {
    $path = Get-Content $p -TotalCount 1
    if ($path -like 'Assets/Tilt Five/Resources/Shaders/*.shader') {
        Copy-Item (Join-Path $p.DirectoryName 'asset') (Join-Path $res (Split-Path $path -Leaf)) -Force
    }
}
Remove-Item -Recurse -Force $tmp
Write-Host "Tilt-Five-SDK eingesetzt: $ziel"
