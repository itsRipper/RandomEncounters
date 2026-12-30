using EFT;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class Hostage : Encounter
{
    private const float LoyalFor = 240f;
    private const float HeardAt = 45f;
    private const float CallInterval = 10f;
    private const float CallsFrom = 15f;
    private const float GuardRange = 80f;
    private const float ChairReach = 5f;
    private const float TableReach = 2.5f;
    private const float GuardDistance = 2.2f;
    private const int BeatenChance = 60;
    private const int LoyalChance = 50;

    private readonly Stage _stage;
    private readonly Party _guards;
    private readonly Party _captive;
    private readonly Vector3 _place;
    private readonly Standoff _standoff;
    private readonly Conversation _talk;
    private readonly Dressing _dressing;
    private Prompt? _prompt;
    private bool _fighting;
    private bool _free;
    private float _leavesAt = Stage.Never;
    private float _nextLine;

    private Hostage(Stage stage, Party guards, Party captive, Vector3 place, Dressing dressing)
    {
        _stage = stage;
        _dressing = dressing;
        _guards = guards;
        _captive = captive;
        _place = place;
        _standoff = new Standoff(stage, place, warnAt: 12f, fightAt: 12f, guards);
        guards.Befriend(captive);
        captive.Befriend(guards);
        captive.Befriend(stage.Player);
        _talk = new Conversation(stage, HeardAt, shortestPause: 9f, longestPause: 18f,
            new Voice(guards, Share: 1, new[] { EPhraseTrigger.Toxic, EPhraseTrigger.OnMutter, EPhraseTrigger.Provocation },
                EInteraction.ThereGesture, EInteraction.NoGesture, EInteraction.HoldGesture));
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var dressing = new Dressing();
        var furnishings = await Furnishings.ScanAsync(spot.Position, stage.Token);
        var chair = furnishings.NearestPerch(spot.Position, ChairReach);
        var centre = chair?.Stand ?? spot.Position;
        var places = Geometry.Circle(centre, GuardDistance, stage.Random.Next(3, 5), stage.Random.Next(360));
        if (places.Count < 2) throw new StagingException("no room for the guards");
        if (places.Count > 3) places.RemoveAt(3);
        var approach = stage.Survey.Approach(centre);
        var door = approach is { Count: > 1 } ? Geometry.ToUnity(approach[^2]) + Vector3.up * 1.3f : centre;

        var captive = await stage.Cast.SpawnAsync(stage.AnyPmc, centre, new Part(places[0] + Vector3.up * 0.6f)
        {
            Pose = 0f, Unarmed = true, Still = chair == null, Clip = chair == null ? BodyClip.Kneeling : BodyClip.Seated, Perch = chair,
        }, prisoner: true);
        var guards = await stage.Cast.SpawnAsync(stage.Locals, places,
            i => new Part(i == 1 ? door : centre + Vector3.up * 0.7f) { Still = i == 0, Relaxed = i != 0 });
        var table = furnishings.NearestTable(centre + Vector3.up * 0.8f, TableReach);
        await stage.Props.LayOutAsync(Loot.Restraints(), table ?? centre + (places[0] - centre) * 0.4f, radius: 0.25f);
        if (stage.Chance(BeatenChance)) dressing.Bloody(captive.Lead).Add(centre, () => stage.Marks.Pool(centre, drops: 2, radius: 0.3f));
        return new Hostage(stage, guards, captive, centre, dressing);
    }

    public override bool Tick()
    {
        _guards.Tick();
        _captive.Tick();
        _dressing.Tick(_stage.Player.Position);
        if (!_captive.Alive && !_guards.Alive) return false;
        var distance = _stage.DistanceTo(_place);

        if (!_fighting)
        {
            if (!_standoff.Warned) _talk.Tick(distance);
            if (!_standoff.Tick() && !_guards.Disturbed) return true;
            _fighting = true;
            Confront(_guards, _stage.Player, distance, GuardRange);
        }
        if (!_captive.Alive) return false;
        if (_guards.Alive) return true;

        if (!_free)
        {
            _prompt ??= new Prompt(_stage.World, _captive.Lead.Position, "Cut loose", Free, _ => _captive.Alive, _stage.Player);
            if (distance < CallsFrom && Time.time > _nextLine)
            {
                _nextLine = Time.time + CallInterval;
                _captive.Lead.Say(EPhraseTrigger.NeedHelp);
            }
            return true;
        }
        var parted = _captive.DistanceTo(_stage.Player.Position) > PartingRange;
        if (parted || Time.time > _leavesAt) _captive.Release();
        return !parted;
    }

    private void Free(Player player)
    {
        _free = true;
        _prompt!.Remove();
        _captive.Lead.Say(EPhraseTrigger.GoodWork);
        _stage.Give(_captive.Lead, Loot.Valuable(_stage.Random), Loot.Valuable(_stage.Random));
        if (_stage.Chance(LoyalChance))
        {
            _leavesAt = Time.time + LoyalFor;
            _captive.Lead.Follow(player);
        }
        else _captive.Release();
    }

    public override void End() => _prompt?.Remove();
}
