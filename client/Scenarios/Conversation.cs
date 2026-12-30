using RandomEncounters.World;

namespace RandomEncounters.Scenarios;

public sealed record Voice(Party Party, int Share, EPhraseTrigger[] Lines, params EInteraction[] Gestures);

public sealed class Conversation(Stage stage, float heardAt, float shortestPause, float longestPause, params Voice[] voices)
{
    private const int AnswerChance = 45;
    private Actor? _speaker;
    private float _next;

    public void Tick(float distance)
    {
        if (distance > heardAt || UnityEngine.Time.time < _next) return;
        var voice = Draw();
        if (voice == null) return;
        var speakers = voice.Party.Actors.FindAll(actor => actor.Alive && (actor != _speaker || voice.Party.Actors.Count == 1));
        if (speakers.Count == 0) return;

        var speaker = speakers[stage.Random.Next(speakers.Count)];
        var listener = _speaker is { Alive: true } ? _speaker : null;
        _speaker = speaker;
        _next = stage.Chance(AnswerChance) ? stage.TimeIn(1.8f, 3.2f) : stage.TimeIn(shortestPause, longestPause);
        speaker.Say(stage.Pick(voice.Lines));
        if (voice.Gestures.Length > 0 && stage.Chance(60)) speaker.Gesture(stage.Pick(voice.Gestures));
        if (listener != null && listener != speaker) speaker.Attend(listener);
        foreach (var other in voices)
            foreach (var actor in other.Party.Actors)
                if (actor != speaker) actor.Attend(speaker);
    }

    private Voice? Draw()
    {
        var total = 0;
        foreach (var voice in voices) if (voice.Party.Alive) total += voice.Share;
        if (total == 0) return null;
        var left = stage.Random.Next(total);
        foreach (var voice in voices)
        {
            if (!voice.Party.Alive) continue;
            left -= voice.Share;
            if (left < 0) return voice;
        }
        return null;
    }
}
