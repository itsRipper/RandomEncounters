using System.Numerics;

namespace RandomEncounters.Pure;

public enum Need : byte { Nothing, Knife, Medkit }

public abstract record Message;

// A guest says hello once they are in the raid. The visit tells a new raid or a repeated question from the last one.
public sealed record Hello(int Visit) : Message;
public sealed record Welcome : Message;
public sealed record Answered(int Prompt, string ProfileId, string ItemId) : Message;

// Everything the host does that EFT and Fika do not show to the guests by themselves.
public abstract record Cue : Message;
public sealed record ItemDropped(string Id, byte[] Item, Vector3 Position, float Yaw) : Cue;
public sealed record ItemRemoved(string Id) : Cue;
public sealed record BodyLaid(string Id, byte[] Profile, Vector3 Position, float Facing, string Clip) : Cue;
public sealed record CasingsScattered(string Ammo, int Count, Vector3 Place, float Radius, int Seed) : Cue;
public sealed record Painted(Mark Mark) : Cue;
public sealed record Bloodied(string ProfileId) : Cue;
public sealed record Posed(string ProfileId, string Clip, float Facing, Vector3? Seat, float SeatHeight) : Cue;
public sealed record StoodUp(string ProfileId) : Cue;
public sealed record HeadTurned(string ProfileId, float Yaw) : Cue;
public sealed record Behaved(string ProfileId, bool Relaxed, bool Rummaging) : Cue;
public sealed record LightOn(int Id, Vector3 Position, Vector3 Color, float Range, float Strength) : Cue;
public sealed record LightOff(int Id) : Cue;
public sealed record PromptOn(int Id, Vector3 Position, string Text, Need Need) : Cue;
public sealed record PromptOff(int Id) : Cue;
public sealed record SafeOpened(string Id) : Cue;
