using EFT;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Party
{
    private const float PeaceInterval = 0.5f;

    private readonly BotsGroup _group;
    private readonly Players _players;
    private readonly List<Player> _friends = new();
    private readonly List<Player> _traitors = new();
    private bool _likesPlayers;
    private float _nextPeace;

    public Party(BotsGroup group, List<Actor> actors, Players players)
    {
        _group = group;
        _players = players;
        Actors = actors;
    }

    public List<Actor> Actors { get; }
    public Actor Lead => Actors[0];
    public bool Alive => Actors.Exists(actor => actor.Alive);
    public bool Disturbed => Actors.Exists(actor => actor.Disturbed);
    public bool Hurt => Actors.Exists(actor => actor.Hurt);

    public void Tick()
    {
        foreach (var actor in Actors) actor.Tick();
        if (Time.time < _nextPeace) return;
        _nextPeace = Time.time + PeaceInterval;
        // EFT's hostility rules know nothing of the scene and may turn a friend into an enemy again.
        if (_likesPlayers) BefriendNewPlayers();
        _friends.RemoveAll(friend => friend == null);
        foreach (var traitor in _friends.FindAll(friend => Actors.Exists(actor => actor.HurtBy(friend)))) EndPeace(traitor);
        foreach (var friend in _friends) MakePeace(friend);
    }

    public bool Sees(Player player) => Actors.Exists(actor => actor.Sees(player));

    public float DistanceTo(Vector3 position)
    {
        var best = float.MaxValue;
        foreach (var actor in Actors) if (actor.Alive) best = Math.Min(best, Vector3.Distance(actor.Position, position));
        return best;
    }

    public void Watch(Player? player)
    {
        foreach (var actor in Actors) actor.Watch(player);
    }

    public void StayCalm(float seconds)
    {
        foreach (var actor in Actors) actor.StayCalm(seconds);
    }

    public void Release()
    {
        foreach (var actor in Actors) actor.Release();
    }

    // Also those who join the raid later.
    public void BefriendPlayers()
    {
        _likesPlayers = true;
        BefriendNewPlayers();
    }

    public void Befriend(Party other)
    {
        foreach (var actor in other.Actors) if (actor.Alive) Befriend(actor.Bot.GetPlayer);
    }

    private void BefriendNewPlayers()
    {
        foreach (var player in _players.All)
            if (!_friends.Contains(player) && !_traitors.Contains(player)) Befriend(player);
    }

    private void Befriend(Player player)
    {
        _friends.Add(player);
        MakePeace(player);
    }

    public void Attack(Player target)
    {
        Release();
        Antagonise(target);
    }

    public void Charge(Player target, float patience)
    {
        Antagonise(target);
        foreach (var actor in Actors) actor.Charge(target, patience);
    }

    public void StandAndFight(Player target, float patience)
    {
        Antagonise(target);
        Shoot(target, patience);
    }

    public void Shoot(Player target, float patience)
    {
        foreach (var actor in Actors) actor.Shoot(target, patience);
    }

    public void Resume(Func<int, Part> parts)
    {
        for (var i = 0; i < Actors.Count; i++) Actors[i].Resume(parts(i));
    }

    private void Antagonise(Player target)
    {
        var reporter = Actors.Find(actor => actor.Alive);
        if (reporter == null) return;
        EndPeace(target);
        if (_likesPlayers && _players.Include(target.ProfileId))
        {
            // Whoever came along with the target is no friend any more either.
            _likesPlayers = false;
            foreach (var player in _players.All) EndPeace(player);
        }
        MakeEnemy(target);
        _group.ReportAboutEnemy(target, EEnemyPartVisibleType.Visible, reporter.Bot);
    }

    public void Attack(Party other)
    {
        foreach (var actor in other.Actors) if (actor.Alive) Attack(actor.Bot.GetPlayer);
    }

    private void MakePeace(Player player)
    {
        if (!_group.IsEnemy(player)) return;
        // EFT lists a bot under its BotOwner or its Player, depending on who reported it, and removes only the one it is given.
        foreach (var enemy in _group.Enemies.Keys.Where(enemy => enemy.ProfileId == player.ProfileId).ToList()) _group.RemoveEnemy(enemy);
        _group.AddNeutral(player);
    }

    private void EndPeace(Player player)
    {
        _friends.RemoveAll(friend => friend == player);
        _traitors.Add(player);
    }

    private void MakeEnemy(Player target)
    {
        if (_group.IsEnemy(target)) return;
        _group.AddEnemy(target, EBotEnemyCause.byKill);
        DebugLog.Write("RE_HOSTILITY", ("enemy", _group.IsEnemy(target)));
    }
}
