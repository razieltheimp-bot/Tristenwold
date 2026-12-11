using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>Vann raises another character once all of his are above level 15, until the court is full.</summary>
public class VannCourtGrowthTests
{
    static readonly string[] Classes = ["MartialArtist", "Barbarian", "Paladin", "Ranger", "Wizard", "Sorcerer", "Scribe"];

    [Fact]
    public void Another_is_raised_only_when_every_one_is_above_fifteen()
    {
        Assert.True(VannCourtGrowth.RaiseAnother([16, 18, 22, 16], 8));
        Assert.False(VannCourtGrowth.RaiseAnother([16, 18, 22, 15], 8)); // level 15 is not above 15
        Assert.False(VannCourtGrowth.RaiseAnother([30, 30, 30, 4], 8));
    }

    [Fact]
    public void One_whose_level_is_not_known_is_not_grown()
    {
        // The one just raised has no level yet: no second one comes on its heels.
        Assert.False(VannCourtGrowth.RaiseAnother([20, 20, 20, 20, null], 8));
        Assert.False(VannCourtGrowth.RaiseAnother([], 8));
    }

    [Fact]
    public void It_stops_when_the_court_is_full()
    {
        Assert.True(VannCourtGrowth.RaiseAnother(Enumerable.Repeat<int?>(20, 7), 8));
        Assert.False(VannCourtGrowth.RaiseAnother(Enumerable.Repeat<int?>(20, 8), 8));
        Assert.False(VannCourtGrowth.RaiseAnother(Enumerable.Repeat<int?>(20, 4), 4));
    }

    [Fact]
    public void The_next_one_is_a_class_the_court_has_not_got()
    {
        Assert.Equal("Scribe", VannCourtGrowth.NextClass(["Sorcerer", "Paladin", "MartialArtist", "Wizard"], Classes));
        Assert.Equal("Barbarian", VannCourtGrowth.NextClass(["Sorcerer", "Paladin", "MartialArtist", "Wizard", "Scribe"], Classes));
        Assert.Equal("Ranger", VannCourtGrowth.NextClass(["Sorcerer", "Paladin", "MartialArtist", "Wizard", "Scribe", "barbarian"], Classes));
        // Every class taken: the one there are fewest of.
        Assert.Equal("Ranger", VannCourtGrowth.NextClass([.. Classes, .. Classes.Where(c => c != "Ranger")], Classes));
    }
}
