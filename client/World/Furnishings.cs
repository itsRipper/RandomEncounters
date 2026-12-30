using RandomEncounters.Pure;
using UnityEngine;
using UnityEngine.AI;

namespace RandomEncounters.World;

public sealed record Perch(Vector3 Surface, float Yaw, float Height, Vector3 Stand);

public sealed class Furnishings
{
    private const float Reach = 6f;
    private const float Cell = 0.15f;
    // Low enough to look under lamps and shelves.
    private const float Above = 1.7f;
    private const float Below = 0.8f;
    private const int RowsPerFrame = 8;
    // Between the wall and the pelvis, with room for a backpack.
    private const float FromWall = 0.55f;
    private const float ElbowRoom = 0.6f;
    private const float Level = 0.05f;
    private const float OverTable = 0.3f;
    private const float SameFloor = 0.3f;

    // Room for somebody who sits, measured from the seat. The sizes are half extents, as Unity's box checks take them.
    private const float TorsoUp = 0.55f;
    private const float TorsoForward = 0.12f;
    private const float ShinWidth = 0.18f;
    private const float ShinDepth = 0.1f;
    private const float ShinsForward = 0.42f;
    private const float FeetForward = 0.6f;
    private static readonly Vector3 Torso = new(0.18f, 0.35f, 0.15f);

    private Furnishings(List<Perch> perches, List<Vector3> tables)
    {
        Perches = perches;
        Tables = tables;
    }

    public List<Perch> Perches { get; }
    public List<Vector3> Tables { get; }

    public static async Task<Furnishings> ScanAsync(Vector3 centre, CancellationToken token)
    {
        var grid = new HeightGrid(Reach, Cell);
        for (var row = 0; row < grid.Side; row++)
        {
            for (var column = 0; column < grid.Side; column++)
            {
                var above = centre + new Vector3((column - grid.Half) * Cell, Above, (row - grid.Half) * Cell);
                if (Geometry.Hit(above, Vector3.down, Above + Below, out var hit)) grid[column, row] = hit.point.y - centre.y;
            }
            if (row % RowsPerFrame == RowsPerFrame - 1) await Frame.NextAsync(token);
        }

        var perches = new List<Perch>();
        foreach (var seat in Furniture.Seats(grid))
            if (Usable(centre, seat) is { } perch) perches.Add(perch);
        var tables = new List<Vector3>();
        foreach (var top in Furniture.Tables(grid))
        {
            var place = centre + new Vector3(top.X, top.Height, top.Z);
            // Window sills and shelves behind walls look the same from above.
            if (Geometry.Sees(centre + Geometry.Chest, place + Vector3.up * OverTable)) tables.Add(place);
        }
        return new Furnishings(perches, tables);
    }

    public static List<Perch> AlongWall(Vector3 centre, float reach, int people = 1)
    {
        const float Shoulders = 1.2f;
        const float LegsReach = 1.3f;
        const float Twigs = 0.6f;
        var best = new List<Perch>();
        foreach (var wall in Geometry.Walls(centre, Shoulders * people))
        {
            var distance = Vector3.Distance(wall.Foot, centre);
            if (distance > reach) continue;
            var row = new List<Perch>();
            for (var i = 0; i < people; i++)
            {
                var foot = wall.Foot + wall.Along * ((i - (people - 1) / 2f) * Shoulders);
                var seat = foot + wall.Normal * FromWall;
                if (!Geometry.Overgrown(seat, Twigs) && Geometry.Clear(seat + wall.Normal * 0.05f, foot + wall.Normal * LegsReach) &&
                    NavMesh.SamplePosition(seat, out var stand, 0.8f, NavMesh.AllAreas) &&
                    Math.Abs(stand.position.y - seat.y) < SameFloor) row.Add(new Perch(seat, Geometry.Yaw(wall.Normal), 0f, stand.position));
            }
            if (row.Count == people) (best, reach) = (row, distance);
        }
        return best;
    }

    public Perch? NearestPerch(Vector3 place, float reach)
    {
        Perch? nearest = null;
        foreach (var perch in Perches)
        {
            var distance = Vector3.Distance(perch.Surface, place);
            if (distance < reach) (nearest, reach) = (perch, distance);
        }
        return nearest;
    }

    public Vector3? NearestTable(Vector3 place, float reach)
    {
        var index = -1;
        for (var i = 0; i < Tables.Count; i++)
        {
            var distance = Vector3.Distance(Tables[i], place);
            if (distance < reach) (index, reach) = (i, distance);
        }
        return index < 0 ? null : Tables[index];
    }

    public static Vector3? Lengthways(Vector3 table, Vector3 wanted, float reach)
    {
        for (var turn = 0; turn < 180; turn = turn > 0 ? -turn : -turn + 30)
        {
            var axis = Quaternion.Euler(0f, turn, 0f) * wanted;
            if (IsTop(axis) && IsTop(-axis)) return axis;
        }
        return null;

        bool IsTop(Vector3 way) =>
            Geometry.Hit(table + way * reach + Vector3.up * OverTable, Vector3.down, OverTable * 2f, out var hit) && Math.Abs(hit.point.y - table.y) < Level;
    }

    public List<Perch> Company(int most, float apart)
    {
        var best = new List<Perch>();
        foreach (var first in Perches)
        {
            var group = new List<Perch>();
            foreach (var other in Perches)
                if (Vector3.Distance(other.Surface, first.Surface) < apart &&
                    group.TrueForAll(taken => Vector3.Distance(taken.Stand, other.Stand) > ElbowRoom)) group.Add(other);
            if (group.Count > best.Count) best = group;
        }
        return best.Count > most ? best.GetRange(0, most) : best;
    }

    private static Perch? Usable(Vector3 centre, Seat seat)
    {
        var surface = centre + new Vector3(seat.X, seat.Height, seat.Z);
        var turn = Quaternion.Euler(0f, seat.Yaw, 0f);
        var forward = turn * Vector3.forward;
        if (!Geometry.Free(surface + forward * TorsoForward + Vector3.up * TorsoUp, Torso, turn)) return null;
        var shins = new Vector3(ShinWidth, seat.Height / 2f - 0.08f, ShinDepth);
        if (!Geometry.Free(surface + forward * ShinsForward + Vector3.down * (seat.Height / 2f - 0.05f), shins, turn)) return null;
        var front = surface + forward * FeetForward + Vector3.down * seat.Height;
        if (!NavMesh.SamplePosition(front, out var stand, 0.9f, NavMesh.AllAreas) || Math.Abs(stand.position.y - front.y) > SameFloor) return null;
        return Geometry.Sees(stand.position + Geometry.Chest, surface + Vector3.up * 0.7f) ? new Perch(surface, seat.Yaw, seat.Height, stand.position) : null;
    }
}
