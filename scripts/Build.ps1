# Tests the decision code, builds the plugin against the SPT 5.0.0 packages and writes the installation ZIP to dist\.
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))

if (!(Test-Path -LiteralPath "$root\client\lib\DrakiaXYZ-BigBrain.dll")) { throw 'client\lib\DrakiaXYZ-BigBrain.dll is missing, see docs\BUILDING.md.' }
if (!(Test-Path -LiteralPath "$root\fika\lib\Fika.Core.dll")) { throw 'fika\lib\Fika.Core.dll is missing, see docs\BUILDING.md.' }

dotnet run --project "$root\tests" -c Release
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
dotnet build "$root\fika" -c Release -nologo
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }

$dist = Join-Path $root 'dist'
if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }
$plugin = Join-Path $dist 'layout\BepInEx\plugins\RandomEncounters'
New-Item -ItemType Directory -Force $plugin | Out-Null
Copy-Item "$root\client\bin\Release\RandomEncounters.dll", "$root\fika\bin\Release\RandomEncounters.Fika.dll", "$root\LICENSE*" $plugin
$version = (Get-Item "$plugin\RandomEncounters.dll").VersionInfo.ProductVersion
$zip = Join-Path $dist "RandomEncounters-$version-SPT5.0.zip"
# Compress-Archive of PowerShell 5.1 writes backslashes, which other systems do not read as folders.
& "$env:SystemRoot\System32\tar.exe" -a -cf $zip -C "$dist\layout" BepInEx
if ($LASTEXITCODE -ne 0) { throw 'Creating the ZIP failed.' }
Write-Host "OK  $zip"
