using Comfort.Common;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using RandomEncounters.Coop;
using RandomEncounters.Pure;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Props
{
    // The limits a player's own tripwire has to keep.
    private const float WireSlant = 0.2f;
    private const float WireLevelGround = 0.95f;

    private const float HalfWire = 0.7f;
    private const float WireHeight = 0.15f;
    private const float DropHeight = 0.4f;
    private const float PutDownHeight = 0.12f;

    private readonly GameWorld _world;
    private readonly Players _players;
    private readonly Stagehand _stagehand;
    private readonly Broadcast _broadcast;
    private readonly System.Random _random;

    public Props(GameWorld world, Players players, Stagehand stagehand, Broadcast broadcast, System.Random random)
    {
        _world = world;
        _players = players;
        _stagehand = stagehand;
        _broadcast = broadcast;
        _random = random;
    }

    private static ItemFactory Items => Singleton<ItemFactory>.Instance;

    public static Item Create(string template, int count = 1)
    {
        var item = Items.CreateItem(Items.NextId.ToString(), template, null!);
        item.StackObjectsCount = Math.Min(count, item.StackMaxSize);
        return item;
    }

    public static Item CreateWeapon(string template) => Items.GetPresetItem(template);

    public static Item CreateMagazine(string template, string ammo)
    {
        var magazine = Create(template).Cast<Magazine>();
        var left = magazine.MaxCount;
        while (left > 0)
        {
            var rounds = Create(ammo, left);
            if (!magazine.Cartridges.Add(rounds, false).Succeeded) break;
            left -= rounds.StackObjectsCount;
        }
        return magazine;
    }

    public static CompoundItem Fill(Item container, IEnumerable<Item> contents)
    {
        var target = container.Cast<CompoundItem>();
        foreach (var item in contents)
            foreach (var grid in target.Grids)
                if (grid.AddAnywhere(item, EErrorHandlingType.Ignore).Succeeded) break;
        return target;
    }

    public async Task LayOutAsync(IEnumerable<Item> items, Vector3 place, float radius)
    {
        var things = items.ToList();
        var first = _random.Next(360);
        for (var i = 0; i < things.Count; i++)
        {
            // The golden angle spreads them evenly, or things that start inside each other would jump apart.
            var offset = Geometry.Heading(first + i * 137.5f) * (radius * MathF.Sqrt((i + 0.5f) / things.Count));
            await DropAsync(things[i], place + offset, PutDownHeight);
        }
    }

    public Task CasingsAsync(string ammo, int count, Vector3 place, float radius)
    {
        var casings = new CasingsScattered(ammo, count, Geometry.ToPure(place), radius, _random.Next());
        _broadcast.Tell(casings);
        return _stagehand.ScatterAsync(casings);
    }

    public async Task<LootItem> DropAsync(Item item, Vector3 position, float height = DropHeight)
    {
        MarkAsFound(item);
        var from = Geometry.Floor(position) + Vector3.up * height;
        var yaw = _random.Next(360);
        var loot = await _stagehand.DropAsync(item, from, yaw);
        _broadcast.TellDrop(item, loot, from, yaw);
        return loot;
    }

    public async Task<bool> HideAsync(Item item, InventoryEquipment equipment)
    {
        MarkAsFound(item);
        await _stagehand.LoadAsync(item);
        foreach (var slot in new[] { EquipmentSlot.Backpack, EquipmentSlot.Pockets, EquipmentSlot.TacticalVest })
        {
            var bag = equipment.GetSlot(slot).ContainedItem?.TryCast<CompoundItem>();
            if (bag == null) continue;
            foreach (var grid in bag.Grids)
                if (grid.AddAnywhere(item, EErrorHandlingType.Ignore).Succeeded) return true;
        }
        return false;
    }

    public static (Vector3 From, Vector3 To)? FindWire(Vector3 centre, Vector3 approach)
    {
        var across = Vector3.Cross(Vector3.up, approach).normalized * HalfWire;
        if (!Geometry.Ground(centre - across, out var left) || !Geometry.Ground(centre + across, out var right)) return null;
        if (Math.Abs(left.point.y - right.point.y) > WireSlant || left.normal.y < WireLevelGround || right.normal.y < WireLevelGround) return null;
        if (!Geometry.Sees(left.point + Vector3.up * WireHeight, right.point + Vector3.up * WireHeight)) return null;
        return (left.point, right.point);
    }

    public async Task RigAsync(string grenadeTemplate, (Vector3 From, Vector3 To) wire)
    {
        var grenade = Create(grenadeTemplate);
        MarkAsFound(grenade);
        await _stagehand.LoadAsync(grenade);
        _world.PlantTripwire(grenade, _players.Nearest(wire.From).RaidId, wire.From, wire.To);
    }

    private static void MarkAsFound(Item root)
    {
        foreach (var item in root.GetAllItems()) item.SpawnedInSession = true;
    }
}
