using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using RandomEncounters.Coop;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class WoundedPmc : Encounter
{
    private const int TreacheryChance = 15;
    private const float TreacheryRange = 4f;
    private const float HeardAt = 40f;
    private const float NoticesAt = 15f;
    private const float MedkitReach = 3f;
    private const float LookInterval = 0.5f;
    private const float PaysAfter = 1.5f;
    private const float LeavesAfter = 12f;
    private const float WallReach = 5f;

    private static readonly EPhraseTrigger[] Calls = { EPhraseTrigger.NeedHelp, EPhraseTrigger.NeedMedkit, EPhraseTrigger.HurtHeavy, EPhraseTrigger.LegBroken };

    private readonly Stage _stage;
    private readonly Party _party;
    private readonly Vector3 _place;
    private readonly bool _treacherous;
    private Handle _prompt;
    private string? _medkit;
    private float _helpedAt = Stage.Never;
    private float _nextCall;
    private float _nextLook;
    private bool _paid;

    private WoundedPmc(Stage stage, Party party, Vector3 place)
    {
        _stage = stage;
        _party = party;
        _place = place;
        _treacherous = stage.Chance(TreacheryChance);
        _party.BefriendPlayers();
        _prompt = Ask();
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var approach = stage.Survey.Approach(spot.Position);
        var entrance = approach is { Count: > 1 } ? Geometry.ToUnity(approach[^2]) : spot.Position + Vector3.forward;
        var perch = Furnishings.AlongWall(spot.Position, WallReach).FirstOrDefault() ?? throw new StagingException("no wall to lean on");
        var place = perch.Surface;
        var party = await stage.Cast.SpawnAsync(stage.AnyPmc, perch.Stand,
            new Part(entrance + Vector3.up) { Pose = 0f, Wounded = true, Unarmed = true, Clip = BodyClip.AgainstWall, Perch = perch });
        stage.Marks.Pool(place, drops: 8, radius: 0.6f);
        stage.Marks.Bloody(party.Lead);
        await stage.Props.LayOutAsync(Loot.FirstAid(), place + Geometry.Heading(perch.Yaw + 70f) * 0.7f, radius: 0.25f);
        if (Geometry.Path(entrance, perch.Stand) is { } way)
            foreach (var drop in Polyline.Walk(way, () => 0.5f + stage.Random.NextSingle() * 0.7f)) stage.Marks.Drop(drop);
        return new WoundedPmc(stage, party, place);
    }

    public override bool Tick()
    {
        _party.Tick();
        if (!_party.Alive) return false;
        var player = _stage.NearestTo(_party);
        var distance = _party.DistanceTo(player.Position);
        if (_party.Hurt || (_treacherous && _medkit == null && distance < TreacheryRange))
        {
            Confront(_party, _stage.Attacker(_party) ?? player, distance);
            return false;
        }
        if (_medkit == null)
        {
            if (distance < HeardAt && Time.time > _nextCall)
            {
                _nextCall = _stage.TimeIn(6f, 11f);
                _party.Lead.Say(_stage.Pick(Calls), EPhraseTrigger.NeedHelp, EPhraseTrigger.OnBeingHurt, EPhraseTrigger.OnAgony);
            }
            if (distance < NoticesAt)
            {
                _party.Lead.Glance(Stage.EyesOf(player));
                if (Time.time > _nextLook)
                {
                    _nextLook = Time.time + LookInterval;
                    if (DroppedMedkit() is { } dropped) Accept(dropped.Id);
                }
            }
            return true;
        }
        if (!_paid && Time.time > _helpedAt + PaysAfter)
        {
            if (_stage.Players.Find(owner => Prompt.Medkits(owner).Exists(medkit => medkit.Id == _medkit)) != null)
            {
                // Picked up again before it was used.
                _medkit = null;
                _prompt = Ask();
                return true;
            }
            _paid = true;
            if (_stage.World.FindItemById(_medkit).Succeeded) _stage.World.DestroyLoot(_medkit);
            _stage.Broadcast.Tell(new ItemRemoved(_medkit));
            _party.Lead.Say(EPhraseTrigger.StartHeal);
            _stage.Give(_party.Lead, Loot.Valuable(_stage.Random), Loot.Valuable(_stage.Random), Loot.Cash(_stage.Random));
        }
        var parted = distance > PartingRange;
        if (parted || Time.time > _helpedAt + LeavesAfter) _party.Release();
        return !parted;
    }

    public override void End() => _prompt.End();

    private Handle Ask() => _stage.Broadcast.Ask(_place, "Give medkit", Need.Medkit, (_, medkit) => Accept(medkit));

    private void Accept(string medkit)
    {
        _medkit = medkit;
        _helpedAt = Time.time;
        _prompt.End();
        _party.Lead.Say(EPhraseTrigger.GoodWork, EPhraseTrigger.Roger);
    }

    private MedKit? DroppedMedkit()
    {
        foreach (var collider in Physics.OverlapSphere(_party.Lead.Position, MedkitReach, Physics.AllLayers, QueryTriggerInteraction.Collide))
            if (collider.GetComponentInParent<LootItem>() is { } loot && loot != null && loot.Item is MedKit medkit) return medkit;
        return null;
    }
}
