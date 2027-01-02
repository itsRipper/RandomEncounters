namespace RandomEncounters.Pure;

public enum ScenarioId
{
    None, ScavAmbush, CultistAmbush, LastStand, BaitBag, BloodTrail, Deal,
    Execution, BlownSafe, WoundedPmc, Hostage, Robbery, Looters, PlayingDead, RiggedStash, SniperAlley, CultistRitual, FiringSquad, RestStop,
    DrunkScavs, Funeral, LostRookie, Stalker, KnifeFight,
}

public static class ScenarioDeck
{
    private static readonly (ScenarioId Id, float Weight, bool DarkOnly)[] Cards =
    {
        (ScenarioId.BloodTrail, 14f, false),
        (ScenarioId.ScavAmbush, 13f, false),
        (ScenarioId.RestStop, 12f, false),
        (ScenarioId.Looters, 11f, false),
        (ScenarioId.WoundedPmc, 10f, false),
        (ScenarioId.Deal, 9f, false),
        (ScenarioId.DrunkScavs, 9f, false),
        (ScenarioId.BaitBag, 8f, false),
        (ScenarioId.Robbery, 8f, false),
        (ScenarioId.BlownSafe, 8f, false),
        (ScenarioId.Hostage, 7f, false),
        (ScenarioId.PlayingDead, 7f, false),
        (ScenarioId.LostRookie, 7f, false),
        (ScenarioId.Funeral, 6f, false),
        (ScenarioId.FiringSquad, 7f, false),
        (ScenarioId.SniperAlley, 6f, false),
        (ScenarioId.Execution, 6f, false),
        (ScenarioId.LastStand, 5f, false),
        (ScenarioId.RiggedStash, 5f, false),
        (ScenarioId.Stalker, 3f, false),
        (ScenarioId.KnifeFight, 3f, false),
        (ScenarioId.CultistRitual, 3f, true),
        (ScenarioId.CultistAmbush, 2f, true),
    };

    public static ScenarioId Draw(double roll, bool dark, IReadOnlySet<ScenarioId> used)
    {
        var total = 0f;
        foreach (var card in Cards) if (Allowed(card, dark, used)) total += card.Weight;
        var left = roll * total;
        var last = ScenarioId.None;
        foreach (var card in Cards)
        {
            if (!Allowed(card, dark, used)) continue;
            last = card.Id;
            left -= card.Weight;
            if (left < 0) break;
        }
        return last;
    }

    private static bool Allowed((ScenarioId Id, float Weight, bool DarkOnly) card, bool dark, IReadOnlySet<ScenarioId> used) =>
        (dark || !card.DarkOnly) && !used.Contains(card.Id);
}
