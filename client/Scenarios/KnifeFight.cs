using EFT;
using EFT.InventoryLogic;
using RandomEncounters.Coop;
using RandomEncounters.Pure;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class KnifeFight : Encounter {
    private const int MostSpectators = 5;
    private const int FewestSpectators = 3;
    private const float RingRadius = 1.2f;
    private const float CrowdDistance = 3.2f;
    private const float StartsAt = 30f;
    private const float HeardAt = 70f;
    private const float LeavesRing = 12f;
    private const float PutGunAwayWithin = 5f;

    private readonly Stage _stage;
    private readonly Party _fighters;
    private readonly Party _crowd;
    private readonly Vector3 _ring;
    private readonly Conversation _cheers;
    private Handle? _prompt;
    private Player? _challenger;
    private Actor? _winner;
    private Phase _phase = Phase.Waiting;
    private float _gunsAwayBy;

    private KnifeFight(Stage stage, Party fighters, Party crowd, Vector3 ring) {
        _stage = stage;
        _fighters = fighters;
        _crowd = crowd;
        _ring = ring;
        crowd.BefriendPlayers();
        crowd.Befriend(fighters);
        fighters.Befriend(crowd);
        fighters.BefriendPlayers();
        _cheers = new Conversation(stage, HeardAt, shortestPause: 0.8f, longestPause: 2.5f, new Voice(crowd, Share: 1,
            new[] { EPhraseTrigger.Provocation, EPhraseTrigger.Toxic, EPhraseTrigger.GoodWork, EPhraseTrigger.BadWork, EPhraseTrigger.OnMutter },
            EInteraction.ThereGesture, EInteraction.OkGesture, EInteraction.NoGesture));
    }

    private enum Phase { Waiting, Fight, Won, Challenge, Over }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot) {
        var ring = spot.Position;
        var corners = Geometry.Circle(ring, RingRadius, 2, stage.Random.Next(360));
        var places = Geometry.Circle(ring, CrowdDistance, MostSpectators, stage.Random.Next(360));
        if (corners.Count < 2 || places.Count < FewestSpectators) throw new StagingException("no room for a ring");
        var fighters = await stage.Cast.SpawnAsync(Role.Scav, corners, i => new Part(corners[1 - i] + Geometry.EyeLevel) { Unarmed = true }, prisoner: true);
        var crowd = await stage.Cast.SpawnAsync(Role.Scav, places, _ => new Part(ring + Geometry.Chest) { Relaxed = true });
        return new KnifeFight(stage, fighters, crowd, ring);
    }

    public override bool Tick() {
        _fighters.Tick();
        _crowd.Tick();
        var distance = _stage.DistanceTo(_ring);
        var shooter = Shooter();
        if (_crowd.Disturbed || shooter != null) {
            Break(shooter ?? _stage.Player);
            return false;
        }
        if (_phase != Phase.Over) _cheers.Tick(distance);
        switch (_phase) {
            case Phase.Waiting when distance < StartsAt && _fighters.Actors.TrueForAll(fighter => fighter.Entered) && Watched(): Start(); break;
            case Phase.Fight when Survivor() is { } winner: Crown(winner); break;
            case Phase.Won when !_winner!.Alive: Finish(); break;
            case Phase.Challenge: Referee(); break;
        }
        if (distance < PartingRange || _phase == Phase.Waiting) return true;
        _fighters.Release();
        _crowd.Release();
        return false;
    }

    public override void End() => _prompt?.End();

    // Through walls and floors nobody would see anything of it, and it would be over on arrival.
    private bool Watched() => _stage.Players.Find(player => Vector3.Distance(player.Position, _ring) < StartsAt &&
        Geometry.Sees(Stage.EyesOf(player), _ring + Geometry.EyeLevel)) != null;

    private void Start() {
        _phase = Phase.Fight;
        var (one, two) = (_fighters.Actors[0], _fighters.Actors[^1]);
        one.Duel(two.Bot.GetPlayer, _ring);
        two.Duel(one.Bot.GetPlayer, _ring);
    }

    private Actor? Survivor() {
        var standing = _fighters.Actors.FindAll(fighter => fighter.Alive);
        return standing.Count == 1 ? standing[0] : null;
    }

    private void Crown(Actor winner) {
        _phase = Phase.Won;
        _winner = winner;
        winner.TreatWounds();
        winner.Say(EPhraseTrigger.GoodWork, EPhraseTrigger.Provocation);
        winner.Watch(_stage.Player);
        winner.Gesture(EInteraction.ThereGesture);
        _prompt = _stage.Broadcast.Ask(_ring, "Fight the winner", Need.Knife, (player, _) => Challenge(player));
    }

    private void Challenge(Player player) {
        _challenger = player;
        _phase = Phase.Challenge;
        _prompt!.End();
        _gunsAwayBy = Time.time + PutGunAwayWithin;
        _winner!.Say(EPhraseTrigger.Provocation, EPhraseTrigger.Toxic);
        _winner.Duel(player, null);
    }

    private void Referee() {
        if (!_winner!.Alive) {
            _stage.Give(_crowd.Lead, Loot.Payment(_stage.Random), Loot.Valuable(_stage.Random));
            Finish();
        }
        else if (!Players.Lives(_challenger) || Vector3.Distance(_challenger.Position, _ring) > LeavesRing) {
            // Whoever runs is laughed at.
            _crowd.Lead.Say(EPhraseTrigger.Toxic, EPhraseTrigger.BadWork);
            _winner.StopDuel();
            Finish();
        }
    }

    private void Finish() {
        _phase = Phase.Over;
        _prompt?.End();
        foreach (var spectator in _crowd.Actors) spectator.Say(_stage.Pick(EPhraseTrigger.GoodWork, EPhraseTrigger.Toxic));
    }

    // A gun in a knife fight, or a shot at somebody in the ring, and everybody draws.
    private Player? Shooter() {
        if (_phase == Phase.Over) return null;
        if (_phase != Phase.Challenge) return _stage.Attacker(_fighters);
        if (Players.Lives(_challenger) && Time.time > _gunsAwayBy && _challenger.HandsController?.Item?.TryCast<Weapon>() != null) return _challenger;
        return _stage.Attacker(_fighters) is { } attacker && attacker != _challenger ? attacker : null;
    }

    private void Break(Player shooter) {
        var distance = Vector3.Distance(shooter.Position, _ring);
        _prompt?.End();
        Confront(_fighters, shooter, distance);
        Confront(_crowd, shooter, distance);
    }
}
