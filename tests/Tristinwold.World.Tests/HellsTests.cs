using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>The Nine Hells: shut until two Sins are out, nine levels, and the price on the hero's head in Demi-crowns.</summary>
public class HellsTests
{
    [Fact]
    public void The_Rift_opens_when_two_Sins_are_out()
    {
        var city = new CityEconomy();
        Assert.False(Hells.Open(city));
        city.SinsReleased = 1;
        Assert.False(Hells.Open(city));
        Assert.Contains("Only 1", Hells.Shut(city));
        city.SinsReleased = 2;
        Assert.True(Hells.Open(city));
    }

    [Fact]
    public void There_are_nine_and_the_gate_is_crowded_with_colonies()
    {
        Assert.Equal(9, Hells.All.Count);
        Assert.Equal(Enumerable.Range(1, 9), Hells.All.Select(l => l.N));
        Assert.True(Hells.Level(1).Colonies > Hells.All.Skip(1).Max(l => l.Colonies));
        Assert.Equal("the Throne Below", Hells.Level(9).Name);
        Assert.Equal(Hells.Level(9), Hells.Level(40));
    }

    [Fact]
    public void They_want_you_for_seven_million_and_more_for_every_demon()
    {
        var b = new HellsBook();
        Assert.Equal(7_000_000, Hells.Bounty(b));
        Assert.Equal(40, Hells.Slain(b, "imp", 1));
        Assert.Equal(7_025_000, Hells.Bounty(b));
        Hells.Slain(b, "hell_warden", 1);
        Assert.Equal(1, b.WardensKilled);
        Assert.Equal(7_275_000, Hells.Bounty(b));
        Assert.Contains("7,275,000 Demi-crowns", Hells.Poster("Ashgrip", b));
    }

    [Fact]
    public void Deeper_demons_carry_more()
    {
        Assert.True(Hells.DemiFrom("demon_grunt", 9) > Hells.DemiFrom("demon_grunt", 1));
        Assert.True(Hells.DemiFrom("hell_warden", 1) > Hells.DemiFrom("demon_grunt", 1));
    }

    [Fact]
    public void A_colony_s_coffers_pay_once()
    {
        var b = new HellsBook();
        var got = Hells.Sack(b, 1, 2);
        Assert.Equal(Hells.Coffers(1, 2), got);
        Assert.Equal(got, b.Demi);
        Assert.Equal(0, Hells.Sack(b, 1, 2));
        Assert.Equal(7_000_000 + 1_000_000, Hells.Bounty(b));
    }

    [Fact]
    public void The_Regent_falls_and_his_throne_stands_empty_a_while()
    {
        var b = new HellsBook();
        Assert.True(Hells.RegentSits(b, 10));
        Hells.RegentDown(b, 10);
        Assert.False(Hells.RegentSits(b, 12));
        Assert.True(Hells.RegentSits(b, 10 + Hells.RegentAway));
        Assert.True(b.Demi >= 250_000);
    }

    [Fact]
    public void The_Turncoat_changes_coin_and_the_deepest_level_is_kept()
    {
        Assert.Equal(100, Hells.CrownsFor(100L * Hells.DemiPerCrown + 5));
        var b = new HellsBook();
        Hells.Reached(b, 3);
        Hells.Reached(b, 2);
        Assert.Equal(3, b.Deepest);
    }

    [Fact]
    public void Colony_names_are_steady()
    {
        Assert.Equal(Hells.ColonyName(1, 3), Hells.ColonyName(1, 3));
        Assert.Equal(6, Enumerable.Range(0, 6).Select(i => Hells.ColonyName(1, i)).Distinct().Count());
    }
}
