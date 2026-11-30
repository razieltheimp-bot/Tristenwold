using Tristinwold.Gameplay;

namespace Tristinwold.World.Tests;

/// <summary>Heroes' halls as guilds other heroes join: open or by the founder's leave, one guild at a time, and what being on the rolls is worth.</summary>
public class PlayerGuildTests
{
    static (CityEconomy City, Hall Hall) Founded(HallKind kind = HallKind.Monastery, string owner = "Mira", double x = 600)
    {
        var city = CityEconomy.Start(7);
        var hall = new Hall { Owner = owner, Hero = owner, Kind = kind, Name = $"{owner}'s {Halls.PlanOf(kind).Word}", X = x, Z = 600 };
        Assert.True(city.Apply(CityAction.HallFound(hall)));
        return (city, city.Halls[hall.Key]);
    }

    [Fact]
    public void Anyone_walks_in_and_joins_an_open_hall_and_is_in_its_guild()
    {
        var (city, h) = Founded();
        Assert.Same(h, city.GuildOf("Mira")); // the founder leads it
        Assert.Null(city.GuildOf("Dax"));
        Assert.True(city.Apply(CityAction.GuildJoin(h.Key, "Dax")));
        Assert.Equal(["Dax"], h.Guild);
        Assert.Same(h, city.GuildOf("dax"));
        Assert.Contains(city.News, n => n.Contains("Dax has joined Mira's Monastery", StringComparison.Ordinal));
        Assert.Equal(["Mira", "Dax"], PlayerGuilds.Everyone(h));
    }

    [Fact]
    public void A_hall_its_founder_keeps_by_their_leave_has_heroes_ask_and_wait()
    {
        var (city, h) = Founded();
        city.Apply(CityAction.GuildDoors(h.Key, false));
        city.Apply(CityAction.GuildJoin(h.Key, "Dax"));
        Assert.Empty(h.Guild);
        Assert.Equal(["Dax"], h.Asking);
        Assert.Same(h, city.AskingAt("Dax"));
        Assert.Null(city.GuildOf("Dax"));
        city.Apply(CityAction.GuildAdmit(h.Key, "Dax"));
        Assert.Equal(["Dax"], h.Guild);
        Assert.Empty(h.Asking);
        // Turned away instead: off the list, and nothing else.
        city.Apply(CityAction.GuildJoin(h.Key, "Bram"));
        city.Apply(CityAction.GuildOut(h.Key, "Bram"));
        Assert.Empty(h.Asking);
        Assert.DoesNotContain("Bram", h.Guild);
    }

    [Fact]
    public void A_hero_is_in_one_guild_at_a_time_and_a_founder_is_on_nobody_elses_rolls()
    {
        var (city, h) = Founded();
        var spire = new Hall { Owner = "Wren", Hero = "Wren", Kind = HallKind.Spire, Name = "Wren's Spire", X = 900, Z = 900 };
        city.Apply(CityAction.HallFound(spire));
        city.Apply(CityAction.GuildJoin(h.Key, "Dax"));
        Assert.False(city.Apply(CityAction.GuildJoin(spire.Key, "Dax"))); // leave the monastery first
        Assert.DoesNotContain("Dax", city.Halls[spire.Key].Guild);
        Assert.False(city.Apply(CityAction.GuildJoin(spire.Key, "Mira"))); // Mira has her own to run
        Assert.False(city.Apply(CityAction.GuildJoin(h.Key, "Mira")));      // and can't join her own

        city.Apply(CityAction.GuildOut(h.Key, "Dax"));
        Assert.True(city.Apply(CityAction.GuildJoin(spire.Key, "Dax")));
        // Dax founds a hall of his own: off Wren's rolls, and leading his.
        var club = new Hall { Owner = "Dax", Hero = "Dax", Kind = HallKind.FightClub, Name = "Dax's Fight Club", X = 1300, Z = 1300 };
        city.Apply(CityAction.HallFound(club));
        Assert.DoesNotContain("Dax", city.Halls[spire.Key].Guild);
        Assert.Equal(club.Key, city.GuildOf("Dax")!.Key);
    }

    [Fact]
    public void A_colony_is_no_guild_it_has_its_council()
    {
        var (city, colony) = Founded(HallKind.Colony);
        Assert.False(city.Apply(CityAction.GuildJoin(colony.Key, "Dax")));
        Assert.Null(city.GuildOf("Mira"));
    }

    [Fact]
    public void On_the_rolls_a_hero_pays_half_and_lends_a_hand()
    {
        var (city, h) = Founded();
        Assert.Equal(40, PlayerGuilds.PriceFor(h, "Bram", 40));
        Assert.Equal(0, PlayerGuilds.PriceFor(h, "Mira", 40));
        city.Apply(CityAction.GuildJoin(h.Key, "Dax"));
        Assert.Equal(20, PlayerGuilds.PriceFor(h, "Dax", 40));

        var alone = Founded(x: 2000).Hall;
        var rng = new Tristinwold.Deviant.Rng(3);
        Halls.Tick(alone, Halls.JobSeconds, 1, rng);
        Halls.Tick(h, Halls.JobSeconds, 1, rng);
        Assert.True(h.Till > alone.Till, $"with a hero on its rolls it earns more ({h.Till} against {alone.Till})");
    }

    [Fact]
    public void Who_may_do_what_to_a_guild()
    {
        var (city, h) = Founded();
        Assert.True(city.GuildActionAllowed("Dax", CityAction.GuildJoin(h.Key, "Dax")));
        Assert.False(city.GuildActionAllowed("Bram", CityAction.GuildJoin(h.Key, "Dax")));
        Assert.True(city.GuildActionAllowed("Dax", CityAction.GuildOut(h.Key, "Dax")));
        Assert.True(city.GuildActionAllowed("Mira", CityAction.GuildOut(h.Key, "Dax")));
        Assert.False(city.GuildActionAllowed("Bram", CityAction.GuildOut(h.Key, "Dax")));
        Assert.True(city.GuildActionAllowed("Mira", CityAction.GuildAdmit(h.Key, "Dax")));
        Assert.False(city.GuildActionAllowed("Dax", CityAction.GuildAdmit(h.Key, "Dax")));
        Assert.False(city.GuildActionAllowed("Dax", CityAction.GuildDoors(h.Key, true)));
        Assert.False(city.GuildActionAllowed("Mira", CityAction.GuildJoin("nowhere#Spire", "Mira")));
    }
}
