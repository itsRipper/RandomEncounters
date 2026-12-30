namespace RandomEncounters.Pure;

public static class SpotChoice
{
    private const double LeastWeight = 0.03;
    private const double RouteFalloff = 25.0;

    // Places near a way to an extract are preferred so encounters get found. Distant ones keep a small chance.
    public static int Pick(IReadOnlyList<float> routeDistances, double roll)
    {
        double total = 0;
        foreach (var distance in routeDistances) total += Weight(distance);
        var left = roll * total;
        for (var i = 0; i < routeDistances.Count; i++)
        {
            left -= Weight(routeDistances[i]);
            if (left < 0) return i;
        }
        return routeDistances.Count - 1;
    }

    private static double Weight(float distance) => LeastWeight + Math.Exp(-distance / RouteFalloff);
}
