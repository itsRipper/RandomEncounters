using System.Diagnostics;
using BepInEx.Logging;
using RandomEncounters.Pure;

namespace RandomEncounters.Framework;

// Patch targets and member names are only valid for the build they were checked against.
public static class SupportedGame
{
    private const string Build = "0.16.9.40743";

    public static bool Check(ManualLogSource log)
    {
        // The numeric fields, because the version strings carry a different, longer label.
        var info = FileVersionInfo.GetVersionInfo(Path.Combine(BepInEx.Paths.GameRootPath, "EscapeFromTarkov.exe"));
        var installed = $"{info.FileMajorPart}.{info.FileMinorPart}.{info.FileBuildPart}.{info.FilePrivatePart}";
        if (installed == Build) return true;
        log.LogError(TraceLine.Format("RE_UNSUPPORTED_GAME", ("installed", installed), ("supported", Build)));
        return false;
    }
}
