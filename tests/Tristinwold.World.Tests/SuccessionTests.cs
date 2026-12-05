using System.Text.Json;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>Anyone can be killed, and someone else takes their post: the same work and errands, another name and face.</summary>
public class SuccessionTests
{
    static readonly Npc Thane = new("deep:trench:0:0:thane", "Thane Borin Ironvein", Sex.Male, 140, "thane of Khazad Greyhollow", "trench:0:0", "Khazad Greyhollow",
        "Old.", ["the deep"], "gruff", "Well met.", 0, 0, Race: "dwarf");

    [Fact]
    public void A_successor_keeps_the_post_and_its_title_but_not_the_name()
    {
        Assert.Same(Thane, Succession.Successor(Thane, 0));
        var next = Succession.Successor(Thane, 1);
        Assert.Equal(Thane.Id, next.Id);
        Assert.Equal(Thane.Occupation, next.Occupation);
        Assert.Equal(Thane.HomeId, next.HomeId);
        Assert.StartsWith("Thane ", next.Name);
        Assert.NotEqual(Thane.Name, next.Name);
        Assert.Equal(next, Succession.Successor(Thane, 1)); // the same for everyone who sees it
        Assert.NotEqual(next.Name, Succession.Successor(Thane, 2).Name);
    }

    [Fact]
    public void The_city_book_counts_each_post_changing_hands_and_keeps_it_through_a_save()
    {
        var city = new CityEconomy();
        Assert.Equal(0, city.Generation(Thane.Id));
        Assert.True(city.Apply(CityAction.NpcFell(Thane.Id, "a demon")));
        Assert.True(city.Apply(CityAction.NpcFell(Thane.Id, "a hero")));
        Assert.False(city.Apply(CityAction.NpcFell("", null)));
        Assert.Equal(2, city.Generation(Thane.Id));
        var back = JsonSerializer.Deserialize<CityEconomy>(JsonSerializer.Serialize(city))!;
        Assert.Equal(2, back.Generation(Thane.Id));
    }

    [Fact]
    public void The_book_is_bounded_and_drops_a_post_that_changed_hands_least()
    {
        var city = new CityEconomy();
        city.Apply(CityAction.NpcFell("busy", null));
        city.Apply(CityAction.NpcFell("busy", null));
        for (var i = 0; i < CityEconomy.SuccessionsKept + 5; i++) city.Apply(CityAction.NpcFell($"post{i}", null));
        Assert.Equal(CityEconomy.SuccessionsKept, city.Successions.Count);
        Assert.Equal(2, city.Generation("busy"));
    }
}
