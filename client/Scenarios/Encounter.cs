using EFT;
using RandomEncounters.World;

namespace RandomEncounters.Scenarios;

public abstract class Encounter
{
    protected const float FightRange = 60f;
    protected const float PartingRange = 120f;

    // For the director, which lets them go when the scene breaks off.
    public List<Actor> Actors { get; set; } = new();

    // False once the scene is over.
    public abstract bool Tick();

    public virtual void End() { }

    protected static void Confront(Party party, Player player, float distance, float range = FightRange)
    {
        if (distance < range) party.Attack(player);
        else party.Release();
    }
}
