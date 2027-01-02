using EFT.Interactive;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class BaitBag : Encounter
{
    private const float ArmsReach = 2.5f;
    private const int EarlierVictimChance = 60;
    private const float SniperPatience = 15f;

    private readonly Stage _stage;
    private readonly Party _sniper;
    private readonly LootItem _bag;
    private readonly string _bagId;
    private readonly Vector3 _place;
    private float _shotAt = Stage.Never;

    private BaitBag(Stage stage, Party sniper, LootItem bag, Vector3 place)
    {
        _stage = stage;
        _sniper = sniper;
        _bag = bag;
        _bagId = bag.ItemId;
        _place = place;
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        if (await stage.Survey.NestAsync(spot.Position, stage.Token) is not { } nest) throw new StagingException("nowhere to watch the bag from");
        var sniper = await stage.Cast.SpawnAsync(Role.Sniper, nest.Place, nest.Watching(spot.Position + Vector3.up));
        var bag = await stage.Props.DropAsync(Loot.Bag(stage.Random), spot.Position);
        if (stage.Chance(EarlierVictimChance) && Geometry.Beside(spot.Position, Geometry.Heading(stage.Random.Next(360)) * 2f) is { } place && Geometry.CanLie(place))
        {
            await stage.Cast.PlaceBodyAsync(Role.Scav, place, Fall.Front, Geometry.Yaw(spot.Position - place));
            stage.Marks.Pool(place, drops: 6, radius: 0.4f);
        }
        return new BaitBag(stage, sniper, bag, spot.Position);
    }

    public override bool Tick()
    {
        _sniper.Tick();
        if (_sniper.Disturbed)
        {
            if (_stage.Attacker(_sniper) is { } attacker) _sniper.StandAndFight(attacker, SniperPatience);
            else _sniper.Release();
            return false;
        }
        if (_shotAt == Stage.Never && Touched()) _shotAt = _stage.TimeIn(0.7f, 1.7f);
        if (Time.time < _shotAt) return true;
        _sniper.StandAndFight(_stage.Player, SniperPatience);
        return false;
    }

    private bool Touched()
    {
        // EFT destroys the loose object when the item is taken, and may reuse it for another one.
        if (_bag == null || _bag.ItemOwner == null || _bag.ItemId != _bagId) return true;
        return _stage.Players.Find(player => player.IsInventoryOpened && Vector3.Distance(player.Position, _place) < ArmsReach) != null;
    }
}
