using UnityEngine;

namespace RandomEncounters.World;

public sealed record Part(Vector3 Focus)
{
    public float Pose { get; init; } = 1f;
    public bool Lying { get; init; }
    public bool Unarmed { get; init; }
    public bool Rummaging { get; init; }
    public bool Wounded { get; init; }
    public BodyClip? Clip { get; init; }
    public Perch? Perch { get; init; }
    public bool Relaxed { get; init; }
    public bool Still { get; init; }
    public bool ShootsInPose { get; init; }
}
