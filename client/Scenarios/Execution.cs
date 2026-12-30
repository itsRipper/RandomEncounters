using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public static class Execution
{
    public const float FromWall = 0.65f;
    private const float Gap = 1.1f;
    private const float ShooterDistance = 2.4f;
    private const float LyingFromWall = 1.3f;
    private const float SpareWall = 0.8f;
    private const float LevelWithin = 0.3f;
    private const int FellForwardChance = 50;

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var (wall, places) = Row(spot, stage.Random.Next(2, 5));
        var victims = stage.Pick(stage.AnyPmc, Role.Ruaf, stage.Locals);
        var overlooked = stage.Random.Next(places.Count);
        var fromWall = Geometry.Yaw(wall.Normal);
        var dressing = new Dressing();
        for (var i = 0; i < places.Count; i++)
        {
            var stood = places[i];
            var lying = Geometry.Floor(stood + wall.Normal * (LyingFromWall - FromWall));
            var fell = stage.Chance(FellForwardChance) && Geometry.CanLie(lying);
            var place = fell ? lying : stood - wall.Normal * (FromWall - Cast.SlumpedFromWall);
            var victim = await stage.Cast.PlaceBodyAsync(victims, place, fell ? Fall.Front : Fall.Slumped, fromWall + stage.Random.Next(-15, 16), disarmed: true,
                carries: i == overlooked ? Loot.Valuable(stage.Random) : null);
            dressing.Bloody(victim);
            await stage.Props.CasingsAsync(ItemId.Ammo545Ps, 2, stood + wall.Normal * ShooterDistance, radius: 0.7f);
            dressing.Add(place, () =>
            {
                stage.Marks.Spatter(stood + Vector3.up, -wall.Normal, drops: 4);
                stage.Marks.BulletMarks(stood + Vector3.up * 1.1f, -wall.Normal, spread: 0.2f, count: 2);
                stage.Marks.Pool(place, drops: 4, radius: 0.4f);
            });
        }
        return new Aftermath(stage, dressing);
    }

    public static (Wall Wall, List<Vector3> Places) Row(Spot spot, int count)
    {
        if (Geometry.FindWall(spot.Position, Gap * (count - 1) + SpareWall) is not { } wall) throw new StagingException("no wall to stand them against");
        var places = new List<Vector3>();
        for (var i = 0; i < count; i++)
        {
            var place = wall.Foot + wall.Normal * FromWall + wall.Along * ((i - (count - 1) / 2f) * Gap);
            if (Geometry.Ground(place, out var ground) && Math.Abs(ground.point.y - wall.Foot.y) < LevelWithin &&
                !Railed(ground.point, wall.Normal)) places.Add(ground.point);
        }
        if (places.Count < 2) throw new StagingException("no floor along the wall");
        return (wall, places);
    }

    // A body that falls onto a railing in front of the wall stays hanging in it.
    private static bool Railed(Vector3 place, Vector3 normal)
    {
        const float Before = 0.5f;
        const float ShortOfWall = 0.2f;
        foreach (var height in new[] { 0.3f, 0.6f, 0.9f })
            if (Geometry.Hit(place + normal * Before + Vector3.up * height, -normal, Before + FromWall - ShortOfWall, out _)) return true;
        return false;
    }
}
