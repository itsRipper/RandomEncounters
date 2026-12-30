using UnityEngine;

namespace RandomEncounters.World;

// A place to shoot from, behind something that hides the body and leaves head and rifle free.
public sealed record Nest(Vector3 Place, float Pose, float EyeHeight, float MuzzleHeight)
{
    private const float CoverWithin = 1.4f;
    private const float HalfWidth = 0.2f;
    private const float Shin = 0.25f;
    private const float Waist = 0.5f;
    private const float BelowMuzzle = 0.35f;

    // Heights measured on snipers holding their rifles ready.
    private static readonly (float Pose, float Eyes, float Muzzle)[] Postures = { (0f, 0.97f, 0.87f), (0.5f, 1.27f, 1.14f), (1f, 1.55f, 1.41f) };

    public Vector3 Eyes => Place + Vector3.up * EyeHeight;
    public Vector3 Muzzle => Place + Vector3.up * MuzzleHeight;

    public Part Watching(Vector3 point) => new(point) { Still = true, Pose = Pose, ShootsInPose = true };

    // The lowest posture that still sees over the cover.
    public static Nest? Behind(Vector3 place, Vector3 target)
    {
        foreach (var (pose, eyes, muzzle) in Postures)
        {
            var nest = new Nest(place, pose, eyes, muzzle);
            if (nest.Hides(target) && Geometry.Sees(nest.Muzzle, target) && Geometry.Sees(nest.Eyes, target)) return nest;
        }
        return null;
    }

    private bool Hides(Vector3 target)
    {
        var chest = Place + Vector3.up * (MuzzleHeight - BelowMuzzle);
        var side = Vector3.Cross(Vector3.up, target - Place).normalized * HalfWidth;
        return Covered(Place + Vector3.up * Shin, target) && Covered(Place + Vector3.up * Waist, target)
            && Covered(chest - side, target) && Covered(chest + side, target);
    }

    private static bool Covered(Vector3 body, Vector3 target) => Geometry.StopsBullets(body, (target - body).normalized, CoverWithin);
}
