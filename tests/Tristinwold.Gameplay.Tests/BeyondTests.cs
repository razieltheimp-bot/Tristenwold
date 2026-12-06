using Tristinwold.Gameplay;

namespace Tristinwold.Gameplay.Tests;

/// <summary>The ventures past the map's edge are a city's undertaking: a seat in a walled city, a hundred thousand in the till, and two more councils or three walled places besides.</summary>
public class BeyondTests
{
    static void Colony(CityEconomy city, string owner, int number, double x)
    {
        var hall = new Hall { Owner = owner, Hero = owner, Kind = HallKind.Colony, Name = Halls.ColonyName(owner, number), X = x, Z = 9000, Number = number };
        Assert.True(city.Apply(CityAction.HallFound(hall)));
    }

    static void Wall(CityEconomy city, string town)
    {
        while (city.GrownOf(town) < Settling.Walls) Assert.True(city.Apply(new CityAction("grew", Town: town, N: city.GrownOf(town) + 1)));
    }

    [Fact]
    public void Nobody_without_a_seat_can_launch_one()
    {
        var city = new CityEconomy();
        var s = city.BeyondFor("Joe");
        Assert.False(s.Seated);
        Assert.False(s.Open);
        Assert.Contains("Sit on a council", s.Said());
    }

    [Fact]
    public void A_colony_s_founder_needs_the_till_and_three_more_walled_colonies()
    {
        var city = new CityEconomy();
        Colony(city, "Joe", 0, 9000);
        var home = Halls.ColonyTown("Joe");
        var s = city.BeyondFor("Joe");
        Assert.True(s.Seated);
        Assert.Equal(home, s.Seat);
        Assert.False(s.Rich);
        Assert.False(s.Holds);

        // The founder pays into the purse: nobody else can.
        Assert.False(city.Apply(CityAction.CouncilPay(home, "Mira", 50_000)));
        Assert.True(city.Apply(CityAction.CouncilPay(home, "Joe", 60_000)));
        Assert.True(city.Apply(CityAction.CouncilPay(home, "Joe", 40_000)));
        Assert.Equal(100_000, city.TillOf(home));
        Assert.True(city.BeyondFor("Joe").Rich);

        // Three more colonies: they only count once they have their stone wall.
        for (var n = 2; n <= 4; n++) Colony(city, "Joe", n, 9000 + n * 400);
        s = city.BeyondFor("Joe");
        Assert.Equal(home, s.Seat);
        Assert.Empty(s.Walled);
        Assert.Equal(3, s.Unwalled.Count);
        Assert.Contains("stone wall", s.Said());
        Wall(city, Halls.ColonyTown("Joe", 2));
        Wall(city, Halls.ColonyTown("Joe", 3));
        Assert.False(city.BeyondFor("Joe").Open);
        Wall(city, Halls.ColonyTown("Joe", 4));
        s = city.BeyondFor("Joe");
        Assert.Equal(3, s.Walled.Count);
        // The seat itself has to be a walled city too.
        Assert.Equal(home, s.Seat);
        Assert.False(s.SeatWalled);
        Assert.False(s.Open);
        Assert.Contains("own stone wall", s.Said());
        Wall(city, home);
        s = city.BeyondFor("Joe");
        Assert.True(s.SeatWalled);
        Assert.True(s.Open);
        Assert.Contains("can stand behind it", s.Said());
    }

    [Fact]
    public void A_seat_on_a_town_s_council_counts_and_so_do_the_towns_it_holds()
    {
        var city = new CityEconomy();
        foreach (var (id, size) in new[] { ("c:1:1", 0.6), ("c:1:2", 0.35), ("c:2:2", 0.35), ("s:4:4", 0.15) })
            city.Roads.Towns[id] = new TownMarket { Id = id, Name = id, Size = size };
        Assert.True(city.SeatHero("c:1:1", "Joe"));
        city.CouncilOf("c:1:1").Purse = 120_000;
        city.CouncilOf("c:1:1").Holds.UnionWith(["c:1:2", "c:2:2", "s:4:4"]);
        var s = city.BeyondFor("Joe");
        Assert.True(s.Rich);
        Assert.Equal(2, s.Walled.Count); // the hamlet has no wall
        Assert.Single(s.Unwalled);
        Assert.False(s.Open);
        // A walled colony of their own makes the third.
        Colony(city, "Joe", 0, 9000);
        Wall(city, Halls.ColonyTown("Joe"));
        s = city.BeyondFor("Joe");
        Assert.Equal("c:1:1", s.Seat); // the fullest till is the seat
        Assert.True(s.Open);
    }

    [Fact]
    public void Seats_on_two_more_walled_cities_councils_will_do_instead_of_three_held_places()
    {
        var city = new CityEconomy();
        foreach (var (id, size) in new[] { ("c:1:1", 0.6), ("c:1:2", 0.35), ("c:2:2", 0.35), ("s:4:4", 0.15) })
            city.Roads.Towns[id] = new TownMarket { Id = id, Name = id, Size = size };
        Assert.True(city.SeatHero("c:1:1", "Joe"));
        city.CouncilOf("c:1:1").Purse = 100_000;
        Assert.True(city.SeatHero("c:1:2", "Joe"));
        var s = city.BeyondFor("Joe");
        Assert.Equal("c:1:1", s.Seat);
        Assert.Single(s.Councils);
        Assert.False(s.Open);
        Assert.Contains("one more walled city's council", s.Said());
        // A hamlet's council isn't a walled city's.
        Assert.True(city.SeatHero("s:4:4", "Joe"));
        s = city.BeyondFor("Joe");
        Assert.Single(s.Councils);
        Assert.False(s.Open);
        Assert.True(city.SeatHero("c:2:2", "Joe"));
        s = city.BeyondFor("Joe");
        Assert.Equal(2, s.Councils.Count);
        Assert.True(s.Open);
        Assert.Contains("your seats at", s.Said());
    }

    [Fact]
    public void The_seat_itself_has_to_be_a_walled_city()
    {
        var city = new CityEconomy();
        foreach (var (id, size) in new[] { ("c:1:1", 0.6), ("c:1:2", 0.35), ("s:4:4", 0.15) })
            city.Roads.Towns[id] = new TownMarket { Id = id, Name = id, Size = size };
        foreach (var id in new[] { "s:4:4", "c:1:1", "c:1:2" }) Assert.True(city.SeatHero(id, "Joe"));
        city.CouncilOf("s:4:4").Purse = 150_000;
        var s = city.BeyondFor("Joe");
        Assert.Equal("s:4:4", s.Seat);
        Assert.False(s.SeatWalled);
        Assert.True(s.Holds);
        Assert.False(s.Open);
        // Once a walled city they sit on has the till, that's the seat; the hamlet doesn't count besides it.
        city.CouncilOf("c:1:1").Purse = 100_000;
        s = city.BeyondFor("Joe");
        Assert.Equal("c:1:1", s.Seat);
        Assert.True(s.SeatWalled);
        Assert.Single(s.Councils);
        Assert.False(s.Open);
    }

    [Fact]
    public void The_first_through_the_Gate_and_the_first_past_the_sky_are_remembered_once()
    {
        var city = new CityEconomy();
        Assert.Equal(-1, city.ElderwildDay);
        Assert.True(city.Apply(CityAction.ElderwildFound("Joe")));
        Assert.False(city.Apply(CityAction.ElderwildFound("Mira")));
        Assert.Equal("Joe", city.ElderwildBy);
        Assert.Contains(city.News, n => n.Contains("Elderwild"));
        Assert.True(city.Apply(CityAction.VoidReached("Mira")));
        Assert.Equal("Mira", city.VoidBy);
    }

    [Fact]
    public void Only_a_Saboteur_sinks_a_ship_on_purpose_and_only_an_Aeronaut_leaves_the_sky()
    {
        Assert.True(Engines.CanFit("Saboteur", Engines.ShipDive));
        Assert.False(Engines.CanFit("EtherAeronaut", Engines.ShipDive));
        Assert.True(Engines.CanFit("EtherAeronaut", Engines.ShipVoid));
        Assert.False(Engines.CanFit("Saboteur", Engines.ShipVoid));
        Assert.True(Engines.CanFit("Saboteur", Engines.ShipSteam));
        Assert.False(Engines.CanFit("Wizard", Engines.ShipSteam));
        Assert.True(Engines.IsVenture(Engines.ShipDive) && Engines.IsVenture(Engines.ShipVoid) && !Engines.IsVenture(Engines.ShipFlight));
    }

    [Fact]
    public void A_world_in_the_dark_is_claimed_once_and_an_orbital_raised_once()
    {
        var city = new CityEconomy();
        var news = city.News.Count;
        Assert.True(city.Apply(CityAction.VoidClaim("near:cinder", "Cinder", "Joe")));
        Assert.False(city.Apply(CityAction.VoidClaim("near:cinder", "Cinder", "Mira")));
        Assert.Equal("Joe", city.VoidClaims["near:cinder"]);
        Assert.True(city.Apply(CityAction.VoidClaim("near:lumen", "the Lumen Seat", "Mira", seat: true)));
        Assert.Contains("imperial seat", city.News[^1]);
        Assert.Equal(news + 2, city.News.Count);
        Assert.True(city.Apply(CityAction.VoidOrbital("Joe")));
        Assert.False(city.Apply(CityAction.VoidOrbital("Joe")));
        Assert.Equal(city.Day, city.Orbitals["Joe"]);
        Assert.True(city.Apply(CityAction.VoidReached("Joe")));
        Assert.False(city.Apply(CityAction.VoidReached("Mira")));
        Assert.Equal("Joe", city.VoidBy);
    }

    [Fact]
    public void The_dark_is_an_ether_aeronaut_s_work()
    {
        foreach (var work in new[] { Engines.ShipVoid, Engines.Orbital })
        {
            Assert.True(Engines.IsVenture(work));
            Assert.True(Engines.CanFit("EtherAeronaut", work));
            Assert.False(Engines.CanFit("Saboteur", work));
            Assert.NotEmpty(Engines.Works[work].Needs);
            Assert.All(Engines.Works[work].Needs, n => Assert.NotNull(Items.Get(n.Id)));
        }
        Assert.True(Engines.OrbitalPrice > Engines.VoidPrice);
    }
}
