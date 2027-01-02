using BepInEx;
using BepInEx.Bootstrap;
using RandomEncounters.Coop;
using RandomEncounters.Framework;
using UnityEngine;

namespace RandomEncounters;

[BepInPlugin("itsripper.randomencounters", "Random Encounters", "1.1.0")]
[BepInDependency("com.SPT.core")]
[BepInDependency("xyz.drakia.bigbrain")]
[BepInDependency(FikaLoader.FikaGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    private RaidHost? _host;

    private void Awake()
    {
        if (!SupportedGame.Check(Logger)) return;
        if (!FikaLoader.TryLoad(Logger, out var link)) return;
        var settings = new Settings(Config);
        DebugLog.Install(Logger, settings);
        World.PartyGroups.Install();
        World.StageLayer.Install();
        World.Puppet.Install(Logger);
        World.Prompt.Install();
        _host = new RaidHost(new Director(settings, link, Logger), link, Logger);
    }

    private void Update() => _host?.Update(Time.deltaTime);

    private void OnDestroy() => _host?.Shutdown();
}
