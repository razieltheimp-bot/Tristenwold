using System.Text.Json;
using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>Each person's ledger of the hero: trust from -100 to 100, and the last three things that stuck.</summary>
public class LedgerTests
{
    [Fact]
    public void A_person_remembers_the_last_three_things_with_what_each_did_to_their_trust()
    {
        var r = new ReputationBook { Day = 12 };
        r.Helped("saffron", "Old Saffron", "brought her moonpetal");
        r.Robbed("saffron", "Old Saffron", "lifted coin from her till");
        r.Day = 13;
        r.Helped("saffron", "Old Saffron");
        r.Harmed("saffron", "Old Saffron");
        var seen = r.Memory("saffron");
        Assert.Equal(ReputationBook.Remembered, seen.Count);
        Assert.Equal("Day 12: lifted coin from her till (-40 trust)", seen[0]);
        Assert.Equal("Day 13: did them harm (-30 trust)", seen[^1]);
        Assert.Equal(ReputationBook.Trust(r.Person("saffron")), (int)Math.Round(r.Person("saffron") * 20));
        Assert.Empty(r.Memory("nobody"));
    }

    [Fact]
    public void Trade_is_remembered_once_a_day_even_after_it_stops_moving_them()
    {
        var r = new ReputationBook { Day = 3 };
        for (var i = 0; i < 100; i++) r.TradedWith("hollis", "Hollis Brandt");
        Assert.Single(r.Memory("hollis"));
        r.Day = 4;
        r.TradedWith("hollis", "Hollis Brandt");
        Assert.Equal(2, r.Memory("hollis").Count);
        Assert.Equal(100, ReputationBook.Trust(9));
        Assert.Equal(-100, ReputationBook.Trust(-9));
    }

    [Fact]
    public void The_ledger_is_saved_with_the_hero_and_kept_to_a_size()
    {
        var r = new ReputationBook { Day = 1 };
        for (var i = 0; i < ReputationBook.LedgersKept + 20; i++) r.Robbed($"p{i}", "someone");
        Assert.Equal(ReputationBook.LedgersKept, r.Memories.Count);
        var back = JsonSerializer.Deserialize<ReputationBook>(JsonSerializer.Serialize(r))!;
        Assert.Equal(r.Memory("p419"), back.Memory("p419"));
    }
}
