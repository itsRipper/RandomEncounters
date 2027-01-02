namespace RandomEncounters.Pure;

// What a guest who joins later has to be told. Whatever is over is left out.
public sealed class Journal {
    private readonly List<(string? Topic, Func<Cue?> Now)> _entries = new();

    // The cue is asked for again each time, because bodies are looted and things are picked up.
    public IReadOnlyList<Func<Cue?>> Entries => _entries.ConvertAll(entry => entry.Now);

    public void Add(Func<Cue?> cue) => _entries.Add((null, cue));

    public void Add(Cue cue) {
        var topic = TopicOf(cue);
        if (topic != null) _entries.RemoveAll(entry => entry.Topic == topic);
        if (cue is StoodUp end) _entries.RemoveAll(entry => entry.Topic == HeadOf(end.ProfileId));
        if (!Passes(cue)) _entries.Add((topic, () => cue));
    }

    private static bool Passes(Cue cue) => cue is StoodUp or LightOff or PromptOff or ItemRemoved or Behaved { Relaxed: false, Rummaging: false }
        or Painted { Mark.Kind: MarkKind.Blast };

    private static string? TopicOf(Cue cue) => cue switch {
        Posed pose => "pose " + pose.ProfileId,
        StoodUp end => "pose " + end.ProfileId,
        HeadTurned turn => HeadOf(turn.ProfileId),
        Behaved mood => "mood " + mood.ProfileId,
        LightOn light => "light " + light.Id,
        LightOff light => "light " + light.Id,
        PromptOn prompt => "prompt " + prompt.Id,
        PromptOff prompt => "prompt " + prompt.Id,
        _ => null,
    };

    private static string HeadOf(string profileId) => "head " + profileId;
}
