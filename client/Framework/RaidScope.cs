using BepInEx.Logging;
using EFT;

namespace RandomEncounters.Framework;

// Cleanups run in reverse order when the world ends, so nothing leaks into the next raid.
public sealed class RaidScope
{
    private readonly List<Action> _cleanups = new();
    private readonly ManualLogSource _log;

    public RaidScope(GameWorld world, Player player, ManualLogSource log)
    {
        World = world;
        Player = player;
        _log = log;
    }

    public GameWorld World { get; }
    // On a headless host the first guest.
    public Player Player { get; }
    public bool IsHideout => World is HideoutGameWorld;

    public void OnEnd(Action cleanup) => _cleanups.Add(cleanup);

    internal void End()
    {
        for (var i = _cleanups.Count - 1; i >= 0; i--)
        {
            try { _cleanups[i](); }
            catch (Exception exception) { _log.LogError($"RE_CLEANUP_FAILED {exception}"); }
        }
        _cleanups.Clear();
    }
}
