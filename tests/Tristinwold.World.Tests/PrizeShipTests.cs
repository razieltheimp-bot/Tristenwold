using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>A beaten crew's ship taken as a prize: loot in her hold, and either crewed as the hero's own or sold.</summary>
public class PrizeShipTests
{
    static SeaRover Rover(int hands, int level, RoverKind kind = RoverKind.Pirates) => new("rover:t", kind, "the Salt Thieves", "the Gallows Bride", "Mother Scathe", hands, level);

    [Fact]
    public void Her_size_goes_by_her_crew()
    {
        Assert.Equal(ShipSize.Small, Rover(6, 5).PrizeSize);
        Assert.Equal(ShipSize.Medium, Rover(9, 5).PrizeSize);
        Assert.Equal(ShipSize.Large, Rover(12, 5).PrizeSize);
    }

    [Fact]
    public void Her_hold_has_loot_and_never_more_than_she_holds()
    {
        for (var seed = 1UL; seed < 40; seed++)
            foreach (var (hands, level) in new[] { (6, 1), (9, 20), (12, 60) })
            {
                var r = Rover(hands, level);
                var hold = r.Hold(new Rng(seed));
                Assert.True(hold.Values.Sum() >= Math.Min(6, SeaBook.Hulls[r.PrizeSize].Hold));
                Assert.True(hold.Values.Sum() <= SeaBook.Hulls[r.PrizeSize].Hold);
                Assert.True(hold.GetValueOrDefault(Good.Precious) > 0);
                Assert.InRange(r.Plunder(new Rng(seed)), 80, 4000);
            }
    }

    [Fact]
    public void Kept_she_joins_the_fleet_crewed_and_sails_home_with_her_hold()
    {
        var sea = new SeaBook { OwnShip = true, ShipName = "the Wren" };
        var hold = new Dictionary<Good, int> { [Good.Ale] = 5, [Good.Precious] = 1 };
        var f = sea.TakePrize(Rover(9, 10), hold, 400, 55, 100, 90)!;
        Assert.Equal("The Gallows Bride", f.Name);
        Assert.Equal(ShipSize.Medium, f.Size);
        Assert.True(f.Crewed);
        Assert.True(f.Sailing);
        Assert.Equal(Seas.Tristinwold, f.Bound);
        Assert.Equal(190, f.Arrives);
        Assert.Equal(6, f.Cargo.Values.Sum());
        Assert.False(f.Mastered);
        Assert.Equal(400, f.Purse);
        // a second with the same name gets a number
        Assert.Equal("The Gallows Bride 2", sea.TakePrize(Rover(9, 10), hold, 400, 55, 100, 90)!.Name);
    }

    [Fact]
    public void No_berth_no_prize()
    {
        var sea = new SeaBook { OwnShip = true, ShipName = "the Wren" };
        for (var i = 0; i < SeaBook.MostFleet; i++) Assert.NotNull(sea.TakePrize(Rover(6, 3), [], 0, 60, 0, 60));
        Assert.False(sea.FleetRoom);
        Assert.Null(sea.TakePrize(Rover(6, 3), [], 0, 60, 0, 60));
    }

    [Fact]
    public void Prices_go_by_the_hull()
    {
        Assert.Equal(2400, SeaBook.PrizePrice(ShipSize.Medium, 125)); // never more than a whole hull
        Assert.Equal(1200, SeaBook.PrizePrice(ShipSize.Medium, 50));
        Assert.Equal(1500, SeaBook.YardPays(new FleetShip { Size = ShipSize.Medium, Hull = 50 }));
        Assert.True(SeaBook.PrizePrice(ShipSize.Large, 70) > SeaBook.PrizePrice(ShipSize.Small, 70));
    }

    [Fact]
    public void Only_a_ship_home_and_masterless_sells()
    {
        var sea = new SeaBook { OwnShip = true, ShipName = "the Wren" };
        var home = new HomeDock(new CityEconomy());
        var f = sea.TakePrize(Rover(6, 3), [], 0, 60, 0, 60)!;
        Assert.Equal(0, sea.SellFleetShip(f, home)); // still at sea
        (f.Bound, f.Plan) = (null, []);
        f.Master = "bond:x";
        Assert.Equal(0, sea.SellFleetShip(f, home));
        f.Master = null;
        f.Cargo[Good.Iron] = 2;
        Assert.True(sea.SellFleetShip(f, home) > SeaBook.YardPays(new FleetShip { Size = f.Size, Hull = f.Hull }));
        Assert.DoesNotContain(f, sea.Fleet);
    }
}
