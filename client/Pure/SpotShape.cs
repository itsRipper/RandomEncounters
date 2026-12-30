namespace RandomEncounters.Pure;

public enum SpotKind { Other, Room, Open, Safe }

public static class SpotShape
{
    public const float RayLength = 40f;
    private const float RoomWidth = 9f;
    private const float RoomHeight = 5f;
    private const float OpenWidth = 12f;
    private const float OpenHeight = 6f;
    private const float Cramped = 1.2f;
    // Cover points sit against a wall, so up to three directions are always short.
    private const int MostCramped = 3;

    public static SpotKind Classify(float ceiling, ReadOnlySpan<float> clearance)
    {
        int enclosed = 0, far = 0, cramped = 0;
        foreach (var distance in clearance)
        {
            if (distance < RoomWidth) enclosed++;
            if (distance > OpenWidth) far++;
            if (distance < Cramped) cramped++;
        }
        if (cramped > MostCramped) return SpotKind.Other;
        if (ceiling < RoomHeight && enclosed >= clearance.Length - 2) return SpotKind.Room;
        // Factory halls have a roof but play like open ground.
        if (ceiling > OpenHeight && far >= clearance.Length / 2) return SpotKind.Open;
        return SpotKind.Other;
    }
}
