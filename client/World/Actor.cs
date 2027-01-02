using BepInEx.Logging;
using Comfort.Common;
using EFT;
using EFT.InventoryLogic;
using RandomEncounters.Coop;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using UnityEngine;
using UnityEngine.AI;

namespace RandomEncounters.World;

public sealed class Actor
{
    private const float CheckInterval = 0.2f;
    private const float WatchInterval = 0.2f;
    private const float AttendInterval = 0.5f;
    private const float FollowInterval = 1f;
    private const float FollowDistance = 5f;
    private const float RunDistance = 12f;
    private const float OffTheMesh = 8f;
    private const float ForgetsEnemyAfter = 6f;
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
    private const float PopSeconds = 2.5f;
    private const float KnifeReach = 1.3f;
    private const float CirclingDistance = 2.4f;
    private const float RingRadius = 1.2f;
    private const float FencingInterval = 0.25f;
    private const float CirclingAngle = 35f;
    private const float CirclingPace = 0.4f;
    private const float SmallestHeadTurn = 3f;

    private static readonly Dictionary<string, Actor> OnStage = new();

    private readonly Part _firstPart;
    private readonly Broadcast _broadcast;
    private readonly Players _players;
    private readonly ManualLogSource _log;
    private readonly string _profileId;
    private Part? _part;
    private Posed? _pose;
    private float _headYaw;
    private Behaved _mood;
    private Player? _watched;
    private Player? _leader;
    private Actor? _attended;
    private Player? _target;
    private Player? _quarry;
    private Player? _opponent;
    private Vector3? _mark;
    private float _marksUntil;
    private float _nextStab;
    private float _circling;
    private Vector3? _ring;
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
    private bool _drawing;

    public Actor(BotOwner bot, Part part, Broadcast broadcast, Players players, ManualLogSource log)
    {
        Bot = bot;
        _firstPart = part;
        _broadcast = broadcast;
        _players = players;
        _log = log;
        _profileId = bot.ProfileId;
        _mood = new Behaved(_profileId, false, false);
        OnStage[_profileId] = this;
    }

    public BotOwner Bot { get; }
    public bool Alive => Bot != null && !Bot.IsDead && Bot.GetPlayer != null && Bot.GetPlayer.HealthController.IsAlive;
    public Vector3 Position => Bot.Position;
    public Vector3 Head => Bot.GetPlayer.MainParts[BodyPartType.head].Position;

    public bool InCharacter => !_released && !_fighting;

    // Bots take a few seconds until their layer runs. Before that they can only be let go.
    public bool Entered => _part != null;

    // An enemy counts only if they are not part of a scene. Players are left to the scene.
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
        if (_mark is { } mark)
        {
            Pop(mark, now);
            return;
        }
        if (_opponent != null)
        {
            Fence(_opponent, now);
            return;
        }
        if (_leader != null)
        {
            if (now < _nextStep) return;
            _nextStep = now + FollowInterval;
            var away = Vector3.Distance(_leader.Position, Position);
            if (away > FollowDistance) Go(Walkable(_leader.Position), 3f, away > RunDistance);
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

    public void Tick()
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
        else if (memory.HaveEnemy && memory.GoalEnemy is { IsVisible: true } enemy && !_players.Include(enemy.ProfileId)
            && Find(enemy.ProfileId) == null) Disturb("enemy");
    }

    // A companion drops out of character for a fight. SAIN keeps hold of a bot that is taken away before its own layers have ended.
    // EFT remembers an enemy for minutes, and the companion would stay behind for as long.
    private bool Fights() => Threatened() || (_fighting && Bot.Brain.ActiveLayerName().StartsWith(SainLayers, StringComparison.Ordinal));

    private bool Threatened()
    {
        var memory = Bot.Memory;
        return memory.IsUnderFire || (memory.HaveEnemy && memory.GoalEnemy is { } enemy &&
            (enemy.IsVisible || (enemy.HaveSeenPersonal && Time.time < enemy.PersonalLastSeenTime + ForgetsEnemyAfter)));
    }

    // Nobody bandages himself while he is in character.
    public void TreatWounds() => Bot.GetPlayer.ActiveHealthController.RemoveNegativeEffects(EBodyPart.Common);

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

    // One or two shots at a thing.
    public void ShootAt(Vector3 mark)
    {
        if (!Entered || !Ready()) return;
        _mark = mark;
        _marksUntil = Time.time + PopSeconds;
        Behave(relaxed: false, rummaging: false);
        Bot.ShootData.SetCanShootByState(true);
    }

    // Without a ring they circle the opponent, wherever that one goes.
    public void Duel(Player opponent, Vector3? ring)
    {
        if (!Ready()) return;
        (_opponent, _ring) = (opponent, ring);
        _watched = null;
        _nextStab = Time.time + UnityEngine.Random.Range(1.5f, 3.5f);
        StandUp();
    }

    public void StopDuel()
    {
        _opponent = null;
        if (Alive && !_released) Bot.StopMove();
    }

    public void StayCalm(float seconds) => _calmFrom = Math.Max(_calmFrom, Time.time + seconds);

    public void Lean(BotTiltType side) => Bot.Tilt.Set(side);

    public void GoTo(Vector3 place, bool run)
    {
        if (!Entered || !Ready()) return;
        StandUp();
        Go(place, 0.5f, run);
    }

    // Takes them off the map. Only while the player cannot see it.
    public void Vanish()
    {
        _released = true;
        OnStage.Remove(_profileId);
        EndPose();
        if (Alive) Bot.LeaveData.RemoveFromMap();
    }

    public void Resume(Part part)
    {
        HoldFire();
        _part = part;
        _nextLook = 0f;
        if (Alive && !_released) Assume();
    }

    public void Glance(Vector3 point)
    {
        if (_pose == null || _part?.Clip is not { Lively: true }) return;
        var yaw = Puppet.HeadYaw(_pose.Facing, _part.Perch?.Surface ?? Position, point);
        if (Math.Abs(yaw - _headYaw) < SmallestHeadTurn) return;
        _headYaw = yaw;
        _broadcast.Show(new HeadTurned(_profileId, yaw));
    }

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

    private void Pop(Vector3 mark, float now)
    {
        var aiming = Bot.AimingManager.CurrentAiming;
        if (now > _marksUntil)
        {
            _mark = null;
            _nextLook = 0f;
            Bot.ShootData.EndShoot();
            aiming.LoseTarget();
            return;
        }
        Bot.Steering.LookToPoint(mark);
        aiming.SetTarget(new BotAimTarget(mark, true, default));
        Bot.AimingManager.NodeUpdate();
        if (aiming.IsReady && Bot.ShootData.Shoot()) _marksUntil = Math.Min(_marksUntil, now + 0.3f);
    }

    // Around each other just out of reach, then one step in for the strike.
    private void Fence(Player opponent, float now)
    {
        if (opponent == null || !opponent.HealthController.IsAlive)
        {
            StopDuel();
            return;
        }
        var weapons = Bot.WeaponManager;
        if (!weapons.IsMelee || weapons.Melee.KnifeController == null)
        {
            DrawKnife();
            return;
        }
        Bot.Steering.LookToPoint(opponent.MainParts[BodyPartType.body].Position, 360f);
        if (now < _nextStep) return;
        _nextStep = now + FencingInterval;
        var away = Vector3.Distance(opponent.Position, Position);
        if (now < _nextStab)
        {
            var side = Quaternion.Euler(0f, _circling, 0f) * ((_ring ?? Position) - opponent.Position).normalized;
            Bot.SetTargetMoveSpeed(CirclingPace);
            Bot.GoToPoint(_ring + side * RingRadius ?? opponent.Position + side * CirclingDistance, false, 0.2f, false, true, true, false, false);
            return;
        }
        if (away > KnifeReach)
        {
            Bot.SetTargetMoveSpeed(1f);
            Bot.GoToPoint(opponent.Position, false, KnifeReach * 0.8f, false, true, true, false, false);
            return;
        }
        Bot.StopMove();
        if (!weapons.Melee.KnifeController.MakeKnifeKick()) return;
        _nextStab = now + UnityEngine.Random.Range(1.2f, 3f);
        _circling = UnityEngine.Random.value < 0.5f ? CirclingAngle : -CirclingAngle;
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
        Behave(part is { Relaxed: true, Unarmed: false }, part.Rummaging);
        LookAt(part.Focus);
    }

    private void PlayClip()
    {
        if (_part!.Clip == null) return;
        var facing = _part.Perch?.Yaw ?? Geometry.Yaw(_part.Focus - Position);
        _headYaw = 0f;
        _pose = new Posed(_profileId, _part.Clip.Name, facing, _part.Perch is { } perch ? Geometry.ToPure(perch.Surface) : null, _part.Perch?.Height ?? 0f);
        _broadcast.Show(_pose);
    }

    private void EndPose()
    {
        if (_pose == null) return;
        _pose = null;
        _broadcast.Show(new StoodUp(_profileId));
    }

    private void LookAt(Vector3 point, float speed = 140f)
    {
        Bot.Steering.LookToPoint(point, speed);
        Glance(point);
    }

    private void Behave(bool relaxed, bool rummaging)
    {
        var movement = Bot.GetPlayer.MovementContext;
        movement.PlayerAnimatorEnableLoot(rummaging);
        // Hands that are still being filled have no animator yet. The next look around tries again.
        if (Bot.GetPlayer.HandsAnimator != null) movement.SetPatrol(relaxed);
        if (_mood.Relaxed == relaxed && _mood.Rummaging == rummaging) return;
        _mood = new Behaved(_profileId, relaxed, rummaging);
        _broadcast.Tell(_mood);
    }

    // EFT drops a change of weapon that is asked for while another one is still going on.
    private void PutWeaponAway()
    {
        _wantsWeapon = false;
        // Asked directly, because EFT's own SetEmptyHands and ChangeToMelee end up in the wrong method of Fika's bots.
        Bot.GetPlayer.Proceed(true, new Action<Result<IEmptyHandsController>>(_ =>
        {
            if (_wantsWeapon && Alive) Bot.WeaponManager.Selector.TakeMainWeapon();
        }), true);
    }

    private void DrawKnife()
    {
        var weapons = Bot.WeaponManager;
        if (_drawing || weapons.Reload.Reloading) return;
        var knife = Bot.GetPlayer.Inventory.Equipment.GetSlot(EquipmentSlot.Scabbard).ContainedItem?.GetItemComponent<KnifeComponent>();
        if (knife == null) return;
        _drawing = true;
        Bot.GetPlayer.Proceed(knife, new Action<Result<IKnifeController>>(drawn =>
        {
            _drawing = false;
            if (!drawn.Succeed || !Alive) return;
            weapons.Selector._lastEquipmentSlot = EquipmentSlot.Scabbard;
            weapons.UpdateHandsController(drawn.Value.Cast<IHandsController>(), out _);
        }), true);
    }

    private void TakeWeapon()
    {
        _wantsWeapon = true;
        Bot.WeaponManager.Selector.TakeMainWeapon();
    }

    private void StandUp()
    {
        EndPose();
        Behave(relaxed: false, rummaging: false);
        if (Bot.BotLay.IsLay) Bot.BotLay.IsLay = false;
        Bot.SetPose(1f);
    }

    // Some exits lie beside the navmesh, and EFT does not move a bot at all towards a place it cannot reach.
    private static Vector3 Walkable(Vector3 place) => NavMesh.SamplePosition(place, out var hit, OffTheMesh, NavMesh.AllAreas) ? hit.position : place;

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
