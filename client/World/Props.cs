using Comfort.Common;
using Diz.Jobs;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using RandomEncounters.Pure;
using SPTushonka.Reflection.Il2Cpp;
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
    private readonly System.Random _random;
    private readonly CancellationToken _token;
    private readonly List<GameObject> _casings = new();

    public Props(GameWorld world, System.Random random, CancellationToken token)
    {
        _world = world;
        _random = random;
        _token = token;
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

    public async Task CasingsAsync(string ammo, int count, Vector3 place, float radius)
    {
        var round = Create(ammo);
        await LoadAsync(round);
        for (var i = 0; i < count; i++)
        {
            if (!Geometry.Ground(place + Geometry.Scatter(_random, radius), out var ground)) continue;
            var casing = Singleton<ObjectsFactory>.Instance.CreateItem(round, false);
            if (casing == null) return;
            _casings.Add(casing);
            casing.GetComponent<EFT.AssetsManager.AmmoPoolObject>()?.SetUsed(true);
            casing.transform.SetPositionAndRotation(ground.point + ground.normal * 0.005f,
                Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.Euler(0f, _random.Next(360), 0f));
            casing.SetActive(true);
        }
    }

    public void Clear()
    {
        foreach (var casing in _casings) if (casing != null) EFT.AssetsManager.AssetPoolObject.ReturnToPool(casing, true);
        _casings.Clear();
    }

    public async Task<LootItem> DropAsync(Item item, Vector3 position, float height = DropHeight)
    {
        await LoadAsync(item);
        position = Geometry.Floor(position);
        var turn = Quaternion.Euler(0f, _random.Next(360), 0f);
        var loot = _world.ThrowItem(item, _world.MainPlayer.Cast<IPlayer>(), position + Vector3.up * height, turn, Vector3.zero, Vector3.zero, false, true, 0f);
        return loot != null ? loot : throw new InvalidOperationException($"could not drop {item.TemplateId}");
    }

    public async Task<bool> HideAsync(Item item, InventoryEquipment equipment)
    {
        await LoadAsync(item);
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
        await LoadAsync(grenade);
        _world.PlantTripwire(grenade, _world.MainPlayer.RaidId, wire.From, wire.To);
    }

    private async Task LoadAsync(Item root)
    {
        var resources = new Il2CppSystem.Collections.Generic.List<ResourceKey>();
        foreach (var item in root.GetAllItems())
            foreach (var resource in item.Template.AllResources) resources.Add(resource);
        await Singleton<ObjectsFactory>.Instance.LoadBundlesAndCreatePools(ObjectsFactory.PoolsCategory.Raid, ObjectsFactory.AssemblyType.Local,
            resources.Cast<Il2CppSystem.Collections.Generic.ICollection<ResourceKey>>(), JobYieldPriority.Low, null, ObjectsFactory.DefaultCancellationToken).AsManaged();
        _token.ThrowIfCancellationRequested();
        foreach (var item in root.GetAllItems()) item.SpawnedInSession = true;
    }
}
