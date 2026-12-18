using Tristinwold.Gameplay;
using Xunit;

namespace Tristinwold.World.Tests;

public class ShrineBookTests
{
    static CityEconomy City() => CityEconomy.Start(7);

    static Shrine Raise(CityEconomy city, string owner, string faith, double x, bool cult = false)
    {
        Assert.True(city.Apply(CityAction.FaithFound(owner, owner, faith, "", cult, x, 0)));
        return city.Shrines.Last();
    }

    [Fact]
    public void A_shrine_the_servers_word_hasnt_got_yet_waits_then_goes_again_then_is_paid_back()
    {
        var mine = City();
        var book = new ShrineBook();
        book.Founded(Raise(mine, "Mira", "the Tide", 1000), Faiths.Cost);
        var server = City(); // never got it

        Assert.Equal(ShrineFate.Waiting, book.Check(server, "Mira", _ => true).Single().Fate);
        Assert.Equal(ShrineFate.Refound, book.Check(server, "Mira", _ => false).Single().Fate);
        var (own, fate) = book.Check(server, "Mira", _ => false).Single();
        Assert.Equal((ShrineFate.Refused, Faiths.Cost), (fate, own.Paid));
        Assert.Empty(book.Shrines);
    }

    [Fact]
    public void A_shrine_the_server_had_and_lost_is_put_back_as_it_stood()
    {
        var server = City();
        var s = Raise(server, "Mira", "the Tide", 1000);
        s.Flock = 41;
        var book = new ShrineBook();
        Assert.Equal(ShrineFate.Standing, book.Check(server, "Mira", _ => false).Single().Fate); // one of theirs the book didn't have is taken in
        Assert.True(book.Shrines.Single().Seen);

        var older = City(); // back from an older save
        var (own, fate) = book.Check(older, "Mira", _ => false).Single();
        Assert.Equal(ShrineFate.Restore, fate);
        Assert.True(older.FaithActionAllowed("Mira", CityAction.FaithRestore(own.Shrine)));
        Assert.False(older.FaithActionAllowed("Someone Else", CityAction.FaithRestore(own.Shrine)));
        Assert.True(older.Apply(CityAction.FaithRestore(own.Shrine)));
        var back = older.Shrines.Single();
        Assert.Equal(("the Tide", 41, 0), (back.Faith, back.Flock, back.Offerings));
        Assert.True(older.Follows("Mira", back));
        Assert.Equal(ShrineFate.Standing, book.Check(older, "Mira", _ => false).Single().Fate);
        Assert.False(older.Apply(CityAction.FaithRestore(own.Shrine))); // not twice on the same spot
        Assert.NotNull(older.WhyNoShrine(CityAction.FaithRestore(own.Shrine)));
    }

    [Fact]
    public void The_faith_a_hero_follows_is_said_again_while_it_stands_and_forgotten_when_its_gone()
    {
        var server = City();
        var s = Raise(server, "Mira", "the Tide", 1000);
        var key = CityEconomy.FaithKey(s);
        Assert.True(server.Apply(CityAction.FaithJoin(s.Id, "Ada")));
        var book = new ShrineBook();
        Assert.Equal(ShrineBook.Following.Nothing, book.CheckFollowing(server, "Ada", false));
        Assert.Equal(key, book.Follows);

        server.Faithful.Remove("Ada"); // the server's lost her name
        Assert.Equal(ShrineBook.Following.Nothing, book.CheckFollowing(server, "Ada", waiting: true)); // only just joined: its word may be older
        Assert.True(server.Follows("Ada", s));
        server.Faithful.Remove("Ada");
        Assert.Equal(ShrineBook.Following.Rejoin, book.CheckFollowing(server, "Ada", false));

        // Its shrines gone for days: it's let go.
        server.Faithful.Remove("Ada");
        server.Shrines.Clear();
        server.Day = 10;
        Assert.Equal(ShrineBook.Following.Nothing, book.CheckFollowing(server, "Ada", false));
        server.Day = 10 + ShrineBook.FollowKeptDays;
        Assert.Equal(ShrineBook.Following.Forgotten, book.CheckFollowing(server, "Ada", false));
        Assert.Null(book.Follows);
    }

    [Fact]
    public void A_faiths_influence_and_what_makes_a_god_of_its_founder()
    {
        var city = City();
        var a = Raise(city, "Mira", "the Tide", 1000);
        var b = Raise(city, "Mira", "the Tide", 2000);
        var key = CityEconomy.FaithKey(a);
        (a.Flock, b.Flock) = (60, 39);
        foreach (var who in new[] { "Ada", "Bram", "Cole", "Dell" }) Assert.True(city.Apply(CityAction.FaithJoin(a.Id, who)));
        Assert.Equal(99 + 4 * Faiths.HeroSway + 2 * Faiths.ShrineSway, city.InfluenceOf(key));
        Assert.Equal(4, city.HeroesOf(key)); // the founder apart
        Assert.False(city.Deified(key)); // one of the country people short
        Assert.True(city.BlessingOf(a) is > 0.3 and <= 1);

        b.Flock = 40;
        Assert.True(city.Apply(CityAction.FaithOffer(a.Id, "Ada", 10))); // anything done at a shrine has the gods looked at again
        Assert.True(city.Deified(key) && city.IsGod("Mira") && city.Gods.Contains(key));
        Assert.Contains(city.News, n => n.Contains("Mira is prayed to as a god"));
        Assert.Equal(1, city.BlessingOf(a));
        Assert.Equal("a god's own", Faiths.Standing(city.InfluenceOf(key), true));

        Assert.True(city.Apply(CityAction.FaithLeave("Dell")));
        Assert.False(city.IsGod("Mira"));
        Assert.DoesNotContain(key, city.Gods);
        Assert.Contains(city.News, n => n.Contains("a god no longer"));

        // A cult's god is news with no name to it.
        var c = Raise(city, "Vex", "the Hollow", 3000, cult: true);
        c.Flock = Faiths.GodFlock;
        foreach (var who in new[] { "Eda", "Finn", "Gil", "Hob" }) Assert.True(city.Apply(CityAction.FaithJoin(c.Id, who)));
        Assert.True(city.IsGod("Vex"));
        Assert.DoesNotContain(city.News, n => n.Contains("Vex"));
        Assert.Equal("Mira", Faiths.FounderOf(key));
        Assert.Equal("the Tide", Faiths.NameOf(key));
    }
}
