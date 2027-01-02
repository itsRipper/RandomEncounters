namespace RandomEncounters.Pure;

public sealed class HeightGrid
{
    private readonly float[] _heights;

    public HeightGrid(float reach, float cell)
    {
        Cell = cell;
        Half = (int)MathF.Ceiling(reach / cell);
        Side = Half * 2 + 1;
        _heights = new float[Side * Side];
        for (var i = 0; i < _heights.Length; i++) _heights[i] = float.NaN;
    }

    public float Cell { get; }
    public int Half { get; }
    public int Side { get; }

    public float this[int x, int z]
    {
        get => _heights[z * Side + x];
        set => _heights[z * Side + x] = value;
    }

    public float AtMetres(float x, float z)
    {
        var column = (int)MathF.Round(x / Cell) + Half;
        var row = (int)MathF.Round(z / Cell) + Half;
        return column < 0 || row < 0 || column >= Side || row >= Side ? float.NaN : this[column, row];
    }
}

public readonly record struct Seat(float X, float Z, float Height, float Yaw, bool Backed, bool AtTable);

public readonly record struct TableTop(float X, float Z, float Height);

// Seats and tables are recognised by shape, because object names differ from map to map.
public static class Furniture
{
    private const float LowestSeat = 0.34f;
    private const float HighestSeat = 0.56f;
    private const float LowestTable = 0.62f;
    private const float HighestTable = 1.05f;
    private const float FloorNoise = 0.12f;
    private const float Uneven = 0.05f;
    private const float SeatSpacing = 0.65f;
    private const float TableSpacing = 0.9f;
    private const int Directions = 16;

    public static List<Seat> Seats(HeightGrid grid)
    {
        var found = new List<(Seat Seat, float Score)>();
        ForEachCell(grid, (x, z, height) =>
        {
            if (height is < LowestSeat or > HighestSeat) return;
            var best = default(Seat);
            var bestScore = float.MinValue;
            for (var i = 0; i < Directions; i++)
            {
                var yaw = 360f / Directions * i;
                if (!Fits(grid, x, z, height, yaw, out var backed, out var atTable, out var slack)) continue;
                var score = (backed ? 1f : 0f) + (atTable ? 1f : 0f) - slack;
                if (score > bestScore) (best, bestScore) = (new Seat(x, z, height, yaw, backed, atTable), score);
            }
            if (bestScore > float.MinValue) found.Add((best, bestScore));
        });
        found.Sort((a, b) => b.Score.CompareTo(a.Score));
        var seats = new List<Seat>();
        foreach (var (seat, _) in found)
            if (seats.TrueForAll(other => Apart(other.X - seat.X, other.Z - seat.Z, SeatSpacing))) seats.Add(seat);
        return seats;
    }

    public static List<TableTop> Tables(HeightGrid grid)
    {
        var found = new List<(TableTop Top, int Size)>();
        ForEachCell(grid, (x, z, height) =>
        {
            if (height is < LowestTable or > HighestTable) return;
            var size = 0;
            for (var dx = -3; dx <= 3; dx++)
                for (var dz = -3; dz <= 3; dz++)
                {
                    var level = MathF.Abs(grid.AtMetres(x + dx * grid.Cell, z + dz * grid.Cell) - height) < Uneven;
                    if (level) size++;
                    else if (Math.Abs(dx) <= 1 && Math.Abs(dz) <= 1) return;
                }
            if (size >= 15) found.Add((new TableTop(x, z, height), size));
        });
        found.Sort((a, b) => b.Size.CompareTo(a.Size));
        var tables = new List<TableTop>();
        foreach (var (top, _) in found)
            if (tables.TrueForAll(other => Apart(other.X - top.X, other.Z - top.Z, TableSpacing))) tables.Add(top);
        return tables;
    }

    private static bool Fits(HeightGrid grid, float x, float z, float height, float yaw, out bool backed, out bool atTable, out float slack)
    {
        backed = atTable = false;
        slack = 0f;
        var forward = (X: MathF.Sin(yaw * MathF.PI / 180f), Z: MathF.Cos(yaw * MathF.PI / 180f));
        float Height(float ahead, float aside) => grid.AtMetres(x + forward.X * ahead + forward.Z * aside, z + forward.Z * ahead - forward.X * aside);
        bool IsSeat(float ahead, float aside) => MathF.Abs(Height(ahead, aside) - height) < Uneven + 0.02f;

        if (!IsSeat(0f, -0.15f) || !IsSeat(0f, 0.15f) || !IsSeat(-0.12f, 0f)) return false;
        for (var ahead = 0.4f; ahead < 0.75f; ahead += 0.15f)
            for (var aside = -0.15f; aside < 0.2f; aside += 0.15f)
            {
                var there = Height(ahead, aside);
                if (MathF.Abs(there) < FloorNoise) continue;
                if (ahead < 0.5f || there is not (>= LowestTable and <= HighestTable)) return false;
                atTable = true;
            }
        backed = Height(-0.3f, 0f) > height + 0.2f || Height(-0.4f, 0f) > height + 0.2f;
        var left = Edge(-0.15f);
        var right = Edge(0.15f);
        var middle = Edge(0f);
        // A skewed edge means sitting at an angle to the furniture, a pointed one means sitting on its corner.
        slack = MathF.Abs(middle - 0.15f) + (MathF.Abs(left - right) + MathF.Abs(middle - (left + right) / 2f)) * 2f;
        return true;

        float Edge(float aside)
        {
            var edge = 0f;
            while (edge < 0.35f && IsSeat(edge + 0.05f, aside)) edge += 0.05f;
            return edge;
        }
    }

    private static void ForEachCell(HeightGrid grid, Action<float, float, float> visit)
    {
        for (var row = 0; row < grid.Side; row++)
            for (var column = 0; column < grid.Side; column++)
                if (!float.IsNaN(grid[column, row])) visit((column - grid.Half) * grid.Cell, (row - grid.Half) * grid.Cell, grid[column, row]);
    }

    private static bool Apart(float x, float z, float distance) => x * x + z * z > distance * distance;
}
