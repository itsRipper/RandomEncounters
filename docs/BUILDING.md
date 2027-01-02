# Building Random Encounters

## Requirements

- Windows with Windows PowerShell 5.1
- .NET 10 SDK
- An SPT 4.1 installation with [BigBrain](https://github.com/DrakiaXYZ/SPT-BigBrain) and [Fika 2.4](https://github.com/project-fika/Fika-Plugin/releases)

## Commands

```powershell
# Test, build and create the installation ZIP in dist\
powershell -ExecutionPolicy Bypass -File scripts\Build.ps1 -SptRoot <SPT folder>
```

## Projects

| Path | Output |
|---|---|
| `client` | BepInEx plugin (.NET Framework 4.7.2) |
| `fika` | The part for co-op raids, loaded by the plugin when Fika is installed |
| `tests` | Tests for the decisions that need no game: places, scenes drawn, seats, trails, leg positions |
