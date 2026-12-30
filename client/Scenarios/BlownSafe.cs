using EFT.Interactive;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class BlownSafe : Encounter
{
    private const float HeardAt = 65f;
    private const float SafeDistance = 15f;
    private static readonly float[] BodyTurns = { 0f, 45f, -45f, 90f, -90f };
    private static readonly float[] BodyDistances = { 0.8f, 1.4f };

    private readonly Stage _stage;
    private readonly Vector3 _place;
    private readonly LootableContainer _safe;
    private readonly Dressing _dressing;
    private bool _blown;

    private BlownSafe(Stage stage, Vector3 place, LootableContainer safe, Dressing dressing)
    {
        _stage = stage;
        _place = place;
        _safe = safe;
        _dressing = dressing;
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot)
    {
        var safe = spot.Safe!;
        var away = spot.Position - safe.transform.position;
        away.y = 0f;
        away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
        // Safes also stand in car boots and behind counters, where a body would be squeezed out onto the roof.
        if (RoomToLie(spot.Position, away) is not { } place) throw new StagingException("no room in front of the safe");
        var body = await stage.Cast.PlaceBodyAsync(stage.Locals, place, Fall.Back, Geometry.Yaw(-away));
        for (var i = stage.Random.Next(3, 6); i > 0; i--)
        {
            var scatter = Geometry.Heading(stage.Random.Next(360)) * (0.4f + stage.Random.NextSingle());
            await stage.Props.DropAsync(Loot.Cash(stage.Random), Geometry.Beside(spot.Position, scatter) ?? spot.Position);
        }
        await stage.Props.LayOutAsync(Loot.BreakInTools(), Geometry.Beside(spot.Position, Vector3.Cross(Vector3.up, away) * 0.9f) ?? spot.Position, radius: 0.35f);
        return new BlownSafe(stage, spot.Position, safe, new Dressing().Bloody(body));
    }

    private static Vector3? RoomToLie(Vector3 front, Vector3 away)
    {
        foreach (var turn in BodyTurns)
            foreach (var distance in BodyDistances)
                if (Geometry.Beside(front, Quaternion.Euler(0f, turn, 0f) * away * distance) is { } place && Geometry.CanLie(place)) return place;
        return null;
    }

    public override bool Tick()
    {
        if (_blown)
        {
            _dressing.Tick(_stage.Player.Position);
            return !_dressing.Done;
        }
        var distance = _stage.DistanceTo(_place);
        if (distance > HeardAt || (distance > SafeDistance && Geometry.Sees(_stage.Eyes, _place + Vector3.up))) return true;
        if (distance > SafeDistance) _stage.Marks.Blast(_place + Vector3.up * 0.3f);
        if (_safe != null && _safe.DoorState == EDoorState.Shut) _safe.Open();
        _stage.Marks.Pool(_place, drops: 5, radius: 0.8f);
        _blown = true;
        return true;
    }
}
