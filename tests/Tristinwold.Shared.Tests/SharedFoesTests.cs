using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>The creatures fighting a hero, passed to the heroes near them, and blows on them passed back to the game that moves them.</summary>
public class SharedFoesTests
{
    static readonly ServerOptions Quiet = new() { RewindChance = 0, InterceptChance = 0, VannEnabled = false, KeystoneMeetChance = 0 };

    static IEnumerable<T> To<T>(IReadOnlyList<Outgoing> outs, string player) where T : Message =>
        outs.Where(o => o.To is null ? !string.Equals(o.Except, player, StringComparison.OrdinalIgnoreCase) : string.Equals(o.To, player, StringComparison.OrdinalIgnoreCase))
            .Select(o => o.Message).OfType<T>();

    static Hello Hi(string who, bool knows = true) => new(who, "", Wire.ProtocolVersion, [who], Knows: knows ? [Wire.ChatFeature, Wire.FoesFeature] : [Wire.ChatFeature]);

    static Moved At(float x, float z, params Foe[] foes) => new("Wizard", null, "hero", x, 0, z, 0, 0, null, 0, Foes: foes.Length == 0 ? null : foes);

    static Foe Wolf(string id, float x = 5, float z = 5) => new(id, "wolf", "wolf", "Wolf", 1, x, 0, z, 0, 2, 30, 40, "Attack", 3);

    [Fact]
    public void A_heros_foes_go_to_the_heroes_near_them_and_nobody_else()
    {
        var core = new ServerCore(CampaignState.SavedMan(), Quiet, seed: 1);
        Assert.Contains(Wire.FoesFeature, To<Welcome>(core.Connect(Hi("Blain")), "Blain").Single().Flags);
        core.Connect(Hi("Chadan"));
        core.Connect(Hi("Faraway"));
        core.Connect(Hi("Old", knows: false));
        core.Handle("Chadan", At(30, 0));
        core.Handle("Faraway", At(5000, 0));
        core.Handle("Old", At(10, 10));

        var seen = core.Handle("Blain", At(0, 0, Wolf("7"), Wolf("8", 6, 6)));
        var near = Assert.Single(To<Seen>(seen, "Chadan"));
        Assert.Equal(2, near.Where.Foes!.Count);
        Assert.Equal(("7", "wolf", 30.0, "Attack"), near.Where.Foes[0] is var f ? (f.Id, f.Kind, f.Health, f.Clip) : default);
        Assert.Null(Assert.Single(To<Seen>(seen, "Faraway")).Where.Foes); // too far to see the fight: only where the hero is
        Assert.Null(Assert.Single(To<Seen>(seen, "Old")).Where.Foes); // a game that can't draw them
        Assert.Empty(To<Seen>(seen, "Blain"));

        // No fight: everyone is told where the hero is, as before.
        var quiet = core.Handle("Blain", At(1, 0));
        Assert.Null(Assert.Single(To<Seen>(quiet, "Chadan")).Where.Foes);

        // Someone joining is told where heroes are, not a fight that's moved on.
        core.Handle("Blain", At(0, 0, Wolf("7")));
        Assert.All(To<Seen>(core.Connect(Hi("Ona")), "Ona"), s => Assert.Null(s.Where.Foes));
    }

    [Fact]
    public void Foes_are_cut_to_size_and_an_older_games_are_dropped()
    {
        var core = new ServerCore(CampaignState.SavedMan(), Quiet, seed: 1);
        core.Connect(Hi("Blain"));
        core.Connect(Hi("Chadan"));
        core.Connect(Hi("Old", knows: false));
        core.Handle("Chadan", At(10, 0));

        var many = Enumerable.Range(0, 40).Select(i => Wolf(i.ToString())).ToArray();
        Assert.Equal(ServerCore.MostFoes, Assert.Single(To<Seen>(core.Handle("Blain", At(0, 0, many)), "Chadan")).Where.Foes!.Count);

        var odd = Wolf("9") with { Name = new string('n', 500), Size = float.NaN, Health = double.PositiveInfinity, MaxHealth = -4, Key = new string('k', 900) };
        var tidy = Assert.Single(Assert.Single(To<Seen>(core.Handle("Blain", At(0, 0, odd, Wolf("10") with { X = float.NaN })), "Chadan")).Where.Foes!);
        Assert.True(tidy.Name.Length <= 60 && tidy.Size == 1 && tidy.Health == 0 && tidy.MaxHealth == 1 && tidy.Key!.Length <= 120);

        // A game that never said it knows them can't put them on the wire.
        Assert.Null(Assert.Single(To<Seen>(core.Handle("Old", At(0, 0, Wolf("1"))), "Chadan")).Where.Foes);
    }

    [Fact]
    public void A_blow_on_another_heros_foe_goes_to_the_game_that_moves_it()
    {
        var core = new ServerCore(CampaignState.SavedMan(), Quiet, seed: 1);
        core.Connect(Hi("Blain"));
        core.Connect(Hi("Chadan"));
        core.Connect(Hi("Old", knows: false));

        var blow = core.Handle("Chadan", new StrikeFoe("blain", "7", 25, Deviant.DamageKind.Fire, Gameplay.AttackKind.Spell, true));
        var struck = Assert.Single(To<FoeStruck>(blow, "Blain"));
        Assert.Equal(("Chadan", "7", 25.0, Deviant.DamageKind.Fire, true), (struck.From, struck.Id, struck.Damage, struck.Kind, struck.Crit));
        Assert.Empty(To<FoeStruck>(blow, "Chadan"));

        Assert.Equal(ServerCore.MostBlow, Assert.Single(To<FoeStruck>(core.Handle("Chadan", new StrikeFoe("Blain", "7", 1e30, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false)), "Blain")).Damage);
        Assert.Empty(core.Handle("Chadan", new StrikeFoe("Blain", "7", double.NaN, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false)));
        Assert.Empty(core.Handle("Chadan", new StrikeFoe("Blain", "7", -3, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false)));
        Assert.Empty(core.Handle("Chadan", new StrikeFoe("Chadan", "7", 5, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false))); // their own
        Assert.Empty(core.Handle("Chadan", new StrikeFoe("Nobody", "7", 5, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false)));
        Assert.Empty(core.Handle("Chadan", new StrikeFoe("Old", "7", 5, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false))); // a game that has no such foes
        Assert.Empty(core.Handle("Old", new StrikeFoe("Blain", "7", 5, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false)));
        Assert.Empty(core.Handle("Chadan", new StrikeFoe("Blain", new string('9', 99), 5, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false)));
    }

    [Fact]
    public void The_words_cross_the_wire_and_an_older_game_reads_past_them()
    {
        var moved = (Moved)Wire.Decode(Wire.Encode(At(1, 2, Wolf("7") with { Key = "herd_1_2#0", Dead = true })));
        Assert.Equal(("7", "herd_1_2#0", true), moved.Foes!.Single() is var f ? (f.Id, f.Key, f.Dead) : default);
        Assert.IsType<StrikeFoe>(Wire.Decode(Wire.Encode(new StrikeFoe("Blain", "7", 5, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false))));
        Assert.IsType<FoeStruck>(Wire.Decode(Wire.Encode(new FoeStruck("Chadan", "7", 5, Deviant.DamageKind.Physical, Gameplay.AttackKind.Weapon, false))));
        // A word with something in it this game has never heard of still reads (as an older game reads one with foes in it).
        var odd = Wire.Encode(new Seen("Blain", At(1, 2))).Replace("\"Look\":", "\"SomethingNew\":[{\"A\":1}],\"Look\":");
        Assert.Equal("Blain", ((Seen)Wire.Decode(odd)).Player);
    }
}
