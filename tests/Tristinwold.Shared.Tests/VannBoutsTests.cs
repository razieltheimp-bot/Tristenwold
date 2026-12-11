using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>The bot's count of its fights with one deviant: round after round and it still stands, and he breaks off.</summary>
public class VannBoutsTests
{
    static readonly Guid Turlin = Guid.NewGuid(), Other = Guid.NewGuid();

    [Fact]
    public void The_fourth_fight_with_the_same_deviant_is_one_too_many()
    {
        var bouts = new VannBouts();
        for (var round = 0; round < VannBouts.Rounds - 1; round++)
        {
            Assert.False(bouts.Fought(Turlin, round * 200, 0, true, out _, out _));
            Assert.False(bouts.Fought(Turlin, round * 200 + 30, 30, false, out _, out _));
        }
        Assert.False(bouts.LeftAlone(Turlin, 600));
        Assert.True(bouts.Fought(Turlin, 600, 0, true, out var rounds, out var fought));
        Assert.Equal(VannBouts.Rounds, rounds);
        Assert.Equal(90, fought, 3);
        Assert.True(bouts.LeftAlone(Turlin, 601));
        Assert.True(bouts.LeftAlone(Turlin, 600 + VannBouts.LeaveFor - 1));
        Assert.False(bouts.LeftAlone(Turlin, 600 + VannBouts.LeaveFor + 1));
    }

    [Fact]
    public void One_long_fight_is_too_many_as_well()
    {
        var bouts = new VannBouts();
        Assert.False(bouts.Fought(Turlin, 0, 0, true, out _, out _));
        var told = 0;
        for (var t = 0.5; t <= VannBouts.FightFor + 5; t += 0.5)
            if (bouts.Fought(Turlin, t, 0.5, false, out _, out _)) told++;
        Assert.Equal(1, told);
        Assert.True(bouts.LeftAlone(Turlin, VannBouts.FightFor + 5));
    }

    [Fact]
    public void He_is_told_once_however_long_it_keeps_coming()
    {
        var bouts = new VannBouts();
        var told = 0;
        for (var round = 0; round < 40; round++)
            if (bouts.Fought(Turlin, round * 100, 0, true, out _, out _)) told++;
        Assert.Equal(1, told);
        // Still coming for him, so still left alone: each time it comes back, the hour starts again.
        Assert.True(bouts.LeftAlone(Turlin, 39 * 100 + VannBouts.LeaveFor - 1));
    }

    [Fact]
    public void A_rival_who_comes_back_every_twenty_five_minutes_is_caught_and_stays_caught()
    {
        // Turlin: 25 minutes of play between visits. The fourth is one too many, and every visit after that finds him
        // still being left alone, for as long as he keeps coming.
        var bouts = new VannBouts();
        const double between = 25 * 60;
        for (var visit = 0; visit < VannBouts.Rounds - 1; visit++) Assert.False(bouts.Fought(Turlin, visit * between, 0, true, out _, out _));
        Assert.True(bouts.Fought(Turlin, 3 * between, 0, true, out _, out _));
        for (var visit = 4; visit < 20; visit++)
        {
            Assert.True(bouts.LeftAlone(Turlin, visit * between));
            Assert.False(bouts.Fought(Turlin, visit * between, 0, true, out _, out _));
        }
        // An hour with no sign of him, and it's over.
        Assert.False(bouts.LeftAlone(Turlin, 19 * between + VannBouts.LeaveFor + 1));
    }

    [Fact]
    public void The_counts_are_kept_between_sittings()
    {
        var bouts = new VannBouts();
        for (var round = 0; round < VannBouts.Rounds; round++) bouts.Fought(Turlin, 1000 + round * 100, 0, true, out _, out _);
        bouts.Fought(Other, 1350, 40, true, out _, out _);
        var kept = System.Text.Json.JsonSerializer.Deserialize<VannBouts>(System.Text.Json.JsonSerializer.Serialize(bouts))!;
        Assert.True(kept.LeftAlone(Turlin, 1400));
        Assert.False(kept.LeftAlone(Other, 1400));
        Assert.False(kept.Fought(Other, 1500, 0, true, out var rounds, out var fought));
        Assert.Equal((2, 40.0), (rounds, fought));
        kept.Tidy(1400 + VannBouts.LeaveFor + VannBouts.Quiet);
        Assert.Empty(kept.Tallies);
        Assert.Empty(kept.LeftUntil);
    }

    [Fact]
    public void A_fight_now_and_then_is_no_matter_and_each_deviant_has_its_own_count()
    {
        var bouts = new VannBouts();
        for (var round = 0; round < 10; round++)
            Assert.False(bouts.Fought(Turlin, round * (VannBouts.Quiet + 60), 20, true, out _, out _));
        Assert.False(bouts.LeftAlone(Turlin, 10 * (VannBouts.Quiet + 60)));
        var other = new VannBouts();
        for (var round = 0; round < VannBouts.Rounds - 1; round++)
        {
            Assert.False(other.Fought(Turlin, round * 100, 0, true, out _, out _));
            Assert.False(other.Fought(Other, round * 100 + 50, 0, true, out _, out _));
        }
        Assert.True(other.Fought(Turlin, 400, 0, true, out _, out _));
        Assert.False(other.LeftAlone(Other, 401));
    }

    [Fact]
    public void A_deviant_brought_down_is_forgotten()
    {
        var bouts = new VannBouts();
        for (var round = 0; round < VannBouts.Rounds; round++) bouts.Fought(Turlin, round * 100, 0, true, out _, out _);
        Assert.True(bouts.LeftAlone(Turlin, 400));
        bouts.Beaten(Turlin);
        Assert.False(bouts.LeftAlone(Turlin, 400));
    }
}
