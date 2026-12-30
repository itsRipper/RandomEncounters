namespace RandomEncounters.World;

public static class Frame
{
    public static async Task NextAsync(CancellationToken token)
    {
        await Task.Yield();
        token.ThrowIfCancellationRequested();
    }
}
