using EFT;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class Standoff
{
    private const float UsualPatience = 6f;
    private const float LookInterval = 0.25f;
    private const float Margin = 5f;

    private readonly Stage _stage;
    private readonly Vector3 _centre;
    private readonly float _warnAt;
    private readonly float _fightAt;
    private readonly float _patience;
    private readonly Party[] _parties;
    private float _deadline = Stage.Never;
    private float _nextLook;

    public Standoff(Stage stage, Vector3 centre, float warnAt, float fightAt, params Party[] parties)
        : this(stage, centre, warnAt, fightAt, UsualPatience, parties) { }

    public Standoff(Stage stage, Vector3 centre, float warnAt, float fightAt, float patience, params Party[] parties)
    {
        _stage = stage;
        _centre = centre;
        _warnAt = warnAt;
        _fightAt = fightAt;
        _patience = patience;
        _parties = parties;
    }

    public bool Warned => _deadline != Stage.Never;

    // True when the talking is over.
    public bool Tick()
    {
        var distance = _stage.DistanceTo(_centre);
        if (Warned)
        {
            if (distance < _fightAt || Time.time > _deadline) return true;
            if (distance < _warnAt + Margin) return false;
            _deadline = Stage.Never;
            foreach (var party in _parties) party.Watch(null);
            return false;
        }
        if (distance > _warnAt || Time.time < _nextLook) return false;
        _nextLook = Time.time + LookInterval;
        var visitor = _stage.Players.Find(player => Vector3.Distance(player.Position, _centre) <= _warnAt && Witness(player) != null);
        if (visitor == null) return false;
        var witness = Witness(visitor)!;
        _deadline = Time.time + _patience;
        foreach (var party in _parties) party.Watch(visitor);
        var speaker = witness.Actors.Find(actor => actor.Alive)!;
        speaker.Say(_stage.Pick(EPhraseTrigger.Warning, EPhraseTrigger.GetBack, EPhraseTrigger.Stop));
        speaker.Gesture(EInteraction.GetOffGesture);
        return distance < _fightAt;
    }

    private Party? Witness(Player player) => Array.Find(_parties, party => party.Sees(player));
}
