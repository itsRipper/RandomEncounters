using UnityEngine;

namespace RandomEncounters.Framework;

// Unity's messages for the plugin, which is not a component on IL2CPP.
public sealed class ModDriver : MonoBehaviour
{
    internal RaidHost? Host;

    public ModDriver(IntPtr pointer) : base(pointer) { }

    private void Update() => Host?.Update(Time.deltaTime);

    private void OnDestroy() => Host?.Shutdown();
}
