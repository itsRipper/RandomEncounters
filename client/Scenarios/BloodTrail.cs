using EFT;
using RandomEncounters.Pure;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class BloodTrail : Encounter
{
    // In percent. What is left is a body without a surprise.
    private const int SurvivorChance = 35;
    private const int TripwireChance = 30;
    private const float ShortestTrail = 15f;
    private const float LongestTrail = 55f;
    private const float FoundAt = 6f;
    private const float HeardAt = 25f;
    private const float WallReach = 3f;
    private const float ShortestStep = 0.8f;
    private const float StepSpread = 0.9f;
    // How far in front of the body, the best place first.
    private static readonly float[] WireDistances = { 1.5f, 2.2f, 1.1f, 3f };

    private readonly Stage _stage;
    private readonly Dressing _dressing;
    private readonly Party? _survivor;
    private float _nextGroan;
    private bool _released;

    private BloodTrail(Stage stage, Dressing dressing, Party? survivor)
    {
        _stage = stage;
        _dressing = dressing;
        _survivor = survivor;
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        List<System.Numerics.Vector3>? path = null;
        var end = Vector3.zero;
        foreach (var point in stage.Survey.Around(spot.Position, min: 14f, max: 38f, maxHeight: 8f))
        {
            if (Geometry.Sees(spot.Position + Geometry.EyeLevel, point + Vector3.up * 0.6f) || !Geometry.CanLie(point)) continue;
            path = Geometry.Path(spot.Position, point);
            end = point;
            if (path != null && path.Count > 1 && Polyline.Length(path) is > ShortestTrail and < LongestTrail) break;
            path = null;
        }
        if (path == null) throw new StagingException("nowhere to lead a trail to");

        var approach = (Geometry.ToUnity(path[^1]) - Geometry.ToUnity(path[^2])).normalized;
        var victim = stage.Random.Next(4) switch { 0 => Role.Usec, 1 => Role.Bear, _ => Role.Scav };
        Party? survivor = null;
        var dressing = new Dressing();
        var ending = stage.Random.Next(100);
        if (ending < SurvivorChance)
        {
            var perch = Furnishings.AlongWall(end, WallReach).FirstOrDefault();
            if (perch != null)
            {
                end = perch.Surface;
                path.Add(Geometry.ToPure(end));
            }
            survivor = await stage.Cast.SpawnAsync(victim, perch?.Stand ?? end,
                new Part(end - approach)
                {
                    Pose = 0f, Wounded = true, Unarmed = perch != null, Relaxed = true, Clip = perch == null ? null : BodyClip.AgainstWall, Perch = perch,
                });
            dressing.Bloody(survivor.Lead);
            await stage.Props.LayOutAsync(Loot.FirstAid(), end + approach * -0.7f, radius: 0.4f);
        }
        else
        {
            var body = await stage.Cast.PlaceBodyAsync(victim, end, Fall.Front, Geometry.Yaw(approach));
            dressing.Bloody(body);
            if (ending < SurvivorChance + TripwireChance)
                foreach (var distance in WireDistances)
                    if (Props.FindWire(end - approach * distance, approach) is { } wire)
                    {
                        await stage.Props.RigAsync(ItemId.F1Grenade, wire);
                        break;
                    }
        }
        dressing.Add(spot.Position, () => stage.Marks.Pool(spot.Position, drops: 7, radius: 0.6f))
            .Add(end, () => stage.Marks.Pool(end, drops: 5, radius: 0.4f));
        foreach (var drop in Polyline.Walk(path, () => ShortestStep + stage.Random.NextSingle() * StepSpread))
            dressing.Add(Geometry.ToUnity(drop), () => stage.Marks.Drop(drop));
        return new BloodTrail(stage, dressing, survivor);
    }

    public override bool Tick()
    {
        _survivor?.Tick();
        var player = _stage.Player.Position;
        _dressing.Tick(player);
        if (_survivor == null || _released) return !_dressing.Done;
        var distance = _survivor.DistanceTo(player);
        if (_survivor.Disturbed || (distance < FoundAt && Geometry.Sees(_stage.Eyes, _survivor.Lead.Position + Vector3.up * 0.7f)))
        {
            // Not forced hostile: their own faction decides whether they shoot.
            _survivor.Release();
            _released = true;
            return !_dressing.Done;
        }
        if (distance < HeardAt && Time.time > _nextGroan)
        {
            _nextGroan = _stage.TimeIn(9f, 17f);
            _survivor.Lead.Say(EPhraseTrigger.OnBeingHurt);
        }
        return true;
    }
}
