using EFT;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

// Nobody explains him: seen twice, gone twice, and very rarely he comes back a third time.
public sealed class Stalker : Encounter {
    private const int Appearances = 2;
    private const int AttackChance = 20;
    private const float Nearest = 30f;
    private const float Furthest = 75f;
    private const float AttacksFrom = 25f;
    private const float AttacksWithin = 50f;
    private const float HeightReach = 10f;
    private const float InView = 14f;
    private const float OutOfView = 55f;
    private const float NotBehind = 120f;
    private const float NoticedAfter = 0.7f;
    private const float LeavesBefore = 18f;
    private const float HiddenFor = 0.6f;
    private const float HidingReach = 14f;
    private const float LookInterval = 0.1f;
    private const float SearchInterval = 1.5f;
    private const float WaitsFor = 20f;
    private const int MostTries = 8;
    private const float SideStep = 0.6f;
    private const float Patience = 8f;
    private const int PlacesPerSearch = 12;

    private readonly Stage _stage;
    private Player _victim;
    private Party? _party;
    private bool _arriving;
    private bool _leaving;
    private int _seen;
    private int _tries;
    private float _appearsAt;
    private float _nextLook;
    private float _noticed;
    private float _hidden;
    private float _givesUpAt;
    private float _nextSearch;
    private Vector3? _hide;

    private Stalker(Stage stage) {
        _stage = stage;
        _victim = stage.Player;
        _appearsAt = stage.Nearest ? Time.time : stage.TimeIn(90f, 300f);
    }

    // He is where his victim is, so the spot only decides that there is one.
    public static Task<Encounter> StageAsync(Stage stage, Spot spot) => Task.FromResult<Encounter>(new Stalker(stage));

    private bool Attacks => _seen == Appearances;

    public override bool Tick() {
        if (_arriving) return true;
        if (_party == null) {
            if (_seen > Appearances || _tries > MostTries) return false;
            if (Time.time < _appearsAt) return true;
            _appearsAt = Time.time + SearchInterval;
            _victim = _stage.Pick(_stage.Players.All.ToArray());
            if (FindPlace() is { } place) _ = AppearAsync(place);
            return true;
        }
        _party.Tick();
        if (!_party.Alive) return false;
        if (!_party.Lead.Entered) return true;
        if (!Players.Lives(_victim)) _victim = _stage.NearestTo(_party);
        if (_party.Hurt || Attacks) {
            _party.Charge(_stage.Attacker(_party) ?? _victim, Patience);
            return false;
        }
        if (Time.time < _nextLook) return true;
        _nextLook = Time.time + LookInterval;
        if (_leaving) Leave();
        else Watch();
        return true;
    }

    private void Watch() {
        var him = _party!.Lead;
        var visible = _stage.Players.Find(player => Sees(player, him)) != null;
        if (_stage.Players.Find(player => Sees(player, him) && OnScreen(player, him.Head, InView)) != null) _noticed += LookInterval;
        if (_noticed < NoticedAfter && _stage.DistanceTo(him.Position) > LeavesBefore) {
            if (visible) _givesUpAt = Time.time + WaitsFor;
            if (Time.time < _givesUpAt) return;
            // Never noticed, so he tries again somewhere else.
            Vanish(TimeUntilNext(15f, 40f));
            return;
        }
        _leaving = true;
        _hidden = 0f;
        Hide();
    }

    private void Leave() {
        var him = _party!.Lead;
        _hidden = _stage.Players.Find(player => Sees(player, him)) != null ? 0f : _hidden + LookInterval;
        // The players move too, and then the place he walks to may be in plain sight.
        if (_hidden == 0f && Time.time > _nextSearch && (_hide is not { } place || !Hidden(place))) Hide();
        if (_hidden < HiddenFor) return;
        _seen++;
        if (Attacks && !_stage.Chance(AttackChance)) _seen++;
        Vanish(TimeUntilNext(60f, 200f));
    }

    private void Hide() {
        _nextSearch = Time.time + SearchInterval;
        _hide = HidingPlace(_party!.Lead.Position);
        if (_hide is { } place) _party.Lead.GoTo(place, run: false);
    }

    private void Vanish(float next) {
        _party!.Lead.Vanish();
        _party = null;
        _leaving = false;
        _appearsAt = next;
    }

    private float TimeUntilNext(float shortest, float longest) => _stage.Nearest ? _stage.TimeIn(3f, 6f) : _stage.TimeIn(shortest, longest);

    private async Task AppearAsync(Vector3 place) {
        _arriving = true;
        _tries++;
        try {
            var last = _seen == Appearances - 1;
            if (last) await _stage.Props.DropAsync(Loot.Keepsake(_stage.Random), place);
            var party = await _stage.Cast.SpawnAsync(Role.Cultist, place, new Part(Stage.EyesOf(_victim)) { Unarmed = !Attacks, Still = true });
            Actors.AddRange(_stage.Cast.TakeActors());
            party.BefriendPlayers();
            party.Watch(_victim);
            _party = party;
            _noticed = 0f;
            _givesUpAt = Time.time + WaitsFor;
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) {
            _stage.Log.LogError($"RE_STALKER_FAILED {exception}");
            _seen = Appearances + 1;
        }
        finally { _arriving = false; }
    }

    // At the edge of the victim's view, where the next turn of the head finds him. For the attack out of sight.
    private Vector3? FindPlace() {
        var (from, within) = Attacks ? (AttacksFrom, AttacksWithin) : (Nearest, Furthest);
        var tried = 0;
        foreach (var point in _stage.Survey.Around(_victim.Position, from, within, HeightReach)) {
            if (_stage.DistanceTo(point) < from || _stage.Players.Find(player => OnScreen(player, point, OutOfView)) != null) continue;
            if (!Attacks && !OnScreen(_victim, point, NotBehind)) continue;
            if (++tried > PlacesPerSearch) return null;
            var place = Geometry.Floor(point);
            bool Unseen() => _stage.Players.Find(player => Geometry.Sees(Stage.EyesOf(player), place + Geometry.EyeLevel)) == null;
            if (Attacks ? Unseen() : InTheOpen(place) && HidingPlace(place) != null) return place;
        }
        return null;
    }

    // Seen whole and from a step to either side, not through a gap that closes with the next move.
    private bool InTheOpen(Vector3 place) {
        var eyes = Stage.EyesOf(_victim);
        var side = Vector3.Cross(Vector3.up, place - eyes).normalized * SideStep;
        return Geometry.SeesThroughLeaves(eyes, place + Vector3.up * 0.6f) && Geometry.SeesThroughLeaves(eyes + side, place + Geometry.EyeLevel) &&
            Geometry.SeesThroughLeaves(eyes - side, place + Geometry.EyeLevel);
    }

    private Vector3? HidingPlace(Vector3 from) {
        var eyes = Stage.EyesOf(_victim);
        Vector3? chosen = null;
        var best = float.MaxValue;
        foreach (var point in _stage.Survey.Around(from, 1f, HidingReach)) {
            // Close to him, but rather away from the victim than towards them.
            var detour = Vector3.Distance(point, from) - Vector3.Distance(point, eyes);
            if (detour >= best || !Hidden(point) || Geometry.Path(from, point) == null) continue;
            (chosen, best) = (point, detour);
        }
        return chosen;
    }

    private bool Hidden(Vector3 place) => _stage.Players.Find(player =>
        Geometry.Sees(Stage.EyesOf(player), place + Geometry.EyeLevel) || Geometry.Sees(Stage.EyesOf(player), place + Vector3.up * 0.5f)) == null;

    private static bool Sees(Player player, Actor actor) =>
        Geometry.SeesThroughLeaves(Stage.EyesOf(player), actor.Head) || Geometry.SeesThroughLeaves(Stage.EyesOf(player), actor.Position + Vector3.up);

    private static bool OnScreen(Player player, Vector3 point, float angle) => Vector3.Angle(player.LookDirection, point - Stage.EyesOf(player)) < angle;
}
