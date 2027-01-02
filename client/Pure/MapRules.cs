namespace RandomEncounters.Pure;

public enum Garrison { Scavs, Raiders }

public sealed record MapRules(float FromStart, float Spacing, float SniperMin, float SniperMax, int MaxEncounters, Garrison Garrison, bool AlwaysDark)
{
    private const int Nightfall = 22;
    private const int Dawn = 5;

    private static readonly MapRules Outdoor =
        new(FromStart: 60f, Spacing: 100f, SniperMin: 35f, SniperMax: 140f, MaxEncounters: 3, Garrison.Scavs, AlwaysDark: false);

    private static readonly MapRules Labs =
        new(FromStart: 30f, Spacing: 40f, SniperMin: 15f, SniperMax: 45f, MaxEncounters: 2, Garrison.Raiders, AlwaysDark: false);

    private static readonly MapRules Factory =
        new(FromStart: 25f, Spacing: 35f, SniperMin: 15f, SniperMax: 50f, MaxEncounters: 1, Garrison.Scavs, AlwaysDark: false);

    public static MapRules For(string location) => location.ToLowerInvariant() switch
    {
        "factory4_day" => Factory,
        "factory4_night" => Factory with { AlwaysDark = true },
        "laboratory" or "laboratory_event" => Labs,
        "laboratory_dark" or "labyrinth" => Labs with { AlwaysDark = true },
        "interchange" => Outdoor with { SniperMin = 25f, SniperMax = 90f },
        "sandbox" or "sandbox_high" or "tarkovstreets" => Outdoor with { FromStart = 45f, Spacing = 70f, SniperMin = 25f, SniperMax = 100f },
        _ => Outdoor,
    };

    // EFT's story scenes are worlds without a location.
    public static bool Excluded(string? location) => location?.ToLowerInvariant() is null or "sandbox_start" or "develop" or "hideout" or "terminal" or "terminal_ui";

    public bool Dark(int hour) => AlwaysDark || hour >= Nightfall || hour < Dawn;
}
