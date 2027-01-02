using BepInEx.Logging;
using EFT;
using EFT.Game.Spawning;
using EFT.Interactive;
using EFT.InventoryLogic;
using Comfort.Common;
using RandomEncounters.Coop;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Cast
{
    private const float SpawnTimeout = 30f;
    // From the pelvis to the wall, with room for armour on the back.
    public const float SlumpedFromWall = 0.45f;
    private const int MoreRequests = 8;
    private const float BackpackDistance = 0.7f;

    private readonly Players _players;
    private readonly Stagehand _stagehand;
    private readonly Broadcast _broadcast;
    private readonly BotsController _controller;
    private readonly BotSpawner _spawner;
    private readonly ManualLogSource _log;
    private readonly CancellationToken _token;
    private readonly Props _props;
    private readonly List<Actor> _newcomers = new();

    public Cast(BotsController controller, Players players, Stagehand stagehand, Broadcast broadcast, Props props, ManualLogSource log, CancellationToken token)
    {
        _log = log;
        _props = props;
        _players = players;
        _stagehand = stagehand;
        _broadcast = broadcast;
        _controller = controller;
        _spawner = controller.BotSpawner;
        _token = token;
    }

    public Task<Party> SpawnAsync(Role role, Vector3 place, Part part, bool prisoner = false) => SpawnAsync(role, new[] { place }, _ => part, prisoner);

    public async Task<Party> SpawnAsync(Role role, IReadOnlyList<Vector3> places, Func<int, Part> parts, bool prisoner = false)
    {
        var data = await CreateProfilesAsync(role, places.Count);
        if (prisoner)
            foreach (var profile in data.Profiles) Disarm(profile.Inventory.Equipment);
        var zone = _spawner.GetClosestZone(places[0], out _);
        var actors = new List<Actor>();
        using var own = PartyGroups.Expect(data);
        var deadline = Time.time + SpawnTimeout;
        for (var i = 0; i < places.Count && Time.time < deadline; i++)
        {
            var place = places[i];
            var part = parts(i);
            var arrived = false;
            void Created(BotOwner bot)
            {
                // EFT marks only what scavs carry.
                bot.Profile.SetSpawnedInSession(true);
                // Too late for the scene, so they stay an ordinary bot.
                if (_token.IsCancellationRequested || Time.time >= deadline) return;
                var actor = new Actor(bot, part, _broadcast, _players, _log);
                actors.Add(actor);
                _newcomers.Add(actor);
                arrived = true;
            }
            var point = new SpawnPoint
            {
                Id = Guid.NewGuid().ToString("N"),
                Name = "RandomEncounters",
                Position = place,
                Rotation = Quaternion.identity,
                BotZone = zone,
                CorePointId = NearestCorePoint(place),
            };
            var points = new Il2CppSystem.Collections.Generic.List<ISpawnPoint>();
            points.Add(point.Cast<ISpawnPoint>());
            _spawner.SpawnBotsInZoneOnPositions(points, zone, data.Separate(1), (Action<BotOwner>)Created, new BotSpawnBossAndGroupParams(false, false));
            do await Frame.NextAsync(_token);
            while (!arrived && Time.time < deadline);
        }
        if (own.Group == null || actors.Count == 0) throw new InvalidOperationException($"no {role.Type} bot was created");
        return new Party(own.Group, actors, _players);
    }

    // Everybody spawned since the last call.
    public List<Actor> TakeActors()
    {
        var actors = _newcomers.ToList();
        _newcomers.Clear();
        return actors;
    }

    // EFT's own AICorePointHolder.GetClosest searches the whole scene for the holder each time, which takes 50 ms.
    private int NearestCorePoint(Vector3 place)
    {
        var (nearest, best) = (0, float.MaxValue);
        foreach (var point in _controller.CoversData.AICorePointsHolder.CorePoints)
        {
            var distance = (point.Position - place).sqrMagnitude;
            if (distance < best) (nearest, best) = (point.Id, distance);
        }
        return nearest;
    }

    public async Task<Corpse> PlaceBodyAsync(Role role, Vector3 position, Fall fall, float? yaw = null, bool disarmed = false, Item? carries = null)
    {
        var profile = (await CreateProfilesAsync(role, 1)).Profiles[0];
        var equipment = profile.Inventory.Equipment;
        profile.SetSpawnedInSession(true);
        position = Geometry.Floor(position);
        if (disarmed) TakeWeapon(equipment);
        var tooBig = carries != null && !await _props.HideAsync(carries, equipment);
        // It would stick in the wall.
        var backpack = fall == Fall.Slumped ? Take(equipment, EquipmentSlot.Backpack) : null;
        var packed = equipment.GetSlot(EquipmentSlot.Backpack).ContainedItem != null;
        var facing = yaw ?? UnityEngine.Random.Range(0f, 360f);
        if (fall is Fall.Back or Fall.Front) facing = Geometry.LyingYaw(position, facing) ?? facing;

        var clip = Clip(fall, packed);
        var corpse = await _stagehand.LayAsync(profile, position, facing, clip);
        _broadcast.ShowBody(profile, corpse, position, facing, clip);
        DebugLog.Write("RE_BODY", ("role", role.Type), ("fall", fall), ("posed", clip.Asset != null));

        if (backpack != null) await _props.DropAsync(backpack, position + Geometry.Heading(facing - 90f) * BackpackDistance);
        if (tooBig) await _props.DropAsync(carries!, position + Geometry.Heading(facing + 90f) * BackpackDistance);
        return corpse;
    }

    private static BodyClip Clip(Fall fall, bool packed) => fall switch
    {
        // Flat on the back only without a backpack under it.
        Fall.Back => packed || UnityEngine.Random.value < 0.4f ? BodyClip.OnSide : BodyClip.OnBack,
        Fall.Front => UnityEngine.Random.value < 0.5f ? BodyClip.OnFront : BodyClip.Sprawled,
        _ => BodyClip.Slumped,
    };

    private static void Disarm(InventoryEquipment equipment)
    {
        if (equipment.GetSlot(EquipmentSlot.Holster).ContainedItem == null) return;
        while (TakeWeapon(equipment) != null) { }
    }

    private static Item? TakeWeapon(InventoryEquipment equipment)
    {
        foreach (var slotName in new[] { EquipmentSlot.FirstPrimaryWeapon, EquipmentSlot.SecondPrimaryWeapon })
            if (Take(equipment, slotName) is { } weapon) return weapon;
        return null;
    }

    private static Item? Take(InventoryEquipment equipment, EquipmentSlot slotName)
    {
        var slot = equipment.GetSlot(slotName);
        var item = slot.ContainedItem;
        return item != null && slot.RemoveItem(false).Succeeded ? item : null;
    }

    private async Task<BotCreationData> CreateProfilesAsync(Role role, int count)
    {
        _token.ThrowIfCancellationRequested();
        // SPT delivers PMCs as Savage too and sets their real side once the profile is chosen. Any other side finds none.
        var request = new GetProfileDataParams(EPlayerSide.Savage, role.Type, role.Difficulty, 0f, new BotSpawnParams(), false);
        // Runs the client's own request, so SPT and other server mods decide the loadout.
        var party = await RequestAsync(count);
        // EFT's pool holds many profiles twice and it refuses the second copy, so a request may bring too few.
        for (var i = 0; i < MoreRequests && party.Count < count; i++) party.AddProfiles((await RequestAsync(count - party.Count)).Profiles);
        if (party.Count < count) throw new InvalidOperationException($"the server supplied {party.Count} of {count} {role.Type} profiles");
        return party;

        async Task<BotCreationData> RequestAsync(int missing)
        {
            var data = await BotCreationData.Create(request.Cast<IGetProfileData>(), _spawner._botCreator, missing, _spawner.Cast<ITokenGetter>()).AsManaged();
            _token.ThrowIfCancellationRequested();
            return data ?? throw new OperationCanceledException("the game stopped spawning bots");
        }
    }
}
