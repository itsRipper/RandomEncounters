using BepInEx.Logging;
using Comfort.Common;
using EFT;
using RandomEncounters.Pure;

namespace RandomEncounters.Framework;

public sealed class RaidHost
{
    private readonly Director _director;
    private readonly ManualLogSource _log;
    private RaidScope? _raid;
    private int _worldId;
    private bool _ticking;

    public RaidHost(Director director, ManualLogSource log)
    {
        _director = director;
        _log = log;
    }

    public void Update(float deltaTime)
    {
        var world = Singleton<GameWorld>.Instantiated ? Singleton<GameWorld>.Instance : null;
        // By id, because a destroyed world and no world at all compare as equal in Unity.
        if (_raid != null && (world != null ? world.GetInstanceID() : 0) != _worldId) Shutdown();
        if (_raid == null && world != null && world.MainPlayer != null) Start(world);
        if (!_ticking) return;
        try { _director.Tick(deltaTime); }
        catch (Exception exception)
        {
            _log.LogError($"RE_DIRECTOR_FAILED {exception}");
            _ticking = false;
        }
    }

    public void Shutdown()
    {
        _ticking = false;
        _raid?.End();
        _raid = null;
    }

    private void Start(GameWorld world)
    {
        _worldId = world.GetInstanceID();
        _raid = new RaidScope(world, world.MainPlayer, _log);
        try
        {
            _director.OnRaidStart(_raid);
            _ticking = true;
        }
        catch (Exception exception) { _log.LogError($"RE_RAID_START_FAILED {exception}"); }
    }
}
