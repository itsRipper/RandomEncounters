using System.Numerics;

namespace RandomEncounters.Pure;

public enum MarkKind : byte { Pool, Drop, Spatter, Bullets, Blast }

// With the seed every machine in a co-op raid paints the same.
public readonly record struct Mark(MarkKind Kind, Vector3 Position, Vector3 Direction, int Count, float Spread, int Seed);
