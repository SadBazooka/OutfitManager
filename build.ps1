$ErrorActionPreference = 'Stop'
$game = (Get-Item "$PSScriptRoot/../..").FullName
$managed = "$game/EscapeFromTarkov_Data/Managed"
$sdk = (dotnet --list-sdks | Select-Object -Last 1)
if ($sdk -notmatch '^([^ ]+) \[(.+)\]') { throw 'Install a .NET SDK to build the plugin.' }
$compiler = Join-Path $Matches[2] "$($Matches[1])/Roslyn/bincore/csc.dll"
$references = Get-ChildItem "$managed/*.dll"
$references += Get-Item "$game/BepInEx/core/BepInEx.dll","$game/BepInEx/core/0Harmony.dll"
$output = New-Item -ItemType Directory -Path "$PSScriptRoot/bin" -Force
$sources = (Get-ChildItem "$PSScriptRoot/*.cs").FullName
& dotnet $compiler /nologo /noconfig /nostdlib+ /deterministic+ /optimize+ /target:library "/out:$output/OutfitManager.dll" @($references | ForEach-Object { "/reference:$($_.FullName)" }) @sources
if ($LASTEXITCODE) { throw "Compilation failed ($LASTEXITCODE)." }
