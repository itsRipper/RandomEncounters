using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class Robbery : Encounter
{
    private const float NoticedAt = 50f;
    private const float GunmanDistance = 1.9f;
    private const float BagDistance = 1.3f;
    private const float SearcherDistance = 2.1f;
    private const float LookoutDistance = 3.5f;
    private const float BagSide = 75f;
    private const float StaysFor = 15f;

    private readonly Stage _stage;
    private readonly Party _robbers;
    private readonly Party _victim;
    private readonly Vector3 _place;
    private readonly Standoff _standoff;
    private readonly Conversation _argument;
    private float _shotAt = Stage.Never;
    private float _leavesAt = Stage.Never;
    private Phase _phase = Phase.HoldUp;

    private Robbery(Stage stage, Party robbers, Party victim, Vector3 place)
    {
        _stage = stage;
        _robbers = robbers;
        _victim = victim;
        _place = place;
        _standoff = new Standoff(stage, place, warnAt: 22f, fightAt: 8f, robbers);
        victim.BefriendPlayers();
        victim.Befriend(robbers);
        robbers.Befriend(victim);
        _argument = new Conversation(stage, NoticedAt, shortestPause: 4f, longestPause: 9f,
            new Voice(robbers, Share: 7, new[] { EPhraseTrigger.LootMoney, EPhraseTrigger.Toxic, EPhraseTrigger.Provocation, EPhraseTrigger.HoldPosition },
                EInteraction.ThereGesture, EInteraction.GetOffGesture, EInteraction.NoGesture),
            new Voice(victim, Share: 3, new[] { EPhraseTrigger.Negative, EPhraseTrigger.DontKnow, EPhraseTrigger.Cooperation }));
    }

    private enum Phase { HoldUp, Shooting, Fight }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var victimAt = spot.Position;
        for (var angle = 0; angle < 360; angle += 45)
            foreach (var side in new[] { BagSide, -BagSide })
            {
                var towardsBag = Geometry.Heading(angle + side);
                if (Geometry.Beside(victimAt, Geometry.Heading(angle) * GunmanDistance) is not { } gunman || !Geometry.CanShootKneeling(gunman, victimAt)) continue;
                if (Geometry.Beside(victimAt, towardsBag * SearcherDistance) is not { } searcher) continue;
                var bag = victimAt + towardsBag * BagDistance;
                var places = new List<Vector3> { gunman, searcher };
                if (Geometry.Beside(victimAt, Geometry.Heading(angle - side) * LookoutDistance) is { } lookout) places.Add(lookout);

                var victim = await stage.Cast.SpawnAsync(stage.AnyPmc, victimAt,
                    new Part(gunman + Geometry.EyeLevel) { Pose = 0f, Unarmed = true, Still = true, Clip = BodyClip.Surrendering }, prisoner: true);
                var robbers = await stage.Cast.SpawnAsync(Role.Scav, places, i => i switch
                {
                    0 => new Part(victimAt + Vector3.up * 0.8f) { Still = true },
                    1 => new Part(bag) { Pose = 0f, Rummaging = true, Still = true },
                    _ => new Part(places[i] + (places[i] - victimAt).normalized * 8f + Geometry.EyeLevel) { Relaxed = true },
                });
                await stage.Props.DropAsync(Loot.EmptiedBag(stage.Random), bag);
                await stage.Props.LayOutAsync(Loot.PocketContents(stage.Random), bag, radius: 0.7f);
                return new Robbery(stage, robbers, victim, victimAt);
            }
        throw new StagingException("no room to hold somebody up");
    }

    public override bool Tick()
    {
        _robbers.Tick();
        _victim.Tick();
        var distance = _stage.DistanceTo(_place);
        if (_phase != Phase.Fight)
        {
            if (_phase == Phase.HoldUp)
            {
                if (_shotAt == Stage.Never && distance < NoticedAt) _shotAt = Time.time + _stage.Random.Next(25, 50);
                if (!_standoff.Warned) _argument.Tick(distance);
                if (Time.time > _shotAt && _victim.Alive)
                {
                    _phase = Phase.Shooting;
                    _robbers.Lead.Shoot(_victim.Lead.Bot.GetPlayer, Stage.Never);
                }
            }
            else if (!_victim.Alive)
            {
                _phase = Phase.HoldUp;
                _robbers.Lead.Resume(new Part(_place + Vector3.up * 0.2f) { Relaxed = true });
                _robbers.Lead.Say(EPhraseTrigger.LootBody, EPhraseTrigger.LootMoney);
            }
            if (!_standoff.Tick() && !_robbers.Disturbed) return true;
            _phase = Phase.Fight;
            Confront(_robbers, _stage.Player, distance);
        }
        if (!_victim.Alive) return false;
        if (_robbers.Alive) return true;

        if (_leavesAt == Stage.Never)
        {
            // On his feet, but without a weapon, or he is taken for the next enemy.
            _leavesAt = Time.time + StaysFor;
            _victim.Watch(_stage.Player);
            _victim.Lead.Say(EPhraseTrigger.GoodWork);
            _victim.Lead.Gesture(EInteraction.OkGesture);
            _stage.Give(_victim.Lead, Loot.Valuable(_stage.Random), Loot.Cash(_stage.Random));
        }
        var parted = _victim.DistanceTo(_stage.Player.Position) > PartingRange;
        if (parted || _victim.Hurt || Time.time > _leavesAt) _victim.Release();
        return !parted && !_victim.Hurt;
    }
}
