using RandomEncounters.Pure;
using UnityEngine;

namespace RandomEncounters.World;

public sealed class Glow
{
    private readonly Light _light;
    private readonly float _strength;

    public Glow(Transform parent, LightOn light)
    {
        _strength = light.Strength;
        _light = new GameObject("RandomEncounters_Glow").AddComponent<Light>();
        _light.transform.SetParent(parent);
        _light.transform.position = Geometry.ToUnity(light.Position);
        _light.type = LightType.Point;
        _light.color = new Color(light.Color.X, light.Color.Y, light.Color.Z);
        _light.range = light.Range;
        _light.shadows = LightShadows.None;
    }

    public void Tick() => _light.intensity = _strength * (0.75f + Mathf.PerlinNoise(Time.time * 4f, 0f) * 0.5f);

    public void Off()
    {
        if (_light != null) UnityEngine.Object.Destroy(_light.gameObject);
    }
}
