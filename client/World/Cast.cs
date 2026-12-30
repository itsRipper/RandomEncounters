using BepInEx.Logging;
using EFT;
using EFT.Game.Spawning;
using EFT.Interactive;
using EFT.InventoryLogic;
using Comfort.Common;
using Diz.Binding;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using RootMotion.FinalIK;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Cast
{
    private const float SpawnTimeout = 30f;
    // From the pelvis to the wall, with room for armour on the back.
    public const float SlumpedFromWall = 0.45f;
    private const float Lift = 0.05f;
    private const int MoreRequests = 8;
    private const float BackpackDistance = 0.7f;

    private readonly GameWorld _world;
    private readonly BotsController _controller;
    private readonly BotSpawner _spawner;
    private readonly ManualLogSource _log;
    private readonly CancellationToken _token;
    private readonly Props _props;
    private readonly List<Actor> _newcomers = new();

    public Cast(GameWorld world, BotsController controller, Props props, ManualLogSource log, CancellationToken token)
    {
        _log = log;
        _props = props;
        _world = world;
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
                var actor = new Actor(bot, part, _log);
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
        return new Party(own.Group, actors, _world.MainPlayer.ProfileId);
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

        var body = CreateBody(position, facing);
        var pelvis = body.GetComponentInChildren<PlayerBones>().Pelvis.Original;
        var corpse = await DressAsync(body, pelvis, profile);
        // Bodies stay in the pose: as a ragdoll they end up kneeling or with their legs in the air.
        var posed = Pose(pelvis, fall, packed, position, facing);
        if (!posed)
        {
            corpse.HasRagdoll = true;
            corpse.TryToCreateRagdoll(false);
        }
        DebugLog.Write("RE_BODY", ("role", role.Type), ("fall", fall), ("posed", posed));

        if (backpack != null) await _props.DropAsync(backpack, position + Geometry.Heading(facing - 90f) * BackpackDistance);
        if (tooBig) await _props.DropAsync(carries!, position + Geometry.Heading(facing + 90f) * BackpackDistance);
        return corpse;
    }

    private static GameObject CreateBody(Vector3 position, float facing)
    {
        var body = Singleton<ObjectsFactory>.Instance.CreatePlayerObject(InGameBundles.PLAYER_BUNDLE_NAME);
        body.name = "RandomEncounters_Body";
        body.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, facing, 0f));
        foreach (var ik in body.GetComponentsInChildren<IK>()) ik.enabled = false;
        body.SetActive(true);
        foreach (var animator in body.GetComponentsInChildren<Animator>())
        {
            animator.Update(0f);
            animator.enabled = false;
        }
        return body;
    }

    private async Task<Corpse> DressAsync(GameObject body, Transform pelvis, Profile profile)
    {
        var side = profile.Info.Side;
        var equipment = profile.Inventory.Equipment;
        var corpse = body.AddComponent<Corpse>();
        corpse.Init(profile.Id, equipment, profile.Customization, false, _world, side, Vector3.zero, pelvis, false,
            new BindableState<Item>(null!), false, null, new MongoID(), false);
        await corpse.InitBody(profile.Customization, equipment, LayerMask.NameToLayer("Player"), side, profile.Id, false).AsManaged();
        _token.ThrowIfCancellationRequested();
        corpse.PlayerBody.UpdatePlayerRenders(EPointOfView.ThirdPerson, side);
        foreach (var collider in body.GetComponent<EFT.AssetsManager.PlayerPoolObject>().Colliders) collider.enabled = true;
        return corpse;
    }

    private bool Pose(Transform pelvis, Fall fall, bool packed, Vector3 position, float facing)
    {
        var clip = fall switch
        {
            // Flat on the back only without a backpack under it.
            Fall.Back => packed || UnityEngine.Random.value < 0.4f ? BodyClip.OnSide : BodyClip.OnBack,
            Fall.Front => UnityEngine.Random.value < 0.5f ? BodyClip.OnFront : BodyClip.Sprawled,
            _ => BodyClip.Slumped,
        };
        if (clip.Asset is not { } asset) return false;
        try
        {
            Doll.Pose(pelvis, clip, asset, fall == Fall.Slumped ? position : position + Vector3.up * Lift, facing);
            return true;
        }
        catch (Exception exception)
        {
            _log.LogError($"RE_POSE_FAILED {clip.Name} {exception}");
            return false;
        }
    }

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
