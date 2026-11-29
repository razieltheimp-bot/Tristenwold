using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.World.Tests;

/// <summary>A hero's colony has a council its founder rules: it can send raiders out, and once it has, it's fair game.</summary>
public class ColonyRaidTests
{
    const string Grey = "city:greywater", Dell = "hamlet:dell", Joe = "Joe";

    static CityEconomy World(out Hall colony)
    {
        var c = CityEconomy.Start(5);
        foreach (var (id, name, x) in new[] { (Grey, "Greywater", 500.0), (Dell, "Dell", 700.0) })
        {
            var m = new TownMarket { Id = id, Name = name, X = x, Size = 0.35, Makes = [Good.Timber], Wants = [Good.Iron] };
            foreach (var g in Enum.GetValues<Good>()) m.Stock[g] = m.Usual(g);
            c.Roads.Know(m);
            c.Apply(CityAction.CouncilMet(id, name, [$"{id}/council0|Ana", $"{id}/council1|Bram", $"{id}/council2|Cass"]));
        }
        var hall = new Hall { Owner = Joe, Hero = "Joe", Kind = HallKind.Colony, Name = "Joe's Colony", X = 560, Z = 40 };
        Assert.True(c.Apply(CityAction.HallFound(hall)));
        colony = c.Halls[hall.Key];
        colony.Members = 6;
        colony.Till = 200;
        colony.Chest["pine_log"] = 10;
        c.Day = 50;
        return c;
    }

    [Fact]
    public void A_colony_s_founder_rules_its_council_and_nobody_raids_a_colony_that_never_raided()
    {
        var c = World(out var colony);
        Assert.Equal(Joe, c.CouncilOf(colony.Town).Ruler);
        Assert.False(c.FairGame(colony.Town));
        Assert.DoesNotContain(colony.Town, c.Neighbours(Grey));
        Assert.Null(c.Raid(Grey, colony.Town, RaidAim.Supplies, new Rng(1)));
        Assert.Equal(200, colony.Till);
    }

    [Fact]
    public void Once_it_sends_raiders_out_it_is_fair_game_and_a_raid_on_it_takes_from_its_stores()
    {
        var c = World(out var colony);
        Assert.Contains(Grey, c.Neighbours(colony.Town).Take(3)); // its neighbours, from where it stands
        Assert.True(c.Apply(CityAction.TownRaid(colony.Town, Dell, RaidAim.Supplies, Joe)));
        Assert.True(c.CouncilOf(colony.Town).Raider);
        Assert.True(c.FairGame(colony.Town));
        Assert.Contains(colony.Town, c.Neighbours(Grey));
        Assert.Single(c.CouncilOf(colony.Town).Raids);
        Assert.Single(c.CouncilOf(Dell).Raids);
        Assert.StartsWith("Day 50: Joe, of Joe's Colony,", c.CouncilOf(colony.Town).Raids[0]);

        // Greywater comes for it, until a raid gets through.
        for (var seed = 0; colony.Till == 200 && seed < 200; seed++)
        {
            c.CouncilOf(Grey).LastRaid = -99;
            c.Raid(Grey, colony.Town, RaidAim.Supplies, new Rng((ulong)seed));
        }
        Assert.True(colony.Till < 200);
        Assert.True(colony.Chest.GetValueOrDefault("pine_log") < 10);
        Assert.True(c.CouncilOf(Grey).Raids.Count >= 1);
    }

    [Fact]
    public void A_colony_taken_answers_to_its_raiders_until_it_beats_them_back()
    {
        var c = World(out var colony);
        c.Apply(CityAction.TownRaid(colony.Town, Dell, RaidAim.Supplies, Joe));
        for (var seed = 0; !c.CouncilOf(Grey).Holds.Contains(colony.Town) && seed < 200; seed++)
        {
            c.CouncilOf(Grey).LastRaid = -99;
            c.Raid(Grey, colony.Town, RaidAim.Land, new Rng((ulong)seed));
        }
        Assert.Equal(Grey, c.Overlord(colony.Town));
        Assert.Equal(Joe, c.CouncilOf(colony.Town).Ruler); // still Joe's: it just pays Greywater a share
        for (var seed = 0; c.Overlord(colony.Town) is not null && seed < 400; seed++)
        {
            c.CouncilOf(colony.Town).LastRaid = -99;
            c.Raid(colony.Town, Grey, RaidAim.Supplies, new Rng((ulong)seed + 1000));
        }
        Assert.Null(c.Overlord(colony.Town));
        Assert.Contains(c.CouncilOf(colony.Town).Raids, r => r.Contains("answers to Greywater no more"));
    }

    [Fact]
    public void A_colony_earns_into_its_council_s_purse_each_week()
    {
        var c = World(out var colony);
        var before = c.CouncilOf(colony.Town).Purse;
        c.Advance(c.NextDayAt + CityEconomy.DaySeconds * 12); // a dozen days: two carpenters' weeks
        Assert.True(c.CouncilOf(colony.Town).Purse > before);
        Assert.True(c.CouncilOf(colony.Town).Colony);
    }
}
