using Tristinwold.Gameplay;

namespace Tristinwold.Shared.Tests;

/// <summary>
/// Heroes' chests on the server: only the owner fills or empties theirs (or sets up and shuts their shops); another hero
/// breaking in gets a copy worked out by the server, the chest keeps everything, the owner is told (now, or when they're
/// back), and the same hero gets nothing more from the same owner for an hour.
/// </summary>
public class HeroChestServerTests
{
    DateTime _now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

    ServerCore Server() => new(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 9, clock: () => _now);

    static Hello Hi(string who) => new(who, "", Wire.ProtocolVersion, [who], Knows: [Wire.ChatFeature]);

    static IEnumerable<Message> For(IEnumerable<Outgoing> outgoing, string player) =>
        outgoing.Where(o => o.To is null ? !player.Equals(o.Except, StringComparison.OrdinalIgnoreCase) : o.To.Equals(player, StringComparison.OrdinalIgnoreCase)).Select(o => o.Message);

    [Fact]
    public void The_server_says_it_keeps_chests_and_only_the_owner_fills_or_empties_one()
    {
        var core = Server();
        Assert.Contains(Wire.ChestFeature, For(core.Connect(Hi("Mira")), "Mira").OfType<Welcome>().Single().Flags);
        core.Connect(Hi("Dax"));
        core.Handle("Mira", new CityTrade(HeroChests.Put("Mira", HeroChests.Ship, "pearl", 3)));
        Assert.Equal(3, core.City.ChestOf("Mira", HeroChests.Ship)!["pearl"]);
        // Someone else's hands in it: refused, and nothing moves.
        var refused = core.Handle("Dax", new CityTrade(HeroChests.Take("Mira", HeroChests.Ship, "pearl", 3)));
        Assert.Equal(NoticeKind.Error, Assert.Single(For(refused, "Dax").OfType<Notice>()).Kind);
        core.Handle("Dax", new CityTrade(HeroChests.Set("Mira", HeroChests.Ship, new Dictionary<string, int>())));
        Assert.Equal(3, core.City.ChestOf("Mira", HeroChests.Ship)!["pearl"]);
        // Nor anyone else's shop set up or shut in their name.
        core.Handle("Mira", new CityTrade(CityAction.StoreSet(new PlayerStore { Owner = "Mira", House = new House { Built = Housing.Stages.Count, Furniture = ["chest"], Chest = new() { ["wolf_pelt"] = 2 } } })));
        core.Handle("Dax", new CityTrade(CityAction.StoreShut("Mira")));
        core.Handle("Dax", new CityTrade(CityAction.StoreSet(new PlayerStore { Owner = "Mira" })));
        Assert.Equal(2, core.City.ChestOf("Mira", HeroChests.Home)!["wolf_pelt"]);
        // The owner takes out what's theirs.
        core.Handle("Mira", new CityTrade(HeroChests.Take("Mira", HeroChests.Ship, "pearl", 2)));
        Assert.Equal(1, core.City.ChestOf("Mira", HeroChests.Ship)!["pearl"]);
    }

    [Fact]
    public void Breaking_in_hands_over_a_copy_leaves_the_chest_as_it_was_and_tells_the_owner_once_an_hour()
    {
        var core = Server();
        core.Connect(Hi("Mira"));
        core.Connect(Hi("Dax"));
        var gear = Items.All.First(i => i.Kind == ItemKind.Gear && i.Value > 0);
        core.Handle("Mira", new CityTrade(HeroChests.Put("Mira", HeroChests.Wagon, "pearl", 3)));
        core.Handle("Mira", new CityTrade(HeroChests.Put("Mira", HeroChests.Wagon, gear.Id, 1)));

        var broke = core.Handle("Dax", new CityTrade(HeroChests.Break("Mira", HeroChests.Wagon, "Dax")));
        var haul = Assert.Single(For(broke, "Dax").OfType<HeroSpoils>());
        Assert.Equal(("Mira", HeroChests.Wagon), HeroChests.FromSpoils(haul.From));
        Assert.Equal([new SpoilItem("pearl", 3)], haul.Items);
        Assert.Equal(gear.Value, haul.GearCrowns);
        Assert.Contains("Dax broke into your strongbox", Assert.Single(For(broke, "Mira").OfType<Notice>()).Text, StringComparison.Ordinal);
        Assert.Equal(3, core.City.ChestOf("Mira", HeroChests.Wagon)!["pearl"]); // the owner loses nothing
        Assert.Equal(1, core.City.ChestOf("Mira", HeroChests.Wagon)![gear.Id]);

        // Again within the hour, at any of her chests: nothing.
        core.Handle("Mira", new CityTrade(HeroChests.Put("Mira", HeroChests.Ship, "pearl", 1)));
        _now += TimeSpan.FromMinutes(20);
        var again = core.Handle("Dax", new CityTrade(HeroChests.Break("Mira", HeroChests.Wagon, "Dax")));
        Assert.Empty(For(again, "Dax").OfType<HeroSpoils>());
        Assert.Contains("40 minutes", Assert.Single(For(again, "Dax").OfType<Notice>()).Text, StringComparison.Ordinal);
        Assert.Empty(For(again, "Mira"));
        // Breaking into your own, or in someone else's name: refused.
        Assert.Empty(For(core.Handle("Mira", new CityTrade(HeroChests.Break("Mira", HeroChests.Wagon, "Mira"))), "Mira").OfType<HeroSpoils>());
        Assert.Empty(For(core.Handle("Bram", new CityTrade(HeroChests.Break("Mira", HeroChests.Wagon, "Dax"))), "Dax").OfType<HeroSpoils>());

        // An hour on, it pays again; and with her away, she hears of it when she's back.
        _now += TimeSpan.FromMinutes(41);
        core.Disconnect("Mira");
        // A ship's lockbox is never forced, by anyone, whenever.
        var locked = core.Handle("Dax", new CityTrade(HeroChests.Break("Mira", HeroChests.Ship, "Dax")));
        Assert.Empty(For(locked, "Dax").OfType<HeroSpoils>());
        Assert.Contains("won't be forced", Assert.Single(For(locked, "Dax").OfType<Notice>()).Text, StringComparison.Ordinal);
        var later = core.Handle("Dax", new CityTrade(HeroChests.Break("Mira", HeroChests.Wagon, "Dax")));
        Assert.Single(For(later, "Dax").OfType<HeroSpoils>());
        var back = core.Connect(Hi("Mira"));
        Assert.Contains(For(back, "Mira").OfType<Notice>(), n => n.Text.Contains("Dax broke into your strongbox", StringComparison.Ordinal));
        Assert.DoesNotContain(For(core.Connect(Hi("Mira")), "Mira").OfType<Notice>(), n => n.Text.Contains("broke into", StringComparison.Ordinal)); // told once
    }

    [Fact]
    public void An_empty_chest_is_nothing_worth_the_trouble_and_does_not_count_against_the_hour()
    {
        var core = Server();
        core.Connect(Hi("Mira"));
        core.Connect(Hi("Dax"));
        var empty = core.Handle("Dax", new CityTrade(HeroChests.Break("Mira", "colony", "Dax")));
        Assert.Contains("nothing in it", Assert.Single(For(empty, "Dax").OfType<Notice>()).Text, StringComparison.Ordinal);
        core.Handle("Mira", new CityTrade(HeroChests.Put("Mira", "colony", "bread", 2)));
        Assert.Single(For(core.Handle("Dax", new CityTrade(HeroChests.Break("Mira", "colony", "Dax"))), "Dax").OfType<HeroSpoils>());
    }
}
