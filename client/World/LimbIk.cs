using RandomEncounters.Pure;
using UnityEngine;

namespace RandomEncounters.World;

public static class LimbIk
{
    public static void Apply(Transform upper, Transform lower, Transform tip, Vector3 target, Vector3 poleHint)
    {
        var (middle, end) = TwoBoneIk.Solve(
            Geometry.ToPure(upper.position),
            Vector3.Distance(upper.position, lower.position),
            Vector3.Distance(lower.position, tip.position),
            Geometry.ToPure(target),
            Geometry.ToPure(poleHint));
        Swing(upper, lower.position, Geometry.ToUnity(middle));
        Swing(lower, tip.position, Geometry.ToUnity(end));
    }

    private static void Swing(Transform bone, Vector3 childPosition, Vector3 wanted) =>
        bone.rotation = Quaternion.FromToRotation(childPosition - bone.position, wanted - bone.position) * bone.rotation;
}
