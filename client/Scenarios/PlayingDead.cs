using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class PlayingDead : Encounter
{
    private const float WatchesFrom = 10f;
    private const float TurnedAwayAngle = 95f;
    private const float TurnedAwayFor = 1.2f;
    private const float LootingRange = 4f;
    private const float TooClose = 1.5f;
    private const float BodySpread = 2.4f;
    private const float BodyLength = 1.9f;

    private readonly Stage _stage;
    private readonly Party _faker;
    private readonly Vector3 _centre;
    private readonly Dressing _dressing;
    private float _unwatched;

    private PlayingDead(Stage stage, Party faker, Vector3 centre, Dressing dressing)
    {
        _stage = stage;
        _faker = faker;
        _centre = centre;
        _dressing = dressing;
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var places = new List<Vector3>();
        foreach (var place in Geometry.Circle(spot.Position, BodySpread, 8, stage.Random.Next(360)))
            if (places.Count < 4 && places.TrueForAll(other => Vector3.Distance(other, place) > BodyLength) && Geometry.CanLie(place)) places.Add(place);
        if (places.Count < 3) throw new StagingException("no room for the bodies");
        if (places.Count == 4 && stage.Chance(50)) places.RemoveAt(3);
        var side = stage.Chance(50) ? Role.Scav : stage.AnyPmc;
        var dressing = new Dressing();
        foreach (var place in places) dressing.Add(place, () => stage.Marks.Pool(place, drops: 5, radius: 0.5f));

        for (var i = 1; i < places.Count; i++)
        {
            var body = await stage.Cast.PlaceBodyAsync(side, places[i], stage.Pick(Fall.Front, Fall.Back));
            dressing.Bloody(body);
        }
        await stage.Props.CasingsAsync(ItemId.Ammo545Ps, stage.Random.Next(8, 15), spot.Position, radius: 2.2f);
        var outward = places[0] + (places[0] - spot.Position).normalized * 3f;
        var faker = await stage.Cast.SpawnAsync(side, places[0], new Part(outward)
        {
            Lying = true, Still = true, Unarmed = true, Clip = stage.Pick(BodyClip.OnBack, BodyClip.OnFront, BodyClip.Sprawled),
        });
        dressing.Bloody(faker.Lead);
        return new PlayingDead(stage, faker, spot.Position, dressing);
    }

    public override bool Tick()
    {
        _faker.Tick();
        var player = _stage.Player;
        _dressing.Tick(player.Position);
        if (!_faker.Alive) return !_dressing.Done;
        var distance = _faker.DistanceTo(player.Position);
        var turnedAway = distance < WatchesFrom && Vector3.Angle(player.LookDirection, _faker.Lead.Position - _stage.Eyes) > TurnedAwayAngle;
        _unwatched = turnedAway ? _unwatched + Time.deltaTime : 0f;
        var looting = player.IsInventoryOpened && _stage.DistanceTo(_centre) < LootingRange;
        if (!_faker.Disturbed && _unwatched < TurnedAwayFor && !looting && distance > TooClose) return true;
        Confront(_faker, player, distance);
        return false;
    }
}
