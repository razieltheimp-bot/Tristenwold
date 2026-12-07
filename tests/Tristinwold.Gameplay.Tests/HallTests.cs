using System.Text.Json;
using Xunit;

namespace Tristinwold.Gameplay.Tests;

/// <summary>Heroes found halls by their class, take people on, and the halls work for them on the shared world's clock.</summary>
public class HallTests
{
    static Hall Found(CityEconomy city, HallKind kind, string owner = "Joe", double x = 500, double z = 500)
    {
        var hall = new Hall { Owner = owner, Hero = owner, Kind = kind, Name = $"{owner}'s {Halls.PlanOf(kind).Word}", X = x, Z = z };
        Assert.True(city.Apply(CityAction.HallFound(hall)));
        return city.HallOf(owner, kind)!;
    }

    [Fact]
    public void Each_class_founds_its_own_kind_and_artificers_and_druids_none()
    {
        Assert.Equal(HallKind.ThievesGuild, Halls.For("Thief")!.Kind);
        Assert.Equal(HallKind.ThievesGuild, Halls.For("Assassin")!.Kind);
        Assert.Equal(HallKind.HuntingLodge, Halls.For("Ranger")!.Kind);
        Assert.Equal(HallKind.FightClub, Halls.For("Barbarian")!.Kind);
        Assert.Equal(HallKind.Monastery, Halls.For("MartialArtist")!.Kind);
        Assert.Equal(HallKind.Chapel, Halls.For("Paladin")!.Kind);
        Assert.Equal(HallKind.Spire, Halls.For("Sorcerer")!.Kind);
        Assert.Equal(HallKind.Playhouse, Halls.For("Poet")!.Kind);
        Assert.Null(Halls.For("Alchemist"));
        Assert.Null(Halls.For("Stormdruid"));
        foreach (var plan in Halls.Plans) Assert.InRange(plan.Buildings.Count, 3, 5); // a courtyard of three to five
    }

    [Fact]
    public void A_hall_is_founded_once_and_never_on_top_of_another()
    {
        var city = CityEconomy.Start(1);
        var hall = Found(city, HallKind.FightClub);
        Assert.Equal(1, hall.Members);
        Assert.False(city.Apply(CityAction.HallFound(new Hall { Owner = "Joe", Hero = "Joe", Kind = HallKind.FightClub, Name = "Again", X = 900, Z = 900 })));
        Assert.False(city.Apply(CityAction.HallFound(new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Chapel, Name = "Too close", X = 520, Z = 510 })));
        Assert.True(city.Apply(CityAction.HallFound(new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Chapel, Name = "Mira's Chapel", X = 600, Z = 500 })));
        Assert.Contains(city.News, n => n.Contains("founded Mira's Chapel"));
    }

    [Fact]
    public void A_hall_keeps_its_own_ground_with_fighters_of_its_own_kind()
    {
        var city = CityEconomy.Start(1);
        var monastery = Found(city, HallKind.Monastery);
        Assert.Equal(1, HallDefence.Fighters(monastery)); // its first disciple stands ready
        monastery.Members = 4;
        Assert.Equal(2, HallDefence.Fighters(monastery)); // one for every two
        monastery.Members = 12;
        Assert.Equal(HallDefence.MostFighters, HallDefence.Fighters(monastery));
        // Each kind fights its own way, as something the bestiary knows; a spire's apprentices cast from a way off.
        foreach (var kind in Enum.GetValues<HallKind>().Where(k => k != HallKind.Colony))
            Assert.NotNull(Bestiary.All.FirstOrDefault(b => b.Id == HallDefence.Fighter(kind).Kind));
        Assert.True(Bestiary.Get(HallDefence.Fighter(HallKind.Spire).Kind).Reach > 6);
        Assert.Equal("Disciple", HallDefence.Fighter(HallKind.Monastery).Title);
        Assert.NotEqual(HallDefence.Fighter(HallKind.Monastery).Look, HallDefence.Fighter(HallKind.ThievesGuild).Look);
        // A colony has its guards and its settlers instead.
        var colony = Found(city, HallKind.Colony, x: 2000, z: 2000);
        Assert.Equal(0, HallDefence.Fighters(colony));
        // Better taught, harder to beat; and as tough as the hero they fight beside.
        var green = HallDefence.Danger(monastery, 10);
        monastery.Prowess = 8;
        Assert.True(HallDefence.Danger(monastery, 10) > green);
        Assert.True(HallDefence.Danger(monastery, 20) > HallDefence.Danger(monastery, 10));
    }

    [Fact]
    public void Its_founder_and_its_guild_can_take_one_of_its_fighters_along_but_not_its_last()
    {
        var city = CityEconomy.Start(1);
        var spire = Found(city, HallKind.Spire, owner: "Mira");
        spire.Guild.Add("Ana");
        Assert.True(HallDefence.OneOfUs(spire, "mira"));
        Assert.True(HallDefence.OneOfUs(spire, "Ana"));
        Assert.False(HallDefence.OneOfUs(spire, "Joe"));
        Assert.True(HallDefence.MayEscort(spire, "Ana", standing: 2, now: 1000, lastSent: double.NegativeInfinity));
        Assert.False(HallDefence.MayEscort(spire, "Joe", standing: 3, now: 1000, lastSent: double.NegativeInfinity)); // not one of theirs
        Assert.False(HallDefence.MayEscort(spire, "Mira", standing: 1, now: 1000, lastSent: double.NegativeInfinity)); // one has to stay
        Assert.False(HallDefence.MayEscort(spire, "Mira", standing: 3, now: 1000, lastSent: 1000 - HallDefence.EscortRest / 2)); // not again so soon
        Assert.True(HallDefence.MayEscort(spire, "Mira", standing: 3, now: 1000, lastSent: 1000 - HallDefence.EscortRest));
    }

    [Fact]
    public void A_monastery_can_stand_out_past_its_founders_colony_but_not_inside_it()
    {
        var city = CityEconomy.Start(1);
        var colony = Found(city, HallKind.Colony, owner: "Ana", x: 3000, z: 3000);
        Assert.False(city.Apply(CityAction.HallFound(new Hall { Owner = "Ana", Hero = "Ana", Kind = HallKind.Monastery, Name = "In the yard", X = 3010, Z = 3005 })));
        Assert.True(city.Apply(CityAction.HallFound(new Hall { Owner = "Ana", Hero = "Ana", Kind = HallKind.Monastery, Name = "Ana's Monastery", X = colony.X + Halls.Apart + 5, Z = 3000 })));
        Assert.NotNull(city.HallOf("Ana", HallKind.Monastery));
        Assert.NotNull(city.HallOf("Ana", HallKind.Colony)); // both hers, side by side
    }

    [Fact]
    public void Recruits_are_capped_by_the_founders_level()
    {
        var city = CityEconomy.Start(1);
        var hall = Found(city, HallKind.Monastery);
        for (var i = 0; i < 20; i++) city.Apply(CityAction.HallRecruit(hall.Key, 6));
        Assert.Equal(Halls.MostMembers(6), hall.Members);
        Assert.True(city.Apply(CityAction.HallRecruit(hall.Key, 30)));
        Assert.Equal(12, Halls.MostMembers(60));
    }

    [Fact]
    public void Halls_work_while_their_founder_is_away()
    {
        var city = CityEconomy.Start(3);
        var lodge = Found(city, HallKind.HuntingLodge);
        var club = Found(city, HallKind.FightClub, "Mira", 800, 800);
        city.Apply(CityAction.HallRecruit(lodge.Key, 9));
        city.TendHalls(Halls.JobSeconds * 5);
        Assert.True(lodge.Chest.Values.Sum() >= 10);
        Assert.True(lodge.Till > 0 && club.Till > 0);
        Assert.True(club.Prowess > 0);
        var take = lodge.Till;
        Assert.True(city.Apply(CityAction.HallTill(lodge.Key, take)));
        Assert.Equal(0, lodge.Till);
        Assert.False(city.Apply(CityAction.HallTill(lodge.Key, 1)));
        var id = lodge.Chest.Keys.First();
        var had = lodge.Chest[id];
        Assert.True(city.Apply(CityAction.HallTake(lodge.Key, id, 7)));
        Assert.Equal(had - 1, lodge.Chest.GetValueOrDefault(id));
        Assert.Equal(7, lodge.Till);
    }

    [Fact]
    public void A_thieves_guild_too_hot_loses_thieves_and_lying_low_cools_it()
    {
        var city = CityEconomy.Start(5);
        var den = Found(city, HallKind.ThievesGuild);
        for (var i = 0; i < 6; i++) city.Apply(CityAction.HallRecruit(den.Key, 30));
        city.TendHalls(Halls.JobSeconds * 40);
        Assert.True(den.Members < 7, $"the Watch took some of them: {den.Members} {den.Heat} {den.Till}");
        Assert.Contains(city.News, n => n.Contains("thieves"));
        city.Apply(CityAction.HallRecruit(den.Key, 30)); // someone left to lie low
        Assert.True(city.Apply(CityAction.HallLow(den.Key)));
        var (heat, till) = (den.Heat, den.Till);
        city.TendHalls(Halls.JobSeconds * 3);
        Assert.True(den.Heat < heat || heat == 0);
        Assert.Equal(till, den.Till);
    }

    [Fact]
    public void Halls_travel_with_the_city()
    {
        var city = CityEconomy.Start(1);
        var hall = Found(city, HallKind.Spire);
        city.TendHalls(Halls.JobSeconds * 3);
        var back = JsonSerializer.Deserialize<CityEconomy>(JsonSerializer.Serialize(city))!;
        Assert.Equal(hall.Till, back.HallOf("Joe", HallKind.Spire)!.Till);
        Assert.True(back.Apply(CityAction.HallClose(hall.Key)));
        Assert.Empty(back.Halls);
    }

    [Fact]
    public void A_druids_trees_grow_and_keep_their_distance()
    {
        var city = CityEconomy.Start(1);
        Assert.True(city.Apply(CityAction.Plant("Oak", 10, 10)));
        Assert.False(city.Apply(CityAction.Plant("Oak", 11, 10)));
        Assert.True(city.Apply(CityAction.Plant("Oak", 14, 10)));
        var p = city.Grove[0];
        Assert.Equal(0, Groves.Stage(p, p.Day));
        Assert.Equal(1, Groves.Stage(p, p.Day + 1));
        Assert.Equal(2, Groves.Stage(p, p.Day + 3));
        for (var i = 0; i < Groves.MostEach + 5; i++) city.Apply(CityAction.Plant("Oak", 100 + i * 3, 0));
        Assert.Equal(Groves.MostEach, city.Grove.Count(t => t.Owner == "Oak"));
        Assert.True(Groves.MayPlant("Spiritcaller") && !Groves.MayPlant("Wizard"));
    }

    static Hall Another(CityEconomy city, HallKind kind, string owner, double x, double z)
    {
        var n = city.NextHall(owner, kind);
        var hall = new Hall { Owner = owner, Hero = owner, Kind = kind, Name = Halls.HallName(owner, Halls.PlanOf(kind), n), X = x, Z = z, Number = n };
        Assert.True(city.Apply(CityAction.HallFound(hall)));
        return city.Halls[hall.Key];
    }

    [Fact]
    public void A_founder_has_as_many_halls_of_a_kind_as_they_find_room_for()
    {
        var city = CityEconomy.Start(1);
        var plan = Halls.PlanOf(HallKind.Monastery);
        Assert.Equal("Ana's Monastery", Halls.HallName("Ana", plan, 0));
        Assert.Equal("Ana's Second Monastery", Halls.HallName("Ana", plan, 2));
        Assert.Equal("Ana's Third Colony", Halls.HallName("Ana", Halls.PlanOf(HallKind.Colony), 3));
        Assert.Equal(0, city.NextHall("Ana", HallKind.Monastery));

        var first = Found(city, HallKind.Monastery, "Ana");
        Assert.Equal(2, city.NextHall("Ana", HallKind.Monastery));
        Assert.Equal(0, city.NextHall("Ana", HallKind.Spire)); // counted kind by kind
        Assert.Equal(0, city.NextHall("Zed", HallKind.Monastery)); // and founder by founder

        var second = Another(city, HallKind.Monastery, "Ana", 900, 500);
        Assert.Equal(2, second.Number); // the shared world keeps its number, as it does a second colony's
        Assert.Equal("Ana's Second Monastery", second.Name);
        Assert.NotEqual(first.Key, second.Key);
        Assert.Same(second, city.Halls[second.Key]);
        Assert.Equal([first.Key, second.Key], city.HallsOf("Ana", HallKind.Monastery).Select(h => h.Key));
        Assert.Same(first, city.HallOf("Ana", HallKind.Monastery)); // "their monastery" is still their first

        // Each wants its own ground, the same as any two halls.
        Assert.False(city.Apply(CityAction.HallFound(new Hall { Owner = "Ana", Hero = "Ana", Kind = HallKind.Monastery, Name = "Too close", X = 920, Z = 510, Number = 3 })));
        var third = Another(city, HallKind.Monastery, "Ana", 1300, 500);
        Assert.Equal((3, "Ana's Third Monastery"), (third.Number, third.Name));

        // Each is run on its own: its own people, its own till.
        Assert.True(city.Apply(CityAction.HallRecruit(second.Key, 10)));
        Assert.Equal((1, 2, 1), (first.Members, second.Members, third.Members));

        // It's all still there after a save, each under its own key.
        var back = JsonSerializer.Deserialize<CityEconomy>(JsonSerializer.Serialize(city))!;
        Assert.Equal(3, back.HallsOf("Ana", HallKind.Monastery).Count());
        Assert.All(back.Halls, kv => Assert.Equal(kv.Key, kv.Value.Key));

        // Shutting one leaves the others, and the next one founded takes a number nobody has.
        Assert.True(city.Apply(CityAction.HallClose(first.Key)));
        Assert.Equal([second.Key, third.Key], city.HallsOf("Ana", HallKind.Monastery).Select(h => h.Key));
        Assert.Equal(4, city.NextHall("Ana", HallKind.Monastery));
    }

    [Fact]
    public void A_founders_halls_talk_as_one_guild()
    {
        var city = CityEconomy.Start(1);
        var first = Found(city, HallKind.Monastery, "Ana");
        var second = Another(city, HallKind.Monastery, "Ana", 900, 500);
        Assert.True(city.Apply(CityAction.GuildJoin(first.Key, "Bram")));
        Assert.True(city.Apply(CityAction.GuildJoin(second.Key, "Dax")));
        Assert.Same(second, city.GuildOf("Dax")); // on the second one's rolls
        Assert.Same(first, city.GuildSeat("Dax")); // heard under the founder's first
        Assert.Same(first, city.GuildSeat("Ana"));
        Assert.Same(first, city.GuildSeat("Bram"));
        Assert.Null(city.GuildSeat("Zed"));
        Assert.Equal(["Ana", "Bram", "Dax"], city.GuildFolk(first));
    }

    [Fact]
    public void A_founders_halls_are_places_to_post_their_company_on_watch()
    {
        var city = CityEconomy.Start(1);
        var first = Found(city, HallKind.Spire, "Ana");
        var second = Another(city, HallKind.Spire, "Ana", 900, 500);
        Found(city, HallKind.Chapel, "Mira", 1300, 500);
        Assert.Equal([Watch.HallPlace(first), Watch.HallPlace(second)], Watch.HallPlaces(city, "Ana"));
        Assert.Equal(Watch.HallPlaces(city, "Ana"), Watch.Posts(city, "Ana")); // no towns or colonies of hers: only her halls
        Assert.Single(Watch.HallPlaces(city, "Mira"));
        Assert.Empty(Watch.HallPlaces(city, "Zed"));
        Assert.NotEqual(Watch.HallPlace(first), Watch.HallPlace(second));

        var place = Watch.HallPlace(second);
        var company = Enumerable.Range(0, Watch.MostAtHall - 1).Select(i => new Bond { Name = $"B{i}", Posted = place }).ToList();
        Assert.True(Watch.RoomAtHall(company, place));
        company.Add(new Bond { Name = "Last", Posted = place });
        Assert.False(Watch.RoomAtHall(company, place));
        Assert.True(Watch.RoomAtHall(company, Watch.HallPlace(first))); // each hall has its own room

        Assert.True(HallDefence.WatchDanger(10) > HallDefence.WatchDanger(3)); // by their own level
        Assert.True(HallDefence.WatchDanger(6) > HallDefence.Danger(first, 6)); // and a little over the hall's hands
    }

    [Fact]
    public void A_hall_keeps_who_stands_watch_at_it_for_every_game_to_see()
    {
        Assert.Equal("Brin|6", Halls.Watcher("Brin", 6));
        Assert.Equal(("Brin", 6), Halls.WatcherOf("Brin|6")!.Value);
        Assert.Equal("Bad Name|1", Halls.Watcher("Bad|Name", 0)); // the bar is the hall's own, and a level's at least one
        Assert.Null(Halls.WatcherOf("no level"));
        Assert.Null(Halls.WatcherOf("|3"));
        Assert.Null(Halls.WatcherOf($"{new string('x', 41)}|3"));
        Assert.Equal(["A|1", "B|2", "C|3", "D|4"], Halls.WatchFrom(["A|1", "garbled", "B|2", "C|3", "D|4", "E|5"])); // four at most, and nothing garbled
        Assert.Empty(Halls.WatchFrom(null));

        var city = CityEconomy.Start(1);
        var spire = Found(city, HallKind.Spire, "Ana");
        Assert.Empty(spire.Watch);
        Assert.True(city.Apply(CityAction.HallWatch(spire.Key, ["Brin|6", "Wyn|3"])));
        Assert.Equal(["Brin|6", "Wyn|3"], spire.Watch);
        var back = JsonSerializer.Deserialize<CityEconomy>(JsonSerializer.Serialize(city))!;
        Assert.Equal(["Brin|6", "Wyn|3"], back.Halls[spire.Key].Watch); // kept with the hall, founder on or not
        Assert.True(city.Apply(CityAction.HallWatch(spire.Key, [])));
        Assert.Empty(spire.Watch);
        Assert.False(city.Apply(CityAction.HallWatch("Nobody#Spire", ["Brin|6"])));

        // Put back up after the server lost it, its watch comes back with it.
        var own = HallBook.Copy(spire);
        own.Watch = ["Brin|6"];
        Assert.True(city.Apply(CityAction.HallClose(spire.Key)));
        Assert.True(city.Apply(CityAction.HallRestore(own)));
        Assert.Equal(["Brin|6"], city.Halls[own.Key].Watch);
    }

    [Fact]
    public void A_halls_watch_goes_for_another_hero_who_comes_armed_and_nobody_else()
    {
        var city = CityEconomy.Start(1);
        var hall = Found(city, HallKind.Monastery, "Ana");
        const double yard = 17;
        Assert.False(HallDefence.WatchTurnsOn(hall, "Ana", fighting: true, away: 5, yard, roused: false)); // never its founder
        Assert.True(city.Apply(CityAction.GuildJoin(hall.Key, "Dax")));
        Assert.False(HallDefence.WatchTurnsOn(hall, "Dax", fighting: true, away: 5, yard, roused: false)); // nor one of its guild
        Assert.False(HallDefence.WatchTurnsOn(hall, "Bram", fighting: false, away: 5, yard, roused: false)); // nor anyone who walks in peaceably
        Assert.True(HallDefence.WatchTurnsOn(hall, "Bram", fighting: true, away: 5, yard, roused: false)); // one who comes ready for a fight
        Assert.True(HallDefence.WatchTurnsOn(hall, "Bram", fighting: true, away: yard + HallDefence.WatchNotice - 1, yard, roused: false));
        Assert.False(HallDefence.WatchTurnsOn(hall, "Bram", fighting: true, away: yard + HallDefence.WatchNotice + 1, yard, roused: false)); // but not from down the road
        Assert.True(HallDefence.WatchTurnsOn(hall, "Bram", fighting: true, away: yard + HallDefence.WatchNotice + 1, yard, roused: true)); // once they've turned, they follow a way
        Assert.False(HallDefence.WatchTurnsOn(hall, "Bram", fighting: true, away: yard + HallDefence.WatchLetsGo + 1, yard, roused: true)); // and let go, well clear
        Assert.False(HallDefence.WatchTurnsOn(hall, "Bram", fighting: false, away: 5, yard, roused: true)); // or when the fight's put away
    }
}
