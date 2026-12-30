using BepInEx.Logging;
using RandomEncounters.Pure;

namespace RandomEncounters.Framework;

public static class DebugLog
{
    private static ManualLogSource _log = null!;
    private static Settings _settings = null!;

    public static void Install(ManualLogSource log, Settings settings)
    {
        _log = log;
        _settings = settings;
    }

    // Written as Info because BepInEx hides its Debug level by default.
    public static void Write(string tag, params (string Key, object? Value)[] fields)
    {
        if (_settings.DebugLog) _log.LogInfo(TraceLine.Format(tag, fields));
    }
}
