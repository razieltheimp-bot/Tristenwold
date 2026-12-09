namespace Tristinwold.World.Tests;

/// <summary>Voyages are sailed over the world's own sea: the way by water from one place to another, round whatever's in it.</summary>
public class SeaLanesTests
{
    /// <summary>Open sea everywhere but a long wall of land down the middle, with a gap far to the south.</summary>
    static bool Walled(double x, double z) => !(Math.Abs(x) < 150 && z < 2000);

    static double Dist((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    [Fact]
    public void Over_open_water_the_way_is_straight()
    {
        var lanes = new SeaLanes((_, _) => true);
        var (way, reached) = lanes.Plan((-900, 40), (1300, 700));
        Assert.True(reached);
        Assert.Equal((-900d, 40d), way[0]);
        Assert.Equal((1300d, 700d), way[^1]);
        Assert.True(SeaLanes.Length(way) < Dist(way[0], way[^1]) * 1.05, $"{SeaLanes.Length(way):0} m by {way.Count} turns against {Dist(way[0], way[^1]):0} m straight");
        Assert.True(way.Count <= 5, $"{way.Count} turns over open water");
    }

    [Fact]
    public void She_goes_round_the_land_and_never_over_it()
    {
        var lanes = new SeaLanes(Walled);
        var (way, reached) = lanes.Plan((-1500, 0), (1500, 0));
        Assert.True(reached);
        Assert.True(SeaLanes.Length(way) > 4000, $"round the end of the wall: {SeaLanes.Length(way):0} m");
        // Every stretch of it is over water, all the way along.
        for (var i = 1; i < way.Count; i++)
            for (var t = 0.0; t <= 1; t += 0.02)
                Assert.True(Walled(way[i - 1].X + (way[i].X - way[i - 1].X) * t, way[i - 1].Z + (way[i].Z - way[i - 1].Z) * t), $"stretch {i} crosses the land");
    }

    [Fact]
    public void A_place_no_water_reaches_is_come_as_near_to_as_she_can()
    {
        // A lake shut in by land on every side, and the sea outside it.
        static bool Sea(double x, double z) => Math.Sqrt(x * x + z * z) < 300 || Math.Sqrt(x * x + z * z) > 900;
        var lanes = new SeaLanes(Sea);
        var (way, reached) = lanes.Plan((3000, 0), (0, 0));
        Assert.False(reached);
        var end = way[^1];
        Assert.True(Sea(end.X, end.Z) && Dist(end, (0, 0)) is > 880 and < 1100, $"she fetches up off the shore nearest it: {end.X:0}, {end.Z:0}");
    }

    [Fact]
    public void A_ship_lies_in_the_open_water_nearest_a_place()
    {
        var lanes = new SeaLanes((x, _) => x > 1000);
        var (x, z) = lanes.Berth(400, 250);
        Assert.True(x is > 1000 and < 1200 && Math.Abs(z - 250) < 80, $"{x:0}, {z:0}");
        Assert.Equal((5000d, 5000d), new SeaLanes((_, _) => false).Berth(5000, 5000)); // no water anywhere: where the charts say
    }

    [Fact]
    public void Where_she_is_along_a_way_and_which_turn_is_next()
    {
        List<(double X, double Z)> way = [(0, 0), (0, 100), (100, 100)];
        Assert.Equal(200, SeaLanes.Length(way), 6);
        var (x, z, heading, next) = SeaLanes.Along(way, 50);
        Assert.Equal((0d, 50d, 1), (x, z, next));
        Assert.Equal(0, heading, 6); // north on the compass is +Z
        (x, z, heading, next) = SeaLanes.Along(way, 150);
        Assert.Equal((50d, 100d, 2), (x, z, next));
        Assert.Equal(Math.PI / 2, heading, 6);
        (x, z, _, next) = SeaLanes.Along(way, 999);
        Assert.Equal((100d, 100d, 3), (x, z, next));
    }

    /// <summary>
    /// On the world itself: out of Tristinwold's cove by the pilot's way, and from the sea off its mouth to the water
    /// off every port on the charts, by water all the way.
    /// </summary>
    [Fact]
    public void Every_port_on_the_charts_is_reached_by_water_from_the_coves_mouth()
    {
        var world = WorldGen.Default;
        bool Deep(double x, double z) => world.Height(x, z) < WorldGen.WaterLevel - 4 && !Brasswake.Blocks(x, z);
        var lanes = new SeaLanes(Deep);
        foreach (var p in SeaLanes.Pilotage.Skip(2)) // past the pier heads
            Assert.True(world.Height(p.X, p.Z) < WorldGen.WaterLevel - 1, $"the pilot's way is over water at {p.X:0}, {p.Z:0} ({world.Height(p.X, p.Z):0.0})");
        Assert.True(lanes.OpenAt(SeaLanes.Gate.X, SeaLanes.Gate.Z), "open sea off the cove's mouth");
        foreach (var (id, site) in SeaLanes.Sites)
        {
            var berth = lanes.Berth(site.X, site.Z);
            Assert.True(Deep(berth.X, berth.Z), $"{id}: deep water to lie in at {berth.X:0}, {berth.Z:0}");
            Assert.True(Dist(berth, site) < 1900, $"{id}: within sight of where the charts have it ({Dist(berth, site):0} m off)");
            var (way, reached) = lanes.Plan(SeaLanes.Gate, berth);
            Assert.True(reached, $"{id}: a way by water from the cove's mouth");
            for (var i = 2; i < way.Count - 1; i++)
                Assert.True(lanes.Clear(way[i - 1], way[i]), $"{id}: stretch {i} of her way is clear water");
            Assert.True(SeaLanes.Length(way) is > 300 and < 30000, $"{id}: {SeaLanes.Length(way):0} m");
        }
        for (var leagues = 1; leagues <= 5; leagues++)
        {
            var (hx, hz) = SeaLanes.HuntingGround(leagues);
            var ground = lanes.Berth(hx, hz);
            Assert.True(lanes.Plan(SeaLanes.Gate, ground).Reached, $"a hunting ground {leagues} days out, reached by water");
        }
    }
}
