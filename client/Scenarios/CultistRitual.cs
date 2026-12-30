using EFT;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class CultistRitual : Encounter
{
    private const float Patience = 8f;
    private const int CircleMarks = 28;
    private const float CircleRadius = 1.5f;
    private const float KneelingRadius = 2.3f;
    private static readonly Color FireLight = new(1f, 0.32f, 0.08f);

    private readonly Stage _stage;
    private readonly Party _circle;
    private readonly Party _priest;
    private readonly Vector3 _place;
    private readonly Standoff _standoff;
    private readonly Dressing _dressing;
    private readonly Glow _fire;

    private CultistRitual(Stage stage, Party circle, Party priest, Vector3 place, Dressing dressing)
    {
        _stage = stage;
        _circle = circle;
        _priest = priest;
        _place = place;
        _dressing = dressing;
        _standoff = new Standoff(stage, place, warnAt: 10f, fightAt: 10f, circle, priest);
        circle.Befriend(priest);
        priest.Befriend(circle);
        _fire = new Glow(stage.World.transform, place + Vector3.up * 0.5f, FireLight, range: 7f, strength: 1.5f);
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var places = Geometry.Circle(spot.Position, KneelingRadius, 5, stage.Random.Next(360));
        if (places.Count < 4 || !Geometry.CanLie(spot.Position)) throw new StagingException("no room for a circle");
        var victim = await stage.Cast.PlaceBodyAsync(stage.AnyPmc, spot.Position, Fall.Back, disarmed: true);
        await stage.Props.DropAsync(Props.Create(ItemId.CultistKnife), spot.Position + Vector3.forward * 0.6f);
        await stage.Props.LayOutAsync(Loot.RitualVessels().Append(Loot.Valuable(stage.Random)).Append(Loot.Valuable(stage.Random)), spot.Position, radius: 1.1f);

        var offering = spot.Position + Vector3.up * 0.1f;
        var priest = await stage.Cast.SpawnAsync(Role.Priest, places[0], new Part(offering) { Still = true });
        places.RemoveAt(0);
        var circle = await stage.Cast.SpawnAsync(Role.Cultist, places,
            _ => new Part(offering) { Pose = 0f, Unarmed = true, Relaxed = true, Still = true, Clip = BodyClip.Kneeling });
        var dressing = new Dressing().Bloody(victim).Add(spot.Position, () => stage.Marks.Pool(spot.Position, drops: 6, radius: 0.5f));
        for (var i = 0; i < CircleMarks; i++)
        {
            var mark = spot.Position + Geometry.Heading(360f / CircleMarks * i) * CircleRadius;
            dressing.Add(mark, () => stage.Marks.Pool(mark, drops: 1, radius: 0.04f));
        }
        return new CultistRitual(stage, circle, priest, spot.Position, dressing);
    }

    public override void End() => _fire.Off();

    public override bool Tick()
    {
        _circle.Tick();
        _priest.Tick();
        _dressing.Tick(_stage.Player.Position);
        _fire.Tick();
        var distance = _stage.DistanceTo(_place);
        if (!_standoff.Tick() && !_circle.Disturbed && !_priest.Disturbed) return true;
        if (distance > FightRange)
        {
            _circle.Release();
            _priest.Release();
            return false;
        }
        // Left to themselves, cultists slip away as soon as they are seen.
        _circle.StandAndFight(_stage.Player, Patience);
        _priest.StandAndFight(_stage.Player, Patience);
        return false;
    }
}
