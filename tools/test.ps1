# Baut die Simulation samt Tests ohne Unity und führt sie aus.  tools\test.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$csc = Join-Path $root '..\werkzeuge\roslyn\tasks\net472\csc.exe'
$fw = (Get-ChildItem 'C:\Program Files\dotnet\shared\Microsoft.NETCore.App' -Directory | Where-Object Name -like '8.*' | Select-Object -Last 1).FullName
$out = Join-Path $root 'tests\out'
New-Item -ItemType Directory -Force $out | Out-Null
$sources = @(Get-ChildItem (Join-Path $root 'unity\Assets\SnakePuzzle\Sim') -Recurse -Filter *.cs) + @(Get-ChildItem (Join-Path $root 'tests') -Filter *.cs)
$refs = Get-ChildItem $fw -Filter *.dll | Where-Object { $_.Name -match '^(System\.Private\.CoreLib|System\.Runtime|System\.Console|System\.Collections|System\.Linq|System\.Numerics\.Vectors|System\.Runtime\.Extensions|netstandard)\.dll$' }
$arguments = @('-noconfig', '-nologo', '-nostdlib', '-optimize', '-debug:portable', '-langversion:9', '-target:exe', "-out:$out\SnakeTests.dll")
$arguments += $refs | ForEach-Object { "-reference:$($_.FullName)" }
$arguments += $sources | ForEach-Object { $_.FullName }
& $csc @arguments
if ($LASTEXITCODE -ne 0) { exit 1 }
$version = Split-Path $fw -Leaf
Set-Content "$out\SnakeTests.runtimeconfig.json" "{`"runtimeOptions`":{`"tfm`":`"net8.0`",`"framework`":{`"name`":`"Microsoft.NETCore.App`",`"version`":`"$version`"}}}" -Encoding ascii
dotnet "$out\SnakeTests.dll" @args
exit $LASTEXITCODE

