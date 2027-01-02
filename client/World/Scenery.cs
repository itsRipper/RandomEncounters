using EFT;
using EFT.Interactive;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using UnityEngine;

namespace RandomEncounters.World;

// What the person at this machine sees of the scenes, apart from bots, bodies and things.
public sealed class Scenery {
    private const float LookInterval = 0.5f;

    private readonly GameWorld _world;
    private readonly Action<int, string> _answer;
    private readonly Dressing _dressing = new();
    private readonly Dictionary<int, Glow> _lights = new();
    private readonly Dictionary<int, Prompt> _prompts = new();
    private readonly Dictionary<string, Pose> _poses = new();
    private readonly Dictionary<string, Behaved> _moods = new();
    private readonly List<string> _bloody = new();
    private float _nextLook;

    public Scenery(GameWorld world, Action<int, string> answer) {
        _world = world;
        _answer = answer;
    }

    public void Show(Cue cue) {
        switch (cue) {
            case Painted { Mark: var mark }: _dressing.Add(mark); break;
            case Bloodied blood: _bloody.Add(blood.ProfileId); break;
            case Posed pose: Strike(pose); break;
            case HeadTurned turn when _poses.TryGetValue(turn.ProfileId, out var pose): pose.TurnHead(turn.Yaw); break;
            case StoodUp end when _poses.Remove(end.ProfileId, out var pose): pose.Puppet?.End(); break;
            case Behaved mood: Behave(mood); break;
            case LightOn light: _lights[light.Id] = new Glow(_world.transform, light); break;
            case LightOff light when _lights.Remove(light.Id, out var glow): glow.Off(); break;
            case PromptOn prompt: _prompts[prompt.Id] = new Prompt(_world, prompt, item => _answer(prompt.Id, item)); break;
            case PromptOff end when _prompts.Remove(end.Id, out var prompt): prompt.Remove(); break;
            case SafeOpened safe: Open(safe.Id); break;
        }
    }

    public void Bloody(Corpse corpse) => _dressing.Bloody(corpse);

    public void Tick() {
        foreach (var light in _lights.Values) light.Tick();
        if (_world.MainPlayer != null) _dressing.Tick(_world.MainPlayer.Position);
        if (Time.time < _nextLook) return;
        _nextLook = Time.time + LookInterval;
        // A guest may hear of a bot before it has appeared on their machine.
        foreach (var pose in _poses.Values) if (!pose.Struck && Find(pose.Cue.ProfileId) is { } player) pose.Strike(player);
        // EFT resets how relaxed somebody is with each change of weapon.
        foreach (var mood in _moods.Values) Apply(mood);
        for (var i = _bloody.Count - 1; i >= 0; i--) {
            if (Find(_bloody[i]) is not { } player) continue;
            _dressing.Bloody(player.PlayerBody);
            _bloody.RemoveAt(i);
        }
    }

    public void Clear() {
        foreach (var light in _lights.Values) light.Off();
        foreach (var prompt in _prompts.Values) prompt.Remove();
        foreach (var pose in _poses.Values) pose.Puppet?.End();
        _lights.Clear();
        _prompts.Clear();
        _poses.Clear();
        _moods.Clear();
    }

    private Player? Find(string profileId) => _world.GetAlivePlayerByProfileID(profileId) is { } player && player != null ? player : null;

    private void Strike(Posed cue) {
        var pose = new Pose(cue);
        _poses[cue.ProfileId] = pose;
        if (Find(cue.ProfileId) is { } player) pose.Strike(player);
    }

    private void Behave(Behaved mood) {
        Apply(mood);
        if (mood is { Relaxed: false, Rummaging: false }) _moods.Remove(mood.ProfileId);
        else _moods[mood.ProfileId] = mood;
    }

    private void Apply(Behaved mood) {
        if (Find(mood.ProfileId) is not { } player || player.HandsAnimator == null) return;
        player.MovementContext.SetPatrol(mood.Relaxed);
        player.MovementContext.PlayerAnimatorEnableLoot(mood.Rummaging);
    }

    private void Open(string id) {
        if (_world.FindDoor(id) is { } safe && safe != null && safe.DoorState == EDoorState.Shut) safe.Open();
    }

    private sealed class Pose(Posed cue) {
        private float _headYaw;

        public Posed Cue => cue;
        public Puppet? Puppet { get; private set; }
        public bool Struck { get; private set; }

        public void Strike(Player player) {
            Struck = true;
            Puppet = Puppet.Play(player, cue);
            Puppet?.TurnHead(_headYaw);
        }

        public void TurnHead(float yaw) {
            _headYaw = yaw;
            Puppet?.TurnHead(yaw);
        }
    }
}
