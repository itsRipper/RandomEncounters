using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace RandomEncounters.World;

// A hidden copy of the skeleton plays the clip, so the body's own animator is never touched.
public sealed class Doll
{
    private const string BonePrefix = "Base Human";
    private const float SteepestLie = 25f;
    private const float KneeHeight = 0.07f;
    private const float AnkleHeight = 0.1f;
    private const float KneeAhead = 0.14f;
    private const float SwaySeconds = 0.12f;

    private readonly GameObject _root;
    private readonly List<Transform> _copies = new();
    private readonly List<Transform> _bones = new();
    private readonly PlayableGraph _graph;
    private readonly AnimationClipPlayable _playable;
    private readonly BodyClip _clip;
    private readonly Vector3 _centre;
    private readonly List<(Transform Bone, Quaternion Unturned)> _neck = new();
    private readonly List<(Transform Thigh, Transform Calf, Transform Foot, Vector3 Target)> _legs = new();
    private readonly List<(Transform Thigh, Transform Calf, Transform Foot, Transform Toe)> _kneeling = new();
    private float _swaying;

    public Doll(Transform pelvis, BodyClip clip, AnimationClip asset, float time, float feetDown = 0f)
    {
        _clip = clip;
        _root = new GameObject("RandomEncounters_Doll");
        try
        {
            var skeleton = new GameObject(pelvis.parent.name).transform;
            skeleton.SetParent(_root.transform, false);
            Copy(pelvis, skeleton);

            var animator = _root.AddComponent<Animator>();
            animator.applyRootMotion = false;
            _graph = PlayableGraph.Create();
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _playable = AnimationClipPlayable.Create(_graph, asset);
            AnimationPlayableOutput.Create(_graph, "pose", animator).SetSourcePlayable(_playable);
            _graph.Play();
            _graph.Evaluate(clip.Moment ?? time);

            var centre = _copies[0].position;
            _centre = new Vector3(centre.x, clip.Rise, centre.z);
            foreach (var name in new[] { "Neck", "Head" }) _neck.Add((Find(name), Find(name).localRotation));
            if (clip.Kneels)
            {
                foreach (var side in new[] { "L", "R" }) _kneeling.Add((Find(side + "Thigh1"), Find(side + "Calf"), Find(side + "Foot"), Find(side + "Toe")));
            }
            if (feetDown <= 0f) return;
            foreach (var side in new[] { "L", "R" })
            {
                var foot = Find(side + "Foot");
                _legs.Add((Find(side + "Thigh1"), Find(side + "Calf"), foot, foot.position + Vector3.down * feetDown));
            }
            ReachFloor();
        }
        catch
        {
            Destroy();
            throw;
        }
    }

    public IReadOnlyList<Transform> Bones => _bones;

    public static void Pose(Transform pelvis, BodyClip clip, AnimationClip asset, Vector3 place, float facing)
    {
        var doll = new Doll(pelvis, clip, asset, 0f);
        var turn = Turn(clip, place, facing);
        try
        {
            for (var i = 0; i < doll._bones.Count; i++)
            {
                var (position, rotation) = doll.Local(i, place, turn);
                doll._bones[i].SetLocalPositionAndRotation(position, rotation);
            }
        }
        finally { doll.Destroy(); }
    }

    public static Quaternion Turn(BodyClip clip, Vector3 place, float facing)
    {
        var normal = clip.Flat ? Geometry.LyingNormal(place, facing) : Vector3.up;
        var slope = Vector3.Angle(normal, Vector3.up) < SteepestLie ? Quaternion.FromToRotation(Vector3.up, normal) : Quaternion.identity;
        return slope * Quaternion.Euler(0f, facing - clip.Yaw, 0f);
    }

    public static (Vector3 Position, Quaternion Rotation) Local(Transform bone) => (bone.localPosition, bone.localRotation);

    public void Evaluate(float deltaTime, float headYaw)
    {
        // The turn must not add up in a clip that leaves these bones alone.
        foreach (var (bone, unturned) in _neck) bone.localRotation = unturned;
        if (_clip.Moment is { } moment)
        {
            _swaying += deltaTime;
            _playable.SetTime(moment + Mathf.Sin(_swaying) * SwaySeconds);
            _graph.Evaluate(0f);
        }
        else _graph.Evaluate(deltaTime);
        if (_clip.Kneels) Kneel();
        var turn = Quaternion.AngleAxis(headYaw / _neck.Count, Vector3.up);
        foreach (var (bone, _) in _neck) bone.rotation = turn * bone.rotation;
        ReachFloor();
    }

    public (Vector3 Position, Quaternion Rotation) Local(int bone, Vector3 place, Quaternion turn)
    {
        var copy = _copies[bone];
        if (bone > 0) return Local(copy);
        var parent = _bones[0].parent;
        return (parent.InverseTransformPoint(place + turn * (copy.position - _centre)), Quaternion.Inverse(parent.rotation) * turn * copy.rotation);
    }

    public void Destroy()
    {
        if (_graph.IsValid()) _graph.Destroy();
        if (_root != null) UnityEngine.Object.Destroy(_root);
    }

    // Hips above the knees, shins on the ground and toes pointing back.
    private void Kneel()
    {
        var (firstThigh, firstCalf, _, _) = _kneeling[0];
        var length = Vector3.Distance(firstThigh.position, firstCalf.position);
        var down = Mathf.Sqrt(length * length - KneeAhead * KneeAhead);
        _copies[0].position += Vector3.up * (KneeHeight + down - firstThigh.position.y);
        foreach (var (thigh, calf, foot, toe) in _kneeling)
        {
            var knee = thigh.position + Vector3.forward * KneeAhead + Vector3.down * down;
            var ankle = new Vector3(knee.x, AnkleHeight, knee.z - Vector3.Distance(calf.position, foot.position));
            LimbIk.Apply(thigh, calf, foot, ankle, knee);
            var pointingBack = new Vector3(0f, KneeHeight - AnkleHeight, -Vector3.Distance(foot.position, toe.position));
            foot.rotation = Quaternion.FromToRotation(toe.position - foot.position, pointingBack) * foot.rotation;
        }
    }

    private void ReachFloor()
    {
        foreach (var (thigh, calf, foot, target) in _legs)
        {
            var flat = foot.rotation;
            LimbIk.Apply(thigh, calf, foot, target, calf.position);
            foot.rotation = flat;
        }
    }

    private Transform Find(string bone) => _copies.Find(copy => copy.name == BonePrefix + bone) ?? throw new InvalidOperationException($"no bone {bone}");

    private void Copy(Transform bone, Transform parent)
    {
        var copy = new GameObject(bone.name).transform;
        copy.SetParent(parent, false);
        var (position, rotation) = Local(bone);
        copy.SetLocalPositionAndRotation(position, rotation);
        _copies.Add(copy);
        _bones.Add(bone);
        for (var i = 0; i < bone.childCount; i++)
        {
            var child = bone.GetChild(i);
            if (child.name.StartsWith(BonePrefix, StringComparison.Ordinal)) Copy(child, copy);
        }
    }
}
