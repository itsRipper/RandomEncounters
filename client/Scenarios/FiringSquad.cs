using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class FiringSquad : Encounter
{
    private const float LongestShot = 12f;
    private const float NoticedAt = 60f;
    private const float SquadRange = 80f;
    private const float SquadDistance = 3.4f;
    private const float ShooterGap = 1.6f;

    private readonly Stage _stage;
    private readonly Party _squad;
    private readonly Party _prisoners;
    private readonly Vector3 _place;
    private readonly Standoff _standoff;
    private readonly Conversation _talk;
    private Actor? _condemned;
    private float _nextShot = Stage.Never;
    private float _givesUpAt;
    private bool _over;
    private bool _fighting;

    private FiringSquad(Stage stage, Party squad, Party prisoners, Vector3 place)
    {
        _stage = stage;
        _squad = squad;
        _prisoners = prisoners;
        _place = place;
        _standoff = new Standoff(stage, place, warnAt: 25f, fightAt: 10f, squad);
        squad.Befriend(prisoners);
        prisoners.Befriend(squad);
        prisoners.Befriend(stage.Player);
        _talk = new Conversation(stage, NoticedAt, shortestPause: 5f, longestPause: 11f,
            new Voice(squad, Share: 3, new[] { EPhraseTrigger.HoldPosition, EPhraseTrigger.Silence, EPhraseTrigger.Ready, EPhraseTrigger.Toxic },
                EInteraction.ThereGesture, EInteraction.GetOffGesture, EInteraction.HoldGesture),
            new Voice(prisoners, Share: 1, new[] { EPhraseTrigger.Negative, EPhraseTrigger.DontKnow, EPhraseTrigger.Cooperation }));
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var (wall, row) = Execution.Row(spot, stage.Random.Next(2, 5));
        var middle = wall.Foot + wall.Normal * Execution.FromWall;
        var line = new List<Vector3>();
        foreach (var side in new[] { -ShooterGap, 0f, ShooterGap })
            if (Geometry.Beside(middle, wall.Normal * SquadDistance + wall.Along * side) is { } place &&
                line.TrueForAll(other => Vector3.Distance(other, place) > 1f)) line.Add(place);
        if (line.Count < 2) throw new StagingException("no room for the squad");
        if (!line.TrueForAll(shooter => row.TrueForAll(prisoner => Geometry.CanShootKneeling(shooter, prisoner))))
            throw new StagingException("something in the line of fire");

        var (shooters, victims) = Sides(stage);
        var prisoners = await stage.Cast.SpawnAsync(victims, row,
            i => new Part(row[i] - wall.Normal * 0.6f + Vector3.up * 0.5f)
            {
                Pose = 0f, Unarmed = true, Still = true, Clip = i % 2 == 0 ? BodyClip.Kneeling : BodyClip.Cowering,
            }, prisoner: true);
        var squad = await stage.Cast.SpawnAsync(shooters, line,
            i => new Part(row[Math.Min(i, row.Count - 1)] + Vector3.up * 0.8f) { Still = i != 0, Relaxed = i == 0 });
        await stage.Props.LayOutAsync(Loot.Restraints(), line[0] + wall.Normal * 0.6f, radius: 0.4f);
        return new FiringSquad(stage, squad, prisoners, middle);
    }

    public override bool Tick()
    {
        _squad.Tick();
        _prisoners.Tick();
        var distance = _stage.DistanceTo(_place);
        if (_fighting) return Rescue();

        if (!_over && _nextShot == Stage.Never && distance < NoticedAt) _nextShot = Time.time + _stage.Random.Next(15, 35);
        var caught = _condemned == null && _standoff.Tick();
        if (caught || _squad.Disturbed || !_squad.Alive)
        {
            _fighting = true;
            _squad.Release();
            if (caught || distance < SquadRange) _squad.Attack(_stage.Player);
            return true;
        }
        if (_condemned != null)
        {
            if (_condemned.Alive && Time.time < _givesUpAt) return true;
            _condemned = null;
            _nextShot = _stage.TimeIn(1.5f, 3.5f);
            StandEasy();
            return true;
        }
        if (Time.time < _nextShot)
        {
            if (!_standoff.Warned) _talk.Tick(distance);
            return true;
        }

        _condemned = _prisoners.Actors.Find(prisoner => prisoner.Alive);
        if (_condemned == null)
        {
            _over = true;
            _nextShot = Stage.Never;
            _squad.Lead.Say(EPhraseTrigger.GoodWork);
            return true;
        }
        _squad.Lead.Say(EPhraseTrigger.Fire);
        _givesUpAt = Time.time + LongestShot;
        _squad.Shoot(_condemned.Bot.GetPlayer, Stage.Never);
        return true;
    }

    private void StandEasy()
    {
        var aimAt = _prisoners.Actors.Find(prisoner => prisoner.Alive)?.Head;
        _squad.Resume(i => new Part(aimAt ?? _place + Vector3.up * 0.3f) { Relaxed = aimAt == null || i == 0, Still = aimAt != null && i != 0 });
    }

    private bool Rescue()
    {
        if (!_prisoners.Alive) return false;
        if (_squad.Alive) return true;
        var first = _prisoners.Actors.Find(prisoner => prisoner.Alive)!;
        first.Say(EPhraseTrigger.GoodWork);
        _stage.Give(first, Loot.Valuable(_stage.Random), Loot.Valuable(_stage.Random), Loot.Cash(_stage.Random));
        _prisoners.Release();
        return false;
    }

    private static (Role Shooters, Role Victims) Sides(Stage stage)
    {
        if (stage.Survey.Rules.Garrison == Pure.Garrison.Raiders) return stage.Pick((Role.BlackDivision, Role.Raider), (Role.Raider, stage.AnyPmc));
        return stage.Pick((Role.BlackDivision, Role.Ruaf), (stage.AnyPmc, Role.Ruaf), (Role.Ruaf, Role.Scav),
            (Role.Ruaf, stage.AnyPmc), (Role.BlackDivision, stage.AnyPmc));
    }
}
