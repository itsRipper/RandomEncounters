using RandomEncounters.Pure;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class Deal : Encounter
{
    private const float NoticedAt = 70f;
    private const float HeardAt = 50f;
    private const float CounterWidth = 2.2f;
    private const float Gap = 1.3f;
    private const float PutDown = 0.25f;
    private const float HalfGoods = 0.35f;
    private const float TableReach = 5f;
    private const int BetrayalChance = 50;
    private const int BlameChance = 50;

    private readonly Stage _stage;
    private readonly Party _sellers;
    private readonly Party _buyers;
    private readonly Vector3 _centre;
    private readonly Standoff _standoff;
    private readonly Conversation _talk;
    private float _betrayalAt = Stage.Never;
    private bool _noticed;

    private Deal(Stage stage, Party sellers, Party buyers, Vector3 centre)
    {
        _stage = stage;
        _sellers = sellers;
        _buyers = buyers;
        _centre = centre;
        _standoff = new Standoff(stage, centre, warnAt: 22f, fightAt: 12f, sellers, buyers);
        sellers.Befriend(buyers);
        buyers.Befriend(sellers);
        var lines = new[] { EPhraseTrigger.OnMutter, EPhraseTrigger.LootWeapon, EPhraseTrigger.LootMoney, EPhraseTrigger.Negative, EPhraseTrigger.Roger };
        var gestures = new[] { EInteraction.OkGesture, EInteraction.NoGesture, EInteraction.ThereGesture, EInteraction.AllRightGesture };
        _talk = new Conversation(stage, HeardAt, shortestPause: 5f, longestPause: 13f,
            new Voice(sellers, Share: 1, lines, gestures), new Voice(buyers, Share: 1, lines, gestures));
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var furnishings = await Furnishings.ScanAsync(spot.Position, stage.Token);
        var table = furnishings.NearestTable(spot.Position + Vector3.up * 0.8f, TableReach);
        return (table is { } top ? await StageAtAsync(stage, new Vector3(top.x, spot.Position.y, top.z), top) : null) ??
            await StageAtAsync(stage, spot.Position, null) ?? throw new StagingException("no room for two parties");
    }

    private static async Task<Encounter?> StageAtAsync(Stage stage, Vector3 centre, Vector3? table)
    {
        for (var angle = 0; angle < 180; angle += 30)
        {
            var axis = Geometry.Heading(angle);
            var sellers = Line(centre, axis, stage.Random.Next(2, 4));
            var buyers = Line(centre, -axis, stage.Random.Next(2, 4));
            if (sellers.Count < 2 || buyers.Count < 2) continue;

            var (first, second) = Sides(stage);
            var sellerParty = await stage.Cast.SpawnAsync(first, sellers, i => Trader(sellers, i, centre, true, table != null));
            var buyerParty = await stage.Cast.SpawnAsync(second, buyers, i => Trader(buyers, i, centre, false, table != null));
            var along = table is { } top ? Furnishings.Lengthways(top, axis, HalfGoods) : axis;
            var shift = (along ?? Vector3.zero) * HalfGoods;
            await stage.Props.DropAsync(Loot.ArmsCase(stage.Random), (table ?? centre) + shift, PutDown);
            await stage.Props.DropAsync(Loot.Payment(stage.Random), along == null ? centre - axis * 1.2f : (table ?? centre) - shift, PutDown);
            return new Deal(stage, sellerParty, buyerParty, centre);
        }
        return null;
    }

    public override bool Tick()
    {
        _sellers.Tick();
        _buyers.Tick();
        var distance = _stage.DistanceTo(_centre);

        if (!_noticed && distance < NoticedAt)
        {
            _noticed = true;
            if (_stage.Chance(BetrayalChance)) _betrayalAt = Time.time + _stage.Random.Next(25, 90);
        }
        if (!_standoff.Warned) _talk.Tick(distance);

        var spotted = _standoff.Tick();
        var disturbed = _sellers.Disturbed || _buyers.Disturbed;
        if (!spotted && !disturbed && Time.time < _betrayalAt) return true;

        _sellers.Release();
        _buyers.Release();
        // An interruption looks like a setup: half the time they blame each other as well.
        if ((!spotted && !disturbed) || _stage.Chance(BlameChance))
        {
            _sellers.Attack(_buyers);
            _buyers.Attack(_sellers);
        }
        if (spotted || (disturbed && distance < FightRange))
        {
            _sellers.Attack(_stage.Player);
            _buyers.Attack(_stage.Player);
        }
        return false;
    }

    private static (Role, Role) Sides(Stage stage)
    {
        if (stage.Survey.Rules.Garrison == Garrison.Raiders) return (Role.Raider, stage.Chance(50) ? Role.Usec : Role.Raider);
        return stage.Random.Next(100) switch
        {
            < 25 => (Role.Scav, Role.Scav),
            < 70 => (Role.Raider, Role.Scav),
            _ => (Role.Usec, Role.Bear),
        };
    }

    private static Part Trader(List<Vector3> line, int index, Vector3 centre, bool seller, bool table)
    {
        if (index == 0) return new Part(centre + Vector3.up * (seller && !table ? 0.3f : 1f)) { Pose = seller && !table ? 0f : 1f, Relaxed = true };
        if (index == 2) return new Part(line[index] + (line[index] - centre).normalized * 8f + Geometry.EyeLevel) { Relaxed = true };
        return new Part(centre + Geometry.EyeLevel) { Relaxed = true };
    }

    private static List<Vector3> Line(Vector3 centre, Vector3 towards, int count)
    {
        var side = Vector3.Cross(Vector3.up, towards);
        var places = new List<Vector3>();
        for (var i = 0; i < count; i++)
            if (Geometry.Beside(centre, towards * CounterWidth + side * ((i - (count - 1) / 2f) * Gap)) is { } place) places.Add(place);
        return places;
    }
}
