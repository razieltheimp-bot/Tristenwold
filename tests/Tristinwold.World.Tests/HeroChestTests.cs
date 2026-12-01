using Tristinwold.Gameplay;

namespace Tristinwold.World.Tests;

/// <summary>Heroes' chests in the shared world: only the owner fills or empties one, and breaking in takes nothing from it.</summary>
public class HeroChestTests
{
    [Fact]
    public void The_owner_puts_in_and_takes_out_and_the_chest_is_there_for_everyone()
    {
        var city = CityEconomy.Start(5);
        Assert.True(city.Apply(HeroChests.Put("Mira", HeroChests.Ship, "iron_ingot", 4)));
        Assert.True(city.Apply(HeroChests.Put("Mira", "colony2", "pearl", 1)));
        Assert.Equal(4, city.ChestOf("Mira", HeroChests.Ship)!["iron_ingot"]);
        Assert.True(city.Apply(HeroChests.Take("Mira", HeroChests.Ship, "iron_ingot", 3)));
        Assert.False(city.Apply(HeroChests.Take("Mira", HeroChests.Ship, "iron_ingot", 3))); // only what's there
        Assert.Equal(1, city.ChestOf("Mira", HeroChests.Ship)!["iron_ingot"]);
        Assert.True(city.Apply(HeroChests.Take("Mira", HeroChests.Ship, "iron_ingot", 1)));
        Assert.Empty(city.ChestOf("Mira", HeroChests.Ship)!);
        Assert.Equal(1, city.ChestOf("Mira", "colony2")!["pearl"]);
        // Nowhere a hero keeps a chest, nothing doing.
        Assert.False(city.Apply(HeroChests.Put("Mira", "moon", "pearl", 1)));
        // A whole chest, as its owner had it, for a world that never had it.
        Assert.True(city.Apply(HeroChests.Set("Mira", HeroChests.Wagon, new Dictionary<string, int> { ["bread"] = 6, ["ale"] = 2 })));
        Assert.Equal(new Dictionary<string, int> { ["bread"] = 6, ["ale"] = 2 }, city.ChestOf("Mira", HeroChests.Wagon));
        // The chest at home is the house's own, as its store has it.
        Assert.Null(city.ChestOf("Mira", HeroChests.Home));
        city.Apply(CityAction.StoreSet(new PlayerStore { Owner = "Mira", House = new House { Built = Housing.Stages.Count, Chest = new() { ["wolf_pelt"] = 2 } } }));
        Assert.Equal(2, city.ChestOf("Mira", HeroChests.Home)!["wolf_pelt"]);
    }

    [Fact]
    public void Only_the_owner_fills_empties_or_shuts_their_own_and_breaks_into_others()
    {
        Assert.True(CityEconomy.ChestActionAllowed("Mira", HeroChests.Put("Mira", HeroChests.Ship, "pearl", 1)));
        Assert.True(CityEconomy.ChestActionAllowed("mira", HeroChests.Take("Mira", HeroChests.Ship, "pearl", 1)));
        Assert.False(CityEconomy.ChestActionAllowed("Dax", HeroChests.Take("Mira", HeroChests.Ship, "pearl", 1)));
        Assert.False(CityEconomy.ChestActionAllowed("Dax", HeroChests.Set("Mira", HeroChests.Ship, new Dictionary<string, int>())));
        Assert.True(CityEconomy.ChestActionAllowed("Dax", HeroChests.Break("Mira", HeroChests.Ship, "Dax")));
        Assert.False(CityEconomy.ChestActionAllowed("Dax", HeroChests.Break("Mira", HeroChests.Ship, "Bram"))); // only in your own name
        Assert.False(CityEconomy.ChestActionAllowed("Mira", HeroChests.Break("Mira", HeroChests.Ship, "Mira"))); // and never your own
        Assert.True(CityEconomy.ChestActionAllowed("Mira", CityAction.StoreSet(new PlayerStore { Owner = "Mira#wagon" })));
        Assert.False(CityEconomy.ChestActionAllowed("Dax", CityAction.StoreSet(new PlayerStore { Owner = "Mira" })));
        Assert.False(CityEconomy.ChestActionAllowed("Dax", CityAction.StoreShut("Mira#ship")));
        Assert.True(CityEconomy.ChestActionAllowed("Dax", CityAction.StoreBuy("Mira", "pearl", 40))); // trading at a counter is anyone's
    }

    [Fact]
    public void Breaking_in_gives_a_copy_with_gear_as_its_worth_and_bound_things_left_out()
    {
        var gear = Items.All.First(i => i.Kind == ItemKind.Gear && i.Value > 0);
        var bound = Items.All.FirstOrDefault(i => i.Bound && i.Kind != ItemKind.Gear);
        var chest = new Dictionary<string, int> { ["pearl"] = 3, [gear.Id] = 2 };
        if (bound is not null) chest[bound.Id] = 1;
        var haul = HeroChests.Copy(chest);
        Assert.Equal([("pearl", 3)], haul.Items);
        Assert.Equal(gear.Value * 2, haul.GearCrowns);
        Assert.Equal(3, chest["pearl"]); // nothing taken from it
        Assert.Equal(("Mira", "colony2"), HeroChests.FromSpoils(HeroChests.SpoilsFrom("Mira", "colony2")));
        Assert.Null(HeroChests.FromSpoils("Mira"));
        Assert.Equal(new Dictionary<string, int> { ["pearl"] = 3, [gear.Id] = 2 }, HeroChests.Unpack(HeroChests.Pack(new Dictionary<string, int> { ["pearl"] = 3, [gear.Id] = 2 })));
    }
}
