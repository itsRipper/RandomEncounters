using EFT;

namespace RandomEncounters.World;

public sealed record Role(WildSpawnType Type, BotDifficulty Difficulty = BotDifficulty.normal)
{
    public static readonly Role Scav = new(WildSpawnType.assault);
    public static readonly Role Raider = new(WildSpawnType.pmcBot);
    public static readonly Role Sniper = new(WildSpawnType.marksman);
    public static readonly Role Cultist = new(WildSpawnType.sectantWarrior);
    public static readonly Role Priest = new(WildSpawnType.sectantPriest);
    public static readonly Role BlackDivision = new(WildSpawnType.blackDivision);
    public static readonly Role Ruaf = new(WildSpawnType.vsRF);
    public static readonly Role Usec = new(WildSpawnType.pmcUSEC);
    public static readonly Role Bear = new(WildSpawnType.pmcBEAR);
}

public enum Fall
{
    Back,
    Front,
    Slumped,
}
