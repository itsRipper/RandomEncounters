using RandomEncounters.Pure;
using RandomEncounters.World;

namespace RandomEncounters.Scenarios;

public static class Playbook
{
    private const int FewestInAmbush = 2;
    private const int MostInAmbush = 4;
    private const int CultistsInAmbush = 3;

    private const float BagRoom = 4f;
    private const float DealRoom = 3f;
    private const float CircleRoom = 2.8f;
    private const float HoldUpRoom = 2.4f;
    private const float DrinkingRoom = 2.6f;
    private const float GraveRoom = 2.4f;
    private const float RingRoom = 3.6f;

    private static readonly SpotKind[] Rooms = { SpotKind.Room };
    private static readonly SpotKind[] OpenGround = { SpotKind.Open };
    private static readonly SpotKind[] Arenas = { SpotKind.Open, SpotKind.Room };
    private static readonly SpotKind[] Safes = { SpotKind.Safe };
    private static readonly SpotKind[] Anywhere = { SpotKind.Open, SpotKind.Room, SpotKind.Other };

    public static float Room(ScenarioId id) => id switch
    {
        ScenarioId.BaitBag => BagRoom,
        ScenarioId.Deal => DealRoom,
        ScenarioId.CultistRitual => CircleRoom,
        ScenarioId.Robbery => HoldUpRoom,
        ScenarioId.DrunkScavs => DrinkingRoom,
        ScenarioId.Funeral => GraveRoom,
        ScenarioId.KnifeFight => RingRoom,
        _ => 0f,
    };

    public static (SpotKind[] Places, Func<Stage, Spot, Task<Encounter>> StageAsync) Find(ScenarioId id) => id switch
    {
        ScenarioId.ScavAmbush => (Anywhere, (stage, spot) => Ambush.StageAsync(stage, spot, stage.Locals, stage.Random.Next(FewestInAmbush, MostInAmbush + 1))),
        ScenarioId.CultistAmbush => (Anywhere, (stage, spot) => Ambush.StageAsync(stage, spot, Role.Cultist, CultistsInAmbush)),
        ScenarioId.BloodTrail => (Anywhere, BloodTrail.StageAsync),
        ScenarioId.Execution => (Anywhere, Execution.StageAsync),
        ScenarioId.WoundedPmc => (Anywhere, WoundedPmc.StageAsync),
        ScenarioId.Robbery => (Anywhere, Robbery.StageAsync),
        ScenarioId.Looters => (Anywhere, Looters.StageAsync),
        ScenarioId.PlayingDead => (Anywhere, PlayingDead.StageAsync),
        ScenarioId.RestStop => (Anywhere, RestStop.StageAsync),
        ScenarioId.FiringSquad => (Anywhere, FiringSquad.StageAsync),
        ScenarioId.CultistRitual => (Anywhere, CultistRitual.StageAsync),
        ScenarioId.DrunkScavs => (Anywhere, DrunkScavs.StageAsync),
        ScenarioId.Funeral => (Anywhere, Funeral.StageAsync),
        ScenarioId.KnifeFight => (Arenas, KnifeFight.StageAsync),
        ScenarioId.LostRookie => (Anywhere, LostRookie.StageAsync),
        ScenarioId.Stalker => (Anywhere, Stalker.StageAsync),
        ScenarioId.LastStand => (Rooms, LastStand.StageAsync),
        ScenarioId.Hostage => (Rooms, Hostage.StageAsync),
        ScenarioId.RiggedStash => (Rooms, RiggedStash.StageAsync),
        ScenarioId.BaitBag => (OpenGround, BaitBag.StageAsync),
        ScenarioId.Deal => (OpenGround, Deal.StageAsync),
        ScenarioId.SniperAlley => (OpenGround, SniperAlley.StageAsync),
        ScenarioId.BlownSafe => (Safes, BlownSafe.StageAsync),
        _ => throw new ArgumentOutOfRangeException(nameof(id)),
    };
}
