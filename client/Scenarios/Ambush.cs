using EFT;
using RandomEncounters.Pure;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed class Ambush : Encounter
{
    private const float Trigger = 11f;
    private const float TooClose = 5f;
    private const float SameFloor = 2.5f;
    private const float LongestDetour = 28f;
    private const float NearestHide = 6f;
    private const float FurthestHide = 18f;
    private const float HideSpacing = 3f;
    private const float CultistPatience = 8f;

    private readonly Stage _stage;
    private readonly Party _party;
    private readonly Vector3 _centre;
    private readonly float _patience;

    private Ambush(Stage stage, Party party, Vector3 centre, float patience)
    {
        _stage = stage;
        _party = party;
        _centre = centre;
        _patience = patience;
    }

    public static async Task<Encounter> StageAsync(Stage stage, Spot spot, Role role, int size)
    {
        var chest = spot.Position + Geometry.EyeLevel;
        var hides = new List<Vector3>();
        foreach (var point in stage.Survey.Around(spot.Position, NearestHide, FurthestHide))
        {
            if (Geometry.Sees(chest, point + Vector3.up * 1.1f) || hides.Exists(other => Vector3.Distance(other, point) < HideSpacing)) continue;
            if (Geometry.Path(point, spot.Position) is not { } path || Polyline.Length(path) > LongestDetour) continue;
            hides.Add(point);
            if (hides.Count == size) break;
        }
        if (hides.Count < 2) throw new StagingException("not enough hiding places");
        var party = await stage.Cast.SpawnAsync(role, hides, _ => new Part(chest) { Pose = 0.2f, Still = true });
        // Left to themselves, cultists slip away as soon as they are seen.
        return new Ambush(stage, party, spot.Position, role == Role.Cultist ? CultistPatience : 0f);
    }

    public override bool Tick()
    {
        _party.Tick();
        if (_stage.Players.Find(Trapped) is { } victim) _party.Charge(victim, _patience);
        else if (_party.Disturbed) Confront(_party, _stage.Player, _party.DistanceTo(_stage.Player.Position));
        else return true;
        return false;
    }

    private bool Trapped(Player player)
    {
        var place = player.Position;
        return (Vector3.Distance(place, _centre) < Trigger && Math.Abs(place.y - _centre.y) < SameFloor) || _party.DistanceTo(place) < TooClose;
    }
}
