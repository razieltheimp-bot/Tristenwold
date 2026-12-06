using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>Deep water out past home, the trenches under it, and the Elderwild past the Sunken Gate.</summary>
public class DeepSeaTests
{
    static readonly WorldGen World = WorldGen.Default;

    [Fact]
    public void Home_waters_are_shallow_and_the_open_ocean_is_deep()
    {
        Assert.Equal(0, DeepSea.Deep(0, 0));
        Assert.Equal(0, DeepSea.Deep(560, 150)); // the cove
        Assert.Equal(0, DeepSea.Deep(1500, 0)); // just outside it
        var deep = Enumerable.Range(0, 40).Select(i => (X: 3200.0 + i * 50, Z: 400.0 + i * 37)).Where(p => Northwood.Island(p.X, p.Z) == 0).ToList();
        Assert.Contains(deep, p => DeepSea.Deep(p.X, p.Z) >= 0.99);
        var (x, z) = deep.First(p => DeepSea.Deep(p.X, p.Z) >= 0.99);
        Assert.True(World.Height(x, z) < -80, $"{World.Height(x, z)}");
        Assert.True(World.Height(1500, 0) > -30);
    }

    [Fact]
    public void Islands_keep_their_shallows()
    {
        // Somewhere out there is an island: the water round it isn't deep.
        for (var x = 2600.0; x < 5200; x += 60)
            for (var z = -1500.0; z < 1500; z += 60)
                if (Northwood.Island(x, z) > 0.5) { Assert.True(DeepSea.Deep(x, z) < DeepSea.DiveAt); return; }
        Assert.Fail("no island found");
    }

    [Fact]
    public void A_trench_is_the_same_wherever_in_its_square_you_dive()
    {
        Assert.Equal(DeepSea.TrenchSeed(3100, 100), DeepSea.TrenchSeed(3400, 700));
        Assert.NotEqual(DeepSea.TrenchSeed(3100, 100), DeepSea.TrenchSeed(4700, 100));
        Assert.Equal(DeepSea.TrenchName(77), DeepSea.TrenchName(77));
        Assert.True(DeepSea.Level(3400, 0) >= 22);
    }

    [Fact]
    public void The_Elderwild_lies_past_a_strait_and_goes_on_for_ever()
    {
        var mid = Elderwild.Shore - Elderwild.StraitWide / 2;
        Assert.True(Northwood.Sea(0, mid) > 0.99);
        Assert.True(World.Height(0, mid) < -60); // and it's deep
        Assert.True(World.Height(Elderwild.GateX, Elderwild.GateZ) > WorldGen.WaterLevel + 1, $"{World.Height(Elderwild.GateX, Elderwild.GateZ)}");
        Assert.True(World.Height(Elderwild.GateX, Elderwild.GateZ) < 6); // a beach
        Assert.Equal(Biome.Jungle, World.BiomeAt(300, Elderwild.Shore + 2000));
        Assert.Equal(Biome.Jungle, World.BiomeAt(-90_000, Elderwild.Shore + 150_000));
        Assert.True(Elderwild.Inside(40_000, Elderwild.Shore + 60_000));
        Assert.False(Elderwild.Inside(0, 12_000));
        Assert.NotEqual(Biome.Jungle, World.BiomeAt(0, 12_000));
    }

    [Fact]
    public void It_starts_hard_and_gets_harder()
    {
        Assert.InRange(WorldGen.LevelAt(Elderwild.GateX, Elderwild.GateZ), 30, 30.01);
        Assert.True(WorldGen.LevelAt(0, Elderwild.GateZ + 4000) >= 40);
    }

    [Fact]
    public void Only_great_beasts_live_there()
    {
        var kinds = new HashSet<string>();
        for (var cx = -20L; cx < 20; cx++)
            for (var cz = 162L; cz < 200; cz++)
                if (Wildlife.In(World, cx, cz) is { } h && Elderwild.Inside(h.X, h.Z) && !Wildlife.Aquatic(h.KindId)) kinds.Add(h.KindId); // (its lagoons have their serpents)
        Assert.True(kinds.Count >= 8, string.Join(", ", kinds));
        Assert.All(kinds, k => Assert.True(Elderwild.Great(k), k));
        Assert.Contains("tyrant", kinds);
        Assert.Contains("longneck", kinds);
        Assert.All(kinds, k => Assert.NotEqual("goblin", Bestiary.Get(k).Id));
        Assert.All(Elderwild.Saurians.Concat(Elderwild.Grown.Keys), k => Assert.Equal(k, Bestiary.Get(k).Id));
    }

    [Fact]
    public void Not_a_hearth_in_it_until_someone_comes_through_and_then_they_come()
    {
        var was = Elderwild.Days;
        try
        {
            Elderwild.Days = -1;
            var world = new WorldGen();
            Assert.Empty(world.SettlementsNear(0, Elderwild.Shore + 3000, 3000));
            Elderwild.Days = 0;
            var first = world.SettlementsNear(0, Elderwild.Shore + 3000, 3000).ToList();
            Assert.Empty(first); // the day it's found there's still nobody: they start coming the day after
            Elderwild.Days = Elderwild.SettlingDays;
            var later = world.SettlementsNear(0, Elderwild.Shore + 3000, 3000).ToList();
            Assert.True(later.Count > first.Count && later.Count >= 10, $"{first.Count} then {later.Count}");
            Assert.DoesNotContain(later, s => s.IsCity || s.Kind is SettlementKind.Farmstead or SettlementKind.Inn or SettlementKind.Mine);
            Assert.Contains(later, s => s.Kind == SettlementKind.AshbornCamp);
            Assert.All(later, s => Assert.True(s.DistanceTo(Elderwild.GateX, Elderwild.GateZ) > 150));
            Assert.Empty(world.CitiesNear(0, Elderwild.Shore + 6000, 8000));
        }
        finally { Elderwild.Days = was; }
    }

    [Fact]
    public void Trench_chests_are_the_same_for_everyone()
    {
        Assert.Equal(DeepSea.Chest(5, 1).Crowns, DeepSea.Chest(5, 1).Crowns);
        Assert.All(Enumerable.Range(0, 6), i => Assert.All(DeepSea.Chest(9, i).Items, it => Assert.NotNull(Items.Get(it.Id))));
    }
}
