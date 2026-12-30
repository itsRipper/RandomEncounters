using System.Numerics;

namespace RandomEncounters.Pure;

// Bone lengths are kept. A target out of reach is clamped instead of stretching the limb.
public static class TwoBoneIk
{
    public static (Vector3 Middle, Vector3 Tip) Solve(Vector3 root, float upperLength, float lowerLength, Vector3 target, Vector3 poleHint)
    {
        const float Epsilon = 1e-5f;
        var toTarget = target - root;
        var distance = toTarget.Length();
        var reach = Math.Min(Math.Max(distance, Math.Abs(upperLength - lowerLength) + Epsilon), upperLength + lowerLength - Epsilon);
        var axis = distance > Epsilon ? toTarget / distance : Vector3.UnitZ;

        // Bend direction: the pole hint with its component along the limb removed.
        var toPole = poleHint - root;
        var bend = toPole - axis * Vector3.Dot(toPole, axis);
        if (bend.LengthSquared() < Epsilon)
        {
            var fallback = Math.Abs(axis.Y) < 0.99f ? Vector3.UnitY : Vector3.UnitX;
            bend = fallback - axis * Vector3.Dot(fallback, axis);
        }
        bend = Vector3.Normalize(bend);

        // Law of cosines: distance from the root to the middle joint's projection on the limb.
        var along = (upperLength * upperLength - lowerLength * lowerLength + reach * reach) / (2f * reach);
        var height = MathF.Sqrt(Math.Max(0f, upperLength * upperLength - along * along));
        return (root + axis * along + bend * height, root + axis * reach);
    }
}
