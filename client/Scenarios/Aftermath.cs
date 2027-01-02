namespace RandomEncounters.Scenarios;

// Nobody is left to act.
public sealed class Aftermath : Encounter
{
    public override bool Tick() => false;
}
