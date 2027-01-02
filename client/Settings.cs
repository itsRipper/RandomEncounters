using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP.Configuration;
using RandomEncounters.Pure;

namespace RandomEncounters;

public sealed class Settings
{
    private readonly ConfigEntry<bool> _enabled;
    private readonly ConfigEntry<int> _perRaid;
    private readonly ConfigEntry<int> _chance;
    private readonly ConfigEntry<ScenarioId> _force;
    private readonly ConfigEntry<bool> _nearby;
    private readonly ConfigEntry<KeyboardShortcut> _stageNow;
    private readonly ConfigEntry<bool> _debugLog;

    public Settings(ConfigFile config)
    {
        _enabled = config.Bind("General", "Enabled", true, "Applies from the next raid.");
        _perRaid = config.Bind("General", "Encounters per raid", 2,
            new ConfigDescription("Most encounters in one raid. Small maps never get more than one or two.", new AcceptableValueRange<int>(0, 3)));
        _chance = config.Bind("General", "Chance", 65,
            new ConfigDescription("Chance in percent for each of them to happen.", new AcceptableValueRange<int>(0, 100)));
        _force = config.Bind("Testing", "Force encounter", ScenarioId.None, "Always stage this one, whatever the chance, map or time of day.");
        _nearby = config.Bind("Testing", "Stage near me", false, "Use the closest suitable place instead of a random one.");
        _stageNow = config.Bind("Testing", "Stage now", KeyboardShortcut.Empty,
            "Stages the forced encounter close to you during a raid, or a random one if none is forced.");
        _debugLog = config.Bind("Testing", "Debug log", false, "Writes to the BepInEx log which encounters were staged, where and why others were not.");
    }

    public bool Enabled => _enabled.Value;
    public int PerRaid => _perRaid.Value;
    public double Chance => _chance.Value / 100.0;
    public ScenarioId Force => _force.Value;
    public bool Nearby => _nearby.Value;
    // IsDown of BepInEx fails while any other key is held, so the key would do nothing for somebody walking.
    public bool StageNow => UnityInput.Current.GetKeyDown(_stageNow.Value.MainKey) && _stageNow.Value.Modifiers.All(UnityInput.Current.GetKey);
    public bool DebugLog => _debugLog.Value;
}
