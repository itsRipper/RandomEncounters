using System.Reflection;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace RandomEncounters.Coop;

// RandomEncounters.Fika.dll refers to Fika, so it must not be loaded without it. This one knows it only by name.
public static class FikaLoader {
    public const string FikaGuid = "com.fika.core";
    private const string FileName = "RandomEncounters.Fika.dll";
    private const string LinkType = "RandomEncounters.Fika.FikaLink";
    private static readonly Version Supported = new(3, 0);

    // False when Fika is there but cannot be used. Then the mod has to stay off, or only the host would see the encounters.
    public static bool TryLoad(ManualLogSource log, out IFikaLink? link) {
        link = null;
        if (!IL2CPPChainloader.Instance.Plugins.TryGetValue(FikaGuid, out var fika)) return true;
        var version = fika.Metadata.Version;
        if (version.Major != Supported.Major || version.Minor != Supported.Minor) {
            log.LogError($"Random Encounters stays off: it supports Fika {Supported}, but {version} is installed.");
            return false;
        }
        var path = Path.Combine(Path.GetDirectoryName(typeof(FikaLoader).Assembly.Location)!, FileName);
        if (!File.Exists(path)) {
            log.LogError($"Random Encounters stays off: {FileName} is missing. Please install the mod again.");
            return false;
        }
        try {
            link = (IFikaLink)Activator.CreateInstance(Assembly.LoadFrom(path).GetType(LinkType, true)!, log)!;
            return true;
        }
        catch (Exception exception) {
            log.LogError($"Random Encounters stays off: the Fika part could not be loaded. {exception}");
            return false;
        }
    }
}
