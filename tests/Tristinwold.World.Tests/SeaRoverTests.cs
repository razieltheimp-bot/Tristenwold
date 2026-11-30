using System.Text.Json;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;
using Xunit;

namespace Tristinwold.World.Tests;

public class SeaRoverTests
{
    [Fact]
    public void Crews_are_harder_the_further_out_and_the_older_the_hero()
    {
        Assert.True(SeaRover.LevelFor(5, 3000) > SeaRover.LevelFor(5, 800));
        Assert.True(SeaRover.LevelFor(12, 800) > SeaRover.LevelFor(3, 800));
        Assert.Equal(1, SeaRover.LevelFor(1, 0));
        Assert.Equal(60, SeaRover.LevelFor(99, 1e6));
    }

    [Fact]
    public void Every_crew_is_one_great_ship_with_a_captain_and_a_full_crew()
    {
        var kinds = new HashSet<RoverKind>();
        for (var seed = 1UL; seed < 200; seed++)
        {
            var r = SeaRover.Muster(new Rng(seed), 6, 1500, []);
            kinds.Add(r.Kind);
            Assert.InRange(r.Hands, SeaRover.FewestHands, SeaRover.MostHands);
            Assert.False(string.IsNullOrWhiteSpace(r.Captain));
            Assert.StartsWith("the ", r.Ship);
            Assert.NotNull(Bestiary.Get(r.HandKind));
            Assert.NotNull(Bestiary.Get(r.CaptainKind));
            Assert.Equal(r.Kind == RoverKind.Pirates, r.PirateCrewId is not null);
            if (PirateCrew.Get(r.PirateCrewId) is { } crew) Assert.Equal((crew.Ship, crew.Captain), (r.Ship, r.Captain)); // the lanes' own crews
        }
        Assert.Equal(3, kinds.Count);
    }

    [Fact]
    public void A_pirate_crew_already_out_or_beaten_isnt_mustered_again()
    {
        var busy = PirateCrew.Small.Skip(1).Select(c => c.Id).ToList();
        for (var seed = 1UL; seed < 100; seed++)
        {
            var r = SeaRover.Muster(new Rng(seed), 6, 1500, busy);
            if (r.Kind == RoverKind.Pirates) Assert.Equal(PirateCrew.Small[0].Id, r.PirateCrewId);
            var none = SeaRover.Muster(new Rng(seed), 6, 1500, busy, quiet: c => c == PirateCrew.Small[0]);
            Assert.NotEqual(RoverKind.Pirates, none.Kind); // every crew out or licking its wounds: it's bandits or barbarians
        }
    }

    [Fact]
    public void The_captains_chest_is_richer_for_a_harder_crew_and_holds_real_goods()
    {
        var near = new SeaRover("a", RoverKind.Pirates, "x", "the X", "Cap", 6, 2);
        var far = near with { Hands = 12, Level = 20 };
        int Average(SeaRover r) => (int)Enumerable.Range(1, 40).Average(s => r.Chest(new Rng((ulong)s)).Crowns);
        Assert.True(Average(far) > Average(near) * 1.5);
        foreach (var kind in Enum.GetValues<RoverKind>())
        {
            var (crowns, goods) = (far with { Kind = kind }).Chest(new Rng(3));
            Assert.True(crowns > 0 && goods.Count >= 2);
            Assert.All(goods, g => Assert.True(Items.Get(g.Id) is not null && g.N >= 1, g.Id));
        }
    }

    [Fact]
    public void Knocks_hurt_only_at_speed()
    {
        Assert.Equal(0, Knocks.Aground(4));
        Assert.True(Knocks.Aground(13) > Knocks.Aground(8));
        Assert.Equal(0, Knocks.Ram(2));
        Assert.True(Knocks.Ram(12) > 0);
        Assert.Equal(0, Knocks.Landing(6, 10)); // an ordinary landing, C held down
        Assert.True(Knocks.Landing(0, 30) > 0);
        Assert.Equal(0, Knocks.CrashHurt(1, 100)); // never the last of it
        Assert.Equal(25, Knocks.CrashHurt(100, 100));
    }

    [Fact]
    public void Wrecked_at_sea_she_is_towed_home_holed_and_empty()
    {
        var s = new SeaBook();
        s.Launch("the Wren");
        s.Hold[Good.Fish] = 5;
        (s.ShipX, s.ShipZ, s.Hull) = (900, -400, 0);
        s.Wreck(148, 5);
        Assert.Equal((Knocks.Wrecked, 148.0, 5.0, 1, 0), (s.Hull, s.ShipX, s.ShipZ, s.Lost, s.Loaded));
    }

    [Fact]
    public void Planks_patch_either_hull_and_the_skyboats_hull_is_saved()
    {
        var s = new SeaBook();
        s.Launch("the Wren");
        Assert.False(s.Patch(skyboat: false)); // whole already
        s.Hull = 95;
        Assert.True(s.Patch(skyboat: false));
        Assert.Equal(100, s.Hull);
        s.KnockSky(80);
        Assert.Equal(20, s.SkyHull);
        Assert.True(s.Patch(skyboat: true));
        Assert.Equal(20 + SeaBook.PlankMends, s.SkyHull);
        s.CrashLand(skyboat: true);
        Assert.Equal(Knocks.Wrecked, s.SkyHull);
        Assert.Equal(0, SeaBook.MendCost(100));
        Assert.True(SeaBook.MendCost(15) > SeaBook.MendCost(80));
        var back = JsonSerializer.Deserialize<SeaBook>(JsonSerializer.Serialize(s))!;
        Assert.Equal(Knocks.Wrecked, back.SkyHull);
        Assert.Equal(100, JsonSerializer.Deserialize<SeaBook>("{}")!.SkyHull); // an old save's skyboat is whole
    }
}
