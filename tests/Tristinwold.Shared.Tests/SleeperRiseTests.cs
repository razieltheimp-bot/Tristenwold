using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.Shared.Tests;

/// <summary>
/// A hero cut down where they slept doesn't lie there till their player comes back: ten minutes on, they stand up whole,
/// everyone sees it, and the player still hears who went for them when they wake.
/// </summary>
public class SleeperRiseTests
{
    DateTime _now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

    static readonly ServerOptions Quiet = new() { RewindChance = 0, InterceptChance = 0, VannEnabled = false, KeystoneMeetChance = 0 };

    ServerCore Server() => new(CampaignState.SavedMan(), Quiet, seed: 1, clock: () => _now);

    static Hello Hi(string player) => new(player, "", Wire.ProtocolVersion, [$"{player}-A"]);

    static IEnumerable<T> To<T>(IReadOnlyList<Outgoing> outs, string player) where T : Message =>
        outs.Where(o => o.To is null ? !string.Equals(o.Except, player, StringComparison.OrdinalIgnoreCase) : o.To == player)
            .Select(o => o.Message).OfType<T>();

    ServerCore WithJoeAsleep()
    {
        var server = Server();
        server.Connect(Hi("Joe"));
        server.Connect(Hi("Mira"));
        server.Handle("Joe", new Moved("Knight", null, "Sir Joe", 10, 0, -3, 0, 0, null, 0));
        server.Handle("Joe", new SleepSpot(10, 0, -3, 0, 500, 100, false));
        server.Disconnect("Joe");
        return server;
    }

    [Fact]
    public void A_sleeper_cut_down_stands_up_whole_ten_minutes_after_falling_and_everyone_sees_it()
    {
        var server = WithJoeAsleep();
        server.Handle("Mira", new StrikeHero("Joe", 1000, DamageKind.Physical, AttackKind.Weapon, true));
        Assert.True(Assert.Single(server.SleepersMessage().All).Fallen);

        // Not yet: he lies there a while, and the server says nothing about him.
        _now = _now.AddMinutes(9);
        Assert.Empty(To<Sleepers>(server.Tick(), "Mira"));
        Assert.True(Assert.Single(server.SleepersMessage().All).Fallen);

        // Ten minutes on he's up, at full health, and everyone hears the sleepers as they now stand.
        _now = _now.AddMinutes(1);
        var risen = Assert.Single(Assert.Single(To<Sleepers>(server.Tick(), "Mira")).All);
        Assert.False(risen.Fallen);
        Assert.Equal(1.0, risen.Health, 3);
        Assert.Equal(server.SleepersMessage().All.Single(), risen);
        Assert.Empty(To<Sleepers>(server.Tick(), "Mira")); // once is enough

        // He can be gone for again, as any sleeper.
        var hit = server.Handle("Mira", new StrikeHero("Joe", 30, DamageKind.Physical, AttackKind.Weapon, false));
        Assert.Equal(0.7, Assert.Single(Assert.Single(To<Sleepers>(hit, "Mira")).All).Health, 3);
    }

    [Fact]
    public void A_sleeper_who_got_up_still_hears_who_cut_them_down_when_their_player_returns()
    {
        var server = WithJoeAsleep();
        server.Handle("Mira", new StrikeHero("Joe", 1000, DamageKind.Physical, AttackKind.Weapon, true));
        _now = _now.AddMinutes(11);
        server.Tick();
        Assert.False(Assert.Single(server.SleepersMessage().All).Fallen);

        var news = Assert.Single(To<WhileAway>(server.Connect(Hi("Joe")), "Joe"));
        Assert.Equal(["Mira"], news.Attackers);
        Assert.Equal(("Mira", 50), (news.Killer, news.Taken));
    }

    [Fact]
    public void A_sleeper_only_struck_and_still_standing_is_left_as_they_are()
    {
        var server = WithJoeAsleep();
        server.Handle("Mira", new StrikeHero("Joe", 40, DamageKind.Physical, AttackKind.Weapon, false));
        _now = _now.AddMinutes(20);
        Assert.Empty(To<Sleepers>(server.Tick(), "Mira"));
        Assert.False(Assert.Single(server.SleepersMessage().All).Fallen);
    }
}
