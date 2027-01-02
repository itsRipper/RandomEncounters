using Comfort.Common;
using EFT;
using EFT.Ballistics;
using RandomEncounters.Coop;
using RandomEncounters.Pure;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Marks(System.Random random, Broadcast broadcast)
{
    private const float SpatterReach = 3f;
    private const float SpatterSpread = 0.25f;
    private const float BulletReach = 12f;
    private const float DropSpread = 0.15f;
    private const int Wounds = 5;

    private static Il2CppSystems.Effects.Effects Effects => Singleton<Il2CppSystems.Effects.Effects>.Instance;

    public void Pool(Vector3 centre, int drops, float radius) => Show(MarkKind.Pool, centre, Vector3.zero, drops, radius);

    public void Drop(System.Numerics.Vector3 point) => Show(MarkKind.Drop, Geometry.ToUnity(point), Vector3.zero, 1, DropSpread);

    public void Spatter(Vector3 from, Vector3 direction, int drops) => Show(MarkKind.Spatter, from, direction, drops, SpatterSpread);

    public void BulletMarks(Vector3 from, Vector3 direction, float spread, int count) => Show(MarkKind.Bullets, from, direction, count, spread);

    public void Blast(Vector3 position) => Show(MarkKind.Blast, position, Vector3.zero, 1, 0f);

    public void Bloody(Actor actor)
    {
        if (actor.Alive) broadcast.Show(new Bloodied(actor.Bot.ProfileId));
    }

    public static void Paint(Mark mark)
    {
        var random = new System.Random(mark.Seed);
        var position = Geometry.ToUnity(mark.Position);
        var direction = Geometry.ToUnity(mark.Direction);
        var effects = Effects;
        if (mark.Kind == MarkKind.Blast)
        {
            effects.EmitGrenade("Grenade_indoor", position, Vector3.up, 1f);
            return;
        }
        for (var i = 0; i < mark.Count; i++)
        {
            switch (mark.Kind)
            {
                case MarkKind.Pool when Geometry.Ground(position + Geometry.Scatter(random, mark.Spread), out var hit):
                    effects.EmitBloodOnEnvironment(hit.point, hit.normal);
                    break;
                case MarkKind.Drop when Geometry.Ground(position + Geometry.Scatter(random, mark.Spread), out var hit):
                    effects.EmitBleeding(hit.point, hit.normal);
                    break;
                case MarkKind.Spatter when Geometry.Hit(position, direction + Geometry.InsideSphere(random) * mark.Spread, SpatterReach, out var hit):
                    effects.EmitBloodOnEnvironment(hit.point, hit.normal);
                    break;
                case MarkKind.Bullets:
                    Hit(effects, position, (direction + Geometry.InsideSphere(random) * mark.Spread).normalized);
                    break;
            }
        }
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

    private static void Hit(Il2CppSystems.Effects.Effects effects, Vector3 from, Vector3 shot)
    {
        if (!Geometry.Hit(from, shot, BulletReach, out var hit)) return;
        var surface = hit.collider.GetComponentInParent<BallisticCollider>();
        if (surface != null) effects.Emit(surface.TypeOfMaterial, surface, hit.point, hit.normal, shot, 0f, false, true, EPointOfView.ThirdPerson);
    }

    private void Show(MarkKind kind, Vector3 position, Vector3 direction, int count, float spread) =>
        broadcast.Show(new Painted(new Mark(kind, Geometry.ToPure(position), Geometry.ToPure(direction), count, spread, random.Next())));
}
