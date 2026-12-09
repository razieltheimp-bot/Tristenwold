using Tristinwold.World;
using Xunit;

namespace Tristinwold.World.Tests;

public class SkyFittingTests
{
    [Fact]
    public void A_flame_thrower_is_fitted_once_to_a_skyboat_for_its_price()
    {
        var sea = new SeaBook();
        var crowns = 2000;
        Assert.Null(sea.FitSky(SeaBook.FlameThrower, ref crowns)); // no skyboat to fit it to
        Assert.False(sea.HasSkyFitting(SeaBook.FlameThrower));
        sea.Skyboat = true;
        Assert.Equal(900, sea.FitSky(SeaBook.FlameThrower, ref crowns));
        Assert.Equal(1100, crowns);
        Assert.True(sea.HasSkyFitting(SeaBook.FlameThrower));
        Assert.Null(sea.FitSky(SeaBook.FlameThrower, ref crowns)); // she has one
        Assert.Equal(1100, crowns);
    }

    [Fact]
    public void Too_few_crowns_buys_nothing_and_the_belts_start_in()
    {
        var sea = new SeaBook { Skyboat = true };
        var crowns = 899;
        Assert.Null(sea.FitSky(SeaBook.FlameThrower, ref crowns));
        Assert.Equal(899, crowns);
        Assert.True(sea.SkyBelts);
        Assert.True(SeaBook.SkyGunShot(10) > SeaBook.SkyGunShot(1));
    }
}
