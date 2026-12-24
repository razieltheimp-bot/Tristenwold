using Tristinwold.Gameplay;
using Tristinwold.World;
using Xunit;

namespace Tristinwold.World.Tests;

/// <summary>
/// The save as a shared world's server is given it: without the city (the server's own, and most of the save) and
/// without the indenting. A long-played character's whole save had grown too large for the server to take.
/// </summary>
public class ServerSaveTests
{
    [Fact]
    public void The_servers_copy_leaves_the_city_out_and_keeps_what_the_exchange_thinks_of_the_company()
    {
        var city = CityEconomy.Start(1);
        city.Renown = 150;
        var save = CompanySave.Capture(1, 40, new ExploredMap(), new QuestLog(), city: city);

        var whole = save.ToJson();
        var sent = save.ToServerJson();

        Assert.Same(city, save.City); // the save itself is as it was: the one on the device stays whole
        Assert.Null(save.CityRenown);
        Assert.Equal(whole, save.ToJson());
        Assert.DoesNotContain("\n", sent);
        Assert.True(sent.Length * 3 < whole.Length, $"a good deal smaller ({sent.Length} against {whole.Length})");

        var back = CompanySave.FromJson(sent);
        Assert.Null(back.City);
        Assert.Equal(150, back.CityRenown);
        Assert.Equal(40, back.Crowns);
        Assert.Equal(150, CompanySave.FromJson(whole).City!.Renown);
        Assert.Null(CompanySave.FromJson(whole).CityRenown);

        Assert.Equal(sent, save.ToServerJson()); // the same save always gives the same copy: its mark is how the game knows the server has it
    }

    [Fact]
    public void A_saves_biggest_parts_can_be_named()
    {
        var city = CityEconomy.Start(1);
        var sizes = CompanySave.Sizes(CompanySave.Capture(1, 0, new ExploredMap(), new QuestLog(), city: city).ToJson(), 2);
        Assert.StartsWith("city ", sizes);
        Assert.Contains(" MB", sizes);
        Assert.Equal("", CompanySave.Sizes("not a save"));
    }
}
