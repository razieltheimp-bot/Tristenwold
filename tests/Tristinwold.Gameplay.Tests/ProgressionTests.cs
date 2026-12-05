using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.Gameplay.Tests;

/// <summary>The twelve classes, levels and skill ranks, companions growing up, and taming the young.</summary>
public class ProgressionTests
{
    [Fact]
    public void Twelve_classes_three_to_a_calling_each_with_its_own_moves()
    {
        Assert.Equal(18, Classes.All.Count);
        foreach (var calling in Enum.GetValues<Calling>()) Assert.Equal(3, Classes.Of(calling).Count());
        // No two classes share a move (bar the mages' element switch; the druids' magic is an older telling of other callings', so theirs don't count).
        var moves = Classes.All.Where(d => d.Calling != Calling.Druid).SelectMany(d => d.Skills).Where(a => a.Id != "attune").Select(a => a.Id).ToList();
        Assert.Equal(moves.Count, moves.Distinct().Count());
        Assert.All(Classes.All, d => Assert.False(string.IsNullOrWhiteSpace(d.Text)));
        // Old characters keep the nearest class.
        Assert.Equal("Paladin", Classes.For("Knight").Id);
        Assert.Equal("Assassin", Classes.For("Rogue_Hooded").Id);
        Assert.Equal("Barbarian", Classes.Get("barbarian").Id);
        // The bards: a poet, a scribe and a musician, taught at the Bards' College.
        Assert.Equal(["Poet", "Scribe", "Musician"], Classes.Of(Calling.Bard).Select(d => d.Id));
        Assert.Equal("the Bards' College", Classes.GuildOf(Calling.Bard));
    }

    [Fact]
    public void Levels_bring_skill_points_that_rank_up_moves()
    {
        var hero = new Hero { Discipline = "Barbarian" };
        Assert.Equal(0, hero.Gain(Hero.XpToNext(1) - 1));
        Assert.Equal(1, hero.Gain(1));
        Assert.Equal(2, hero.Level);
        Assert.Equal(1, hero.Points);
        Assert.True(hero.Raise("cleave"));
        Assert.False(hero.Raise("cleave")); // no points left
        Assert.Equal(1.15, hero.Power("cleave"), 3);
        hero.Gain(100000);
        while (hero.Raise("cleave")) { }
        Assert.Equal(Hero.MaxRank, hero.Rank("cleave"));
        // Joining another class keeps the old one's ranks for later, and gives half the hero's levels in points for the new way.
        var points = hero.Points;
        hero.Join("Wizard");
        Assert.Equal(points + hero.Level / 2, hero.Points);
        Assert.Equal(Hero.MaxRank, hero.Learned["Barbarian"]["cleave"]);
        Assert.Equal(1, hero.Rank("cleave"));
    }

    [Fact]
    public void A_companion_grows_up_learns_moves_and_gets_hungry()
    {
        var pup = new Bond { KindId = "wolf", Role = BondRole.Pet };
        Assert.True(pup.Size < 0.5);
        Assert.Empty(pup.Skills);
        pup.Gain(100000);
        Assert.True(pup.Level > 10);
        Assert.Equal(1, pup.Growth);
        Assert.Contains(pup.Skills, s => s.Name == "Savage Bite");
        pup.Tick(Bond.HungerSeconds);
        Assert.True(pup.Starving);
        var hungry = pup.Strength;
        pup.Feed();
        Assert.True(pup.Strength > hungry);

        var squire = new Bond { KindId = "squire", Role = BondRole.Squire };
        squire.Tick(Bond.HungerSeconds * 2);
        Assert.False(squire.Hungry); // people feed themselves
    }

    [Fact]
    public void A_hero_struck_down_drops_half_their_crowns_and_half_their_goods_but_keeps_their_gear()
    {
        var pack = new Pack();
        pack.Add("iron_ore", 7);
        pack.Add("oak_log", 4);
        pack.Add("herring", 1); // half of one is nothing
        pack.Add("healing_draught", 4);
        var sword = Items.All.First(i => i.Kind == ItemKind.Gear).Id;
        pack.Add(sword);
        var hoard = Forfeit.Halve(pack, 101);
        Assert.Equal(50, hoard.Crowns);
        Assert.Equal(3, hoard.Items["iron_ore"]);
        Assert.Equal(2, hoard.Items["oak_log"]);
        Assert.False(hoard.Items.ContainsKey("herring"));
        Assert.Equal(4, pack.Count("iron_ore"));
        Assert.Equal(2, pack.Count("oak_log"));
        Assert.Equal(1, pack.Count("herring"));
        Assert.Equal(4, pack.Count("healing_draught")); // not goods
        Assert.Equal(1, pack.Count(sword)); // nor gear
        Assert.All(hoard.Items.Keys, id => Assert.True(Forfeit.Forfeits(Items.Get(id)!)));

        // Taken back off whatever killed them.
        Assert.Equal(50, Forfeit.Recover(pack, hoard));
        Assert.Equal(7, pack.Count("iron_ore"));
        Assert.Equal(0, Forfeit.Recover(pack, new Hoard { Items = { ["no_such_thing"] = 5 } }));
        Assert.Equal(0, pack.Count("no_such_thing"));
    }

    [Fact]
    public void Every_beast_struck_down_is_dead_unless_its_hero_is_a_Ranger_or_a_Shapeshifter()
    {
        var wolf = new Bond { KindId = "wolf", Role = BondRole.Pet };
        var horse = new Bond { KindId = "horse", Role = BondRole.Pet };
        foreach (var hero in new[] { "Paladin", "Wizard", "Barbarian", "Stormdruid", "Spiritcaller" })
        {
            Assert.True(PartyRules.Dies(wolf, hero));
            Assert.True(PartyRules.Dies(horse, hero));
        }
        foreach (var keeper in new[] { "Ranger", "Shapeshifter" })
        {
            Assert.True(PartyRules.KeepsPets(keeper));
            Assert.False(PartyRules.Dies(wolf, keeper));
            Assert.False(PartyRules.Dies(horse, keeper));
            Assert.True(PartyRules.Dies(new Bond { KindId = "dragon_gold", Role = BondRole.Dragon }, keeper)); // a dragon is a dragon
            Assert.True(PartyRules.Dies(new Bond { Role = BondRole.Apprentice }, keeper));
        }
        Assert.False(PartyRules.Dies(new Bond { Role = BondRole.Golem }, "Paladin")); // a golem is mended
    }

    [Fact]
    public void A_dragon_can_carry_its_knight_from_level_ten_and_is_lost_if_it_falls_at_any_age()
    {
        var dragon = new Bond { KindId = "dragon_gold", Role = BondRole.Dragon };
        Assert.True(dragon.DiesIfFelled);
        Assert.False(dragon.Rideable);
        Assert.Equal("hatchling", dragon.Stage);
        while (dragon.Level < 10) dragon.Gain(Bond.XpToNext(dragon.Level));
        Assert.True(dragon.Rideable);
        Assert.True(dragon.DiesIfFelled); // grown or not: struck down, it's dead, and it's another egg
        Assert.Equal(1, dragon.Size);
        Assert.Contains(dragon.Skills, s => s.Id == "breath");
    }

    [Fact]
    public void Young_beasts_and_monsters_can_be_tamed_but_not_people_or_the_dead()
    {
        Assert.True(Taming.Tameable("wolf"));
        Assert.True(Taming.Tameable("frost_troll"));
        Assert.True(Taming.Tameable("dragon_red"));
        Assert.False(Taming.Tameable("dragon_red_corrupt"));
        Assert.False(Taming.Tameable("bandit"));
        Assert.False(Taming.Tameable("draugr"));
        Assert.Equal("Bear Cub", Taming.YoungName("bear", "Cave Bear"));
        Assert.Equal("Red Wyrmling", Taming.YoungName("dragon_red", "Red Dragon"));
        Assert.Equal(0, Taming.Chance(kinNearby: true, offeringMeat: true, beastmaster: true, 30));
        Assert.Equal(1, Taming.Chance(false, false, beastmaster: true, 1));
        Assert.True(Taming.Chance(false, true, false, 1) > Taming.Chance(false, false, false, 1));
    }

    [Fact]
    public void Corrupted_dragons_are_tougher_and_never_wary()
    {
        var gold = Bestiary.Get("dragon_gold");
        var fallen = Bestiary.Get("dragon_gold_corrupt");
        Assert.Equal("dragon_gold_corrupt", fallen.Id);
        Assert.True(gold.Wary);
        Assert.False(fallen.Wary);
        Assert.True(fallen.Health > gold.Health && fallen.Damage > gold.Damage);
    }
}

/// <summary>The Rift spreading from dragon to dragon.</summary>
public class CorruptionTests
{
    [Fact]
    public void Enough_wounds_from_a_corrupted_dragon_turn_another_and_a_little_ebbs_away()
    {
        var c = 0.0;
        c = Corruption.Infect(c, 150, 600);
        Assert.False(Corruption.Turns(c));
        Assert.Equal(0.4, c, 3);
        Assert.Equal(0.4 - 30 / Corruption.EbbSeconds, Corruption.Ebb(c, 30), 3);
        Assert.Equal(0, Corruption.Ebb(c, 1000));
        for (var i = 0; i < 3; i++) c = Corruption.Infect(c, 80, 600);
        Assert.True(Corruption.Turns(c));
        Assert.Equal(1, c); // never more than full
    }

    [Fact]
    public void A_wyrmling_is_far_harder_to_win_over_than_any_beast()
    {
        // It won't look at a green hero at all, and a ranger's knack doesn't decide it.
        Assert.Equal(0, Taming.Chance(false, true, true, Taming.DragonLevel - 1, 10, dragon: true));
        Assert.True(Taming.Chance(false, false, true, Taming.DragonLevel, dragon: true) < 1);
        // Far worse odds than a wolf pup's, for the same hero.
        Assert.True(Taming.Chance(false, true, false, 10, 3, dragon: true) < Taming.Chance(false, true, false, 10, 3) / 2);
        // Years and a way with beasts count for most; meat for little; never better than even.
        Assert.True(Taming.Chance(false, false, false, 20, 8, dragon: true) > Taming.Chance(false, false, false, 10, 1, dragon: true));
        Assert.True(Taming.Chance(false, true, false, 10, dragon: true) - Taming.Chance(false, false, false, 10, dragon: true) <= 0.05 + 1e-9);
        Assert.Equal(0.5, Taming.Chance(false, true, true, 60, 10, dragon: true));
        Assert.Equal(0, Taming.Chance(true, true, true, 60, 10, dragon: true)); // and never with its kin close
        Assert.True(Taming.Tameable("dragon_red") && Taming.Tameable("dragon_gold") && !Taming.Tameable("dragon_red_corrupt"));
    }

    [Fact]
    public void An_immortal_keeps_every_class_they_learn_with_its_ranks()
    {
        var hero = new Hero { Discipline = "Paladin", Level = 10, Points = 2 };
        hero.Raise("holy_light");
        hero.Raise("holy_light");
        Assert.Equal(3, hero.Rank("holy_light"));
        hero.Join("Wizard");
        Assert.Equal("Wizard", hero.Discipline);
        Assert.Equal(1, hero.Rank("holy_light")); // the wizard knows no holy light
        Assert.Equal(5, hero.Points); // half their levels, to spend on the new way
        Assert.True(hero.Knows("Paladin") && hero.Knows("Wizard") && !hero.Knows("Thief"));
        Assert.Equal(["Wizard", "Paladin"], hero.Classes);
        hero.Raise("fireball");
        hero.Join("Paladin");
        Assert.Equal(3, hero.Rank("holy_light")); // back, with every rank
        Assert.Equal(4, hero.Points); // nothing given twice for a way learned already
        hero.Join("Wizard");
        Assert.Equal(2, hero.Rank("fireball"));
        var back = System.Text.Json.JsonSerializer.Deserialize<Hero>(System.Text.Json.JsonSerializer.Serialize(hero))!;
        Assert.Equal(["Wizard", "Paladin"], back.Classes);
        Assert.Equal(3, back.Learned["Paladin"]["holy_light"]);
    }

    [Fact]
    public void A_Poet_and_a_Scribe_take_on_any_number_of_apprentices_and_a_Musician_keeps_any_number_of_beasts_but_loses_the_fallen()
    {
        Assert.False(PartyRules.FreeApprentices("Poet")); // a Poet raises the dead instead: five living, and as many bones as they like
        Assert.False(PartyRules.FreeApprentices("Warlock"));
        Assert.True(PartyRules.FreeApprentices("Scribe"));
        Assert.False(PartyRules.FreeApprentices("Musician"));
        Assert.True(PartyRules.FreePets("Musician"));
        Assert.False(PartyRules.KeepsPets("Musician"));
        Assert.True(PartyRules.Dies(new Bond { Role = BondRole.Pet }, "Musician"));
        var many = Enumerable.Range(0, 9).Select(_ => new Bond { Role = BondRole.Pet, Following = true }).ToList();
        Assert.True(PartyRules.MayFollow(many, new Bond { Role = BondRole.Pet }, PartyRules.FreePets("Musician")));
        Assert.False(PartyRules.MayFollow(many, new Bond { Role = BondRole.Pet }, PartyRules.FreePets("Poet")));
    }

    [Fact]
    public void Beating_another_hero_is_worth_a_share_of_a_level_of_theirs()
    {
        Assert.Equal((int)Math.Round(Hero.XpToNext(10) * Hero.BeatenHeroShare), Hero.XpForHero(10));
        Assert.True(Hero.XpForHero(20) > Hero.XpForHero(5), "a stronger hero is worth more");
        Assert.Equal(Hero.XpForHero(1), Hero.XpForHero(0)); // a level nobody said: worth a first-level hero
        Assert.True(Hero.XpForHero(1) >= 10);
    }

    [Fact]
    public void An_apprentice_on_watch_at_a_place_the_hero_rules_stays_off_the_road_till_brought_back()
    {
        var city = new CityEconomy();
        var colony = city.CouncilOf(Halls.ColonyTown("Vann"));
        colony.Colony = true;
        colony.Heroes.Add("Vann");
        var town = city.CouncilOf("c:3:4");
        town.Heroes.Add("Vann");
        town.Members["m1"] = "Old Brann";
        town.Fallen.Add("m1"); // the last of its table drawn on: it answers to him
        var shared = city.CouncilOf("c:5:6");
        shared.Heroes.AddRange(["Vann", "Ysolde"]); // two at the table: nobody rules it
        Assert.Equal(["c:3:4", Halls.ColonyTown("Vann")], Watch.Places(city, "Vann"));
        Assert.Empty(Watch.Places(city, "Ysolde"));

        var lad = new Bond { Name = "Brin", Role = BondRole.Apprentice, Following = true };
        Assert.True(Watch.CanPost(lad));
        Assert.False(Watch.CanPost(new Bond { Role = BondRole.Pet }), "a dog stands no watch");
        Assert.False(Watch.CanPost(new Bond { Role = BondRole.Apprentice, Keeps = Keeping.Home }), "not while keeping shop");
        lad.Posted = "c:3:4";
        lad.Following = false;
        Assert.False(Watch.CanPost(lad), "posted once is enough");
        Assert.False(PartyRules.MayFollow([lad], lad, false, true), "they can't be called while they're on watch");
        Assert.False(Homestead.Free(lad), "nor set to work at home");
        var saved = System.Text.Json.JsonSerializer.Deserialize<Bond>(System.Text.Json.JsonSerializer.Serialize(lad))!;
        Assert.Equal("c:3:4", saved.Posted);
    }

    [Fact]
    public void A_Warlock_raises_a_fallen_apprentice_as_bones_of_their_class_at_level_one_and_a_Sorcerer_raises_beasts()
    {
        var pupil = new Bond { Name = "Edda", KindId = "squire", Role = BondRole.Squire, Trains = "Paladin", Level = 7, Xp = 300, Race = "human", Gear = { [Slot.Weapon] = "iron_sword" } };
        Assert.True(PartyRules.Raises("Warlock", pupil));
        Assert.True(PartyRules.Raises("Poet", pupil));
        Assert.True(PartyRules.Raises("Spiritcaller", pupil));
        Assert.False(PartyRules.FreeApprentices("Spiritcaller"));
        Assert.False(PartyRules.Raises("Scribe", pupil));
        Assert.False(PartyRules.Raises("Sorcerer", pupil));
        Assert.False(PartyRules.Raises("Wizard", pupil));
        var bones = PartyRules.Raise(pupil);
        Assert.Equal(("Edda", "squire", BondRole.Squire, "Paladin", 1, 0), (bones.Name, bones.KindId, bones.Role, bones.Trains, bones.Level, bones.Xp));
        Assert.True(bones.Undead);
        Assert.Empty(bones.Gear); // what they carried came back to the hero when they fell
        Assert.False(PartyRules.Raises("Warlock", bones)); // dust doesn't get up twice
        var five = Enumerable.Range(0, PartyRules.MaxApprentices).Select(_ => new Bond { Role = BondRole.Apprentice, Following = true }).ToList();
        Assert.False(PartyRules.MayFollow(five, new Bond { Role = BondRole.Apprentice }, false)); // a sixth living one waits at home
        Assert.True(PartyRules.MayFollow(five, bones, false)); // but bones always have room
        var crowd = five.Concat(Enumerable.Range(0, 8).Select(_ => new Bond { Role = BondRole.Apprentice, Following = true, Undead = true })).ToList();
        Assert.True(PartyRules.MayFollow(crowd.Skip(1).ToList(), new Bond { Role = BondRole.Apprentice }, false)); // and they don't count towards the living five
        Assert.True(PartyRules.Dies(bones, "Warlock"));

        var wolf = new Bond { Name = "Grey", KindId = "wolf", Role = BondRole.Pet, Level = 5 };
        Assert.True(PartyRules.FreePets("Sorcerer"));
        Assert.True(PartyRules.Raises("Sorcerer", wolf));
        Assert.False(PartyRules.Raises("Warlock", wolf));
        Assert.False(PartyRules.Raises("Musician", wolf));
        Assert.False(PartyRules.Raises("Poet", wolf));
        var bonewolf = PartyRules.Raise(wolf);
        Assert.Equal((5, true, false), (bonewolf.Level, bonewolf.Undead, bonewolf.Eats)); // the dead don't eat
        var saved = System.Text.Json.JsonSerializer.Deserialize<Bond>(System.Text.Json.JsonSerializer.Serialize(bonewolf))!;
        Assert.True(saved.Undead);
    }

    [Fact]
    public void Every_caster_can_keep_up_their_basic_spell_for_twenty_seconds()
    {
        // Mana comes back at 3% a second in a fight (Combatant.Tick). (A Paladin's Smite tires them in about 12: the
        // strongest class's brake, on purpose.)
        foreach (var c in Classes.All.Where(c => c.Primary.Pays == AttackKind.Spell))
        {
            var (pool, back) = (c.Mana, c.Mana * 0.03);
            var spend = c.Primary.Cost / Math.Max(c.Primary.Cooldown, 0.3);
            var lasts = spend <= back ? double.PositiveInfinity : pool / (spend - back);
            Assert.True(lasts >= 20, $"{c.Name}: {lasts:0} s");
        }
    }
}
