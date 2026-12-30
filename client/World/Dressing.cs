using EFT;
using EFT.Interactive;
using UnityEngine;

namespace RandomEncounters.World;

// Decals share one buffer with every shot fired in the raid, so they are painted when the player gets near.
public sealed class Dressing
{
    private const float Distance = 60f;
    private const float BodyDistance = 25f;
    private readonly List<(Vector3 Position, Action Paint)> _marks = new();
    private readonly List<PlayerBody> _bodies = new();

    public bool Done => _marks.Count == 0 && _bodies.Count == 0;

    public Dressing Add(Vector3 position, Action paint)
    {
        _marks.Add((position, paint));
        return this;
    }

    public Dressing Bloody(Corpse corpse)
    {
        _bodies.Add(corpse.PlayerBody);
        return this;
    }

    public Dressing Bloody(Actor actor)
    {
        if (actor.Alive) _bodies.Add(actor.Bot.GetPlayer.PlayerBody);
        return this;
    }

    public void Tick(Vector3 player)
    {
        for (var i = _bodies.Count - 1; i >= 0; i--)
        {
            var body = _bodies[i];
            // Painted onto the mesh as it is drawn, so it has to be on screen in its final pose.
            if (body != null && ((body.transform.position - player).sqrMagnitude > BodyDistance * BodyDistance || !body.IsVisible())) continue;
            _bodies.RemoveAt(i);
            if (body == null) continue;
            Marks.Bleed(body, player + Geometry.Chest);
            return;
        }
        for (var i = _marks.Count - 1; i >= 0; i--)
        {
            var (position, paint) = _marks[i];
            if ((position - player).sqrMagnitude > Distance * Distance) continue;
            _marks.RemoveAt(i);
            paint();
            // One mark per frame keeps a long trail from showing up as a hitch.
            return;
        }
    }
}
