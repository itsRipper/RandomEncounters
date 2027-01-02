# Tests the decision code, builds the plugin against an SPT 4.1 installation and writes the installation ZIP to dist\.
param([string]$SptRoot = $env:SPT_ROOT)
$ErrorActionPreference = 'Stop'
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))

if (!$SptRoot) { throw 'Pass -SptRoot <SPT folder> or set SPT_ROOT.' }
foreach ($needed in 'DrakiaXYZ-BigBrain.dll', 'Fika\Fika.Core.dll') {
    if (!(Test-Path -LiteralPath "$SptRoot\BepInEx\plugins\$needed")) { throw "$needed is missing in $SptRoot, see docs\BUILDING.md." }
}

dotnet run --project "$root\tests" -c Release
if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
foreach ($project in 'client', 'fika') {
    dotnet build "$root\$project" -c Release -nologo "-p:SptRoot=$SptRoot"
    if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
}

$dist = Join-Path $root 'dist'
if (Test-Path -LiteralPath $dist) { Remove-Item -LiteralPath $dist -Recurse -Force }
$plugin = Join-Path $dist 'layout\BepInEx\plugins\RandomEncounters'
New-Item -ItemType Directory -Force $plugin | Out-Null
Copy-Item "$root\client\bin\Release\RandomEncounters.dll", "$root\fika\bin\Release\RandomEncounters.Fika.dll", "$root\LICENSE*" $plugin
$version = (Get-Item "$plugin\RandomEncounters.dll").VersionInfo.ProductVersion
$zip = Join-Path $dist "RandomEncounters-$version-SPT4.1.zip"
# Compress-Archive of PowerShell 5.1 writes backslashes, which other systems do not read as folders.
& "$env:SystemRoot\System32\tar.exe" -a -cf $zip -C "$dist\layout" BepInEx
if ($LASTEXITCODE -ne 0) { throw 'Creating the ZIP failed.' }
Write-Host "OK  $zip"
