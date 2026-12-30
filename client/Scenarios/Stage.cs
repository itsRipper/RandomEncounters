using BepInEx.Logging;
using EFT;
using EFT.InventoryLogic;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed record Stage(GameWorld World, Player Player, Survey Survey, Cast Cast, Props Props, Marks Marks, System.Random Random, bool Nearest,
    bool Dark, ManualLogSource Log, CancellationToken Token)
{
    public const float Never = float.MaxValue;

    public bool Chance(int percent) => Random.Next(100) < percent;
    public Vector3 Eyes => Player.MainParts[BodyPartType.head].Position;
    public Role AnyPmc => Chance(50) ? Role.Usec : Role.Bear;
    public Role Locals => Survey.Rules.Garrison == Pure.Garrison.Raiders ? Role.Raider : Role.Scav;
    public Actor AnyOf(Party party) => party.Actors[Random.Next(party.Actors.Count)];
    public float DistanceTo(Vector3 place) => Vector3.Distance(Player.Position, place);
    public float TimeIn(float least, float most) => Time.time + least + Random.NextSingle() * (most - least);
    public T Pick<T>(params T[] from) => from[Random.Next(from.Length)];

    public async void Give(Actor giver, params Item[] items)
    {
        try
        {
            var place = giver.Position + Vector3.up * 0.4f;
            foreach (var item in items) await Props.DropAsync(item, place);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { Log.LogError($"RE_GIFT_FAILED {exception}"); }
    }
}
