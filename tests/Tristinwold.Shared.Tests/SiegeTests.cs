using Tristinwold.Gameplay;

namespace Tristinwold.Shared.Tests;

/// <summary>Towns under siege: demons once a raid's surfaced, bandits every few days; three waves broken lifts it, for everyone.</summary>
public class SiegeTests
{
    static CityEconomy Quiet()
    {
        var city = CityEconomy.Start(1);
        city.NextBanditSiege = 999;
        city.NextRaid = 999;
        return city;
    }

    [Fact]
    public void Bandits_come_down_on_a_town_every_few_days_and_sack_it_if_nobody_breaks_them()
    {
        var city = Quiet();
        city.NextBanditSiege = city.Day;
        city.TendRaid();
        var s = Assert.Single(city.Sieges);
        Assert.Equal(SiegeFoe.Bandits, s.By);
        Assert.False(string.IsNullOrEmpty(s.Leader));
        Assert.Equal(1, s.Wave);
        Assert.Equal(city.Day + Sieges.Every, city.NextBanditSiege);
        Assert.Contains(city.News, n => n.Contains("bandit host"));
        city.TendRaid();
        Assert.Single(city.Sieges); // one at a time
        var burnt = city.FabricOf(s.Town).Burnt;
        city.Day += Sieges.Lasts;
        city.TendRaid();
        Assert.DoesNotContain(s, city.Sieges);
        Assert.Equal(burnt + 2, city.FabricOf(s.Town).Burnt);
        Assert.Contains(city.News, n => n.Contains("sacked"));
    }

    [Fact]
    public void Three_waves_broken_lift_a_bandit_siege()
    {
        var city = Quiet();
        city.NextBanditSiege = city.Day;
        city.TendRaid();
        var s = city.Sieges[0];
        Assert.True(city.Apply(CityAction.SiegeWave(s.Id, "Ann")));
        Assert.True(city.Apply(CityAction.SiegeWave(s.Id, "Bo")));
        Assert.Equal(3, s.Wave);
        Assert.Contains(s, city.Sieges);
        Assert.True(city.Apply(CityAction.SiegeWave(s.Id, "Cy")));
        Assert.Empty(city.Sieges);
        Assert.Contains(city.News, n => n.Contains("Cy broke") && n.Contains(s.Leader));
        Assert.False(city.Apply(CityAction.SiegeWave(s.Id, "Cy")));
        var burnt = city.FabricOf(s.Town).Burnt;
        city.Day += Sieges.Lasts;
        city.TendRaid();
        Assert.Equal(burnt, city.FabricOf(s.Town).Burnt); // saved: nothing sacked
    }

    static DemonRaid Raid(bool heaven)
    {
        for (var i = 0; ; i++)
            if (new DemonRaid { Id = $"raid-{i}" } is { } r && r.Heaven == heaven)
                return new DemonRaid { Id = r.Id, Trench = "t", City = "Deepholm", Mine = "s:4:7", MineName = "the Black Pit", X = 300, Z = 40, Town = "s:5:2", TownName = "Ashford" };
    }

    [Fact]
    public void A_surfaced_demon_raid_besieges_its_town_and_breaking_the_siege_ends_the_raid()
    {
        var city = Quiet();
        city.NextRaid = city.Day;
        Assert.True(city.Apply(CityAction.RaidBegan(Raid(heaven: false))));
        city.TendRaid();
        Assert.Empty(city.Sieges); // still down in the Trenches
        city.Day += DemonRaids.RiseAfter;
        city.TendRaid(); // they surface
        city.TendRaid(); // and march on the town
        var s = Assert.Single(city.Sieges);
        Assert.Equal((SiegeFoe.Demons, "s:5:2", "the Black Pit"), (s.By, s.Town, s.Leader));
        Assert.True(s.FromAMine);
        for (var w = 0; w < Sieges.Waves; w++) Assert.True(city.Apply(CityAction.SiegeWave(s.Id, "Ann")));
        Assert.Empty(city.Sieges);
        Assert.Null(city.Demons);
        Assert.Contains(city.News, n => n.Contains("drove the demons back"));
    }

    [Fact]
    public void Heaven_answering_means_no_siege_and_a_ravaged_town_ends_one()
    {
        var city = Quiet();
        city.NextRaid = city.Day;
        city.Apply(CityAction.RaidBegan(Raid(heaven: true)));
        city.Day += DemonRaids.RiseAfter;
        city.TendRaid();
        city.TendRaid();
        Assert.Empty(city.Sieges);

        var other = Quiet();
        other.NextRaid = other.Day;
        other.Apply(CityAction.RaidBegan(Raid(heaven: false)));
        other.Day += DemonRaids.RiseAfter;
        other.TendRaid();
        other.TendRaid();
        Assert.Single(other.Sieges);
        other.Day += DemonRaids.RavageAfter;
        other.TendRaid(); // ravaged
        other.TendRaid();
        Assert.Empty(other.Sieges);
    }

    [Fact]
    public void A_bandit_host_comes_from_a_bearing_of_its_own_and_demons_from_their_mine()
    {
        var bandits = new Siege { Id = "siege:4:x", By = SiegeFoe.Bandits };
        Assert.Equal(bandits.Bearing(0, 0), bandits.Bearing(500, 500));
        var demons = new Siege { Id = "r", By = SiegeFoe.Demons, X = 100, Z = 0 };
        Assert.Equal(0, demons.Bearing(0, 0), 3);
        Assert.Equal(Math.PI / 2, demons.Bearing(100, -100), 3);
        Assert.True(Sieges.WaveSize(3, true) > Sieges.WaveSize(1, false));
        Assert.InRange(Sieges.WaveSize(3, true), 10, 26);
    }
}
