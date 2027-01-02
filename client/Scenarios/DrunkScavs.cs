using RandomEncounters.Coop;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class DrunkScavs : Encounter {
    private const int Drinkers = 3;
    private const float HeardAt = 60f;
    private const float ShotsHeardAt = 150f;
    private const float StandingDistance = 1.6f;
    private const float BottleGap = 0.4f;
    private const float BottleHeight = 0.12f;
    private const float WarnAt = 8f;
    private const float FightAt = 2.5f;
    private const float Patience = 15f;
    private const float SafeAngle = 30f;
    private const float EchoSeconds = 6f;
    private const int MostShots = 14;
    private static readonly float[] RangeLengths = { 9f, 7f, 5f };
    private static readonly Color TorchLight = new(1f, 0.93f, 0.8f);

    private readonly Stage _stage;
    private readonly Party _party;
    private readonly Vector3 _centre;
    private readonly List<Vector3> _bottles;
    private readonly Standoff _standoff;
    private readonly Conversation _talk;
    private readonly Handle? _lamp;
    private int _shots;
    private float _nextShot;
    private float _nextSway;
    private float _cheerAt = Stage.Never;

    private DrunkScavs(Stage stage, Party party, Vector3 centre, List<Vector3> bottles, Handle? lamp) {
        _stage = stage;
        _party = party;
        _centre = centre;
        _bottles = bottles;
        _lamp = lamp;
        _nextShot = stage.TimeIn(4f, 10f);
        _standoff = new Standoff(stage, centre, WarnAt, FightAt, Patience, party);
        _talk = new Conversation(stage, HeardAt, shortestPause: 2f, longestPause: 6f, new Voice(party, Share: 1,
            new[] { EPhraseTrigger.OnMutter, EPhraseTrigger.Toxic, EPhraseTrigger.GoodWork, EPhraseTrigger.Provocation, EPhraseTrigger.Roger },
            EInteraction.ThereGesture, EInteraction.OkGesture, EInteraction.NoGesture));
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot) {
        var centre = spot.Position;
        var (places, bottles) = FindRange(stage, centre);
        var party = await stage.Cast.SpawnAsync(Role.Scav, places, i => i == 0
            ? new Part(bottles[1]) { Still = true }
            : new Part(centre + Geometry.EyeLevel) { Relaxed = true, Unarmed = i == 1 });
        foreach (var bottle in bottles) await stage.Props.DropAsync(Props.Create(ItemId.PevkoBeer), bottle, BottleHeight);
        await stage.Props.LayOutAsync(Loot.Booze(stage.Random, Drinkers), centre, radius: 0.5f);
        var lamp = stage.Dark ? stage.Broadcast.Light(centre + Vector3.up * 0.5f, TorchLight, range: 8f, strength: 1.1f) : null;
        if (lamp != null) await stage.Props.DropAsync(Props.Create(ItemId.Flashlight), centre);
        return new DrunkScavs(stage, party, centre, bottles, lamp);
    }

    public override bool Tick() {
        _party.Tick();
        var distance = _stage.DistanceTo(_centre);
        if (!_standoff.Warned) {
            _talk.Tick(distance);
            if (Time.time > _nextShot && distance < ShotsHeardAt) Shoot();
            if (Time.time > _cheerAt) Cheer();
            if (Time.time > _nextSway) Sway();
        }
        if (!_standoff.Tick() && !_party.Disturbed) return true;
        Confront(_party, _stage.Player, distance);
        return false;
    }

    public override void End() => _lamp?.End();

    private void Sway() {
        _nextSway = _stage.TimeIn(0.6f, 1.6f);
        var drinker = _stage.AnyOf(_party);
        if (drinker.Alive) drinker.Lean(_stage.Pick(BotTiltType.left, BotTiltType.right));
    }

    private void Shoot() {
        _nextShot = _stage.TimeIn(5f, 14f);
        var shooter = _party.Lead;
        if (_shots >= MostShots || !shooter.Alive || InTheWay(shooter)) return;
        _shots++;
        // The others hear the bullets pass.
        _party.StayCalm(EchoSeconds);
        shooter.ShootAt(_stage.Pick(_bottles.ToArray()) + Vector3.up * BottleHeight);
        _cheerAt = _stage.TimeIn(2.5f, 3.5f);
    }

    private bool InTheWay(Actor shooter) =>
        _stage.Players.Find(player => Vector3.Angle(_bottles[1] - shooter.Position, player.Position - shooter.Position) < SafeAngle) != null;

    private void Cheer() {
        _cheerAt = Stage.Never;
        var fan = _stage.AnyOf(_party);
        fan.Say(_stage.Pick(EPhraseTrigger.GoodWork, EPhraseTrigger.BadWork, EPhraseTrigger.Toxic), EPhraseTrigger.OnMutter);
        fan.Gesture(_stage.Pick(EInteraction.OkGesture, EInteraction.NoGesture));
    }

    // The shooter stands nearest to the bottles, so nobody is in the line of fire.
    private static (List<Vector3> Places, List<Vector3> Bottles) FindRange(Stage stage, Vector3 centre) {
        const int Directions = 12;
        var first = stage.Random.Next(360);
        foreach (var length in RangeLengths)
            for (var i = 0; i < Directions; i++) {
                var angle = first + i * 360f / Directions;
                var way = Geometry.Heading(angle);
                if (Geometry.Beside(centre, way * StandingDistance) is not { } shooter) continue;
                var bottles = Bottles(shooter + way * length, Geometry.Heading(angle + 90f));
                if (!bottles.TrueForAll(bottle => Geometry.SeesThroughLeaves(Geometry.Floor(shooter) + Geometry.EyeLevel, bottle + Vector3.up * BottleHeight))) continue;
                var places = new List<Vector3> { shooter };
                foreach (var side in new[] { 120f, -120f })
                    if (Geometry.Beside(centre, Geometry.Heading(angle + side) * StandingDistance) is { } place) places.Add(place);
                if (places.Count == Drinkers) return (places, bottles);
            }
        throw new StagingException("no room to shoot at bottles");
    }

    private static List<Vector3> Bottles(Vector3 middle, Vector3 along) {
        var bottles = new List<Vector3>();
        foreach (var offset in new[] { -BottleGap, 0f, BottleGap }) bottles.Add(Geometry.Floor(middle + along * offset));
        return bottles;
    }
}
