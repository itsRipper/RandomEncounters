using Comfort.Common;
using EFT;
using EFT.Ballistics;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Marks(System.Random random)
{
    private const float SpatterReach = 3f;
    private const float BulletReach = 12f;
    private const int Wounds = 5;

    private static Il2CppSystems.Effects.Effects Effects => Singleton<Il2CppSystems.Effects.Effects>.Instance;

    public void Pool(Vector3 centre, int drops, float radius)
    {
        var effects = Effects;
        for (var i = 0; i < drops; i++)
            if (Geometry.Ground(centre + Geometry.Scatter(random, radius), out var hit)) effects.EmitBloodOnEnvironment(hit.point, hit.normal);
    }

    public static void Bleed(PlayerBody body, Vector3 eyes)
    {
        var bones = body.PlayerBones;
        var renderers = new Il2CppSystem.Collections.Generic.List<BodyRenderer>();
        body.GetBodyRenderersNonAlloc(renderers);
        var chest = bones.Ribcage.Original.position;
        var belly = bones.Pelvis.Original.position;
        for (var i = 0; i < Wounds; i++)
        {
            var wound = Vector3.Lerp(belly, chest, UnityEngine.Random.Range(0.3f, 1.1f)) + UnityEngine.Random.insideUnitSphere * 0.12f;
            var sight = (wound - eyes).normalized;
            Effects.PlayerMeshesHit(renderers, wound - sight * 0.15f, sight);
        }
    }

    public void Drop(System.Numerics.Vector3 point)
    {
        if (Geometry.Ground(Geometry.ToUnity(point) + Geometry.Scatter(random, 0.15f), out var hit)) Effects.EmitBleeding(hit.point, hit.normal);
    }

    public void Spatter(Vector3 from, Vector3 direction, int drops)
    {
        var effects = Effects;
        for (var i = 0; i < drops; i++)
            if (Geometry.Hit(from, direction + UnityEngine.Random.insideUnitSphere * 0.25f, SpatterReach, out var hit))
                effects.EmitBloodOnEnvironment(hit.point, hit.normal);
    }

    public void BulletMarks(Vector3 from, Vector3 direction, float spread, int count)
    {
        var effects = Effects;
        for (var i = 0; i < count; i++)
        {
            var shot = (direction + UnityEngine.Random.insideUnitSphere * spread).normalized;
            if (!Geometry.Hit(from, shot, BulletReach, out var hit)) continue;
            var surface = hit.collider.GetComponentInParent<BallisticCollider>();
            if (surface != null) effects.Emit(surface.TypeOfMaterial, surface, hit.point, hit.normal, shot, 0f, false, true, EPointOfView.ThirdPerson);
        }
    }

    public void Blast(Vector3 position) => Effects.EmitGrenade("Grenade_indoor", position, Vector3.up, 1f);
}
