using Tristinwold.Gameplay;

namespace Tristinwold.Gameplay.Tests;

public class SettlingTests
{
    [Fact]
    public void Two_classes_learned_give_the_moves_of_both_and_one_limit_break_of_either()
    {
        var hero = new Hero { Discipline = "EtherAeronaut", Level = 12 };
        hero.Join("Shapeshifter"); // an artificer cross-classed into a druid
        var moves = QuickBar.Moves(hero).Select(a => a.Id).ToList();
        Assert.Contains("shift", moves);
        Assert.Contains("harpoon", moves); // the old class's moves are still there
        Assert.Equal("half_form", Classes.Get(hero.UltimateOf).Limit.Id);
        Assert.Equal("EtherAeronaut", hero.Artificer); // and the golem walks with them still
        hero.Ultimate = "EtherAeronaut";
        Assert.Equal("overdrive", Classes.Get(hero.UltimateOf).Limit.Id);
        Assert.Single(QuickBar.Moves(hero), a => a.Id is "overdrive" or "half_form"); // one limit break at a time
        hero.Ultimate = "Wizard"; // not one they've learned
        Assert.Equal("Shapeshifter", hero.UltimateOf);
        var druid = new Hero { Discipline = "Shapeshifter", Level = 12 };
        druid.Join("Saboteur"); // a druid who becomes an artificer
        druid.Ultimate = "Shapeshifter";
        Assert.Contains(QuickBar.Moves(druid), a => a.Id == "half_form");
        Assert.Contains(QuickBar.Moves(druid), a => a.Id == "shift");
        Assert.Equal("Saboteur", druid.Artificer);
    }

    [Fact]
    public void The_company_wears_what_the_hero_gives_them_and_its_stronger_for_it()
    {
        var pack = new Pack();
        foreach (var id in new[] { "steel_sword", "steel_plate", "iron_mail", "heavy_crossbow" }) pack.Add(id);
        var squire = new Bond { Role = BondRole.Squire, KindId = "squire" };
        var wolf = new Bond { Role = BondRole.Pet, KindId = "wolf" };
        Assert.True(Kit.Give(squire, pack, "steel_sword"));
        Assert.True(Kit.Give(squire, pack, "steel_plate"));
        Assert.Equal(0, pack.Count("steel_sword"));
        var (damage, armor, _) = Kit.Adds(squire);
        Assert.True(damage > 0.15 && armor >= 40, $"{damage} {armor}");
        Assert.False(Kit.Give(wolf, pack, "heavy_crossbow")); // a beast carries no weapon
        Assert.True(Kit.Give(wolf, pack, "iron_mail")); // but wears armour
        Assert.True(Kit.Give(squire, pack, "heavy_crossbow")); // a crossbow for the sword: the sword comes back
        Assert.Equal(1, pack.Count("steel_sword"));
        Kit.TakeBack(squire, pack, Slot.Body);
        Assert.Equal(1, pack.Count("steel_plate"));
        var kept = System.Text.Json.JsonSerializer.Deserialize<Bond>(System.Text.Json.JsonSerializer.Serialize(squire))!;
        Assert.Equal("heavy_crossbow", kept.Gear[Slot.Weapon]);
    }

    [Fact]
    public void The_best_spare_in_the_pack_goes_to_an_apprentice_and_nothing_goes_back_and_forth()
    {
        var pack = new Pack();
        foreach (var id in new[] { "apprentice_staff", "oak_wand", "leather_cap", "wooden_shield" }) pack.Add(id);
        var apprentice = new Bond { Role = BondRole.Apprentice, KindId = "squire" };
        var wolf = new Bond { Role = BondRole.Pet, KindId = "wolf" };

        // In their shirt: the staff first (the most damage), then the rest, until there's nothing in the pack for them.
        var given = new List<string>();
        while (Kit.Upgrade(apprentice, pack) is { } up)
        {
            Assert.True(up.Gain > 0);
            Assert.True(Kit.Give(apprentice, pack, up.Item.Id));
            given.Add(up.Item.Id);
            Assert.True(given.Count < 10, string.Join(", ", given)); // never a loop
        }
        Assert.Equal("apprentice_staff", given[0]);
        Assert.Contains("leather_cap", given);
        Assert.Equal("apprentice_staff", apprentice.Gear[Slot.Weapon]);
        // A one-handed wand and a shield aren't worth the staff, so the staff stays.
        Assert.True(Kit.Gain(apprentice, Items.Get("oak_wand")!) <= 0);

        // Nothing the hero would sooner wear himself.
        var fresh = new Bond { Role = BondRole.Apprentice, KindId = "squire" };
        Assert.Null(Kit.Upgrade(fresh, pack, keep: i => i.Slot == Slot.Weapon || i.Slot == Slot.Offhand || i.Slot == Slot.Head || i.Slot == Slot.Body));

        // Worth making or buying another only while more of them lack it than there are spares.
        var company = new[] { fresh, apprentice, wolf };
        var staff = Items.Get("apprentice_staff")!;
        var empty = new Pack();
        Assert.True(Kit.Wanted(company, empty, staff)); // fresh has no weapon
        empty.Add("apprentice_staff");
        Assert.False(Kit.Wanted(company, empty, staff)); // one spare, one wanting
        Assert.False(Kit.Wanted([wolf], new Pack(), staff)); // a beast carries no weapon
    }

    [Fact]
    public void A_colony_hires_guards_only_once_it_has_a_barracks_and_they_are_paid_from_the_till()
    {
        var city = CityEconomy.Start(5);
        var hall = new Hall { Owner = "Ana", Hero = "Ana", Kind = HallKind.Colony, Name = "Ana's Colony", X = 900, Z = 900 };
        Assert.True(city.Apply(CityAction.HallFound(hall)));
        var colony = city.HallOf("Ana", HallKind.Colony)!;
        Assert.False(city.Apply(CityAction.HallGuard(colony.Key))); // no barracks yet: the settlers defend it
        Assert.True(ColonyDefence.SettlersFight(barracks: false, guardsStanding: 0));
        for (var s = Settling.Market; s <= Settling.Barracks; s++) Assert.True(city.Apply(CityAction.Grew(colony.Town, s)));
        colony.Members = 4;
        for (var i = 0; i < ColonyDefence.MostGuards(colony); i++) Assert.True(city.Apply(CityAction.HallGuard(colony.Key)));
        Assert.False(city.Apply(CityAction.HallGuard(colony.Key))); // more people, more guards; not past that
        Assert.Equal(3, colony.Guards);
        Assert.False(ColonyDefence.SettlersFight(barracks: true, guardsStanding: 2));
        Assert.True(ColonyDefence.SettlersFight(barracks: true, guardsStanding: 0)); // every guard down: they take up arms again
        colony.Till = 50;
        city.TendHalls(Halls.JobSeconds);
        Assert.Equal(50 + 3 * 4 - ColonyDefence.Wage * 3, colony.Till);
        Assert.True(ColonyDefence.Blow(close: true, deviant: false) > ColonyDefence.Blow(close: true, deviant: true));
    }

    [Fact]
    public void With_guards_up_only_a_colonys_woodcutters_go_in_beside_them_and_the_rest_get_out_of_the_way()
    {
        Assert.Equal(Defender.Fights, ColonyDefence.SettlerRole(0)); // the first settler cuts timber
        Assert.Equal(Defender.Throws, ColonyDefence.SettlerRole(1));
        Assert.Equal(Defender.Fights, ColonyDefence.SettlerRole(2));
        // No barracks, or every guard down: they all take up arms.
        Assert.True(ColonyDefence.SettlersFight(barracks: false, guardsStanding: 0, Defender.Throws));
        Assert.True(ColonyDefence.SettlersFight(barracks: true, guardsStanding: 0, Defender.Throws));
        // Guards standing: the fighters go in with them; the others shelter.
        Assert.True(ColonyDefence.SettlersFight(barracks: true, guardsStanding: 2, Defender.Fights));
        Assert.False(ColonyDefence.SettlersFight(barracks: true, guardsStanding: 2, Defender.Throws));
        Assert.False(ColonyDefence.SettlersFight(barracks: false, guardsStanding: 0, Defender.Cowers)); // nobody sends a child at it
    }

    [Fact]
    public void A_colonys_stone_wall_makes_only_its_own_guards_harder_to_beat()
    {
        Assert.Equal((1.0, 1.0, 0.0), ColonyDefence.GuardEdge(walled: false, inside: true)); // no wall, no edge
        var (health, damage, armor) = ColonyDefence.GuardEdge(walled: true, inside: true);
        Assert.True(health > 1 && damage > 1 && armor > 0);
        var outside = ColonyDefence.GuardEdge(walled: true, inside: false);
        Assert.Equal(health, outside.Health); // their kit and practice go with them
        Assert.Equal(0, outside.Armor); // but not the wall at their backs
    }

    [Fact]
    public void A_world_saved_before_the_barracks_keeps_its_walls()
    {
        var old = """{"Grown":{"camp:rimecrag":4,"camp:holt":3,"colony:Ana":2}}""";
        var city = System.Text.Json.JsonSerializer.Deserialize<CityEconomy>(old)!;
        Assert.Equal(Settling.Walls, city.GrownOf("camp:rimecrag")); // had its palisade: keeps it, and has its barracks
        Assert.Equal(Settling.Chamber, city.GrownOf("camp:holt"));
        Assert.Equal(Settling.Market, city.GrownOf("colony:Ana"));
        Assert.Equal(Settling.Barracks, Settling.Next(Settling.Chamber)!.Stage);
        var saved = System.Text.Json.JsonSerializer.Serialize(city);
        Assert.DoesNotContain("\"Grown\"", saved);
        Assert.Equal(Settling.Walls, System.Text.Json.JsonSerializer.Deserialize<CityEconomy>(saved)!.GrownOf("camp:rimecrag"));
    }

    [Fact]
    public void A_refuge_grows_a_step_at_a_time_and_a_colony_starts_with_its_tavern()
    {
        var city = CityEconomy.Start(5);
        const string refuge = "camp:rimecrag", colony = "colony:Ana";
        Assert.Equal((0, Settling.Tavern), (city.GrownOf(refuge), city.GrownOf(colony)));
        Assert.False(city.Apply(CityAction.Grew(refuge, Settling.Market))); // not before the tavern
        Assert.True(city.Apply(CityAction.Grew(refuge, Settling.Tavern)));
        Assert.False(city.Apply(CityAction.Grew(refuge, Settling.Tavern))); // not twice
        Assert.True(city.Apply(CityAction.Grew(colony, Settling.Market))); // a colony goes straight on to its market
        for (var s = Settling.Market; s <= Settling.Walls; s++) Assert.True(city.Apply(CityAction.Grew(refuge, s)));
        Assert.Equal(Settling.Walls, city.GrownOf(refuge));
        Assert.Null(Settling.Next(city.GrownOf(refuge)));
        Assert.False(city.Apply(CityAction.Grew(refuge, Settling.Walls + 1)));
        Assert.All(Settling.Steps, s => Assert.All(s.Needs, n => Assert.NotNull(Items.Get(n.Id))));
        var copy = System.Text.Json.JsonSerializer.Deserialize<CityEconomy>(System.Text.Json.JsonSerializer.Serialize(city))!;
        Assert.Equal(Settling.Walls, copy.GrownOf(refuge));
    }
}
