using BepInEx.Logging;
using Comfort.Common;
using EFT;
using RandomEncounters.Framework;
using RandomEncounters.Pure;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Coop;

// A guest stages nothing. The bots come from Fika, everything else from the host's messages.
public sealed class Guest {
    private const int MostHellos = 6;
    private const float FirstWait = 2f;

    private readonly RaidScope _raid;
    private readonly IFikaLink _link;
    private readonly ManualLogSource _log;
    private readonly CancellationToken _token;
    private readonly Scenery _scenery;
    private readonly Stagehand _stagehand;
    private readonly Queue<Cue> _work = new();
    // After a second welcome the host tells everything again, and these would be there twice.
    private readonly HashSet<Cue> _painted = new();
    private readonly HashSet<string> _bodies = new();
    private bool _ready;
    private bool _working;
    private bool _welcome;
    private bool _foreign;
    private int _hellos;
    private int _expected;
    private float _nextHello;

    public Guest(RaidScope raid, IFikaLink link, ManualLogSource log, CancellationToken token) {
        _raid = raid;
        _link = link;
        _log = log;
        _token = token;
        _scenery = new Scenery(raid.World, (prompt, item) => link.SendToHost(Wire.Write(0, new Answered(prompt, raid.Player.ProfileId, item))));
        _stagehand = new Stagehand(raid.World, new Players(raid.Player, null), token);
        raid.OnEnd(_stagehand.Clear);
        raid.OnEnd(() => link.Received = null);
        link.Received = Receive;
    }

    public async Task StartAsync(Func<Task> loadClipsAsync) {
        while (!Singleton<AbstractGame>.Instantiated || Singleton<AbstractGame>.Instance.Status != GameStatus.Started) await Frame.NextAsync(_token);
        await loadClipsAsync();
        _ready = true;
    }

    public void Tick() {
        if (!_ready) return;
        if (!_welcome && !_foreign && Time.time > _nextHello) Greet();
        _scenery.Tick();
        if (!_working && _work.Count > 0) _ = WorkAsync();
    }

    // A host without this mod cannot read the question, so it is not asked for ever.
    private void Greet() {
        if (_hellos == MostHellos) {
            _foreign = true;
            _log.LogWarning("The host does not answer. Random Encounters has to be installed there too, in the same version.");
            return;
        }
        _nextHello = Time.time + FirstWait * (1 << _hellos);
        _hellos++;
        _link.SendToHost(Wire.Write(0, new Hello(UnityEngine.Random.Range(1, int.MaxValue))));
    }

    private void Receive(int host, byte[] bytes) {
        if (_foreign) return;
        if (Wire.VersionOf(bytes) != Wire.Version) {
            _foreign = true;
            _log.LogWarning("The host runs another version of Random Encounters, so its encounters are not shown completely. Every player needs the same version.");
            return;
        }
        var (number, message) = Wire.Read(bytes);
        if (message is Welcome) {
            (_welcome, _expected) = (true, 1);
            _scenery.Clear();
            return;
        }
        if (!_welcome) return;
        if (number != _expected) {
            // Another mod's error can swallow a message. The host then tells everything again.
            _welcome = false;
            return;
        }
        _expected++;
        if (message is Cue cue) Play(cue);
    }

    private void Play(Cue cue) {
        if (cue is Painted or Bloodied or CasingsScattered && !_painted.Add(cue)) return;
        // Takes a while to load, so it is done one after the other.
        if (cue is ItemDropped or ItemRemoved or BodyLaid or CasingsScattered) _work.Enqueue(cue);
        else _scenery.Show(cue);
    }

    private async Task WorkAsync() {
        _working = true;
        var cue = _work.Dequeue();
        try { await PutAsync(cue); }
        catch (OperationCanceledException) { }
        catch (Exception exception) { _log.LogError($"RE_CUE_FAILED {cue.GetType().Name} {exception}"); }
        finally { _working = false; }
    }

    private async Task PutAsync(Cue cue) {
        switch (cue) {
            // Fika sends what already lies around to those who join later.
            case ItemDropped drop when !_raid.World.FindItemById(drop.Id).Succeeded:
                await _stagehand.DropAsync(_link.UnpackItem(drop.Item), Geometry.ToUnity(drop.Position), drop.Yaw);
                break;
            case ItemRemoved removal when _raid.World.FindItemById(removal.Id).Succeeded:
                _raid.World.DestroyLoot(removal.Id);
                break;
            case BodyLaid body when BodyClip.Find(body.Clip) is { } clip && _bodies.Add(body.Id):
                _scenery.Bloody(await _stagehand.LayAsync(_link.UnpackProfile(body.Profile), Geometry.ToUnity(body.Position), body.Facing, clip));
                break;
            case CasingsScattered casings:
                await _stagehand.ScatterAsync(casings);
                break;
        }
    }
}
