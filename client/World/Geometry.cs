using RandomEncounters.Framework;
using UnityEngine;
using UnityEngine.AI;
using Numerics = System.Numerics;

namespace RandomEncounters.World;

public readonly record struct Wall(Vector3 Foot, Vector3 Normal, Vector3 Along);

public static class Geometry
{
    public static readonly Vector3 Chest = new(0f, 1.2f, 0f);
    public static readonly Vector3 EyeLevel = new(0f, 1.4f, 0f);
    private static readonly int Solid = LayerMask.GetMask("Terrain", "HighPolyCollider", "LowPolyCollider");
    private static readonly int Bulletproof = LayerMask.GetMask("Terrain", "HighPolyCollider");

    public static Vector3 Heading(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;

    public static float Yaw(Vector3 direction) => Quaternion.LookRotation(direction).eulerAngles.y;

    public static Vector3 Scatter(System.Random random, float radius) =>
        new((random.NextSingle() * 2f - 1f) * radius, 0f, (random.NextSingle() * 2f - 1f) * radius);

    public static Vector3 InsideSphere(System.Random random)
    {
        while (true)
        {
            var point = new Vector3(random.NextSingle() * 2f - 1f, random.NextSingle() * 2f - 1f, random.NextSingle() * 2f - 1f);
            if (point.sqrMagnitude <= 1f) return point;
        }
    }

    public static Wall? FindWall(Vector3 centre, float width)
    {
        foreach (var wall in Walls(centre, width)) return wall;
        return null;
    }

    public static IEnumerable<Wall> Walls(Vector3 centre, float width)
    {
        const float ProbeDistance = 1.2f;
        const float FootDistance = 0.7f;
        for (var angle = 0f; angle < 360f; angle += 22.5f)
        {
            var direction = Heading(angle);
            if (!Hit(centre + Chest, direction, 6f, out var middle) || Math.Abs(middle.normal.y) > 0.1f) continue;
            var along = Vector3.Cross(Vector3.up, middle.normal).normalized;
            var straight = true;
            foreach (var side in new[] { -width / 2f, width / 2f })
                straight &= Hit(middle.point + middle.normal * ProbeDistance + along * side, -middle.normal, ProbeDistance + 0.4f, out var edge) &&
                    Math.Abs(edge.distance - ProbeDistance) < 0.25f;
            if (straight && Ground(middle.point + middle.normal * FootDistance - Chest, out var foot) && Math.Abs(foot.point.y - centre.y) < 0.5f)
                yield return new Wall(foot.point - middle.normal * FootDistance, middle.normal, along);
        }
    }

    public static bool Hit(Vector3 from, Vector3 direction, float length, out RaycastHit hit) =>
        Physics.Raycast(from, direction, out hit, length, Solid, QueryTriggerInteraction.Ignore);

    // LowPolyCollider is only for movement: there a railing is one closed box that bullets and eyes pass through.
    public static bool StopsBullets(Vector3 from, Vector3 direction, float length) =>
        Physics.Raycast(from, direction, length, Bulletproof, QueryTriggerInteraction.Ignore);

    public static List<Vector3> Circle(Vector3 centre, float radius, int count, float firstAngle)
    {
        var places = new List<Vector3>();
        for (var i = 0; i < count; i++)
            if (Beside(centre, Heading(firstAngle + 360f / count * i) * radius) is { } place &&
                places.TrueForAll(other => Vector3.Distance(other, place) > 0.8f)) places.Add(place);
        return places;
    }

    public static bool Clear(Vector3 from, Vector3 to)
    {
        const float HalfWidth = 0.25f;
        const float OffFloor = 0.1f;
        var length = to - from;
        var size = new Vector3(HalfWidth, HalfWidth, length.magnitude / 2f + HalfWidth);
        return Free((from + to) / 2f + Vector3.up * (HalfWidth + OffFloor), size, Quaternion.LookRotation(length));
    }

    public static bool Free(Vector3 centre, Vector3 halfSize, Quaternion turn) => !Physics.CheckBox(centre, halfSize, turn, Solid, QueryTriggerInteraction.Ignore);

    public static bool CanLie(Vector3 place) => LyingYaw(place, 0f) != null;

    public static float? LyingYaw(Vector3 place, float wanted)
    {
        const float HalfBody = 0.95f;
        const float Step = 20f;
        place = Floor(place);
        for (var turn = 0f; turn <= 180f; turn += Step)
            foreach (var yaw in new[] { wanted + turn, wanted - turn })
            {
                var half = Heading(yaw) * HalfBody;
                if (Level(place, place + half) && Level(place, place - half) && Clear(place - half, place + half)) return yaw;
            }
        return null;
    }

    // From both ends of the body, since a single point may be a stone or a railway sleeper.
    public static Vector3 LyingNormal(Vector3 place, float yaw)
    {
        const float HalfBody = 0.7f;
        var half = Heading(yaw) * HalfBody;
        return Ground(place + half, out var head) && Ground(place - half, out var feet)
            ? Vector3.Cross(head.point - feet.point, Heading(yaw + 90f)).normalized
            : Vector3.up;
    }

    private static bool Level(Vector3 place, Vector3 end, float slope = 0.2f) => Ground(end, out var hit) && Math.Abs(hit.point.y - place.y) < slope;

    public static bool Sees(Vector3 from, Vector3 to) => !Physics.Linecast(from, to, Solid, QueryTriggerInteraction.Ignore);

    public static bool SeesThroughLeaves(Vector3 from, Vector3 to) =>
        Sees(from, to) && !Physics.Linecast(from, to, LayersMaskController.Foliage, QueryTriggerInteraction.Collide);

    public static bool CanShootKneeling(Vector3 shooter, Vector3 kneeling)
    {
        const float KneelingChest = 0.55f;
        return SeesThroughLeaves(Floor(shooter) + EyeLevel, Floor(kneeling) + Vector3.up * KneelingChest);
    }

    public static bool Overgrown(Vector3 place, float radius) =>
        Physics.CheckSphere(place + Vector3.up * radius, radius, LayersMaskController.Foliage, QueryTriggerInteraction.Collide);

    // Outdoors the navmesh can lie half a metre above or below the ground that is seen and collided with.
    public static Vector3 Floor(Vector3 place)
    {
        const float Step = 0.3f;
        const float Furthest = 0.9f;
        if (Hit(place + Vector3.up * Step, Vector3.down, Step * 2f, out var hit)) return hit.point;
        return Ground(place, out hit) && Math.Abs(hit.point.y - place.y) < Furthest ? hit.point : place;
    }

    // Cover points stand next to something by nature, so scenes that need room look for it nearby.
    public static Vector3? Clearing(Vector3 near, float room)
    {
        const float Reach = 16f;
        const float Step = 4f;
        const int Directions = 10;
        const float KneeHeight = 0.5f;
        const float Shrub = 1.5f;
        Vector3? best = null;
        var widest = room;
        for (var distance = 0f; distance <= Reach; distance += Step)
            for (var i = 0; i < (distance == 0f ? 1 : Directions); i++)
            {
                if (!NavMesh.SamplePosition(near + Heading(360f / Directions * i) * distance, out var hit, 1.5f, NavMesh.AllAreas)) continue;
                var place = Floor(hit.position);
                if (Overgrown(place, Shrub)) continue;
                var clear = room * 2f;
                for (var side = 0; side < 8 && clear > widest; side++)
                {
                    var way = Heading(45f * side);
                    if (Hit(place + Vector3.up * KneeHeight, way, clear, out var obstacle)) clear = obstacle.distance;
                    if (!Level(place, place + way * room, KneeHeight)) clear = 0f;
                }
                if (clear > widest && Path(near, place) != null) (best, widest) = (place, clear);
            }
        return best;
    }

    public static bool Ground(Vector3 near, out RaycastHit hit) =>
        Physics.Raycast(near + Chest, Vector3.down, out hit, 3f, Solid, QueryTriggerInteraction.Ignore);

    public static Vector3? Beside(Vector3 centre, Vector3 offset)
    {
        if (!NavMesh.SamplePosition(centre + offset, out var hit, 0.6f, NavMesh.AllAreas)) return null;
        return Math.Abs(hit.position.y - centre.y) < 0.7f && Sees(centre + Chest, hit.position + Chest) ? hit.position : null;
    }

    public static List<Numerics.Vector3>? Path(Vector3 from, Vector3 to, bool partial = false)
    {
        const float PathSnap = 2f;
        var path = new NavMeshPath();
        if (!NavMesh.SamplePosition(from, out var start, PathSnap, NavMesh.AllAreas) || !NavMesh.SamplePosition(to, out var end, PathSnap, NavMesh.AllAreas) ||
            !NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path) ||
            (path.status != NavMeshPathStatus.PathComplete && !partial)) return null;
        var corners = new List<Numerics.Vector3>();
        foreach (var corner in path.corners) corners.Add(ToPure(corner));
        return corners;
    }

    public static Numerics.Vector3 ToPure(Vector3 v) => new(v.x, v.y, v.z);
    public static Vector3 ToUnity(Numerics.Vector3 v) => new(v.X, v.Y, v.Z);
}
