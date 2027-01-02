using System.Diagnostics.CodeAnalysis;
using EFT;
using RandomEncounters.Coop;
using UnityEngine;

namespace RandomEncounters.World;

// Everybody in the raid who is not a bot. In single player that is one person.
public sealed class Players {
    private const float RefreshInterval = 0.5f;

    private readonly IFikaLink? _link;
    private readonly List<Player> _all = new();
    private readonly List<Player> _found = new();
    private float _nextRefresh;

    public Players(Player first, IFikaLink? link) {
        _link = link;
        _all.Add(first);
    }

    public IReadOnlyList<Player> All => _all;

    // The profiles of guests come without it, the host knows it for everybody.
    public string? EntryPoint => _link != null ? _link.EntryPoint : _all[0].Profile.Info.EntryPoint;

    // A headless host has no player of its own, the raid begins with the first guest.
    public static Player? First(GameWorld world, IFikaLink? link) {
        if (world.MainPlayer != null) return world.MainPlayer;
        if (link is not { IsHeadless: true }) return null;
        var players = new List<Player>();
        link.CollectPlayers(players);
        return players.Find(Lives);
    }

    // False while nobody is left whom a scene could be played for.
    public bool Refresh() {
        if (_link == null) return true;
        _all.RemoveAll(player => player == null);
        if (Time.time < _nextRefresh) return _all.Count > 0;
        _nextRefresh = Time.time + RefreshInterval;
        _found.Clear();
        _link.CollectPlayers(_found);
        _found.RemoveAll(player => !Lives(player));
        if (_found.Count == 0) return _all.Count > 0;
        _all.Clear();
        _all.AddRange(_found);
        return true;
    }

    public Player Nearest(Vector3 place) {
        var nearest = _all[0];
        if (_all.Count == 1) return nearest;
        var best = float.MaxValue;
        foreach (var player in _all) {
            var distance = Vector3.Distance(player.Position, place);
            if (distance < best) (nearest, best) = (player, distance);
        }
        return nearest;
    }

    public float DistanceTo(Vector3 place) => Vector3.Distance(Nearest(place).Position, place);

    public Player? Find(Predicate<Player> match) => _all.Find(match);

    public bool Include(string profileId) => _all.Exists(player => player.ProfileId == profileId);

    public static bool Lives([NotNullWhen(true)] Player? player) => player != null && player.HealthController.IsAlive;
}
