using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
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
    private readonly Dressing _dressing;
    private Prompt _prompt;
    private string? _medkit;
    private float _helpedAt = Stage.Never;
    private float _nextCall;
    private float _nextLook;
    private bool _paid;

    private WoundedPmc(Stage stage, Party party, Vector3 place, Dressing dressing)
    {
        _stage = stage;
        _party = party;
        _place = place;
        _dressing = dressing;
        _treacherous = stage.Chance(TreacheryChance);
        _party.Befriend(stage.Player);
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
        var dressing = new Dressing().Add(place, () => stage.Marks.Pool(place, drops: 8, radius: 0.6f));
        dressing.Bloody(party.Lead);
        await stage.Props.LayOutAsync(Loot.FirstAid(), place + Geometry.Heading(perch.Yaw + 70f) * 0.7f, radius: 0.25f);
        if (Geometry.Path(entrance, perch.Stand) is { } way)
            foreach (var drop in Polyline.Walk(way, () => 0.5f + stage.Random.NextSingle() * 0.7f)) dressing.Add(Geometry.ToUnity(drop), () => stage.Marks.Drop(drop));
        return new WoundedPmc(stage, party, place, dressing);
    }

    public override bool Tick()
    {
        _party.Tick();
        _dressing.Tick(_stage.Player.Position);
        if (!_party.Alive) return false;
        var distance = _party.DistanceTo(_stage.Player.Position);
        if (_party.Hurt || (_treacherous && _medkit == null && distance < TreacheryRange))
        {
            Confront(_party, _stage.Player, distance);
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
                _party.Lead.Glance(_stage.Eyes);
                if (Time.time > _nextLook)
                {
                    _nextLook = Time.time + LookInterval;
                    if (DroppedMedkit() is { } dropped) Accept(dropped);
                }
            }
            return true;
        }
        if (!_paid && Time.time > _helpedAt + PaysAfter)
        {
            if (Medkits(_stage.Player).Exists(medkit => medkit.Id == _medkit))
            {
                // Picked up again before it was used.
                _medkit = null;
                _prompt = Ask();
                return true;
            }
            _paid = true;
            if (_stage.World.FindItemById(_medkit).Succeeded) _stage.World.DestroyLoot(_medkit);
            _party.Lead.Say(EPhraseTrigger.StartHeal);
            _stage.Give(_party.Lead, Loot.Valuable(_stage.Random), Loot.Valuable(_stage.Random), Loot.Cash(_stage.Random));
        }
        var parted = distance > PartingRange;
        if (parted || Time.time > _helpedAt + LeavesAfter) _party.Release();
        return !parted;
    }

    public override void End() => _prompt.Remove();

    private Prompt Ask() =>
        new(_stage.World, _place, "Give medkit", Help, player => _medkit == null && _party.Alive && Medkits(player).Count > 0, _stage.Player);

    private void Help(Player player)
    {
        var medkit = Medkits(player).MinBy(item => item.MedKitComponent.HpResource);
        if (medkit == null || !player.InventoryController.TryThrowItem(medkit, null!, false).Succeeded) return;
        Accept(medkit);
    }

    private void Accept(MedKit medkit)
    {
        _medkit = medkit.Id;
        _helpedAt = Time.time;
        _prompt.Remove();
        _party.Lead.Say(EPhraseTrigger.GoodWork, EPhraseTrigger.Roger);
    }

    private MedKit? DroppedMedkit()
    {
        foreach (var collider in Physics.OverlapSphere(_party.Lead.Position, MedkitReach, Physics.AllLayers, QueryTriggerInteraction.Collide))
            if (collider.GetComponentInParent<LootItem>() is { } loot && loot != null && loot.Item?.TryCast<MedKit>() is { } medkit) return medkit;
        return null;
    }

    private static List<MedKit> Medkits(Player player)
    {
        var medkits = new List<MedKit>();
        var items = new Il2CppSystem.Collections.Generic.List<Item>();
        player.InventoryController.Inventory.GetPlayerItemsNonAlloc(items, EPlayerItems.Equipment);
        foreach (var item in items)
            if (item.TryCast<MedKit>() is { } medkit) medkits.Add(medkit);
        return medkits;
    }
}
