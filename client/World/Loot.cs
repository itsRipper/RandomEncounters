using EFT.InventoryLogic;

namespace RandomEncounters.World;

public static class Loot
{
    private const int LooseRounds = 60;
    private const int FindChance = 5;

    private static readonly string[] Bags = { ItemId.ScavBackpack, ItemId.Attack2Backpack, ItemId.TriZipBackpack, ItemId.PilgrimBackpack };

    private static readonly string[] Meals = { ItemId.BeefStew, ItemId.SquashSpread, ItemId.Sprats, ItemId.Saury, ItemId.ArmyCrackers, ItemId.Noodles };

    private static readonly string[] Drinks = { ItemId.Vodka, ItemId.PevkoBeer, ItemId.IceTea, ItemId.Water };

    private static readonly string[] Bottles = { ItemId.Vodka, ItemId.PevkoBeer };
    private static readonly string[] Keepsakes = { ItemId.CultistKnife, ItemId.Cigarettes, ItemId.Matches, ItemId.Syringe };

    private static readonly string[] Belongings =
    {
        ItemId.Bandage, ItemId.Cigarettes, ItemId.DuctTape, ItemId.Matches, ItemId.ZibboLighter, ItemId.ArmyCrackers, ItemId.Screwdriver, ItemId.Bolts,
    };

    private static readonly string[] Valuables = { ItemId.GoldenChain, ItemId.Salewa, ItemId.Propital, ItemId.Sugar, ItemId.Vodka, ItemId.ZibboLighter };
    private static readonly string[] Finds = { ItemId.GraphicsCard, ItemId.Moonshine };

    private static readonly (string Weapon, string Magazine, string Ammo)[] Guns =
    {
        (ItemId.Ak74N, ItemId.Ak74Magazine, ItemId.Ammo545Ps),
        (ItemId.Akm, ItemId.AkmMagazine, ItemId.Ammo762Ps),
        (ItemId.M4A1, ItemId.M4A1Magazine, ItemId.Ammo556M855),
        (ItemId.Mp5, ItemId.Mp5Magazine, ItemId.Ammo9M882),
        (ItemId.AsVal, ItemId.AsValMagazine, ItemId.Ammo939Sp5),
    };

    public static CompoundItem Bag(Random random)
    {
        var contents = new List<Item> { Valuable(random) };
        for (var i = random.Next(2, 4); i > 0; i--) contents.Add(Props.Create(Pick(random, Belongings)));
        return Props.Fill(Props.Create(Pick(random, Bags)), contents);
    }

    public static CompoundItem EmptiedBag(Random random) =>
        Props.Fill(Props.Create(ItemId.ScavBackpack), new[] { Props.Create(Pick(random, Belongings)), Props.Create(Pick(random, Meals)) });

    public static CompoundItem ArmsCase(Random random)
    {
        var contents = new List<Item>();
        for (var i = random.Next(2, 4); i > 0; i--)
        {
            var gun = Pick(random, Guns);
            contents.Add(Props.CreateWeapon(gun.Weapon));
            contents.Add(Props.CreateMagazine(gun.Magazine, gun.Ammo));
            contents.Add(Props.CreateMagazine(gun.Magazine, gun.Ammo));
            contents.Add(Props.Create(gun.Ammo, LooseRounds));
        }
        return Props.Fill(Props.Create(ItemId.WeaponCase), contents);
    }

    public static Item Valuable(Random random) => Props.Create(Pick(random, random.Next(100) < FindChance ? Finds : Valuables));

    public static Item Cash(Random random) => Props.Create(ItemId.Roubles, random.Next(5, 40) * 1000);

    public static IEnumerable<Item> Meal(Random random, int people)
    {
        for (var i = 0; i < people; i++) yield return Props.Create(Pick(random, Meals));
        for (var i = 0; i < people; i++) yield return Props.Create(Pick(random, Drinks));
        yield return Props.Create(ItemId.Cigarettes);
    }

    public static IEnumerable<Item> Booze(Random random, int count)
    {
        for (var i = 0; i < count; i++) yield return Props.Create(Pick(random, Bottles));
        yield return Props.Create(ItemId.Cigarettes);
    }

    public static IEnumerable<Item> LastDrink() => new[] { Props.Create(ItemId.Vodka), Props.Create(ItemId.Cigarettes) };

    public static Item Keepsake(Random random) => Props.Create(Pick(random, Keepsakes));

    public static IEnumerable<Item> PocketContents(Random random)
    {
        for (var i = random.Next(3, 6); i > 0; i--) yield return Props.Create(Pick(random, Belongings));
    }

    public static IEnumerable<Item> FirstAid() => new[] { Props.Create(ItemId.Bandage), Props.Create(ItemId.Tourniquet), Props.Create(ItemId.Syringe) };

    public static IEnumerable<Item> Restraints() => new[] { Props.Create(ItemId.DuctTape), Props.Create(ItemId.Paracord), Props.Create(ItemId.Pliers) };

    public static IEnumerable<Item> BreakInTools() => new[] { Props.Create(ItemId.TntBrick), Props.Create(ItemId.ElectricDrill), Props.Create(ItemId.DuctTape) };

    public static IEnumerable<Item> RitualVessels() => new[] { Props.Create(ItemId.Saline), Props.Create(ItemId.Saline), Props.Create(ItemId.Syringe) };

    public static IEnumerable<Item> Stash(Random random)
    {
        var gun = Pick(random, Guns);
        yield return Props.CreateWeapon(gun.Weapon);
        yield return Bag(random);
        yield return Props.Create(ItemId.Grizzly);
        yield return Props.Create(ItemId.Propital);
        yield return Props.CreateMagazine(gun.Magazine, gun.Ammo);
        yield return Props.CreateMagazine(gun.Magazine, gun.Ammo);
    }

    public static CompoundItem Payment(Random random) => Props.Fill(Props.Create(ItemId.DuffleBag), new[]
    {
        Props.Create(ItemId.Roubles, random.Next(80, 220) * 1000),
        Props.Create(ItemId.Dollars, random.Next(3, 12) * 100),
    });

    private static T Pick<T>(Random random, T[] from) => from[random.Next(from.Length)];
}
