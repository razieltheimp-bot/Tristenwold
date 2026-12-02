using Tristinwold.Deviant;
using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>The deviants every game on the server shares: one health, worn down by everyone, one death, and one body to a deviant.</summary>
public class SharedDeviantsTests
{
    static readonly ServerOptions Quiet = new() { RewindChance = 0, InterceptChance = 0, VannEnabled = false, KeystoneMeetChance = 0 };

    static IEnumerable<T> To<T>(IReadOnlyList<Outgoing> outs, string player) where T : Message =>
        outs.Where(o => o.To is null ? !string.Equals(o.Except, player, StringComparison.OrdinalIgnoreCase) : string.Equals(o.To, player, StringComparison.OrdinalIgnoreCase))
            .Select(o => o.Message).OfType<T>();

    static Hello Hi(string who, bool knows = true) => new(who, "", Wire.ProtocolVersion, [who], Knows: knows ? [Wire.ChatFeature, Wire.DeviantsFeature] : [Wire.ChatFeature]);

    /// <summary>A server with Mira and Dax on it (games that know the shared deviants) and Bram (one that doesn't), and a wolf that beat Mira carrying 40 of her crowns.</summary>
    static (ServerCore Core, Tristinwold.Deviant.Deviant Wolf) World()
    {
        var core = new ServerCore(CampaignState.SavedMan(), Quiet, seed: 1);
        Assert.Contains(Wire.DeviantsFeature, To<Welcome>(core.Connect(Hi("Mira")), "Mira").Single().Flags);
        core.Connect(Hi("Dax"));
        core.Connect(Hi("Bram", knows: false));
        core.Handle("Mira", new ReportBattle(new BattleReport("The Warrens", BattleResult.Defeat, [new EnemyReport(0, "wolf", "Wolf", 300, false, false)], ["Mira"], 10,
            KillerSlot: 0, Dropped: new Hoard { Crowns = 40 })));
        return (core, core.World.Living.Single());
    }

    [Fact]
    public void Two_heroes_wear_down_one_wolf_and_it_falls_once_to_the_last_blow_whose_hoard_it_is()
    {
        var (core, wolf) = World();

        var first = core.Handle("Mira", new StrikeDeviant(wolf.Id, 0.4));
        Assert.Equal(0.6, Assert.Single(To<DeviantHurt>(first, "Dax")).Health, 6);
        Assert.Empty(To<DeviantHurt>(first, "Mira")); // she knows what she did
        Assert.Empty(To<DeviantHurt>(first, "Bram")); // an older game isn't sent what it can't read

        var second = core.Handle("Dax", new StrikeDeviant(wolf.Id, 0.3));
        Assert.Equal(0.3, Assert.Single(To<DeviantHurt>(second, "Mira")).Health, 6);
        Assert.Equal(0.3, DeviantWorld.FromJson(core.World.ToJson()).Find(wolf.Id)!.Health, 6); // a game joining now has it as hurt as it is

        var last = core.Handle("Dax", new StrikeDeviant(wolf.Id, 0.5));
        foreach (var who in new[] { "Mira", "Dax" })
        {
            var down = Assert.Single(To<DeviantHurt>(last, who));
            Assert.Equal((0.0, "Dax"), (down.Health, down.Killer));
        }
        Assert.False(wolf.Alive);
        var hoard = Assert.Single(To<HoardRecovered>(last, "Dax"));
        Assert.Equal(40, hoard.Crowns);
        Assert.Empty(To<HoardRecovered>(last, "Mira"));
        Assert.False(DeviantWorld.FromJson(To<DeviantSnapshot>(last, "Bram").Single().WorldJson).Find(wolf.Id)!.Alive); // everyone's roster has it dead
        Assert.Contains(To<DeviantEvents>(last, "Mira").Single().Events, e => e.Kind == WorldEventKind.Slain && e.Text.Contains("Dax"));

        // Dead once: more blows, or the fight's report coming in after, change nothing and hand out nothing more.
        Assert.Empty(core.Handle("Mira", new StrikeDeviant(wolf.Id, 0.5)));
        var report = core.Handle("Mira", new ReportBattle(new BattleReport("The Warrens", BattleResult.Victory,
            [new EnemyReport(0, "wolf", "Wolf", 300, true, false, wolf.Id, KilledBy: "Mira")], ["Mira"], 10)));
        Assert.Empty(To<HoardRecovered>(report, "Mira"));
        Assert.Equal(1, wolf.Losses);
    }

    [Fact]
    public void An_older_game_and_nonsense_blows_change_nothing()
    {
        var (core, wolf) = World();
        Assert.Empty(core.Handle("Bram", new StrikeDeviant(wolf.Id, 0.9)));
        Assert.Empty(core.Handle("Mira", new StrikeDeviant(wolf.Id, double.PositiveInfinity)));
        Assert.Empty(core.Handle("Mira", new StrikeDeviant(wolf.Id, -0.5)));
        Assert.Empty(core.Handle("Mira", new StrikeDeviant(Guid.NewGuid(), 0.5)));
        Assert.Equal(1, wolf.Health);
        Assert.Empty(core.Handle("Mira", new DeviantRoams(wolf.Id, double.NaN, 0, 1)));
        Assert.Null(wolf.Roam);
    }

    [Fact]
    public void A_wolf_sent_roaming_walks_by_the_servers_clock_and_is_never_dropped_into_a_fight_as_well()
    {
        var (core, wolf) = World();
        core.State.CitySeconds = 500;
        var roams = core.Handle("Mira", new DeviantRoams(wolf.Id, -150, -120, 77));
        Assert.Equal(new RoamPath(-150, -120, 77, 500), DeviantWorld.FromJson(To<DeviantSnapshot>(roams, "Dax").Single().WorldJson).Find(wolf.Id)!.Roam);
        for (var i = 0; i < 60; i++)
            Assert.Empty(To<DeviantAppears>(core.Handle("Dax", new EncounterStarted("The Warrens", [new FormationSlot(0, "wolf", "Wolf")])), "Dax"));
    }

    [Fact]
    public void A_wolf_in_one_heros_fight_isnt_in_anyone_elses_till_it_is_over()
    {
        var (core, wolf) = World();
        DeviantAppears? Meets(string who) => To<DeviantAppears>(core.Handle(who, new EncounterStarted("The Warrens", [new FormationSlot(0, "wolf", "Wolf")])), who).SingleOrDefault();

        DeviantAppears? met = null;
        for (var i = 0; i < 60 && met is null; i++) met = Meets("Mira");
        Assert.Equal(wolf.Id, Assert.Single(met!.Spawns).DeviantId);
        for (var i = 0; i < 60; i++) Assert.Null(Meets("Dax")); // it's in Mira's fight: Dax doesn't get a second one

        // Mira's fight is over (she ran): it's free to be anyone's again.
        core.Handle("Mira", new ReportBattle(new BattleReport("The Warrens", BattleResult.PartyEscaped, [new EnemyReport(0, "wolf", "Wolf", 300, false, false, wolf.Id)], ["Mira"], 10)));
        DeviantAppears? dax = null;
        for (var i = 0; i < 60 && dax is null; i++) dax = Meets("Dax");
        Assert.NotNull(dax);
    }
}
