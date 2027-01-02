using EFT;
using EFT.Interactive;
using RandomEncounters.Pure;
using UnityEngine;
using UnityEngine.AI;
using static RandomEncounters.World.Geometry;
using Numerics = System.Numerics;

namespace RandomEncounters.World;

public sealed record Spot(Vector3 Position, SpotKind Kind, float Route, LootableContainer? Safe = null);

// Every map ships cover points for its bots, all on the navmesh, so places are found without authored coordinates.
public sealed class Survey
{
    private const int Samples = 500;
    private const int SamplesPerFrame = 8;
    private const int PointsPerFrame = 1500;
    private const int LootPerFrame = 200;
    private const int NestSamplesPerFrame = 25;
    private const float HighestNest = 25f;
    private const float RouteStep = 10f;
    private const float SameCorner = 6f;
    private const float Shrub = 1f;
    private const float ExitShare = 0.3f;

    private static readonly HashSet<string> Safes = new()
    {
        "578f8782245977354405a1e3", "64d11702dd0cd96ab82c3280", "66acff0a1d8e1083b303f5af", "6a6a4c751cac0620b20ad5fb", // safes
        "578f879c24597735401e6bc6", "5ad74cf586f774391278f6f0", "64d116f41a9c6143a956127d", "6ab0ec1bf193bffd360d9d10", // registers
    };

    private readonly List<Vector3> _points = new();
    private readonly List<Spot> _spots = new();
    private readonly List<Numerics.Vector3> _route = new();
    private readonly List<Numerics.Vector3> _reached = new();
    private readonly List<Vector3> _taken = new();
    private readonly List<Vector3> _exits = new();
    private readonly List<ExfiltrationPoint> _waysOut = new();
    private readonly System.Random _random;
    private readonly Vector3 _foothold;

    private Survey(System.Random random, MapRules rules, Vector3 start)
    {
        _random = random;
        Rules = rules;
        Start = start;
        _foothold = Foothold(start);
    }

    public MapRules Rules { get; }
    public Vector3 Start { get; }
    public IReadOnlyList<Vector3> Taken => _taken;

    // Only those the player may use.
    public IReadOnlyList<ExfiltrationPoint> WaysOut => _waysOut;

    // EFT starts the countdown anywhere inside the box of an exit, and some are more than a hundred metres long.
    public bool AtAnExit(Vector3 position, float margin) => _waysOut.Exists(exit => exit != null && DistanceToBox(exit, position) < margin);

    private static float DistanceToBox(ExfiltrationPoint exit, Vector3 position)
    {
        if (!exit.TryGetComponent<BoxCollider>(out var box)) return Vector3.Distance(exit.transform.position, position);
        var inside = box.transform.InverseTransformPoint(position) - box.center;
        var half = box.size * 0.5f;
        var nearest = new Vector3(Mathf.Clamp(inside.x, -half.x, half.x), Mathf.Clamp(inside.y, -half.y, half.y), Mathf.Clamp(inside.z, -half.z, half.z));
        return Vector3.Distance(box.transform.TransformPoint(nearest + box.center), position);
    }

    public int Count(SpotKind kind) => _spots.FindAll(spot => spot.Kind == kind).Count;

    public static async Task<Survey> ScanAsync(GameWorld world, Player player, string? entryPoint, AICoversData covers, MapRules rules, System.Random random,
        CancellationToken token, float reach = float.MaxValue)
    {
        var survey = new Survey(random, rules, player.Position);
        await survey.PlotRouteAsync(world, player.Side, entryPoint, token);
        survey.FindExits(world);

        var points = covers.Points;
        for (var i = 0; i < points.Count; i++)
        {
            survey._points.Add(points[i].Position);
            if (i % PointsPerFrame == PointsPerFrame - 1) await Frame.NextAsync(token);
        }

        var near = survey._points.FindAll(point => Vector3.Distance(point, survey.Start) < reach);
        var clearance = new float[8];
        for (var i = 0; i < Samples && near.Count > 0; i++)
        {
            survey.Measure(near[random.Next(near.Count)], clearance);
            if (i % SamplesPerFrame == SamplesPerFrame - 1) await Frame.NextAsync(token);
        }
        await survey.FindSafesAsync(world, reach, token);
        await survey.DropUnreachableAsync(token);
        return survey;
    }

    // The players have moved since the survey, so the distance is checked again.
    public Spot? Choose(Players players, bool nearest, params SpotKind[] kinds)
    {
        var candidates = _spots.FindAll(spot => Array.IndexOf(kinds, spot.Kind) >= 0 && players.DistanceTo(spot.Position) > Rules.FromStart &&
            _taken.TrueForAll(other => Vector3.Distance(other, spot.Position) > Rules.Spacing));
        if (candidates.Count == 0) return null;
        return nearest
            ? candidates.MinBy(spot => Vector3.Distance(spot.Position, Start))
            : candidates[SpotChoice.Pick(candidates.ConvertAll(spot => spot.Route), _random.NextDouble())];
    }

    // Not from the start: spawn areas can be cut off on the navmesh, and long paths come back incomplete.
    public List<Numerics.Vector3>? Approach(Vector3 position)
    {
        var target = ToPure(position);
        var nearest = _reached.MinBy(point => Numerics.Vector3.DistanceSquared(point, target));
        return Path(ToUnity(nearest), position) ?? Path(_foothold, position);
    }

    public void Take(Vector3 position) => _taken.Add(position);

    // What does not fit here does not fit a step further either.
    public void Reject(Spot spot) => _spots.RemoveAll(other => Vector3.Distance(other.Position, spot.Position) < SameCorner);

    public List<Vector3> Around(Vector3 centre, float min, float max, float maxHeight = 3f)
    {
        var found = _points.FindAll(point =>
        {
            var offset = point - centre;
            return Math.Abs(offset.y) < maxHeight && offset.sqrMagnitude > min * min && offset.sqrMagnitude < max * max;
        });
        for (var i = found.Count - 1; i > 0; i--)
        {
            var other = _random.Next(i + 1);
            (found[i], found[other]) = (found[other], found[i]);
        }
        return found;
    }

    public async Task<Nest?> NestAsync(Vector3 target, CancellationToken token)
    {
        Nest? best = null;
        var highest = 0f;
        var tried = 0;
        foreach (var point in Around(target, Rules.SniperMin, Rules.SniperMax, HighestNest))
        {
            if (++tried % NestSamplesPerFrame == 0) await Frame.NextAsync(token);
            var score = Vector3.Distance(point, target) + Math.Max(0f, point.y - target.y) * 8f;
            if (score <= highest) continue;
            if (Nest.Behind(Floor(point), target + Vector3.up) is { } nest && Overlooks(nest.Eyes, target + Vector3.up)) (best, highest) = (nest, score);
        }
        return best;
    }

    // Whoever comes for the bait stands beside it, not on it.
    private static bool Overlooks(Vector3 eyes, Vector3 target)
    {
        const float Beside = 2f;
        const int Enough = 3;
        if (!SeesThroughLeaves(eyes, target)) return false;
        var seen = 0;
        for (var side = 0; side < 4; side++)
        {
            var beside = target + Heading(90f * side) * Beside;
            if (!Sees(eyes, beside)) return false;
            if (SeesThroughLeaves(eyes, beside)) seen++;
        }
        return seen >= Enough;
    }

    // Players also spawn at the edge of a map, where bots never go and the navmesh is tens of metres away.
    private static Vector3 Foothold(Vector3 start)
    {
        foreach (var reach in new[] { 2f, 10f, 40f, 100f })
            if (NavMesh.SamplePosition(start, out var hit, reach, NavMesh.AllAreas)) return hit.position;
        return start;
    }

    private async Task PlotRouteAsync(GameWorld world, EPlayerSide side, string? entryPoint, CancellationToken token)
    {
        _route.Add(ToPure(_foothold));
        var exits = world.ExfiltrationController;
        if (exits == null) return;
        if (side == EPlayerSide.Savage)
        {
            foreach (var exit in exits.ScavExfiltrationPoints) if (exit != null) _waysOut.Add(exit);
        }
        else
        {
            foreach (var exit in exits.EligiblePoints(entryPoint?.ToLowerInvariant())) if (exit != null) _waysOut.Add(exit);
        }
        foreach (var exit in _waysOut)
        {
            if (Path(_foothold, exit.transform.position, true) is { } path) _route.AddRange(Polyline.Walk(path, () => RouteStep));
            await Frame.NextAsync(token);
        }
    }

    // Paths across half a map come back incomplete, so every place reached becomes a start for those behind it.
    private async Task DropUnreachableAsync(CancellationToken token)
    {
        const int Rounds = 3;
        _reached.AddRange(_route);
        var left = _spots.OrderBy(spot => Vector3.Distance(spot.Position, Start)).ToList();
        _spots.Clear();
        for (var round = 0; round < Rounds; round++)
        {
            var missed = new List<Spot>();
            foreach (var spot in left)
            {
                if (Approach(spot.Position) == null) missed.Add(spot);
                else
                {
                    _spots.Add(spot);
                    _reached.Add(ToPure(spot.Position));
                }
                await Frame.NextAsync(token);
            }
            if (missed.Count == left.Count) return;
            left = missed;
        }
    }

    private void FindExits(GameWorld world)
    {
        foreach (var scene in LocationScene.LoadedScenes)
            if (scene.TransitPoints != null)
                foreach (var transit in scene.TransitPoints) if (transit != null) _exits.Add(transit.transform.position);
        var exits = world.ExfiltrationController;
        if (exits == null) return;
        foreach (var exit in exits.ExfiltrationPoints) if (exit != null) _exits.Add(exit.transform.position);
        foreach (var exit in exits.ScavExfiltrationPoints) if (exit != null) _exits.Add(exit.transform.position);
    }

    private async Task FindSafesAsync(GameWorld world, float reach, CancellationToken token)
    {
        var loot = world.LootList;
        for (var i = 0; i < loot.Count; i++)
        {
            if (i % LootPerFrame == LootPerFrame - 1) await Frame.NextAsync(token);
            var safe = loot[i]?.TryCast<LootableContainer>();
            if (safe == null || !Safes.Contains(safe.Template) || safe.DoorState != EDoorState.Shut) continue;
            var position = safe.transform.position;
            var distance = Vector3.Distance(position, Start);
            if (distance < Rules.FromStart || distance > reach) continue;
            if (!NavMesh.SamplePosition(position, out var front, 1.6f, NavMesh.AllAreas)) continue;
            _spots.Add(new Spot(front.position, SpotKind.Safe, Polyline.Distance(_route, ToPure(front.position)), safe));
        }
    }

    private void Measure(Vector3 position, float[] clearance)
    {
        if (Vector3.Distance(position, Start) < Rules.FromStart || Overgrown(position, Shrub)) return;
        if (_exits.Exists(exit => Vector3.Distance(exit, position) < Rules.Spacing * ExitShare)) return;
        var eye = position + Chest;
        for (var i = 0; i < clearance.Length; i++)
            clearance[i] = Free(eye, Heading(360f / clearance.Length * i));
        var kind = SpotShape.Classify(Free(eye, Vector3.up) + Chest.y, clearance);
        _spots.Add(new Spot(position, kind, Polyline.Distance(_route, ToPure(position))));
    }

    private static float Free(Vector3 from, Vector3 direction) =>
        Hit(from, direction, SpotShape.RayLength, out var hit) ? hit.distance : SpotShape.RayLength;
}
