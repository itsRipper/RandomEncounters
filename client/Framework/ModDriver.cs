using UnityEngine;

namespace RandomEncounters.Framework;

// Unity's messages for the plugin, which is not a component on IL2CPP.
public sealed class ModDriver : MonoBehaviour
{
    internal Func<RaidHost?> Start = null!;

    private RaidHost? _host;
    private bool _started;

    public ModDriver(IntPtr pointer) : base(pointer) { }

    private void Update()
    {
        // BepInEx lists a plugin only once it is loaded, so whether Fika is there shows in the first frame.
        if (!_started) _host = Start();
        _started = true;
        _host?.Update(Time.deltaTime);
    }

    private void OnDestroy() => _host?.Shutdown();
}
