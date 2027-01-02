using EFT;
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
    private float _unwatched;

    private PlayingDead(Stage stage, Party faker, Vector3 centre)
    {
        _stage = stage;
        _faker = faker;
        _centre = centre;
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var places = new List<Vector3>();
        foreach (var place in Geometry.Circle(spot.Position, BodySpread, 8, stage.Random.Next(360)))
            if (places.Count < 4 && places.TrueForAll(other => Vector3.Distance(other, place) > BodyLength) && Geometry.CanLie(place)) places.Add(place);
        if (places.Count < 3) throw new StagingException("no room for the bodies");
        if (places.Count == 4 && stage.Chance(50)) places.RemoveAt(3);
        var side = stage.Chance(50) ? Role.Scav : stage.AnyPmc;
        foreach (var place in places) stage.Marks.Pool(place, drops: 5, radius: 0.5f);

        for (var i = 1; i < places.Count; i++) await stage.Cast.PlaceBodyAsync(side, places[i], stage.Pick(Fall.Front, Fall.Back));
        await stage.Props.CasingsAsync(ItemId.Ammo545Ps, stage.Random.Next(8, 15), spot.Position, radius: 2.2f);
        var outward = places[0] + (places[0] - spot.Position).normalized * 3f;
        var faker = await stage.Cast.SpawnAsync(side, places[0], new Part(outward)
        {
            Lying = true, Still = true, Unarmed = true, Clip = stage.Pick(BodyClip.OnBack, BodyClip.OnFront, BodyClip.Sprawled),
        });
        stage.Marks.Bloody(faker.Lead);
        return new PlayingDead(stage, faker, spot.Position);
    }

    public override bool Tick()
    {
        _faker.Tick();
        if (!_faker.Alive) return false;
        var player = _stage.NearestTo(_faker);
        var distance = _faker.DistanceTo(player.Position);
        var turnedAway = distance < WatchesFrom && _stage.Players.Find(Watching) == null;
        _unwatched = turnedAway ? _unwatched + Time.deltaTime : 0f;
        if (!_faker.Disturbed && _unwatched < TurnedAwayFor && _stage.Players.Find(Looting) == null && distance > TooClose) return true;
        Confront(_faker, player, distance);
        return false;
    }

    private bool Watching(Player player) =>
        _faker.DistanceTo(player.Position) < WatchesFrom && Vector3.Angle(player.LookDirection, _faker.Lead.Position - Stage.EyesOf(player)) <= TurnedAwayAngle;

    private bool Looting(Player player) => player.IsInventoryOpened && Vector3.Distance(player.Position, _centre) < LootingRange;
}
