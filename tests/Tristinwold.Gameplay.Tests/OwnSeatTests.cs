using Xunit;

namespace Tristinwold.Gameplay.Tests;

/// <summary>
/// A hero's council seats, kept in their save apart from the shared city and claimed back when the server's city has
/// lost one for no reason it gives; and what a game shut while its server couldn't be reached keeps beside its save.
/// </summary>
public class OwnSeatTests
{
    const string Town = "s:4:-5", World = "tw.example:7777";

    static (SeatFate Fate, OwnSeat Seat) One(SeatBook book, CityEconomy city, bool waiting = false)
    {
        var (seat, fate) = Assert.Single(book.Check(city, "Hiese", World, _ => waiting));
        return (fate, seat);
    }

    [Fact]
    public void A_seat_the_servers_city_has_lost_waits_then_is_claimed_back_then_given_up()
    {
        var server = CityEconomy.Start(3);
        var book = new SeatBook();
        book.Taken(Town, "Stagrest", World);

        Assert.Equal(SeatFate.Waiting, One(book, server, waiting: true).Fate); // the city came in before the server had it
        for (var i = 0; i < SeatBook.MostTries; i++) Assert.Equal(SeatFate.Reclaim, One(book, server).Fate);
        Assert.Equal(SeatFate.Refused, One(book, server).Fate); // the server won't have it: let go
        Assert.Empty(book.Seats);
    }

    [Fact]
    public void A_seat_claimed_back_is_the_heros_again_and_the_count_starts_over()
    {
        var server = CityEconomy.Start(3);
        var book = new SeatBook();
        book.Taken(Town, "Stagrest", World);
        Assert.Equal(SeatFate.Reclaim, One(book, server).Fate);
        Assert.True(server.Apply(CityAction.CouncilSeat(Town, "Hiese")));
        var (fate, seat) = One(book, server);
        Assert.Equal(SeatFate.Seated, fate);
        Assert.Equal(0, seat.Tries);
    }

    [Fact]
    public void A_seat_the_city_shows_is_kept_though_the_book_never_heard_of_it()
    {
        var server = CityEconomy.Start(3);
        server.Apply(CityAction.CouncilSeat(Town, "Hiese"));
        var book = new SeatBook();
        Assert.Equal(SeatFate.Seated, One(book, server).Fate);
        server.CouncilOf(Town).Heroes.Remove("Hiese"); // lost, with nothing to say why
        Assert.Equal(SeatFate.Reclaim, One(book, server).Fate);
    }

    [Fact]
    public void A_seat_the_council_voted_away_is_not_claimed_back()
    {
        var server = CityEconomy.Start(3);
        foreach (var hero in new[] { "Hiese", "Brann", "Odda", "Wyn" }) server.Apply(CityAction.CouncilSeat(Town, hero));
        var book = new SeatBook();
        Assert.Equal(SeatFate.Seated, One(book, server).Fate);

        // The server keeps who it voted off, so even a game that never saw the motion knows.
        var c = server.CouncilOf(Town);
        Assert.True(server.Apply(CityAction.CouncilMotion(Town, "Brann", MotionKind.Unseat, "Hiese", RaidAim.Supplies, 5)));
        var motion = Assert.Single(c.Motions);
        foreach (var hero in new[] { "Odda", "Wyn" }) server.Apply(CityAction.CouncilVote(Town, hero, motion.Id, true, 5));
        if (c.Heroes.Contains("Hiese")) server.TendMotions(CityEconomy.DaySeconds * 2);
        Assert.DoesNotContain("Hiese", c.Heroes);
        Assert.Contains("Hiese", c.VotedOff);
        Assert.Equal(SeatFate.VotedOff, One(book, server).Fate);
        Assert.Empty(book.Seats);

        // Asked for again and given, the vote's forgotten.
        Assert.True(server.Apply(CityAction.CouncilSeat(Town, "Hiese")));
        Assert.DoesNotContain("Hiese", c.VotedOff);
    }

    [Fact]
    public void A_seat_gone_after_a_motion_against_the_hero_was_seen_is_taken_for_voted_away_on_a_server_that_keeps_no_record()
    {
        var server = CityEconomy.Start(3);
        foreach (var hero in new[] { "Hiese", "Brann" }) server.Apply(CityAction.CouncilSeat(Town, hero));
        var book = new SeatBook();
        var c = server.CouncilOf(Town);
        c.Motions.Add(new Motion { Id = 1, Kind = MotionKind.Unseat, By = "Brann", Target = "Hiese" });
        Assert.True(One(book, server).Seat.Accused);
        c.Motions.Clear();
        c.Heroes.Remove("Hiese"); // an older server: no VotedOff kept
        Assert.Equal(SeatFate.VotedOff, One(book, server).Fate);
    }

    [Fact]
    public void A_seat_a_deviant_took_waits_for_the_deviant_to_fall()
    {
        var server = CityEconomy.Start(3);
        server.Apply(CityAction.CouncilSeat(Town, "Hiese"));
        var book = new SeatBook();
        One(book, server);
        server.CouncilOf(Town).Heroes.Remove("Hiese");
        server.CouncilOf("s:0:0").Warlord = new Warlord { Id = "lord", Name = "Grash", Rules = true, Thrown = { [Town] = ["Hiese"] } };
        for (var i = 0; i < 6; i++) Assert.Equal(SeatFate.Thrown, One(book, server).Fate);
        Assert.Single(book.Seats); // still theirs to have back
        server.CouncilOf("s:0:0").Warlord = null;
        server.CouncilOf(Town).Warlord = new Warlord { Id = "other", Name = "Vesk" }; // one at this very table: nobody's seated beside it
        Assert.Equal(SeatFate.Thrown, One(book, server).Fate);
    }

    [Fact]
    public void A_seat_in_a_colony_that_is_gone_goes_with_it_and_another_worlds_seats_are_left_alone()
    {
        var server = CityEconomy.Start(3);
        var book = new SeatBook();
        book.Taken("colony:Brann", "Brann's Rest", World);
        book.Taken(Town, "Stagrest", "another.server:7777");
        var (seat, fate) = Assert.Single(book.Check(server, "Hiese", World, _ => false));
        Assert.Equal(("colony:Brann", SeatFate.Gone), (seat.Town, fate));
        Assert.Equal("another.server:7777", Assert.Single(book.Seats).World); // untouched, for when the hero's back there
    }

    [Fact]
    public void A_save_the_server_holds_in_its_own_shorter_form_is_still_known_to_be_there()
    {
        // The server's given the save without the city, so what it holds is never the text on the device: each has its mark.
        const string onDevice = "{\"save\":2,\"city\":{}}", asSent = "{\"save\":2}", older = "{\"save\":1}";
        var (device, sent) = (UnsentBook.Mark(onDevice), UnsentBook.Mark(asSent));
        static (bool, int) Count((bool UseLocal, IReadOnlyList<CityAction> Actions) r) => (r.UseLocal, r.Actions.Count);

        // The server has it: nothing to keep, though the two texts differ.
        Assert.Null(UnsentBook.Keep(World, account: true, serverHas: sent, local: device, [], sent));
        // It doesn't yet (it holds the one before): kept, and at the next start the device's save is the one to play.
        var kept = UnsentBook.FromJson(UnsentBook.Keep(World, account: true, serverHas: UnsentBook.Mark(older), local: device, [], sent)!.ToJson())!;
        Assert.Equal((true, 0), Count(UnsentBook.Resume(kept, World, true, older, onDevice)));
        // And if the server got it after all (the game was shut before hearing so), the server's is played: they're the same save.
        Assert.Equal((false, 0), Count(UnsentBook.Resume(kept, World, true, asSent, onDevice)));

        // A note written before the two differed has one mark for both, and still reads as it did.
        var old = UnsentBook.FromJson(UnsentBook.Keep(World, account: true, serverHas: UnsentBook.Mark(older), local: sent, [])!.ToJson())!;
        Assert.Equal("", old.Sent);
        Assert.Equal((true, 0), Count(UnsentBook.Resume(old, World, true, older, asSent)));
    }

    [Fact]
    public void What_was_never_sent_is_taken_up_again_only_where_nothing_has_moved_on()
    {
        var seat = CityAction.CouncilSeat(Town, "Hiese");
        const string before = "{\"save\":1}", after = "{\"save\":2}";

        // Not logged in: the save on the device is always the one played, and what was held goes to the same server.
        var kept = UnsentBook.Keep(World, account: false, UnsentBook.Mark(null), UnsentBook.Mark(after), [seat])!;
        kept = UnsentBook.FromJson(kept.ToJson())!;
        Assert.Equal(seat, Assert.Single(kept.Actions));
        Assert.Equal((false, 1), Count(UnsentBook.Resume(kept, World, false, null, after)));
        Assert.Equal((false, 0), Count(UnsentBook.Resume(kept, "another.server:7777", false, null, after)));
        Assert.Equal((false, 0), Count(UnsentBook.Resume(kept, World, false, null, before))); // the save's moved on (played alone since, say)
        Assert.Null(UnsentBook.Keep(World, account: false, UnsentBook.Mark(null), UnsentBook.Mark(after), [])); // nothing waiting: nothing kept

        // Logged in: the server's copy is played, unless the device's never reached it and the server's heard nothing since.
        var mine = UnsentBook.Keep(World, account: true, UnsentBook.Mark(before), UnsentBook.Mark(after), [seat])!;
        Assert.Equal((true, 1), Count(UnsentBook.Resume(mine, World, true, before, after)));
        Assert.Equal((false, 0), Count(UnsentBook.Resume(mine, World, true, "{\"save\":3}", after))); // played on from another device
        Assert.Equal((false, 0), Count(UnsentBook.Resume(mine, World, true, after, after))); // the server got it after all: its copy is the same save
        Assert.NotNull(UnsentBook.Keep(World, account: true, UnsentBook.Mark(before), UnsentBook.Mark(after), [])); // the save itself hasn't gone
        Assert.Null(UnsentBook.Keep(World, account: true, UnsentBook.Mark(after), UnsentBook.Mark(after), []));
        Assert.Null(UnsentBook.FromJson("not json"));

        static (bool, int) Count((bool UseLocal, IReadOnlyList<CityAction> Actions) r) => (r.UseLocal, r.Actions.Count);
    }
}
