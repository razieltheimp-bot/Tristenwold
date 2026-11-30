using Tristinwold.Deviant;

namespace Tristinwold.World.Tests;

/// <summary>Robbers on the roads, and pirates camped on the beaches.</summary>
public class BrigandTests
{
    static readonly WorldGen W = WorldGen.Default;

    [Fact]
    public void Bands_are_met_on_the_roads_out_of_town_and_never_in_one()
    {
        Assert.False(Brigands.Roadside(W, 0, 0)); // Tristinwold's own streets
        var road = W.Highways.Roads.First(r => r.To == "city:greywater");
        var town = W.Find("city:greywater")!;
        Assert.False(Brigands.Roadside(W, town.X, town.Z));
        // Somewhere along the road between, out in the country, a band could come out of the trees.
        var open = Enumerable.Range(1, 40).Select(i => road.At(road.Length * i / 41)).Where(p => Brigands.Roadside(W, p.X, p.Z)).ToList();
        Assert.NotEmpty(open);
        // Far off any road: nobody waits for travellers who never come.
        var (rx, rz) = open[0];
        Assert.False(Enumerable.Range(0, 8).Select(i => (rx + Math.Cos(i) * 400, rz + Math.Sin(i) * 400)).All(p => Brigands.Roadside(W, p.Item1, p.Item2)));
    }

    [Fact]
    public void Bands_grow_with_the_hero_and_the_distance_and_stay_three_to_six()
    {
        var rng = new Rng(7);
        for (var i = 0; i < 200; i++)
        {
            var n = Brigands.Size(1 + i % 30, i * 37 % 5000, i * 91 % 5000, rng);
            Assert.InRange(n, Brigands.Fewest, Brigands.Most);
        }
        var home = Enumerable.Range(0, 50).Average(_ => Brigands.Size(Brigands.Level(1, 600, 0), 600, 0, rng));
        var far = Enumerable.Range(0, 50).Average(_ => Brigands.Size(Brigands.Level(25, 4000, 0), 4000, 0, rng));
        Assert.True(far > home + 1, $"{home} near home, {far} far out");
        // A strong hero brings out stronger bands, but not far past the country's own.
        Assert.True(Brigands.Danger(20, 600, 0) > Brigands.Danger(1, 600, 0));
        Assert.Equal(1 + Brigands.KeepUp, Brigands.Level(40, 600, 0));
        Assert.Equal(WorldGen.LevelAt(4000, 0), Brigands.Level(1, 4000, 0));
    }

    [Fact]
    public void In_the_cold_and_the_crags_they_are_barbarians()
    {
        Assert.Equal(("raider_chief", "raider"), Brigands.Kinds(Brigands.Barbarian(Biome.Snowfield)));
        Assert.True(Brigands.Barbarian(Biome.Tundra) && Brigands.Barbarian(Biome.Crags));
        Assert.Equal(("bandit_chief", "bandit"), Brigands.Kinds(Brigands.Barbarian(Biome.AutumnForest)));
        Assert.False(Brigands.Barbarian(Biome.Marsh));
    }

    [Fact]
    public void Somewhere_the_roads_run_through_barbarian_country()
    {
        var cold = W.Highways.Roads.SelectMany(r => Enumerable.Range(0, 80).Select(i => r.At(r.Length * i / 80)))
            .Where(p => Brigands.Roadside(W, p.X, p.Z) && Brigands.Barbarian(W.BiomeAt(p.X, p.Z))).ToList();
        Assert.NotEmpty(cold);
    }

    [Fact]
    public void Pirates_camp_on_beaches_with_their_ship_in_deep_water_and_move_every_few_days()
    {
        var camps = Coves.Camps(W, 0);
        Assert.True(camps.Count >= 2, $"{camps.Count} camps");
        foreach (var c in camps)
        {
            var h = W.Height(c.X, c.Z);
            Assert.InRange(h, WorldGen.WaterLevel + 0.4, WorldGen.WaterLevel + 9);
            Assert.True(W.Height(c.ShipX, c.ShipZ) < WorldGen.WaterLevel - 2.5, $"{c.Name}'s ship lies in deep water");
            Assert.InRange(Math.Sqrt(c.X * c.X + c.Z * c.Z), Coves.Nearest * 0.8, Coves.Furthest + 400);
            Assert.InRange(c.Crew, Coves.FewestCrew, Coves.MostCrew);
            Assert.DoesNotContain(W.SettlementsNear(c.X, c.Z, 300), s => s.DistanceTo(c.X, c.Z) < s.Radius + 100);
        }
        // The same for everyone on the same day; somewhere else a few days on.
        Assert.Equal(camps, Coves.Camps(W, Coves.DaysEach - 1));
        var later = Coves.Camps(W, Coves.DaysEach);
        Assert.NotEqual(camps.Select(c => (c.X, c.Z)), later.Select(c => (c.X, c.Z)));
        Assert.Equal(camps[0], Coves.Near(W, 1, camps[0].X + 5, camps[0].Z, 50));
    }

    [Fact]
    public void A_pirate_chest_holds_crowns_and_plunder_by_the_level()
    {
        var rng = new Rng(3);
        var low = Enumerable.Range(0, 30).Select(_ => Coves.Chest(1, rng)).ToList();
        var high = Enumerable.Range(0, 30).Select(_ => Coves.Chest(20, rng)).ToList();
        Assert.All(low.Concat(high), c => Assert.True(c.Crowns > 0 && c.Goods.Count > 0 && c.Goods.All(g => Gameplay.Items.Get(g.Id) is not null && g.N > 0)));
        Assert.True(high.Average(c => c.Crowns) > low.Average(c => c.Crowns) * 3);
    }
}
