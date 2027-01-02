using EFT;
using EFT.Interactive;
using RandomEncounters.Pure;
using UnityEngine;

namespace RandomEncounters.World;

// Decals share one buffer with every shot fired in the raid, so they are painted when the player gets near.
public sealed class Dressing
{
    private const float Distance = 60f;
    private const float BodyDistance = 25f;
    private readonly List<Mark> _marks = new();
    private readonly List<PlayerBody> _bodies = new();

    public void Add(Mark mark) => _marks.Add(mark);

    public void Bloody(Corpse corpse) => Bloody(corpse.GetComponentInChildren<PlayerBody>());

    public void Bloody(PlayerBody body) => _bodies.Add(body);

    public void Tick(Vector3 player)
    {
        for (var i = _bodies.Count - 1; i >= 0; i--)
        {
            var body = _bodies[i];
            // EFT takes the skins off when a body goes back to the pool, for example at the end of the raid.
            if (body == null || body.BodySkins.Count == 0)
            {
                _bodies.RemoveAt(i);
                continue;
            }
            // Painted onto the mesh as it is drawn, so it has to be on screen in its final pose.
            if ((body.transform.position - player).sqrMagnitude > BodyDistance * BodyDistance || !body.IsVisible()) continue;
            _bodies.RemoveAt(i);
            Marks.Bleed(body, player + Geometry.Chest);
            return;
        }
        for (var i = _marks.Count - 1; i >= 0; i--)
        {
            var mark = _marks[i];
            if (mark.Kind != MarkKind.Blast && (Geometry.ToUnity(mark.Position) - player).sqrMagnitude > Distance * Distance) continue;
            _marks.RemoveAt(i);
            Marks.Paint(mark);
            // One mark per frame keeps a long trail from showing up as a hitch.
            return;
        }
    }
}
