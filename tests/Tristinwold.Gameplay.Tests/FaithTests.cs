using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.Gameplay.Tests;

/// <summary>Shrines and the faiths they're raised to: any hero founds one in their own words; others join, pray and give; what's given is the founder's.</summary>
public class FaithTests
{
    [Fact]
    public void A_hero_raises_a_shrine_and_founds_a_faith_in_their_own_words()
    {
        var city = new CityEconomy();
        Assert.True(city.Apply(CityAction.FaithFound("Mira", "Mira", "  the Ashen Road ", "the Drowned King", false, 900, 40)));
        var s = Assert.Single(city.Shrines);
        Assert.Equal(("Mira", "the Ashen Road", "the Drowned King", false, 900.0), (s.Owner, s.Faith, s.To, s.Cult, s.X));
        Assert.True(city.Follows("Mira", s));
        Assert.Contains(city.News, n => n.Contains("the Ashen Road, raised to the Drowned King"));
        Assert.Equal(s, city.ShrineAt(902, 41));
        Assert.Null(city.ShrineAt(950, 40));
        // Her next is another to the same; nobody else takes the name; shrines want room; three's the most.
        Assert.Contains("the Ashen Road", city.WhyNoShrine("Mira", "Something Else", 2000, 0));
        Assert.NotNull(city.WhyNoShrine("Dax", "The Ashen Road", 2000, 0));
        Assert.Contains("Too near", city.WhyNoShrine("Dax", "the Ninth Bell", 910, 40));
        Assert.NotNull(city.WhyNoShrine("Dax", "ab", 2000, 0));
        Assert.True(city.Apply(CityAction.FaithFound("Mira", "Mira", "the Ashen Road", "", false, 2000, 0)));
        Assert.True(city.Apply(CityAction.FaithFound("Mira", "Mira", "the Ashen Road", "", false, 3000, 0)));
        Assert.False(city.Apply(CityAction.FaithFound("Mira", "Mira", "the Ashen Road", "", false, 4000, 0)));
        Assert.Equal(3, city.Shrines.Count);
    }

    [Fact]
    public void A_cult_is_kept_quiet()
    {
        var city = new CityEconomy();
        var news = city.News.Count;
        Assert.True(city.Apply(CityAction.FaithFound("Dax", "Dax", "the Ninth Bell", "", true, 500, 500)));
        Assert.True(city.Shrines[0].Cult);
        Assert.Equal(news, city.News.Count);
        Assert.Equal("the Ninth Bell", Faiths.Called(city.Shrines[0]));
    }

    [Fact]
    public void Heroes_join_pray_once_a_day_give_and_leave()
    {
        var city = new CityEconomy();
        city.Apply(CityAction.FaithFound("Mira", "Mira", "the Ashen Road", "", false, 900, 40));
        var s = city.Shrines[0];
        Assert.False(city.Apply(CityAction.FaithBless(s.Id, "Dax"))); // not one of its own
        Assert.True(city.Apply(CityAction.FaithJoin(s.Id, "Dax")));
        Assert.Equal(["Dax", "Mira"], city.FollowersOf(s));
        Assert.True(city.Apply(CityAction.FaithBless(s.Id, "Dax")));
        Assert.False(city.Apply(CityAction.FaithBless(s.Id, "Dax"))); // once a day
        city.Day++;
        Assert.True(city.Apply(CityAction.FaithBless(s.Id, "Dax")));
        Assert.True(city.Apply(CityAction.FaithOffer(s.Id, "Dax", 250)));
        Assert.Equal((250, 2), (s.Offerings, s.Flock));
        Assert.True(city.Apply(CityAction.FaithCollect(s.Id)));
        Assert.Equal(0, s.Offerings);
        Assert.False(city.Apply(CityAction.FaithCollect(s.Id)));
        Assert.True(city.Apply(CityAction.FaithLeave("Dax")));
        Assert.False(city.Follows("Dax", s));
        Assert.False(city.Apply(CityAction.FaithLeave("Mira"))); // its founder doesn't walk out on it
        // A founder doesn't join another's while their own shrine stands.
        city.Apply(CityAction.FaithFound("Dax", "Dax", "the Ninth Bell", "", true, 500, 500));
        Assert.False(city.Apply(CityAction.FaithJoin(city.Shrines[1].Id, "Mira")));
        Assert.True(Faiths.Strength(s, 4) > Faiths.Strength(s, 1));
    }

    [Fact]
    public void Only_its_founder_collects_and_pulls_down_and_everyone_acts_in_their_own_name()
    {
        var city = new CityEconomy();
        city.Apply(CityAction.FaithFound("Mira", "Mira", "the Ashen Road", "", false, 900, 40));
        var s = city.Shrines[0];
        Assert.False(city.FaithActionAllowed("Dax", CityAction.FaithFound("Mira", "Mira", "x", "", false, 0, 0)));
        Assert.False(city.FaithActionAllowed("Dax", CityAction.FaithCollect(s.Id)));
        Assert.False(city.FaithActionAllowed("Dax", CityAction.FaithDown(s.Id)));
        Assert.False(city.FaithActionAllowed("Dax", CityAction.FaithJoin(s.Id, "Bram")));
        Assert.True(city.FaithActionAllowed("Dax", CityAction.FaithJoin(s.Id, "Dax")));
        Assert.True(city.FaithActionAllowed("mira", CityAction.FaithDown(s.Id)));
    }

    [Fact]
    public void The_country_people_drift_to_a_shrine_and_a_faith_ends_with_its_last_shrine()
    {
        var city = new CityEconomy();
        city.Apply(CityAction.FaithFound("Mira", "Mira", "the Ashen Road", "", false, 900, 40));
        var s = city.Shrines[0];
        city.Apply(CityAction.FaithJoin(s.Id, "Dax"));
        var rng = new Rng(9);
        for (var day = 0; day < 10; day++) city.TendShrines(rng);
        Assert.InRange(s.Flock, 10, Faiths.MostFlock);
        Assert.True(s.Offerings > 0);
        Assert.True(city.Apply(CityAction.FaithDown(s.Id)));
        Assert.Empty(city.Shrines);
        Assert.Empty(city.Faithful);
    }
}
