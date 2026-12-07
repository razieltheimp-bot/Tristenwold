using System.Text.Json;
using Tristinwold.Gameplay;

namespace Tristinwold.Gameplay.Tests;

/// <summary>Tristinwold's gangs: pushed out of the city by a hero doing the Watch's work, for everyone, once.</summary>
public class GangTests
{
    [Fact]
    public void A_gang_pushed_out_stays_out_for_everyone_and_the_news_says_so()
    {
        var city = CityEconomy.Start(1);
        Assert.False(city.GangOut(Gangs.Ravenscrew.Id));
        Assert.True(city.Apply(CityAction.GangOut(Gangs.Ravenscrew.Id)));
        Assert.False(city.Apply(CityAction.GangOut(Gangs.Ravenscrew.Id))); // out is out
        Assert.False(city.Apply(CityAction.GangOut("the_nobodies")));
        Assert.True(city.GangOut(Gangs.Ravenscrew.Id));
        Assert.Contains(city.News, n => n.Contains("Ravenscrew House") && n.Contains("refugee camps"));
        var back = JsonSerializer.Deserialize<CityEconomy>(JsonSerializer.Serialize(city))!;
        Assert.True(back.GangOut(Gangs.Ravenscrew.Id));
        Assert.Equal(3, Gangs.All.Select(g => g.Id).Distinct().Count());
    }

    [Fact]
    public void A_gangs_leader_is_in_about_one_day_in_four_and_each_gang_on_its_own_days()
    {
        foreach (var gang in Gangs.All)
        {
            var days = Enumerable.Range(1, 2000).Count(d => Gangs.LeaderIn(gang.Id, d));
            Assert.InRange(days, 2000 * 0.20, 2000 * 0.30);
            Assert.Equal(Gangs.LeaderIn(gang.Id, 77), Gangs.LeaderIn(gang.Id, 77)); // the same answer for everyone who asks
            Assert.False(string.IsNullOrWhiteSpace(gang.Leader));
        }
        Assert.Equal(3, Gangs.All.Select(g => g.Leader).Distinct().Count());
        // Not all three in on the same days: each keeps their own.
        Assert.Contains(Enumerable.Range(1, 200), d => Gangs.LeaderIn(Gangs.LanternBoys.Id, d) != Gangs.LeaderIn(Gangs.Ravenscrew.Id, d));
        Assert.Contains(Enumerable.Range(1, 200), d => Gangs.LeaderIn(Gangs.Ravenscrew.Id, d) != Gangs.LeaderIn(Gangs.DrownedHand.Id, d));
    }

    [Fact]
    public void A_beaten_leader_lies_low_for_a_while_and_no_longer()
    {
        const int beaten = 40;
        var mark = beaten + 1; // the day, plus one, so a mark of nothing means never
        Assert.False(Gangs.LyingLow(0, beaten));
        Assert.True(Gangs.LyingLow(mark, beaten));
        Assert.True(Gangs.LyingLow(mark, beaten + Gangs.LeaderLiesLow - 1));
        Assert.False(Gangs.LyingLow(mark, beaten + Gangs.LeaderLiesLow));
        Assert.False(Gangs.LyingLow(mark, beaten - 5)); // a mark from another world's calendar holds nobody back
        Assert.True(Gangs.LeaderPurse(30) > Gangs.StrongboxCrowns(30));
    }

    [Fact]
    public void Every_walled_place_has_a_gang_of_its_own_always_the_same_one()
    {
        var towns = new[] { "city:galeholt", "c:3:-2", "c:-7:4", "c:0:9", "c:12:1", "colony:Hiese", "colony:Hiese#2", "colony:Brann" };
        foreach (var town in towns)
        {
            var gang = Gangs.ForTown(town);
            Assert.Equal(gang, Gangs.ForTown(town)); // the same for everyone who asks
            Assert.Equal(Gangs.TownPrefix + town, gang.Id);
            Assert.True(Gangs.OfATown(gang));
            Assert.Equal(gang, Gangs.Find(gang.Id));
            Assert.Null(Gangs.Get(gang.Id)); // not one of Tristinwold's: nothing that drives those out touches it
            Assert.StartsWith("the ", gang.Name);
            Assert.EndsWith(" Hall", gang.House);
            Assert.StartsWith("The ", gang.House);
            Assert.False(string.IsNullOrWhiteSpace(gang.Leader));
            Assert.False(string.IsNullOrWhiteSpace(gang.Member));
            Assert.Contains(gang.Kind, Gangs.All.Select(g => g.Kind)); // people the bestiary already has
            // Its leader keeps the same one day in four as any other.
            Assert.InRange(Enumerable.Range(1, 2000).Count(d => Gangs.LeaderIn(gang.Id, d)), 2000 * 0.20, 2000 * 0.30);
        }
        Assert.Equal(towns.Length, towns.Select(t => Gangs.ForTown(t).Id).Distinct().Count());
        Assert.True(towns.Select(t => Gangs.ForTown(t).Name).Distinct().Count() >= 4, "not the same gang everywhere");
        foreach (var gang in Gangs.All)
        {
            Assert.False(Gangs.OfATown(gang));
            Assert.Equal(gang, Gangs.Find(gang.Id));
        }
        Assert.Null(Gangs.Find(Gangs.TownPrefix));
        Assert.Null(Gangs.Find("nobody"));

        // Driving a gang out is Tristinwold's business: a town's gang can't be sent to the refugee camps by it.
        var city = CityEconomy.Start(5);
        Assert.False(city.Apply(CityAction.GangOut(Gangs.ForTown("c:3:-2").Id)));
        Assert.Empty(city.GangsOut);
    }
}
