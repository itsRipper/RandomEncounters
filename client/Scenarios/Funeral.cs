using RandomEncounters.Coop;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class Funeral : Encounter {
    private const int MostMourners = 4;
    private const int FewestMourners = 3;
    private const float KneelingDistance = 1.9f;
    private const float WarnAt = 6f;
    private const float FightAt = 1.8f;
    private const float Patience = 15f;
    private static readonly Color CandleLight = new(1f, 0.62f, 0.28f);

    private readonly Stage _stage;
    private readonly Party _mourners;
    private readonly Vector3 _place;
    private readonly Standoff _standoff;
    private readonly Handle? _candle;

    private Funeral(Stage stage, Party mourners, Vector3 place, Handle? candle) {
        _stage = stage;
        _mourners = mourners;
        _place = place;
        _candle = candle;
        _standoff = new Standoff(stage, place, WarnAt, FightAt, Patience, mourners);
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot) {
        var grave = spot.Position;
        var places = Geometry.Circle(grave, KneelingDistance, MostMourners, stage.Random.Next(360));
        if (places.Count < FewestMourners || !Geometry.CanLie(grave)) throw new StagingException("no room to mourn");
        var side = stage.Chance(50) ? stage.AnyPmc : stage.Locals;
        await stage.Cast.PlaceBodyAsync(side, grave, Fall.Back, carries: Loot.Valuable(stage.Random));

        var face = grave + Vector3.up * 0.2f;
        var mourners = await stage.Cast.SpawnAsync(side, places, i => i == 0
            ? new Part(face) { Relaxed = true, Still = true }
            : new Part(face) { Pose = 0f, Unarmed = true, Relaxed = true, Still = true, Clip = BodyClip.Kneeling });
        await stage.Props.LayOutAsync(Loot.LastDrink(), grave + (places[0] - grave) * 0.5f, radius: 0.25f);
        var candle = stage.Dark ? stage.Broadcast.Light(grave + Vector3.up * 0.4f, CandleLight, range: 5f, strength: 0.9f) : null;
        stage.Marks.Pool(grave, drops: 3, radius: 0.4f);
        return new Funeral(stage, mourners, grave, candle);
    }

    public override bool Tick() {
        _mourners.Tick();
        if (!_standoff.Tick() && !_mourners.Disturbed) return true;
        Confront(_mourners, _stage.Player, _stage.DistanceTo(_place));
        return false;
    }

    public override void End() => _candle?.End();
}
