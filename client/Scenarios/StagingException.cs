namespace RandomEncounters.Scenarios;

// Thrown before anything has been spawned, so the director can try another place.
public sealed class StagingException(string message) : Exception(message);
