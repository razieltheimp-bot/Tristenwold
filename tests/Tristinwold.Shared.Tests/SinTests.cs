using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.Shared.Tests;

public class SinTests
{
    const string Capital = "city:tristinwold";

    static void KillDuragon(CityEconomy city, string by = "Joe")
    {
        city.DuragonBack = 0; // he's climbed back out
        Assert.True(city.Apply(CityAction.DuragonFell(by)));
    }

    [Fact]
    public void Past_three_Sins_out_the_demons_raid_up_the_road_heroes_most_take_to_the_Rift()
    {
        var city = CityEconomy.Start(1);
        Assert.True(city.Apply(CityAction.DepthsVia("s:4:7")));
        Assert.True(city.Apply(CityAction.DepthsVia("s:4:7")));
        Assert.True(city.Apply(CityAction.DepthsVia(DemonRaids.Greyhollow)));
        Assert.False(city.Apply(CityAction.DepthsVia("")));
        Assert.Equal(2, city.DepthsVia["s:4:7"]);
        for (var i = 0; i < DemonRaids.FocusAfterSins; i++) KillDuragon(city);
        Assert.Null(city.RaidFocus); // three out: they still come up wherever they like
        KillDuragon(city);
        Assert.Equal("s:4:7", city.RaidFocus);
        city.Day = city.NextRaid;
        Assert.True(city.Apply(CityAction.RaidBegan(new DemonRaid { Id = "raid-x", Trench = "t", City = "Deepholm", Mine = "s:4:7", MineName = "the Black Pit" })));
        Assert.Contains(city.News, n => n.Contains("the road the heroes take down to the Rift"));
    }

    [Fact]
    public void Each_death_of_Duragon_lets_the_next_Sin_out_in_order_and_then_nothing_more()
    {
        var city = CityEconomy.Start(1);
        Assert.Empty(city.SinsOut);
        for (var i = 0; i < Sins.All.Count; i++)
        {
            KillDuragon(city);
            Assert.Equal(i + 1, city.SinsReleased);
            Assert.True(city.SinOut(Sins.All[i].Id));
            Assert.Contains(city.News, n => n.Contains(Sins.All[i].Name) && n.Contains("Rift"));
        }
        Assert.Equal(new[] { "Wrath", "Envy", "Greed", "Sloth", "Gluttony", "Lust" }, city.SinsOut.Select(s => s.Sin));
        KillDuragon(city);
        Assert.Equal(6, city.SinsReleased); // all out: his death just leaves his chest
        Assert.Equal(7, city.DuragonDeaths);
        Assert.Equal("", city.DuragonSpoils.Last().Sigil);
    }

    [Fact]
    public void He_can_only_die_once_till_he_climbs_back_out()
    {
        var city = CityEconomy.Start(1);
        KillDuragon(city);
        Assert.False(city.Apply(CityAction.DuragonFell("Ann"))); // the same day: he's down
        Assert.Equal(1, city.SinsReleased);
        Assert.Equal(1, city.DuragonDeaths);
    }

    [Fact]
    public void Every_seal_Pride_has_broken_brings_the_next_Sin_out_a_level_stronger()
    {
        var city = CityEconomy.Start(1);
        city.SealsBroken = 3;
        KillDuragon(city);
        Assert.Equal(Drifters.LeastLevel + 3, city.SinLevel("wrath"));
        city.SealsBroken = 0;
        KillDuragon(city);
        Assert.Equal(Drifters.LeastLevel, city.SinLevel("envy"));
        Assert.Equal(Drifters.LeastLevel + 3, city.SinLevel("wrath")); // his stays
    }

    [Fact]
    public void A_Sin_levels_like_a_deviant_with_no_ceiling_and_is_never_dead_for_good()
    {
        var city = CityEconomy.Start(1);
        Assert.False(city.Apply(CityAction.SinFell("wrath", "Joe"))); // not out yet
        KillDuragon(city);
        Assert.True(city.Apply(CityAction.SinWon("wrath", "Joe")));
        Assert.Equal(Drifters.LeastLevel + 2, city.SinLevel("wrath"));
        Assert.True(city.Apply(CityAction.SinFell("wrath", "Ann")));
        Assert.True(city.SinDown("wrath"));
        Assert.False(city.Apply(CityAction.SinFell("wrath", "Bo"))); // down already
        Assert.Equal(Drifters.LeastLevel + 3, city.SinLevel("wrath"));
        city.Day += Sins.Down;
        Assert.False(city.SinDown("wrath")); // back the next day
        for (var i = 0; i < 100; i++) city.Apply(CityAction.SinWon("wrath", "Joe"));
        Assert.Equal(Drifters.LeastLevel + 203, city.SinLevel("wrath"));
    }

    [Fact]
    public void Everyone_who_struck_Duragon_has_their_own_share_of_his_chest()
    {
        var city = CityEconomy.Start(1);
        Assert.True(city.Apply(CityAction.DuragonStruck("Ann")));
        Assert.False(city.Apply(CityAction.DuragonStruck("Ann"))); // once is enough
        Assert.True(city.Apply(CityAction.DuragonStruck("Bo")));
        KillDuragon(city, "Joe");
        Assert.Equal(new[] { "Ann", "Bo", "Joe" }, city.DuragonSpoils.Select(s => s.Hero).Order());
        Assert.All(city.DuragonSpoils, s => Assert.Equal(("sigil_wrath", 1, DemonRaids.DuragonLeast), (s.Sigil, s.Fall, s.Level)));
        Assert.Empty(city.DuragonFoes);
        Assert.True(city.Apply(CityAction.DuragonSpoilsTaken("Ann", 1)));
        Assert.False(city.Apply(CityAction.DuragonSpoilsTaken("Ann", 1)));
        Assert.Equal(new[] { "Bo", "Joe" }, city.DuragonSpoils.Select(s => s.Hero).Order());
        Assert.False(city.Apply(CityAction.DuragonStruck("Cy"))); // he's down: nothing to strike
    }

    [Fact]
    public void His_chest_holds_crowns_gems_ingots_forged_pieces_of_his_level_and_the_sigil()
    {
        var loot = Sins.ChestSpoils(new Rng(7), 31, "sigil_envy");
        Assert.InRange(loot.Count(l => Forging.IsForged(l.Id)), 3, 4);
        Assert.All(loot.Where(l => Forging.IsForged(l.Id)), l => Assert.NotNull(Items.Get(l.Id)));
        foreach (var g in new[] { "sapphire", "garnet", "gold_ingot", "steel_ingot" }) Assert.Contains(loot, l => l.Id == g && l.N > 0);
        Assert.Contains(loot, l => l.Id == "sigil_envy");
        Assert.All(Sins.All, s => Assert.Equal(ItemKind.Trophy, Items.Get(s.Sigil)!.Kind));
        Assert.True(Sins.ChestCrowns(40) > Sins.ChestCrowns(25));
    }

    [Fact]
    public void Duragon_comes_back_from_each_death_stronger_and_more_demonic()
    {
        var city = CityEconomy.Start(1);
        var level = city.DuragonLevel;
        KillDuragon(city);
        Assert.Equal(level + 1, city.DuragonLevel);
        Assert.Equal("Duragon, Lord of the Seven", Sins.DuragonTitle(0));
        Assert.Equal("Duragon the Risen", Sins.DuragonTitle(1));
        Assert.Equal("Duragon the Hellborn", Sins.DuragonTitle(6));
        Assert.Equal("Duragon the Hellborn", Sins.DuragonTitle(40));
        for (var d = 1; d < 10; d++) Assert.True(Sins.DuragonMight(d) > Sins.DuragonMight(d - 1));
        Assert.True(Sins.DuragonScale(3) > Sins.DuragonScale(2));
    }

    [Fact]
    public void The_Sins_come_down_on_the_towns_in_their_turn_and_can_be_driven_out_between_everyone()
    {
        var city = CityEconomy.Start(1);
        for (var i = 0; i < 4; i++) KillDuragon(city); // Wrath, Envy, Greed, Sloth
        city.Assaults.Clear();
        city.TendAssaults(0, []);
        Assert.DoesNotContain(city.Assaults, a => a.IsSin); // nobody playing
        city.Day += 30;
        city.TendAssaults(20, []);
        var held = Assert.Single(city.Assaults.Where(a => a.IsSin)); // only one town to go round (the capital), and one at a time on it
        var sin = Sins.OfAssault(held)!;
        Assert.Equal(Capital, held.Town);
        Assert.Equal(sin.ShutsTrade, city.TradeShut(Capital));
        Assert.Equal(1.5, held.MostHurt);
        Assert.True(city.Apply(CityAction.AssaultHurt(Capital, 0.5)));
        Assert.True(city.Apply(CityAction.AssaultHurt(Capital, 0.5)));
        Assert.True(city.Apply(CityAction.AssaultHurt(Capital, 0.5)));
        Assert.Equal(1.5, held.Hurt);
        Assert.True(city.Apply(CityAction.AssaultBroken(Capital, "Joe")));
        Assert.True(city.SinDown(sin.Id));
        Assert.Equal(1, city.SinDeaths[sin.Id]);
        Assert.False(city.TradeShut(Capital));
    }

    [Fact]
    public void Greed_keeps_what_he_takes_till_he_dies_and_it_spills()
    {
        var city = CityEconomy.Start(1);
        Assert.False(city.Apply(CityAction.SinTithe(100))); // he isn't out
        for (var i = 0; i < 3; i++) KillDuragon(city);
        Assert.True(city.Apply(CityAction.SinTithe(300)));
        Assert.True(city.Apply(CityAction.SinTithe(99999)));
        Assert.Equal(5300, city.SinHoard);
        Assert.True(city.Apply(CityAction.SinFell("greed", "Joe")));
        Assert.Equal(0, city.SinHoard);
    }

    [Fact]
    public void Wrath_and_Sloth_shut_a_town_the_rest_leave_its_market_open()
    {
        Assert.Equal(new[] { "wrath", "sloth" }, Sins.All.Where(s => s.ShutsTrade).Select(s => s.Id));
        Assert.Equal(new[] { "sloth" }, Sins.All.Where(s => !s.Hunts).Select(s => s.Id));
    }
}
