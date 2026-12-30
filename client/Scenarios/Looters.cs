using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class Looters : Encounter
{
    private const float HeardAt = 45f;
    private const float BodyDistance = 1.3f;

    private readonly Stage _stage;
    private readonly Party _party;
    private readonly Vector3 _place;
    private readonly Standoff _standoff;
    private readonly Dressing _dressing;
    private readonly Conversation _talk;

    private Looters(Stage stage, Party party, Vector3 place, Dressing dressing)
    {
        _stage = stage;
        _party = party;
        _place = place;
        _dressing = dressing;
        _standoff = new Standoff(stage, place, warnAt: 16f, fightAt: 6f, party);
        _talk = new Conversation(stage, HeardAt, shortestPause: 5f, longestPause: 12f, new Voice(party, Share: 1,
            new[] { EPhraseTrigger.LootBody, EPhraseTrigger.LootNothing, EPhraseTrigger.LootMoney, EPhraseTrigger.Negative, EPhraseTrigger.BadWork },
            EInteraction.NoGesture, EInteraction.ThereGesture, EInteraction.OkGesture));
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var places = Geometry.Circle(spot.Position, BodyDistance, stage.Random.Next(3, 5), stage.Random.Next(360));
        if (places.Count < 2 || !Geometry.CanLie(spot.Position)) throw new StagingException("no room around the body");
        if (places.Count > 3) places.RemoveAt(3);
        var victim = await stage.Cast.PlaceBodyAsync(stage.AnyPmc, spot.Position, stage.Pick(Fall.Back, Fall.Front), carries: Loot.Valuable(stage.Random));
        var body = spot.Position + Vector3.up * 0.2f;
        var party = await stage.Cast.SpawnAsync(stage.Locals, places, i => i switch
        {
            0 => new Part(body) { Pose = 0f, Rummaging = true, Still = true },
            1 => new Part(body) { Pose = 0f, Relaxed = true },
            _ => new Part(places[i] + (places[i] - spot.Position).normalized * 6f + Geometry.EyeLevel) { Relaxed = true },
        });
        await stage.Props.LayOutAsync(Loot.PocketContents(stage.Random), spot.Position, radius: 0.9f);
        return new Looters(stage, party, spot.Position, new Dressing().Bloody(victim).Add(spot.Position, () => stage.Marks.Pool(spot.Position, drops: 7, radius: 0.5f)));
    }

    public override bool Tick()
    {
        _party.Tick();
        _dressing.Tick(_stage.Player.Position);
        var distance = _stage.DistanceTo(_place);
        if (!_standoff.Warned) _talk.Tick(distance);
        if (!_standoff.Tick() && !_party.Disturbed) return true;
        Confront(_party, _stage.Player, distance);
        return false;
    }
}
