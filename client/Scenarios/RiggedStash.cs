using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public static class RiggedStash
{
    private const int MostWires = 4;
    private const int FewestWires = 2;
    private const float WallReach = 6f;
    private const float WireSpacing = 1.2f;
    private const float WireRing = 1.6f;

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var stash = Furnishings.AlongWall(spot.Position, WallReach).FirstOrDefault()?.Surface ?? spot.Position;
        var wires = new List<(Vector3 From, Vector3 To)>();
        void Try(Vector3 centre, Vector3 approach)
        {
            if (wires.Count < MostWires && Props.FindWire(centre, approach) is { } wire &&
                wires.TrueForAll(other => Vector3.Distance((other.From + other.To) / 2f, centre) > WireSpacing)) wires.Add(wire);
        }
        if (stage.Survey.Approach(stash) is { Count: > 1 } path)
        {
            var entrance = Geometry.ToUnity(path[^2]);
            var way = stash - entrance;
            foreach (var before in new[] { 1.4f, 3f, 5f })
                if (before < way.magnitude) Try(stash - way.normalized * before, way.normalized);
        }
        var first = stage.Random.Next(360);
        for (var i = 0; i < 6; i++)
        {
            var outward = Geometry.Heading(first + i * 60f);
            if (Geometry.Beside(stash, outward * WireRing) is { } place) Try(place, outward);
        }
        if (wires.Count < FewestWires) throw new StagingException("nowhere to hang tripwires");

        await stage.Props.LayOutAsync(Loot.Stash(stage.Random), stash, radius: 0.5f);
        // Last, so nothing that is still falling can set one off.
        foreach (var wire in wires) await stage.Props.RigAsync(ItemId.F1Grenade, wire);
        return new Aftermath(stage, new Dressing());
    }
}
