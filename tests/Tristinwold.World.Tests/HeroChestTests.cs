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
    public void A_hall_a_guild_a_hold_and_a_colony_on_another_world_each_keep_a_chest()
    {
        var city = CityEconomy.Start(5);
        var hall = new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Monastery, Number = 2 };
        string[] places = [HeroChests.HallPlace(hall), HeroChests.GuildPlace("iron_circle"), HeroChests.HoldPlace(3), HeroChests.StarPlace("w1")];
        foreach (var place in places)
        {
            Assert.True(HeroChests.Later(place) && HeroChests.Kept(place) && HeroChests.IsPlace(place), place);
            Assert.True(city.Apply(HeroChests.Put("Mira", place, HeroChests.Crowns, 500)), place);
            Assert.Equal(500, city.ChestOf("Mira", place)![HeroChests.Crowns]);
            Assert.False(HeroChests.Forced(place)); // nobody else gets into one of these
            Assert.False(HeroChests.Seen(place));
            Assert.True(CityEconomy.ChestActionAllowed("Mira", HeroChests.Take("Mira", place, HeroChests.Crowns, 500)));
            Assert.False(CityEconomy.ChestActionAllowed("Dax", HeroChests.Take("Mira", place, HeroChests.Crowns, 500)));
        }
        // A member's chest at a hall is their own, apart from its founder's.
        Assert.Null(city.ChestOf("Dax", places[0]));
        // A mark with nothing after it, a bar in it (the book's own divider), or far too long: no such place.
        foreach (var bad in new[] { HeroChests.HallMark, "hall:Mi|ra#Monastery", "bank:tristinwold", HeroChests.GuildMark + new string('x', 120) })
        {
            Assert.False(HeroChests.Later(bad), bad);
            Assert.False(city.Apply(HeroChests.Put("Mira", bad, "pearl", 1)), bad);
        }
        // The first places are as they were: seen by all, forced by anyone (but a ship's lockbox).
        Assert.True(HeroChests.Seen(HeroChests.Wagon) && HeroChests.Forced(HeroChests.Wagon) && !HeroChests.Forced(HeroChests.Ship) && !HeroChests.Later("colony2"));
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
