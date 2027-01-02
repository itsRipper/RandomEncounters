using EFT;
using RandomEncounters.Coop;
using RandomEncounters.Pure;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class LostRookie : Encounter {
    private const float HeardAt = 35f;
    private const float NoticesAt = 15f;
    private const float ExitReach = 10f;
    private const float HandoverReach = 6f;
    private const float BehindAtMost = 25f;
    private const float LongestWait = 3f;
    private const float LooksInterval = 0.5f;

    private readonly Stage _stage;
    private readonly Party _party;
    private readonly Handle _prompt;
    private Player? _leader;
    private bool _paid;
    private float _nextCall;
    private float _nextLook;
    private float? _atExitSince;

    private LostRookie(Stage stage, Party party) {
        _stage = stage;
        _party = party;
        party.BefriendPlayers();
        _prompt = stage.Broadcast.Ask(party.Lead.Position, "Lead to an extraction", Need.Nothing, (player, _) => Lead(player));
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot) {
        if (stage.Survey.WaysOut.Count == 0) throw new StagingException("no extraction to go to");
        var approach = stage.Survey.Approach(spot.Position);
        var entrance = approach is { Count: > 1 } ? Geometry.ToUnity(approach[^2]) : spot.Position + Vector3.forward;
        var party = await stage.Cast.SpawnAsync(stage.AnyPmc with { Difficulty = BotDifficulty.easy }, spot.Position,
            new Part(entrance + Geometry.EyeLevel) { Unarmed = true, Clip = BodyClip.Afraid }, prisoner: true);
        return new LostRookie(stage, party);
    }

    public override bool Tick() {
        _party.Tick();
        if (!_party.Alive) return false;
        if (_leader is null) {
            if (_party.Hurt) {
                _party.Release();
                return false;
            }
            Call(_stage.NearestTo(_party));
            return true;
        }
        var distance = Players.Lives(_leader) ? _party.DistanceTo(_leader.Position) : Stage.Never;
        if (!_paid && Time.time > _nextLook) {
            _nextLook = Time.time + LooksInterval;
            if (distance > BehindAtMost || !_stage.Survey.AtAnExit(_leader.Position, ExitReach)) _atExitSince = null;
            else if (ReadyToPay(distance)) Pay(_leader);
        }
        if (distance < PartingRange) return true;
        _party.Release();
        return false;
    }

    public override void End() => _prompt.End();

    private void Call(Player player) {
        var distance = _party.DistanceTo(player.Position);
        if (distance < NoticesAt) _party.Lead.Glance(Stage.EyesOf(player));
        if (distance > HeardAt || Time.time < _nextCall) return;
        _nextCall = _stage.TimeIn(7f, 13f);
        _party.Lead.Say(_stage.Pick(EPhraseTrigger.NeedHelp, EPhraseTrigger.DontKnow, EPhraseTrigger.Cooperation), EPhraseTrigger.NeedHelp);
    }

    private void Lead(Player player) {
        _leader = player;
        _prompt.End();
        _party.Lead.Say(EPhraseTrigger.Roger, EPhraseTrigger.GoodWork);
        _party.Lead.Follow(player);
    }

    // The shortest countdown takes eight seconds, so somebody who cannot get closer pays from where they are.
    private bool ReadyToPay(float distance) {
        _atExitSince ??= Time.time;
        return distance < HandoverReach || Time.time > _atExitSince + LongestWait;
    }

    private void Pay(Player leader) {
        _paid = true;
        _party.Lead.Say(EPhraseTrigger.GoodWork);
        _party.Lead.Gesture(EInteraction.OkGesture);
        _stage.Give(leader.Position, Loot.Valuable(_stage.Random), Loot.Valuable(_stage.Random), Loot.Cash(_stage.Random));
    }
}
