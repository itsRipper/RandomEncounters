using EFT;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class SniperAlley : Encounter
{
    private const int MostBodies = 4;
    private const float BodyReach = 5f;
    private const float NestReach = 8f;
    private const float SniperPatience = 15f;

    private readonly Stage _stage;
    private readonly Party _sniper;
    private readonly List<Vector3> _bodies;
    private readonly Dressing _dressing;
    private float _shotAt = Stage.Never;

    private SniperAlley(Stage stage, Party sniper, List<Vector3> bodies, Dressing dressing)
    {
        _stage = stage;
        _sniper = sniper;
        _bodies = bodies;
        _dressing = dressing;
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        if (await stage.Survey.NestAsync(spot.Position, stage.Token) is not { } nest) throw new StagingException("nowhere to shoot from");
        var bodies = Line(stage, spot.Position, nest);
        if (bodies.Count < 2) throw new StagingException("no open ground for the bodies");

        var side = stage.Chance(50) ? stage.AnyPmc : Role.Scav;
        var dressing = new Dressing();
        for (var i = 0; i < bodies.Count; i++)
        {
            var place = bodies[i];
            var ahead = i == 0 ? place - bodies[1] : bodies[i - 1] - place;
            var body = await stage.Cast.PlaceBodyAsync(side, place, Fall.Front, Geometry.Yaw(ahead), carries: i == 0 ? Loot.Valuable(stage.Random) : null);
            dressing.Bloody(body);
            var shot = (place - nest.Place).normalized;
            dressing.Add(place, () =>
            {
                stage.Marks.Pool(place, drops: 6, radius: 0.5f);
                stage.Marks.BulletMarks(place + Geometry.Chest, shot, spread: 0.12f, count: 3);
            });
        }
        var sniper = await stage.Cast.SpawnAsync(Role.Sniper, nest.Place, nest.Watching(spot.Position + Vector3.up));
        return new SniperAlley(stage, sniper, bodies, dressing);
    }

    public override bool Tick()
    {
        _sniper.Tick();
        var player = _stage.Player.Position;
        _dressing.Tick(player);
        if (!_sniper.Alive) return !_dressing.Done;
        if (_sniper.Disturbed)
        {
            if (_sniper.Lead.HurtBy(_stage.Player)) _sniper.StandAndFight(_stage.Player, SniperPatience);
            else _sniper.Release();
            return false;
        }
        if (_shotAt == Stage.Never && _bodies.Exists(body => Vector3.Distance(body, player) < BodyReach)) _shotAt = _stage.TimeIn(1f, 3f);
        if (Time.time < _shotAt && _sniper.DistanceTo(player) > NestReach) return true;
        _sniper.StandAndFight(_stage.Player, SniperPatience);
        return false;
    }

    private static List<Vector3> Line(Stage stage, Vector3 start, Nest nest)
    {
        var across = Vector3.Cross(Vector3.up, start - nest.Place).normalized;
        var best = new List<Vector3>();
        if (!Geometry.CanLie(start)) return best;
        foreach (var turn in new[] { 0f, 180f, 30f, -30f, 150f, 210f })
        {
            var step = Quaternion.Euler(0f, turn, 0f) * across;
            var line = new List<Vector3> { start };
            while (line.Count < MostBodies)
            {
                var next = Geometry.Beside(line[^1], step * (3f + stage.Random.NextSingle() * 2f));
                if (next is not { } place || !Geometry.CanLie(place) || !Geometry.Sees(nest.Eyes, place + Vector3.up)) break;
                line.Add(place);
            }
            if (line.Count > best.Count) best = line;
        }
        return best;
    }
}
