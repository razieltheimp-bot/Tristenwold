using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>Shrines, faiths and guilds on the server: a shrine it won't take is refused with the reason, a lost one is put back for its founder, and nobody's taken in before level 5.</summary>
public class ShrineServerTests
{
    static ServerCore Server() => new(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 7);
    static Hello Hi(string player) => new(player, "", Wire.ProtocolVersion, [player]);
    static IEnumerable<Notice> Told(IReadOnlyList<Outgoing> sent, string player) => sent.Where(o => o.To == player).Select(o => o.Message).OfType<Notice>();
    static CityTrade Raise(string who, string faith, double x) => new(CityAction.FaithFound(who, who, faith, "", false, x, 0));

    [Fact]
    public void The_server_says_it_keeps_shrines()
    {
        var welcome = Server().Connect(Hi("Mira")).Select(o => o.Message).OfType<Welcome>().Single();
        Assert.Contains(Wire.FaithKeepFeature, welcome.Flags);
    }

    [Fact]
    public void A_shrine_the_server_wont_take_is_refused_with_the_reason()
    {
        var core = Server();
        foreach (var p in new[] { "Mira", "Ada" }) core.Connect(Hi(p));
        Assert.Empty(Told(core.Handle("Mira", Raise("Mira", "the Tide", 1000)), "Mira"));
        Assert.Single(core.City.Shrines);

        var said = Assert.Single(Told(core.Handle("Ada", Raise("Ada", "the Other", 1010)), "Ada")); // on top of Mira's
        Assert.Contains("couldn't be raised", said.Text, StringComparison.Ordinal);
        Assert.Contains("Too near", said.Text, StringComparison.Ordinal);
        Assert.Single(core.City.Shrines);
        Assert.Contains("isn't yours", Assert.Single(Told(core.Handle("Ada", Raise("Mira", "the Tide", 5000)), "Ada")).Text, StringComparison.Ordinal); // nor in someone else's name
    }

    [Fact]
    public void A_lost_shrine_goes_back_up_only_for_its_own_founder()
    {
        var core = Server();
        foreach (var p in new[] { "Mira", "Ada" }) core.Connect(Hi(p));
        var lost = new Shrine { Owner = "Mira", Hero = "Mira", Faith = "the Tide", X = 1000, Z = 0, Flock = 37, Offerings = 9000 };
        Assert.NotEmpty(Told(core.Handle("Ada", new CityTrade(CityAction.FaithRestore(lost))), "Ada"));
        Assert.Empty(core.City.Shrines);
        Assert.Empty(Told(core.Handle("Mira", new CityTrade(CityAction.FaithRestore(lost))), "Mira"));
        var back = Assert.Single(core.City.Shrines);
        Assert.Equal(("the Tide", 37, 0), (back.Faith, back.Flock, back.Offerings)); // its flock, not what lay on its altar
        Assert.True(core.City.Follows("Mira", back));
    }

    [Fact]
    public void Nobody_below_level_five_is_taken_into_a_faith_or_a_guild()
    {
        var core = Server();
        foreach (var p in new[] { "Mira", "Ada", "Bram" }) core.Connect(Hi(p));
        core.Handle("Mira", Raise("Mira", "the Tide", 1000));
        var shrine = core.City.Shrines.Single();
        var hall = new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Monastery, Name = "Mira's Monastery", X = 3000, Z = 3000 };
        core.Handle("Mira", new CityTrade(CityAction.HallFound(hall)));

        core.Handle("Ada", new Presence("The Wilds", ["Ada"], Level: Faiths.JoinLevel - 1));
        Assert.Contains("beginner", Assert.Single(Told(core.Handle("Ada", new CityTrade(CityAction.FaithJoin(shrine.Id, "Ada"))), "Ada")).Text, StringComparison.Ordinal);
        Assert.Contains("beginner", Assert.Single(Told(core.Handle("Ada", new CityTrade(CityAction.GuildJoin(hall.Key, "Ada"))), "Ada")).Text, StringComparison.Ordinal);
        Assert.False(core.City.Faithful.ContainsKey("Ada"));
        Assert.Empty(core.City.Halls[hall.Key].Guild);

        core.Handle("Ada", new Presence("The Wilds", ["Ada"], Level: Faiths.JoinLevel));
        core.Handle("Ada", new CityTrade(CityAction.FaithJoin(shrine.Id, "Ada")));
        core.Handle("Ada", new CityTrade(CityAction.GuildJoin(hall.Key, "Ada")));
        Assert.True(core.City.Follows("Ada", shrine));
        Assert.Contains("Ada", core.City.Halls[hall.Key].Guild);

        // A game that never said its level is taken at its word (older games don't say).
        core.Handle("Bram", new CityTrade(CityAction.FaithJoin(shrine.Id, "Bram")));
        Assert.True(core.City.Follows("Bram", shrine));
    }
}
