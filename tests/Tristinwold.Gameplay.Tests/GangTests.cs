using System.Text.Json;
using Tristinwold.Gameplay;

namespace Tristinwold.Gameplay.Tests;

/// <summary>Tristinwold's gangs: pushed out of the city by a hero doing the Watch's work, for everyone, once.</summary>
public class GangTests
{
    [Fact]
    public void A_gang_pushed_out_stays_out_for_everyone_and_the_news_says_so()
    {
        var city = CityEconomy.Start(1);
        Assert.False(city.GangOut(Gangs.Ravenscrew.Id));
        Assert.True(city.Apply(CityAction.GangOut(Gangs.Ravenscrew.Id)));
        Assert.False(city.Apply(CityAction.GangOut(Gangs.Ravenscrew.Id))); // out is out
        Assert.False(city.Apply(CityAction.GangOut("the_nobodies")));
        Assert.True(city.GangOut(Gangs.Ravenscrew.Id));
        Assert.Contains(city.News, n => n.Contains("Ravenscrew House") && n.Contains("refugee camps"));
        var back = JsonSerializer.Deserialize<CityEconomy>(JsonSerializer.Serialize(city))!;
        Assert.True(back.GangOut(Gangs.Ravenscrew.Id));
        Assert.Equal(3, Gangs.All.Select(g => g.Id).Distinct().Count());
    }
}
