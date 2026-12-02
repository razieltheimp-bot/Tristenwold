using Xunit;

namespace Tristinwold.Gameplay.Tests;

/// <summary>A hero's own halls, kept in their save apart from the shared city, and put back whenever the server's city is missing one.</summary>
public class OwnHallTests
{
    static Hall Colony(CityEconomy seen, string owner, double x, double z)
    {
        var number = seen.NextColony(owner);
        return new Hall { Owner = owner, Hero = owner, Kind = HallKind.Colony, Name = Halls.ColonyName(owner, number), X = x, Z = z, Number = number };
    }

    [Fact]
    public void A_colony_the_servers_city_does_not_have_yet_waits_then_goes_again_then_is_paid_back()
    {
        var server = CityEconomy.Start(3);
        var book = new HallBook();
        var hall = Colony(server, "Hiese", 2400, -1800);
        book.Founded(hall, 800);
        var waiting = true;

        var (own, fate) = Assert.Single(book.Check(server, "Hiese", _ => waiting));
        Assert.Equal(HallFate.Waiting, fate); // the city came in before the server had it

        waiting = false;
        Assert.Equal(HallFate.Refound, Assert.Single(book.Check(server, "Hiese", _ => waiting)).Fate); // it goes again
        var again = HallBook.Rebuild(own, server, restore: false);
        Assert.Equal("hall_found", Assert.Single(again).Kind);
        Assert.True(server.Apply(again[0]));
        Assert.Equal(HallFate.Standing, Assert.Single(book.Check(server, "Hiese", _ => false)).Fate);
        Assert.True(book.Of(hall.Key)!.Seen);
        Assert.Equal(0, book.Of(hall.Key)!.Paid); // it stands: nothing to pay back now

        // One the server never takes (someone's built right there) is paid back after it's been tried again.
        var crowded = CityEconomy.Start(4);
        crowded.Apply(CityAction.HallFound(new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Chapel, Name = "Mira's Chapel", X = 600, Z = 600 }));
        var book2 = new HallBook();
        var mine = Colony(crowded, "Hiese", 610, 600);
        book2.Founded(mine, 800);
        Assert.NotNull(crowded.WhyNoHall(CityAction.HallFound(mine)));
        Assert.False(crowded.Apply(CityAction.HallFound(mine)));
        Assert.Equal(HallFate.Refound, Assert.Single(book2.Check(crowded, "Hiese", _ => false)).Fate);
        var refused = Assert.Single(book2.Check(crowded, "Hiese", _ => false));
        Assert.Equal(HallFate.Refused, refused.Fate);
        Assert.Equal(800, refused.Own.Paid);
        Assert.Empty(book2.Halls);
    }

    [Fact]
    public void A_colony_the_server_lost_goes_back_up_as_it_stood_grown_guarded_and_peopled()
    {
        var server = CityEconomy.Start(5);
        var book = new HallBook();
        var hall = Colony(server, "Hiese", 900, 900);
        book.Founded(hall, 800);
        Assert.True(server.Apply(CityAction.HallFound(hall)));
        var colony = server.HallOf("Hiese", HallKind.Colony)!;
        for (var s = Settling.Market; s <= Settling.Barracks; s++) Assert.True(server.Apply(CityAction.Grew(colony.Town, s)));
        colony.Members = 6;
        Assert.True(server.Apply(CityAction.HallGuard(colony.Key)));
        Assert.Equal(HallFate.Standing, Assert.Single(book.Check(server, "Hiese", _ => false)).Fate);

        // The server comes back from an older save, without it.
        var fresh = CityEconomy.Start(5);
        var (own, fate) = Assert.Single(book.Check(fresh, "Hiese", _ => false));
        Assert.Equal(HallFate.Restore, fate);
        foreach (var a in HallBook.Rebuild(own, fresh, restore: true)) Assert.True(fresh.Apply(a), a.Kind);
        var back = fresh.HallOf("Hiese", HallKind.Colony)!;
        Assert.Equal(6, back.Members);
        Assert.Equal(1, back.Guards);
        Assert.Equal(Settling.Barracks, fresh.GrownOf(back.Town));
        Assert.Contains("Hiese", fresh.CouncilOf(back.Town).Heroes);
        Assert.DoesNotContain(fresh.News, n => n.Contains("has founded")); // put back, not news

        // An older server that doesn't know how founds it again.
        var older = CityEconomy.Start(5);
        var refound = HallBook.Rebuild(own, older, restore: false);
        Assert.Equal("hall_found", refound[0].Kind);
        foreach (var a in refound) Assert.True(older.Apply(a), a.Kind);
        Assert.Equal(Settling.Barracks, older.GrownOf(older.HallOf("Hiese", HallKind.Colony)!.Town));
    }

    [Fact]
    public void Halls_of_the_heros_the_book_did_not_know_are_taken_in_and_a_shut_one_is_let_go()
    {
        var server = CityEconomy.Start(6);
        server.Apply(CityAction.HallFound(new Hall { Owner = "Hiese", Hero = "Hiese", Kind = HallKind.Colony, Name = "Hiese's Colony", X = 2000, Z = 2000 }));
        server.Apply(CityAction.HallFound(new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Colony, Name = "Mira's Colony", X = -2000, Z = 2000 }));
        var book = new HallBook();
        Assert.Equal(HallFate.Standing, Assert.Single(book.Check(server, "Hiese", _ => false)).Fate); // Mira's isn't ours
        book.Closed("Hiese#Colony");
        Assert.Empty(book.Halls);
    }

    [Fact]
    public void Only_a_sound_hall_goes_back_up_and_never_over_another()
    {
        var city = CityEconomy.Start(7);
        var a = new Hall { Owner = "Hiese", Hero = "Hiese", Kind = HallKind.Colony, Name = "Hiese's Colony", X = 100, Z = 100, Members = 40, Guards = 30 };
        Assert.True(city.Apply(CityAction.HallRestore(a)));
        Assert.Equal(Halls.MostMembers(60), city.HallOf("Hiese", HallKind.Colony)!.Members); // no more than a hero could have
        Assert.InRange(city.HallOf("Hiese", HallKind.Colony)!.Guards, 0, ColonyDefence.MostGuards(city.HallOf("Hiese", HallKind.Colony)!));
        Assert.False(city.Apply(CityAction.HallRestore(new Hall { Owner = "Dax", Hero = "Dax", Kind = HallKind.Chapel, Name = "Dax's Chapel", X = 110, Z = 100 })));
        Assert.Contains("too near", city.WhyNoHall(CityAction.HallFound(new Hall { Owner = "Dax", Hero = "Dax", Kind = HallKind.Chapel, Name = "Dax's Chapel", X = 110, Z = 100 })));
    }
}
