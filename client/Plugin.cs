using BepInEx;
using BepInEx.Unity.IL2CPP;
using RandomEncounters.Framework;
using SPTushonka.Reflection.Patching;

namespace RandomEncounters;

[BepInPlugin("itsripper.randomencounters", "Random Encounters", "1.0.0")]
[BepInDependency("com.sptushonka.core")]
[BepInDependency("xyz.drakia.bigbrain", "2.0.0")]
[BepInDependency(FikaCore, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    private const string FikaCore = "com.fika.core";
    private Director _director = null!;

    public override void Load()
    {
        if (!SupportedGame.Check(Log)) return;
        // Staged bodies, loot and tripwires exist only on this client, co-op players would not see them.
        if (IL2CPPChainloader.Instance.Plugins.ContainsKey(FikaCore))
        {
            Log.LogWarning("Random Encounters does not support Fika yet and stays off.");
            return;
        }
        var settings = new Settings(Config);
        DebugLog.Install(Log, settings);
        _director = new Director(settings, Log);
        try
        {
            World.PartyGroups.Install();
            World.StageLayer.Install();
            World.Puppet.Install(Log);
            World.Prompt.Install();
        }
        finally { ModulePatch.Summarise("Random Encounters"); }
        AddComponent<ModDriver>().Host = new RaidHost(_director, Log);
    }
}
