using System.Numerics;

namespace RandomEncounters.Pure;

public static class Polyline
{
    private const float ShortestStep = 0.05f;

    public static float Length(IReadOnlyList<Vector3> corners)
    {
        var length = 0f;
        for (var i = 1; i < corners.Count; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    public static List<Vector3> Walk(IReadOnlyList<Vector3> corners, Func<float> step)
    {
        var points = new List<Vector3>();
        if (corners.Count == 0) return points;
        points.Add(corners[0]);
        var next = Math.Max(step(), ShortestStep);
        for (var i = 1; i < corners.Count; i++)
        {
            var segment = Vector3.Distance(corners[i - 1], corners[i]);
            var at = next;
            for (; at <= segment; at += Math.Max(step(), ShortestStep)) points.Add(Vector3.Lerp(corners[i - 1], corners[i], at / segment));
            next = at - segment;
        }
        return points;
    }

    public static float Distance(IReadOnlyList<Vector3> points, Vector3 to)
    {
        var best = float.MaxValue;
        foreach (var point in points) best = Math.Min(best, Vector3.DistanceSquared(point, to));
        return MathF.Sqrt(best);
    }
}
