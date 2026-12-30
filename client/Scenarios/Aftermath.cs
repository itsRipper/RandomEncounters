using RandomEncounters.World;

namespace RandomEncounters.Scenarios;

public sealed class Aftermath(Stage stage, Dressing dressing) : Encounter
{
    public override bool Tick()
    {
        dressing.Tick(stage.Player.Position);
        return !dressing.Done;
    }
}
