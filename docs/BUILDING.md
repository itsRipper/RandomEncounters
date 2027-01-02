# Building Random Encounters

## Requirements

- Windows with Windows PowerShell 5.1
- .NET 10 SDK
- [BigBrain 2.0.0 for SPT 5.0](https://github.com/ArchangelWTF/SPT-BigBrain/releases/tag/v2.0.0): copy `DrakiaXYZ-BigBrain.dll` from its ZIP to `client\lib`
- [Fika 3.0](https://github.com/project-fika/Fika-Plugin/releases): copy `Fika.Core.dll` from its ZIP to `fika\lib`
- Internet access for the reference packages from nuget.org and nuget.sp-tushonka.com (see `NuGet.Config`)

An SPT installation is not needed.

## Commands

```powershell
# Test, build and create the installation ZIP in dist\
powershell -ExecutionPolicy Bypass -File scripts\Build.ps1
```

## Projects

| Path | Output |
|---|---|
| `client` | BepInEx plugin (.NET 10, IL2CPP) |
| `fika` | The part for co-op raids, loaded by the plugin when Fika is installed |
| `tests` | Tests for the decisions that need no game: places, scenes drawn, seats, trails, leg positions |
