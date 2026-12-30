using System.Reflection;
using BepInEx.Logging;
using EFT;
using EFT.CameraControl;
using HarmonyLib;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Puppet
{
    private const float BlendSeconds = 0.4f;
    private const float FurthestTurn = 55f;
    private const float TurnSpeed = 90f;
    private static readonly List<Puppet> Playing = new();
    private static ManualLogSource _log = null!;

    private readonly Player _player;
    private readonly Doll _doll;
    private readonly (Vector3 Position, Quaternion Rotation)[] _before;
    private readonly (Vector3 Position, Quaternion Rotation)[] _written;
    private readonly bool[] _untouched;
    private readonly Quaternion _turn;
    private readonly BodyClip _clip;
    private readonly Perch? _perch;
    private readonly float _facing;
    private float _headYaw;
    private float _headTarget;
    private float _weight;
    private bool _ending;
    private bool _untouchedKnown;

    private Puppet(Player player, BodyClip clip, AnimationClip asset, Vector3 focus, Perch? perch)
    {
        _player = player;
        _clip = clip;
        _perch = perch;
        _doll = new Doll(player.PlayerBones.Pelvis.Original, clip, asset, UnityEngine.Random.Range(0f, asset.length),
            perch == null ? 0f : perch.Height - clip.SeatHeight);
        _before = new (Vector3, Quaternion)[_doll.Bones.Count];
        for (var i = 0; i < _before.Length; i++) _before[i] = Doll.Local(_doll.Bones[i]);
        _written = new (Vector3, Quaternion)[_before.Length];
        _untouched = new bool[_before.Length];
        _facing = perch?.Yaw ?? Geometry.Yaw(focus - player.Transform.position);
        _turn = Doll.Turn(clip, Place, _facing);
    }

    private Vector3 Place => _perch?.Surface ?? _player.Transform.position;

    public static void Install(ManualLogSource log)
    {
        _log = log;
        new AfterBodiesPatch().Enable();
    }

    public static Puppet? Play(Player player, BodyClip clip, Vector3 focus, Perch? perch)
    {
        if (clip.Asset is not { } asset) return null;
        try
        {
            var puppet = new Puppet(player, clip, asset, focus, perch);
            Playing.Add(puppet);
            return puppet;
        }
        catch (Exception exception)
        {
            _log.LogError($"RE_POSE_FAILED {clip.Name} {exception}");
            return null;
        }
    }

    public void LookAt(Vector3 point)
    {
        if (!_clip.Lively) return;
        var turn = Mathf.DeltaAngle(_facing, Geometry.Yaw(point - Place));
        _headTarget = Math.Abs(turn) > 120f ? 0f : Mathf.Clamp(turn, -FurthestTurn, FurthestTurn);
    }

    public void End() => _ending = true;

    public static void Clear()
    {
        foreach (var puppet in Playing) puppet._doll.Destroy();
        Playing.Clear();
    }

    private bool Apply(float deltaTime)
    {
        // The dead are left as they are: the ragdoll starts from this pose.
        if (_player == null || !_player.HealthController.IsAlive) return false;
        if (_ending && !_untouchedKnown) FindUntouched();
        _weight = Mathf.MoveTowards(_weight, _ending ? 0f : 1f, deltaTime / BlendSeconds);
        var weight = Mathf.SmoothStep(0f, 1f, _weight);
        _headYaw = Mathf.MoveTowards(_headYaw, _headTarget, TurnSpeed * deltaTime);
        _doll.Evaluate(deltaTime, _headYaw);
        var place = Place;
        for (var i = 0; i < _written.Length; i++)
        {
            var (position, rotation) = _doll.Local(i, place, _turn);
            if (weight < 1f)
            {
                var (livePosition, liveRotation) = _untouched[i] ? _before[i] : Doll.Local(_doll.Bones[i]);
                position = Vector3.Lerp(livePosition, position, weight);
                rotation = Quaternion.Slerp(liveRotation, rotation, weight);
            }
            _doll.Bones[i].SetLocalPositionAndRotation(position, rotation);
            _written[i] = (position, rotation);
        }
        return weight > 0f;
    }

    private void FindUntouched()
    {
        _untouchedKnown = true;
        for (var i = 0; i < _written.Length; i++)
        {
            var (position, rotation) = Doll.Local(_doll.Bones[i]);
            _untouched[i] = position == _written[i].Position && rotation == _written[i].Rotation;
        }
    }

    // Limb IK runs at script order 9997 and finger poses at 10200. The camera controller (10350) is the first thing
    // after them that runs exactly once per frame.
    private sealed class AfterBodiesPatch : ModulePatch
    {
        protected override MethodBase GetTargetMethod() => AccessTools.DeclaredMethod(typeof(PlayerCameraController), nameof(PlayerCameraController.LateUpdate));

        [PatchPostfix]
        private static void Postfix()
        {
            for (var i = Playing.Count - 1; i >= 0; i--)
            {
                var puppet = Playing[i];
                try
                {
                    if (puppet.Apply(Time.deltaTime)) continue;
                }
                catch (Exception exception) { _log.LogError($"RE_POSE_FAILED {exception}"); }
                puppet._doll.Destroy();
                Playing.RemoveAt(i);
            }
        }
    }
}
