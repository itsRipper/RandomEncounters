using BepInEx.Logging;
using EFT;
using EFT.InventoryLogic;
using RandomEncounters.Coop;
using RandomEncounters.Framework;
using RandomEncounters.World;
using UnityEngine;

namespace RandomEncounters.Scenarios;

public sealed record Stage(GameWorld World, Players Players, Survey Survey, Cast Cast, Props Props, Marks Marks, Broadcast Broadcast, System.Random Random,
    bool Nearest, bool Dark, ManualLogSource Log, CancellationToken Token)
{
    public const float Never = float.MaxValue;

    public Vector3 Centre { get; init; }
    // Whoever is closest to the scene. In single player always the same person.
    public Player Player => Players.Nearest(Centre);

    public bool Chance(int percent) => Random.Next(100) < percent;
    public Vector3 Eyes => EyesOf(Player);
    public Role AnyPmc => Chance(50) ? Role.Usec : Role.Bear;
    public Role Locals => Survey.Rules.Garrison == Pure.Garrison.Raiders ? Role.Raider : Role.Scav;
    public Actor AnyOf(Party party) => party.Actors[Random.Next(party.Actors.Count)];
    public float DistanceTo(Vector3 place) => Players.DistanceTo(place);
    public Player NearestTo(Party party) => Players.Nearest(party.Lead.Position);
    public Player? Attacker(Party party) => Players.Find(player => party.Actors.Exists(actor => actor.HurtBy(player)));
    public static Vector3 EyesOf(Player player) => player.MainParts[BodyPartType.head].Position;
    public float TimeIn(float least, float most) => Time.time + least + Random.NextSingle() * (most - least);
    public T Pick<T>(params T[] from) => from[Random.Next(from.Length)];

    public void Give(Actor giver, params Item[] items) => Give(giver.Position, items);

    public async void Give(Vector3 ground, params Item[] items)
    {
        try
        {
            var place = ground + Vector3.up * 0.4f;
            foreach (var item in items) await Props.DropAsync(item, place);
        }
        catch (OperationCanceledException) { }
        catch (Exception exception) { Log.LogError($"RE_GIFT_FAILED {exception}"); }
    }
}
