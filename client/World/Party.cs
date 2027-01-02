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
    private Il2CppSystem.Collections.Generic.HashSet<int> Neutrals => _group.BotGroupHostility.InnerHostilityData.NeutralsByFollow;

    public void Tick()
    {
        foreach (var actor in Actors) actor.Tick();
        if (Time.time < _nextPeace) return;
        _nextPeace = Time.time + PeaceInterval;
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
        _group.ReportAboutEnemy(target.Cast<IPlayer>(), EEnemyPartVisibleType.Visible, reporter.Bot);
    }

    public void Attack(Party other)
    {
        foreach (var actor in other.Actors) if (actor.Alive) Attack(actor.Bot.GetPlayer);
    }

    private void MakePeace(Player player)
    {
        var person = player.Cast<IPlayer>();
        if (!_group.IsEnemy(person)) return;
        // EFT works out from its rules who is an enemy. This list of people a group follows is what makes it leave somebody alone.
        if (Neutrals.Add(player.PlayerId)) _group.BotGroupHostility.UpdateHostilityStatusForAllPlayers();
        foreach (var actor in Actors) if (actor.Alive) actor.Bot.Memory.DeleteInfoAboutEnemy(person);
    }

    private void EndPeace(Player player)
    {
        _friends.RemoveAll(friend => friend == player);
        _traitors.Add(player);
        if (Neutrals.Remove(player.PlayerId)) _group.BotGroupHostility.UpdateHostilityStatusForAllPlayers();
    }

    private void MakeEnemy(Player target)
    {
        var enemy = target.Cast<IPlayer>();
        if (_group.IsEnemy(enemy)) return;
        // Hostility is re-evaluated from rules, so an entry in the "hit us" list lasts where a direct change would not.
        // Players have two ids in the raid and the list does not say which one it holds: the result is checked.
        var aggressors = _group.BotGroupHostility.InnerHostilityData.EnemiesByHit;
        foreach (var id in new[] { target.RaidId, target.PlayerId })
        {
            var added = aggressors.Add(id);
            _group.BotGroupHostility.UpdateHostilityStatusForAllPlayers();
            if (_group.IsEnemy(enemy)) return;
            if (added) aggressors.Remove(id);
        }
        _group.BotGroupHostility.AddEnemyAction(enemy, new BotGroupEnemyInfo(enemy, _group));
        DebugLog.Write("RE_HOSTILITY", ("rule", "ignored"), ("enemy", _group.IsEnemy(enemy)));
    }
}
