using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class Glow
{
    private readonly Light _light;
    private readonly float _strength;

    public Glow(Transform parent, Vector3 position, Color color, float range, float strength)
    {
        _strength = strength;
        _light = new GameObject("RandomEncounters_Glow").AddComponent<Light>();
        _light.transform.SetParent(parent);
        _light.transform.position = position;
        _light.type = LightType.Point;
        _light.color = color;
        _light.range = range;
        _light.shadows = LightShadows.None;
    }

    public void Tick() => _light.intensity = _strength * (0.75f + Mathf.PerlinNoise(Time.time * 4f, 0f) * 0.5f);

    public void Off()
    {
        if (_light != null) UnityEngine.Object.Destroy(_light.gameObject);
    }
}
