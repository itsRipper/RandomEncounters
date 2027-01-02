using DrakiaXYZ.BigBrain.Brains;
using EFT;

namespace RandomEncounters.World;

public sealed class StageLayer : CustomLayer
{
    // EFT's own layers go up to 200.
    private const int AboveEverything = 1000;
    // SPT gives some scavs the brain of a PMC or of Killa.
    private static readonly List<string> Brains = new()
    {
        "Assault", "Killa", "PMC", "PmcBear", "PmcUsec", "Marksman", "SectantWarrior", "SectantPriest", "BlackDiv", "VSRF",
    };

    private readonly string _profileId;

    public StageLayer(BotOwner bot, int priority) : base(bot, priority) => _profileId = bot.ProfileId;

    public static void Install() => BrainManager.AddCustomLayer(typeof(StageLayer), Brains, AboveEverything);

    public override string GetName() => "RandomEncounters";
    public override bool IsActive() => Actor.Find(_profileId) is { InCharacter: true };
    public override Action GetNextAction() => new(typeof(StageLogic), "scene");
    public override bool IsCurrentActionEnding() => false;
}

public sealed class StageLogic : CustomLogic
{
    private readonly string _profileId;

    public StageLogic(BotOwner bot) : base(bot) => _profileId = bot.ProfileId;

    public override void Start() => Actor.Find(_profileId)?.Enter();
    public override void Update(CustomLayer.ActionData data) => Actor.Find(_profileId)?.Perform();
}
