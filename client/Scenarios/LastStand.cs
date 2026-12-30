using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public static class LastStand
{
    private const float WallWidth = 1.2f;
    private const float LegsReach = 1.2f;
    private const float NearestAttacker = 2.6f;
    private const float AttackerSpread = 1.4f;
    private const float FromDefender = 2.2f;
    private const float BodyGap = 1.6f;
    // Where the attackers came from, seen from the wall.
    private static readonly float[] Angles = { -50f, -15f, 20f, 55f };

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var (wall, seat, attackers) = Arrange(stage, spot);
        var dressing = new Dressing().Add(seat, () =>
        {
            stage.Marks.Pool(seat, drops: 5, radius: 0.35f);
            stage.Marks.Spatter(seat + Vector3.up * 0.8f, -wall.Normal, drops: 5);
            stage.Marks.BulletMarks(seat + wall.Normal * 2f + Geometry.Chest, -wall.Normal, spread: 0.3f, count: 8);
        });
        var defender = await stage.Cast.PlaceBodyAsync(Role.BlackDivision, seat, Fall.Slumped, Geometry.Yaw(wall.Normal));
        dressing.Bloody(defender);
        await stage.Props.CasingsAsync(ItemId.Ammo545Ps, stage.Random.Next(9, 16), seat + wall.Normal * 0.6f, radius: 0.9f);

        var pmc = stage.AnyPmc;
        foreach (var place in attackers)
        {
            var shot = (place - seat).normalized;
            var attacker = await stage.Cast.PlaceBodyAsync(pmc, place, stage.Pick(Fall.Back, Fall.Front), Geometry.Yaw(-shot));
            dressing.Bloody(attacker);
            await stage.Props.CasingsAsync(ItemId.Ammo545Ps, stage.Random.Next(4, 10), place, radius: 0.8f);
            dressing.Add(place, () =>
            {
                stage.Marks.Pool(place, drops: 4, radius: 0.5f);
                stage.Marks.Spatter(place + Geometry.Chest, shot, drops: 3);
                stage.Marks.BulletMarks(seat + Vector3.up * 0.7f, shot + Vector3.up * 0.15f, spread: 0.2f, count: 5);
            });
        }
        return new Aftermath(stage, dressing);
    }

    private static (Wall Wall, Vector3 Seat, List<Vector3> Attackers) Arrange(Stage stage, Spot spot)
    {
        var most = stage.Random.Next(1, 3);
        foreach (var wall in Geometry.Walls(spot.Position, WallWidth))
        {
            var seat = wall.Foot + wall.Normal * Cast.SlumpedFromWall;
            if (!Geometry.Clear(seat, wall.Foot + wall.Normal * LegsReach)) continue;
            var attackers = new List<Vector3>();
            var first = stage.Random.Next(Angles.Length);
            for (var i = 0; i < Angles.Length && attackers.Count < most; i++)
            {
                var direction = Quaternion.Euler(0f, Angles[(first + i) % Angles.Length], 0f) * wall.Normal;
                if (Geometry.Beside(seat, direction * (NearestAttacker + stage.Random.NextSingle() * AttackerSpread)) is { } place &&
                    Vector3.Distance(place, seat) > FromDefender &&
                    attackers.TrueForAll(other => Vector3.Distance(other, place) > BodyGap) && Geometry.CanLie(place)) attackers.Add(place);
            }
            if (attackers.Count > 0) return (wall, seat, attackers);
        }
        throw new StagingException("no wall with room in front of it");
    }
}
