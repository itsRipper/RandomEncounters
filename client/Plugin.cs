using BepInEx;
using BepInEx.Unity.IL2CPP;
using RandomEncounters.Coop;
using RandomEncounters.Framework;
using SPTushonka.Reflection.Patching;

namespace RandomEncounters;

[BepInPlugin("itsripper.randomencounters", "Random Encounters", "2.0.0")]
[BepInDependency("com.sptushonka.core")]
[BepInDependency("xyz.drakia.bigbrain", "2.0.0")]
[BepInDependency(FikaLoader.FikaGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    public override void Load()
    {
        if (!SupportedGame.Check(Log)) return;
        var settings = new Settings(Config);
        DebugLog.Install(Log, settings);
        try
        {
            World.PartyGroups.Install();
            World.StageLayer.Install();
            World.Puppet.Install(Log);
            World.Prompt.Install();
        }
        finally { ModulePatch.Summarise("Random Encounters"); }
        AddComponent<ModDriver>().Start = () => FikaLoader.TryLoad(Log, out var link) ? new RaidHost(new Director(settings, link, Log), link, Log) : null;
    }
}
