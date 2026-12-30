using BepInEx.Logging;
using Comfort.Common;
using EFT;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Actor
{
    private const float CheckInterval = 0.2f;
    private const float WatchInterval = 0.2f;
    private const float AttendInterval = 0.5f;
    private const float FollowInterval = 1f;
    private const float FollowDistance = 5f;
    private const float RunDistance = 12f;
    private const float GlanceChance = 0.35f;
    private const float FieldOfView = 80f;
    private const float HearingRange = 3f;
    private const float LayerTimeout = 5f;
    private const float AimInterval = 0.2f;
    private const float EchoSeconds = 6f;
    private const float LeavesHideAfter = 6f;
    private const float ChargeInterval = 0.3f;
    private const float LongestCharge = 12f;
    private const string SainLayers = "SAIN";

    private static readonly Dictionary<string, Actor> OnStage = new();

    private readonly Part _firstPart;
    private readonly ManualLogSource _log;
    private readonly string _profileId;
    private Part? _part;
    private Puppet? _puppet;
    private Player? _watched;
    private Player? _leader;
    private Actor? _attended;
    private Player? _target;
    private Player? _quarry;
    private float _chargesUntil;
    private Vector3 _targetSeenAt;
    private float _patience;
    private float _lastSight;
    private float _lastClear;
    private float _nextSight;
    private bool _inSight;
    private bool _wantsWeapon;
    private BodyPartType _aimPart = BodyPartType.body;
    private float _calmFrom;
    private bool _fighting;
    private float _attendUntil;
    private float _health;
    private float _nextLook;
    private float _nextStep;
    private float _nextCheck;
    private float _missingSince;
    private bool _released;
    private bool _couldStandBy;

    public Actor(BotOwner bot, Part part, ManualLogSource log)
    {
        Bot = bot;
        _firstPart = part;
        _log = log;
        _profileId = bot.ProfileId;
        OnStage[_profileId] = this;
    }

    public BotOwner Bot { get; }
    public bool Alive => Bot != null && !Bot.IsDead && Bot.GetPlayer != null && Bot.GetPlayer.HealthController.IsAlive;
    public Vector3 Position => Bot.Position;
    public Vector3 Head => Bot.GetPlayer.MainParts[BodyPartType.head].Position;

    public bool InCharacter => !_released && !_fighting;

    // An enemy counts only if they are not part of a scene. The player is left to the scene.
    public bool Disturbed { get; private set; }
    public bool Hurt { get; private set; }

    public static Actor? Find(string profileId) => OnStage.TryGetValue(profileId, out var actor) ? actor : null;

    public static void Clear() => OnStage.Clear();

    public void Enter()
    {
        if (_part == null)
        {
            _part = _firstPart;
            _couldStandBy = Bot.StandBy.CanDoStandBy;
            if (_part.Wounded)
            {
                Bot.GetPlayer.ActiveHealthController.DoFracture(EBodyPart.LeftLeg);
                Bot.GetPlayer.ActiveHealthController.DoFracture(EBodyPart.RightLeg);
            }
            if (_part.Unarmed) PutWeaponAway();
            PlayClip();
            _health = Health();
            // Reports every shot to the priest who leads the group, and fails where there is none.
            if (Bot.IsRole(WildSpawnType.sectantWarrior)) Bot.ShootData.OnTriggerPressedField = null!;
        }
        // Standby would walk the bot to the next cover point once nobody is near.
        Bot.StandBy.Activate();
        Bot.StandBy.CanDoStandBy = false;
        Bot.StopMove();
        Assume();
    }

    public void Perform()
    {
        if (_part == null || !Alive) return;
        var now = Time.time;
        if (_target != null)
        {
            Fire(now);
            return;
        }
        if (_quarry != null)
        {
            Chase(now);
            return;
        }
        if (_leader != null)
        {
            if (now < _nextStep) return;
            _nextStep = now + FollowInterval;
            var away = Vector3.Distance(_leader.Position, Position);
            if (away > FollowDistance) Go(_leader.Position, 3f, away > RunDistance);
            else Bot.Steering.LookToDirection(_leader.LookDirection);
            return;
        }
        if (now < _nextLook) return;
        if (_watched != null)
        {
            _nextLook = now + WatchInterval;
            LookAt(_watched.Position + Vector3.up * 1.3f);
            return;
        }
        if (now < _attendUntil && _attended is { Alive: true })
        {
            _nextLook = Math.Min(now + AttendInterval, _attendUntil);
            LookAt(_attended.Head);
            return;
        }
        _nextLook = now + UnityEngine.Random.Range(2.5f, 7f);
        // Something else may have changed the pose, for example a hit.
        Assume();
        var glance = !_part.Still && UnityEngine.Random.value < GlanceChance;
        LookAt(glance ? _part.Focus + UnityEngine.Random.insideUnitSphere * 4f : _part.Focus, glance ? 90f : 140f);
    }

    public void Tick(string playerId)
    {
        if (_leader != null && !_released && Alive) _fighting = Fights();
        if (_released || Hurt || Time.time < _nextCheck) return;
        _nextCheck = Time.time + CheckInterval;
        if (!Alive)
        {
            Hurt = true;
            Disturb("dead");
            return;
        }
        if (_part == null)
        {
            ReportMissingLayer();
            return;
        }
        if (Health() < _health - 1f)
        {
            Hurt = true;
            Disturb("hurt");
            return;
        }
        // Their own shots can count as being under fire.
        if (Disturbed || _target != null || Time.time < _calmFrom) return;
        var memory = Bot.Memory;
        if (memory.IsUnderFire) Disturb("under_fire");
        else if (memory.HaveEnemy && memory.GoalEnemy is { IsVisible: true } enemy && enemy.ProfileId != playerId && Find(enemy.ProfileId) == null) Disturb("enemy");
    }

    // A companion drops out of character for a fight. SAIN keeps hold of a bot that is taken away before its own layers have ended.
    private bool Fights() => Bot.Memory.HaveEnemy || (_fighting && Bot.Brain.ActiveLayerName().StartsWith(SainLayers, StringComparison.Ordinal));

    private void Disturb(string reason)
    {
        if (!Disturbed) DebugLog.Write("RE_DISTURBED", ("role", Bot != null ? Bot.Profile.Info.Settings.Role : "gone"), ("reason", reason));
        Disturbed = true;
    }

    public bool HurtBy(Player player) => Alive && Bot.GetPlayer.LastAggressor?.ProfileId == player.ProfileId;

    public bool Sees(Player player)
    {
        if (!Alive) return false;
        var eyes = player.MainParts[BodyPartType.head].Position;
        var offset = eyes - Head;
        return (offset.magnitude < HearingRange || Vector3.Angle(Bot.LookDirection, offset) < FieldOfView) && Geometry.Sees(Head, eyes);
    }

    public void Watch(Player? player)
    {
        if (_watched == player) return;
        _watched = player;
        _nextLook = 0f;
        if (!Alive || _released || _part == null) return;
        if (player == null)
        {
            if (_part.Unarmed) PutWeaponAway();
            PlayClip();
            Assume();
            return;
        }
        StandUp();
        if (_part is { Relaxed: true, Unarmed: true }) TakeWeapon();
    }

    public void Attend(Actor other)
    {
        if (_part is not { Still: false } || _watched != null) return;
        _attended = other;
        _attendUntil = Time.time + UnityEngine.Random.Range(2f, 4.5f);
        _nextLook = Time.time + UnityEngine.Random.Range(0.1f, 0.7f);
    }

    public void Follow(Player leader)
    {
        _leader = leader;
        _part = new Part(leader.Position);
        if (!Alive || _released) return;
        StandUp();
        TakeWeapon();
    }

    // EFT sends somebody who does not see their enemy to cover, often far away, so they come into view first.
    // Then they shoot from there for as long as the patience lasts. Without any, EFT's own fight takes over at once.
    public void Charge(Player target, float patience)
    {
        if (!Ready()) return;
        _quarry = target;
        _patience = patience;
        _chargesUntil = Time.time + LongestCharge;
        _nextStep = 0f;
        StandUp();
    }

    // Shoots from where they stand, unlike EFT's own fight, which starts with a run for cover.
    // Returns to that fight once the target has been out of sight for longer than the patience lasts.
    public void Shoot(Player target, float patience)
    {
        if (!Ready()) return;
        _target = target;
        _targetSeenAt = target.Position;
        _patience = patience;
        _lastSight = _lastClear = Time.time;
        _nextSight = 0f;
        StandUp();
        if (_part!.ShootsInPose) Bot.SetPose(_part.Pose);
        // EFT allows shooting only after a change of movement, which somebody who never took a step has not had.
        Bot.ShootData.SetCanShootByState(true);
        if (_part.Unarmed) TakeWeapon();
    }

    public void Resume(Part part)
    {
        HoldFire();
        _part = part;
        _nextLook = 0f;
        if (Alive && !_released) Assume();
    }

    public void Glance(Vector3 point) => _puppet?.LookAt(point);

    // Voices differ in what they can say, so the first line this one knows is used.
    public void Say(params EPhraseTrigger[] phrases)
    {
        if (!Alive) return;
        var player = Bot.GetPlayer;
        foreach (var phrase in phrases)
        {
            player.Say(phrase, true, 0f, 0, 100, false, 0);
            if (player.Speaker.Speaking) return;
            // SAIN stops its bots from saying anything it has not chosen itself, but only in Player.Say.
            player.Speaker.Play(phrase, player.HealthStatus | ETagStatus.Unaware, true);
            if (player.Speaker.Speaking) return;
        }
    }

    public void Gesture(EInteraction gesture)
    {
        if (Alive) Bot.GetPlayer.MovementContext.SetInteractInHands(gesture);
    }

    public void Release()
    {
        if (_released) return;
        _released = true;
        OnStage.Remove(_profileId);
        HoldFire();
        if (!Alive || _part == null) return;
        StandUp();
        if (_part.Unarmed) TakeWeapon();
        Bot.StandBy.CanDoStandBy = _couldStandBy;
    }

    // Whoever has not entered the scene yet cannot act in it and fights the way EFT wants.
    private bool Ready()
    {
        if (_part == null) Release();
        return Alive && !_released;
    }

    private void Chase(float now)
    {
        if (now < _nextStep) return;
        _nextStep = now + ChargeInterval;
        var quarry = _quarry!;
        if (now < _chargesUntil && quarry != null && !Geometry.Sees(Head, quarry.MainParts[BodyPartType.body].Position))
        {
            Go(quarry.Position, 1f, true);
            return;
        }
        Bot.StopMove();
        Bot.Sprint(false);
        _quarry = null;
        if (quarry != null && _patience > 0f) Shoot(quarry, _patience);
        else Release();
    }

    private void Fire(float now)
    {
        var target = _target!;
        if (target == null || !target.HealthController.IsAlive)
        {
            HoldFire();
            return;
        }
        var aim = target.MainParts[_aimPart].Position;
        if (now >= _nextSight)
        {
            _nextSight = now + AimInterval;
            _aimPart = Geometry.Sees(Head, target.MainParts[BodyPartType.body].Position) ? BodyPartType.body : BodyPartType.head;
            aim = target.MainParts[_aimPart].Position;
            var clear = Geometry.SeesThroughLeaves(Head, aim);
            if (clear) _lastClear = now;
            // Leaves do not stop somebody who has just seen where the target went.
            _inSight = clear || (now < _lastClear + LeavesHideAfter && Geometry.Sees(Head, aim));
            if (_inSight) (_lastSight, _targetSeenAt) = (now, aim);
            else
            {
                Bot.ShootData.EndShoot();
                Bot.Steering.LookToPoint(_targetSeenAt);
            }
        }
        if (now > _lastSight + _patience)
        {
            Release();
            return;
        }
        if (!_inSight) return;
        var aiming = Bot.AimingManager.CurrentAiming;
        aiming.SetTarget(new BotAimTarget(aim, true, default));
        Bot.AimingManager.NodeUpdate();
        if (aiming.IsReady) Bot.ShootData.Shoot();
    }

    private void HoldFire()
    {
        if (_target == null) return;
        _target = null;
        _calmFrom = Time.time + EchoSeconds;
        if (!Alive) return;
        Bot.ShootData.EndShoot();
        Bot.AimingManager.CurrentAiming.LoseTarget();
    }

    private void Assume()
    {
        var part = _part!;
        if (Bot.BotLay.IsLay != part.Lying) Bot.BotLay.IsLay = part.Lying;
        if (!part.Lying) Bot.SetPose(part.Pose);
        Bot.GetPlayer.MovementContext.PlayerAnimatorEnableLoot(part.Rummaging);
        Relax(part is { Relaxed: true, Unarmed: false });
        LookAt(part.Focus);
    }

    private void PlayClip()
    {
        if (_part!.Clip != null) _puppet = Puppet.Play(Bot.GetPlayer, _part.Clip, _part.Focus, _part.Perch);
    }

    private void LookAt(Vector3 point, float speed = 140f)
    {
        Bot.Steering.LookToPoint(point, speed);
        _puppet?.LookAt(point);
    }

    private void Relax(bool relaxed)
    {
        // Hands that are still being filled have no animator yet. The next look around tries again.
        if (Bot.GetPlayer.HandsAnimator != null) Bot.GetPlayer.MovementContext.SetPatrol(relaxed);
    }

    // EFT drops a change of weapon that is asked for while another one is still going on.
    private void PutWeaponAway()
    {
        _wantsWeapon = false;
        Bot.GetPlayer.SetEmptyHands(new Action<Result<IEmptyHandsController>>(_ =>
        {
            if (_wantsWeapon && Alive) Bot.WeaponManager.Selector.TakeMainWeapon();
        }));
    }

    private void TakeWeapon()
    {
        _wantsWeapon = true;
        Bot.WeaponManager.Selector.TakeMainWeapon();
    }

    private void StandUp()
    {
        _puppet?.End();
        _puppet = null;
        Relax(false);
        Bot.GetPlayer.MovementContext.PlayerAnimatorEnableLoot(false);
        if (Bot.BotLay.IsLay) Bot.BotLay.IsLay = false;
        Bot.SetPose(1f);
    }

    private void Go(Vector3 target, float reach, bool run)
    {
        Bot.SetPose(1f);
        Bot.SetTargetMoveSpeed(run ? 1f : 0.6f);
        Bot.GoToPoint(target, true, reach, false, true, true, false, false);
        Bot.Sprint(run);
        Bot.Steering.LookToMovingDirection();
    }

    private float Health() => Bot.GetPlayer.HealthController.GetBodyPartHealth(EBodyPart.Common, false).Current;

    private void ReportMissingLayer()
    {
        if (Bot.BotState != EBotState.Active || _missingSince < 0f) return;
        if (_missingSince == 0f) _missingSince = Time.time;
        if (Time.time < _missingSince + LayerTimeout) return;
        _missingSince = -1f;
        _log.LogWarning(TraceLine.Format("RE_NO_LAYER", ("brain", Bot.Brain.BaseBrain.ShortName()), ("active", Bot.Brain.ActiveLayerName())));
    }
}
