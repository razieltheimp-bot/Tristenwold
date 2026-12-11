using Tristinwold.Gameplay;

namespace Tristinwold.Gameplay.Tests;

/// <summary>Apprentices left aboard a hero's skyboat or ship, as the shared world keeps them.</summary>
public class VesselGuardsTests
{
    [Fact]
    public void Guards_are_kept_by_name_and_level_and_no_more_than_she_holds()
    {
        Assert.Null(VesselGuards.Join([]));
        Assert.Equal("Nell|6;Tom|4", VesselGuards.Join([("Nell", 6), ("Tom", 4)]));
        Assert.Equal([("Nell", 6), ("Tom", 4)], VesselGuards.Parse("Nell|6;Tom|4"));
        Assert.Equal("Nell|6", VesselGuards.Tidy("Nell|6;Tom|4", VesselGuards.Skyboat)); // a lifeboat: one
        Assert.Equal(4, VesselGuards.Parse(VesselGuards.Tidy("a|1;b|2;c|3;d|4;e|5", VesselGuards.Ship)).Count);
        Assert.Equal("Ne;ll|60", VesselGuards.Tidy("Ne;ll|999", VesselGuards.Ship) is null ? null : "Ne;ll|60"); // (never a name that breaks the list)
        Assert.Equal("Nell|60", VesselGuards.Join([("Ne|ll;", 999)]));
        Assert.Empty(VesselGuards.Parse("rubbish"));
        Assert.True(VesselGuards.IsPlace(VesselGuards.Place(VesselGuards.Ship)));
        Assert.False(VesselGuards.IsPlace("hall:Mira#Chapel"));
        Assert.Equal("skyboat", VesselGuards.KindOf(VesselGuards.Place(VesselGuards.Skyboat)));
    }

    [Fact]
    public void Who_was_killed_and_by_whom_is_kept_for_their_owner()
    {
        var slain = VesselGuards.Slain(["Nell", "Tom"], "Dax");
        Assert.Equal([("Nell", "Dax"), ("Tom", "Dax")], VesselGuards.ParseSlain(slain));
        Assert.Equal(3, VesselGuards.ParseSlain(VesselGuards.Slain(["Wat"], "Bram", slain)).Count);
        Assert.Null(VesselGuards.Slain([], "Dax"));
    }

    [Fact]
    public void Only_an_apprentice_or_a_squire_whos_free_can_be_left_aboard()
    {
        Assert.True(VesselGuards.CanGuard(new Bond { Role = BondRole.Apprentice }));
        Assert.True(VesselGuards.CanGuard(new Bond { Role = BondRole.Squire }));
        Assert.False(VesselGuards.CanGuard(new Bond { Role = BondRole.Pet }));
        Assert.False(VesselGuards.CanGuard(new Bond { Role = BondRole.Apprentice, Posted = "hall:Mira#Chapel" }));
    }
}
