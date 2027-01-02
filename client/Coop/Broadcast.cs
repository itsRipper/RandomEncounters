using BepInEx.Logging;
using EFT;
using EFT.Interactive;
using EFT.InventoryLogic;
using RandomEncounters.Pure;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Coop;

// The host's side: shows what happens on this machine and tells the guests, also those who join later.
public sealed class Broadcast {
    private const int CuesPerFrame = 4;
    private const float ExpectedWithin = 60f;

    private readonly Scenery? _scenery;
    private readonly IFikaLink? _link;
    private readonly Players _players;
    private readonly ManualLogSource _log;
    private readonly Journal _journal = new();
    private readonly Dictionary<int, Listener> _listeners = new();
    private readonly Dictionary<int, Action<Player, string>> _prompts = new();
    private float _countsAt = float.MaxValue;
    private int _lastId;

    public Broadcast(GameWorld world, Players players, IFikaLink? link, ManualLogSource log) {
        _players = players;
        _link = link;
        _log = log;
        if (link is not { IsHeadless: true }) _scenery = new Scenery(world, (prompt, item) => Answer(prompt, world.MainPlayer, item));
        if (link == null) return;
        link.Received = Receive;
        link.GuestLeft = guest => _listeners.Remove(guest);
    }

    // Before the raid starts, guests may still be loading.
    public void OnGameStarted() => _countsAt = Time.time + ExpectedWithin;

    public void Show(Cue cue) {
        _scenery?.Show(cue);
        Tell(cue);
    }

    public void Tell(Cue cue) {
        if (_link == null) return;
        _journal.Add(cue);
        Queue(() => cue);
    }

    public void TellDrop(Item item, LootItem loot, Vector3 position, float yaw) {
        if (_link == null) return;
        var id = item.Id;
        // EFT destroys the loose object when the item is taken, and may reuse it for another one.
        Cue? Now() => loot != null && loot.ItemOwner != null && loot.ItemId == id ? new ItemDropped(id, _link.Pack(item), Geometry.ToPure(position), yaw) : null;
        _journal.Add(Now);
        Queue(Now);
    }

    public void ShowBody(Profile profile, Corpse corpse, Vector3 position, float facing, BodyClip clip) {
        _scenery?.Bloody(corpse);
        if (_link == null) return;
        Cue? Now() => corpse != null ? new BodyLaid(profile.Id, _link.Pack(profile), Geometry.ToPure(position), facing, clip.Name) : null;
        _journal.Add(Now);
        Queue(Now);
    }

    public Handle Light(Vector3 position, Color color, float range, float strength) {
        var id = ++_lastId;
        Show(new LightOn(id, Geometry.ToPure(position), new(color.r, color.g, color.b), range, strength));
        return new Handle(() => Show(new LightOff(id)));
    }

    // Runs with whoever pressed it and the id of what they handed over.
    public Handle Ask(Vector3 position, string text, Need need, Action<Player, string> run) {
        var id = ++_lastId;
        _prompts[id] = run;
        Show(new PromptOn(id, Geometry.ToPure(position), text, need));
        return new Handle(() => {
            _prompts.Remove(id);
            Show(new PromptOff(id));
        });
    }

    public void Tick() {
        _scenery?.Tick();
        if (_link == null) return;
        foreach (var listener in _listeners) listener.Value.Send(listener.Key, _link, CuesPerFrame);
        if (Time.time < _countsAt) return;
        _countsAt = float.MaxValue;
        if (_listeners.Count < _link.Guests)
            _log.LogWarning("Somebody in this raid does not have the same version of Random Encounters and will not see all of the encounters. Every player needs it.");
    }

    public void End() {
        if (_link == null) return;
        _link.Received = null;
        _link.GuestLeft = null;
    }

    private void Queue(Func<Cue?> cue) {
        foreach (var listener in _listeners.Values) listener.Waiting.Enqueue(cue);
    }

    private void Answer(int prompt, Player player, string item) {
        if (_prompts.TryGetValue(prompt, out var run)) run(player, item);
    }

    private void Receive(int guest, byte[] bytes) {
        if (Wire.VersionOf(bytes) != Wire.Version) {
            // They find out from the answer that the versions differ.
            _link!.SendToGuest(guest, Wire.Write(0, new Welcome()));
            return;
        }
        switch (Wire.Read(bytes).Message) {
            case Hello hello when !_listeners.TryGetValue(guest, out var known) || known.Visit != hello.Visit:
                var listener = new Listener(hello.Visit);
                listener.Waiting.Enqueue(() => new Welcome());
                foreach (var entry in _journal.Entries) listener.Waiting.Enqueue(entry);
                _listeners[guest] = listener;
                break;
            case Answered answer when _players.Find(player => player.ProfileId == answer.ProfileId) is { } player:
                Answer(answer.Prompt, player, answer.ItemId);
                break;
        }
    }

    private sealed class Listener(int visit) {
        private int _sent;

        public int Visit => visit;
        public Queue<Func<Message?>> Waiting { get; } = new();

        public void Send(int guest, IFikaLink link, int most) {
            for (; most > 0 && Waiting.Count > 0; most--) {
                var message = Waiting.Peek()();
                if (message != null && !link.SendToGuest(guest, Wire.Write(_sent, message))) return;
                Waiting.Dequeue();
                if (message != null) _sent++;
            }
        }
    }
}

public sealed class Handle(Action end) {
    private bool _ended;

    public void End() {
        if (_ended) return;
        _ended = true;
        end();
    }
}
