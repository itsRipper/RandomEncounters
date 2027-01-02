using Comfort.Common;
using Diz.Binding;
using Diz.Jobs;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using RandomEncounters.Pure;
using RootMotion.FinalIK;
using SPTushonka.Reflection.Il2Cpp;
using UnityEngine;

namespace RandomEncounters.World;

// Puts things and bodies into the world. In co-op every machine does this for itself.
public sealed class Stagehand(GameWorld world, Players players, CancellationToken token) {
    private const float Lift = 0.05f;
    private const float AboveGround = 0.005f;

    private readonly List<GameObject> _casings = new();

    public async Task<LootItem> DropAsync(Item item, Vector3 position, float yaw) {
        await LoadAsync(item);
        var loot = world.ThrowItem(item, players.Nearest(position).Cast<IPlayer>(), position, Quaternion.Euler(0f, yaw, 0f), Vector3.zero, Vector3.zero, false, true, 0f);
        return loot != null ? loot : throw new InvalidOperationException($"could not drop {item.TemplateId}");
    }

    public async Task ScatterAsync(CasingsScattered casings) {
        var random = new System.Random(casings.Seed);
        var round = Props.Create(casings.Ammo);
        await LoadAsync(round);
        for (var i = 0; i < casings.Count; i++) {
            if (!Geometry.Ground(Geometry.ToUnity(casings.Place) + Geometry.Scatter(random, casings.Radius), out var ground)) continue;
            var casing = Singleton<ObjectsFactory>.Instance.CreateItem(round, false);
            if (casing == null) return;
            _casings.Add(casing);
            casing.GetComponent<EFT.AssetsManager.AmmoPoolObject>()?.SetUsed(true);
            casing.transform.SetPositionAndRotation(ground.point + ground.normal * AboveGround,
                Quaternion.FromToRotation(Vector3.up, ground.normal) * Quaternion.Euler(0f, random.Next(360), 0f));
            casing.SetActive(true);
        }
    }

    public async Task<Corpse> LayAsync(Profile profile, Vector3 position, float facing, BodyClip clip) {
        await LoadAsync(profile.GetAllPrefabPaths(false).ToManagedList());
        var body = CreateBody(position, facing);
        var pelvis = body.GetComponentInChildren<PlayerBones>().Pelvis.Original;
        var corpse = await DressAsync(body, pelvis, profile);
        if (clip.Asset is { } asset) Doll.Pose(pelvis, clip, asset, clip.Flat ? position + Vector3.up * Lift : position, facing);
        else {
            // Only the fallback: as a ragdoll they end up kneeling or with their legs in the air.
            corpse.HasRagdoll = true;
            corpse.TryToCreateRagdoll(false);
        }
        return corpse;
    }

    public async Task LoadAsync(Item root) {
        var resources = new List<ResourceKey>();
        foreach (var item in root.GetAllItems())
            foreach (var resource in item.Template.AllResources) resources.Add(resource);
        await LoadAsync(resources);
    }

    public void Clear() {
        foreach (var casing in _casings) if (casing != null) EFT.AssetsManager.AssetPoolObject.ReturnToPool(casing, true);
        _casings.Clear();
    }

    private async Task LoadAsync(List<ResourceKey> resources) {
        await Singleton<ObjectsFactory>.Instance.LoadBundlesAndCreatePools(ObjectsFactory.PoolsCategory.Raid, ObjectsFactory.AssemblyType.Local,
            resources.ToIl2CppList().Cast<Il2CppSystem.Collections.Generic.ICollection<ResourceKey>>(), JobYieldPriority.Low, null,
            ObjectsFactory.DefaultCancellationToken).AsManaged();
        token.ThrowIfCancellationRequested();
    }

    private static GameObject CreateBody(Vector3 position, float facing) {
        var body = Singleton<ObjectsFactory>.Instance.CreatePlayerObject(InGameBundles.PLAYER_BUNDLE_NAME);
        body.name = "RandomEncounters_Body";
        body.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, facing, 0f));
        foreach (var ik in body.GetComponentsInChildren<IK>()) ik.enabled = false;
        body.SetActive(true);
        foreach (var animator in body.GetComponentsInChildren<Animator>()) {
            animator.Update(0f);
            animator.enabled = false;
        }
        return body;
    }

    private async Task<Corpse> DressAsync(GameObject body, Transform pelvis, Profile profile) {
        var side = profile.Info.Side;
        var equipment = profile.Inventory.Equipment;
        var corpse = body.AddComponent<Corpse>();
        corpse.Init(profile.Id, equipment, profile.Customization, false, world, side, Vector3.zero, pelvis, false,
            new BindableState<Item>(null!), false, null, new MongoID(), false);
        await corpse.InitBody(profile.Customization, equipment, LayerMask.NameToLayer("Player"), side, profile.Id, false).AsManaged();
        token.ThrowIfCancellationRequested();
        corpse.PlayerBody.UpdatePlayerRenders(EPointOfView.ThirdPerson, side);
        foreach (var collider in body.GetComponent<EFT.AssetsManager.PlayerPoolObject>().Colliders) collider.enabled = true;
        return corpse;
    }
}
