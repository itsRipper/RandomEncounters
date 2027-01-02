using RandomEncounters.Coop;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class RestStop : Encounter
{
    private const int MostSitting = 3;
    private const float Apart = 3.2f;
    private const float HeardAt = 45f;
    private const float WallReach = 6f;
    private const float TableReach = 1.8f;
    private const float StandingDistance = 1.7f;
    private static readonly Color TorchLight = new(1f, 0.93f, 0.8f);

    private readonly Stage _stage;
    private readonly Party _party;
    private readonly Vector3 _centre;
    private readonly Standoff _standoff;
    private readonly Conversation _talk;
    private readonly Handle? _lamp;

    private RestStop(Stage stage, Party party, Vector3 centre, Handle? lamp)
    {
        _stage = stage;
        _party = party;
        _centre = centre;
        _lamp = lamp;
        _standoff = new Standoff(stage, centre, warnAt: 14f, fightAt: 5f, party);
        _talk = new Conversation(stage, HeardAt, shortestPause: 4f, longestPause: 11f, new Voice(party, Share: 1,
            new[] { EPhraseTrigger.OnMutter, EPhraseTrigger.Roger,
                EPhraseTrigger.Negative, EPhraseTrigger.LootMoney, EPhraseTrigger.GoodWork },
            EInteraction.ThereGesture, EInteraction.OkGesture, EInteraction.NoGesture));
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var furnishings = await Furnishings.ScanAsync(spot.Position, stage.Token);
        var perches = furnishings.Company(MostSitting, Apart);
        var seated = BodyClip.Seated;
        if (perches.Count < 2)
        {
            seated = BodyClip.AgainstWall;
            perches = Furnishings.AlongWall(spot.Position, WallReach, 2);
        }
        if (perches.Count < 2) throw new StagingException("nowhere to sit");

        var centre = Vector3.zero;
        foreach (var perch in perches) centre += (perch.Surface + Vector3.down * perch.Height + Geometry.Heading(perch.Yaw) * 0.9f) / perches.Count;
        var heads = centre + Vector3.up * 1.1f;

        var places = perches.ConvertAll(perch => perch.Stand);
        var parts = perches.ConvertAll(perch => new Part(heads) { Pose = 0f, Unarmed = true, Relaxed = true, Clip = seated, Perch = perch });
        foreach (var place in Geometry.Circle(centre, StandingDistance, 4, stage.Random.Next(360)))
        {
            if (places.Exists(other => Vector3.Distance(other, place) < 1.2f)) continue;
            places.Add(place);
            parts.Add(new Part(heads) { Relaxed = true });
            break;
        }

        var party = await stage.Cast.SpawnAsync(Side(stage), places, i => parts[i]);
        var table = furnishings.NearestTable(centre + Vector3.up * 0.8f, TableReach);
        await stage.Props.LayOutAsync(Loot.Meal(stage.Random, Math.Min(places.Count, 3)), table ?? centre, radius: table == null ? 0.45f : 0.25f);
        Handle? lamp = null;
        if (stage.Dark)
        {
            var place = table ?? centre;
            await stage.Props.DropAsync(Props.Create(ItemId.Flashlight), place);
            lamp = stage.Broadcast.Light(place + Vector3.up * 0.35f, TorchLight, range: 6f, strength: 1.1f);
        }
        return new RestStop(stage, party, centre, lamp);
    }

    public override bool Tick()
    {
        _party.Tick();
        var distance = _stage.DistanceTo(_centre);
        if (!_standoff.Warned) _talk.Tick(distance);
        if (!_standoff.Tick() && !_party.Disturbed) return true;
        Confront(_party, _stage.Player, distance);
        return false;
    }

    private static Role Side(Stage stage) => stage.Random.Next(100) switch
    {
        < 65 => stage.Locals,
        < 85 => stage.AnyPmc,
        _ => Role.Raider,
    };
}
