using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>The wild's creatures shared: one wolf of a pack, the same in every game, its wounds and its death everyone's.</summary>
public class SharedCreaturesTests
{
    static readonly ServerOptions Quiet = new() { RewindChance = 0, InterceptChance = 0, VannEnabled = false, KeystoneMeetChance = 0 };

    static IEnumerable<T> To<T>(IReadOnlyList<Outgoing> outs, string player) where T : Message =>
        outs.Where(o => o.To is null ? !string.Equals(o.Except, player, StringComparison.OrdinalIgnoreCase) : string.Equals(o.To, player, StringComparison.OrdinalIgnoreCase))
            .Select(o => o.Message).OfType<T>();

    static Hello Hi(string who, bool knows = true) => new(who, "", Wire.ProtocolVersion, [who], Knows: knows ? [Wire.ChatFeature, Wire.CreaturesFeature] : [Wire.ChatFeature]);

    const string Wolf = "herd_12_-4#2";

    [Fact]
    public void Two_heroes_blows_add_up_on_one_wolf_and_it_dies_once_for_everyone()
    {
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
        var core = new ServerCore(CampaignState.SavedMan(), Quiet, seed: 1, clock: () => now);
        Assert.Contains(Wire.CreaturesFeature, To<Welcome>(core.Connect(Hi("Mira")), "Mira").Single().Flags);
        core.Connect(Hi("Dax"));
        core.Connect(Hi("Bram", knows: false));

        var first = core.Handle("Mira", new StrikeCreature(Wolf, 0.6));
        Assert.Equal(0.4, Assert.Single(To<CreatureHurt>(first, "Dax")).Health, 6);
        Assert.Empty(To<CreatureHurt>(first, "Mira"));
        Assert.Empty(To<CreatureHurt>(first, "Bram"));

        var last = core.Handle("Dax", new StrikeCreature(Wolf, 0.5));
        foreach (var who in new[] { "Mira", "Dax" })
            Assert.Equal((0.0, "Dax"), Assert.Single(To<CreatureHurt>(last, who)) is var h ? (h.Health, h.Killer) : default);
        Assert.Empty(core.Handle("Mira", new StrikeCreature(Wolf, 0.5))); // dead once

        // A game joining now is told it's dead, so its pack comes back without it.
        var late = Assert.Single(To<Creatures>(core.Connect(Hi("Ona")), "Ona"));
        Assert.Contains(late.Hurt, c => c.Key == Wolf && c.Health == 0);
        Assert.Empty(To<Creatures>(core.Connect(Hi("Old", knows: false)), "Old"));

        // Ten minutes on, the pack's moved back in: it's forgotten, whole again.
        now += ServerCore.CreatureMemory;
        Assert.DoesNotContain(To<Creatures>(core.Connect(Hi("Ona")), "Ona").Single().Hurt, c => c.Key == Wolf);
        Assert.Equal(0.9, Assert.Single(To<CreatureHurt>(core.Handle("Mira", new StrikeCreature(Wolf, 0.1)), "Dax")).Health, 6);
    }

    [Fact]
    public void Nonsense_and_older_games_change_nothing()
    {
        var core = new ServerCore(CampaignState.SavedMan(), Quiet, seed: 1);
        core.Connect(Hi("Mira"));
        core.Connect(Hi("Bram", knows: false));
        Assert.Empty(core.Handle("Bram", new StrikeCreature(Wolf, 0.5)));
        Assert.Empty(core.Handle("Mira", new StrikeCreature(Wolf, double.NaN)));
        Assert.Empty(core.Handle("Mira", new StrikeCreature(Wolf, 0)));
        Assert.Empty(core.Handle("Mira", new StrikeCreature(new string('x', 500), 0.5)));
        Assert.Empty(core.Handle("Mira", new StrikeCreature("", 0.5)));
        Assert.Empty(To<Creatures>(core.Connect(Hi("Ona")), "Ona").Single().Hurt);
    }
}
