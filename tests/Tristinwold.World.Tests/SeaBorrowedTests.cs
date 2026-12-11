using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>Another hero's vessel in the book while it's taken, and the hero's own back as it was afterwards.</summary>
public class SeaBorrowedTests
{
    [Fact]
    public void A_taken_skyboat_sits_where_the_heros_own_was_and_their_own_comes_back_as_it_was()
    {
        var sea = new SeaBook { Skyboat = true, SkyX = 10, SkyZ = 20, SkyFuel = 400, SkyLevel = 7, SkyHull = 55, SkyBelts = false };
        sea.SkyFittings.Add(SeaBook.FlameThrower);
        Assert.True(sea.Borrow(SeaBook.SkyboatKind, "Blain", "", "skyboat", 500, 40, 120, 90));
        Assert.Equal((true, 500.0, 40.0, 120.0, 90.0, true), (sea.Skyboat, sea.SkyX, sea.SkyZ, sea.SkyFuel, sea.SkyHull, sea.SkyBelts));
        Assert.Empty(sea.SkyFittings);
        Assert.False(sea.Borrow(SeaBook.SkyboatKind, "Dax", "", "skyboat", 1, 1, 1, 1)); // one at a time

        sea.SkyFuel = 80; // burnt on the way
        Assert.Equal((SeaBook.SkyboatKind, "Blain", 80.0, 90.0), sea.GiveBack());
        Assert.Equal((true, 10.0, 20.0, 400.0, 7, 55.0, false), (sea.Skyboat, sea.SkyX, sea.SkyZ, sea.SkyFuel, sea.SkyLevel, sea.SkyHull, sea.SkyBelts));
        Assert.Contains(SeaBook.FlameThrower, sea.SkyFittings);
        Assert.Null(sea.PutBy);
        Assert.Null(sea.GiveBack());
    }

    [Fact]
    public void A_hero_with_no_ship_has_none_again_after_giving_a_taken_one_up()
    {
        var sea = new SeaBook();
        Assert.True(sea.Borrow(SeaBook.ShipKind, "Blain", "Wavecutter", "ship:flying:steam:large", 300, -80, 60, 75));
        Assert.Equal((true, "Wavecutter", true, true, false, ShipSize.Large, 300.0, 75.0), (sea.OwnShip, sea.ShipName, sea.Flies, sea.Steam, sea.Dives, sea.Size, sea.ShipX, sea.Hull));
        Assert.Equal("ship:flying:steam:large", sea.ShipLook);
        Assert.Equal((SeaBook.ShipKind, "Blain", 60.0, 75.0), sea.GiveBack());
        Assert.Equal((false, "", false, 100.0), (sea.OwnShip, sea.ShipName, sea.Flies, sea.Hull));
        Assert.False(sea.Borrow("wheelbarrow", "Blain", "", "", 0, 0, 0, 0));
    }
}
