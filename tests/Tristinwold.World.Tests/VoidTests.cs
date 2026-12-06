using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>The dark between the worlds: the four that can be seen from home, and the rest, which never end.</summary>
public class VoidTests
{
    [Fact]
    public void Four_worlds_hang_near_home_one_of_each_kind()
    {
        Assert.Equal(4, TheVoid.Neighbours.Count);
        Assert.Equal(Enum.GetValues<StarWorldKind>().Order(), TheVoid.Neighbours.Select(n => n.Kind).Order());
        foreach (var n in TheVoid.Neighbours)
        {
            Assert.True(n.DistanceTo(0, 0, 0) > TheVoid.HomeRadius + n.Radius + 500, $"{n.Name} is clear of home");
            Assert.True(Math.Abs(n.X) + n.Radius < TheVoid.Sector / 2 && Math.Abs(n.Y) + n.Radius < TheVoid.Sector / 2 && Math.Abs(n.Z) + n.Radius < TheVoid.Sector / 2, $"{n.Name} is in the middle cube");
            Assert.Same(n, TheVoid.Find(n.Id));
        }
        foreach (var a in TheVoid.Neighbours)
            foreach (var b in TheVoid.Neighbours.Where(b => b != a))
                Assert.True(a.DistanceTo(b.X, b.Y, b.Z) > a.Radius + b.Radius + 400);
        Assert.Null(TheVoid.In(0, 0, 0));
    }

    [Fact]
    public void It_goes_on_for_ever_and_is_the_same_for_everyone()
    {
        foreach (var (x, y, z) in new[] { (40_000.0, -12_000.0, 9_000.0), (-3e6, 2e6, 5e6), (8e8, -8e8, 1e7) })
        {
            var there = TheVoid.Near(x, y, z, 14_000).ToList();
            Assert.True(there.Count >= 5, $"{there.Count} worlds near ({x}, {y}, {z})");
            Assert.Equal(there.Select(w => (w.Id, w.Name, w.X, w.Kind)), TheVoid.Near(x, y, z, 14_000).Select(w => (w.Id, w.Name, w.X, w.Kind)));
            foreach (var w in there)
            {
                Assert.Equal(w, TheVoid.Find(w.Id));
                Assert.True(w.Level >= TheVoid.BaseLevel);
            }
        }
    }

    [Fact]
    public void Every_kind_of_world_is_out_there_and_no_two_touch()
    {
        var worlds = new List<StarWorld>();
        for (var i = -5; i <= 5; i++)
            for (var j = -5; j <= 5; j++)
                for (var k = -5; k <= 5; k++)
                    if (TheVoid.In(i, j, k) is { } w) worlds.Add(w);
        Assert.InRange(worlds.Count, 500, 950); // a world to about half of it
        foreach (var kind in Enum.GetValues<StarWorldKind>()) Assert.True(worlds.Count(w => w.Kind == kind) > 40, $"{kind}: {worlds.Count(w => w.Kind == kind)}");
        Assert.True(worlds.Select(w => w.Name).Distinct().Count() > worlds.Count * 0.8, "names mostly their own");
        foreach (var w in worlds)
        {
            var parts = w.Id.Split(':').Skip(1).Select(long.Parse).ToArray();
            Assert.True(Math.Abs(w.X - parts[0] * TheVoid.Sector) + w.Radius < TheVoid.Sector / 2 - 300, $"{w.Id} keeps inside its own cube");
            Assert.True(w.DistanceTo(0, 0, 0) > TheVoid.Sector / 2);
        }
    }

    [Fact]
    public void Further_out_is_harder_and_more_of_it_is_already_somebody_s()
    {
        Assert.True(TheVoid.LevelAt(0, 90_000, 0) > TheVoid.LevelAt(3000, 0, 0) + 30);
        double Held(double far)
        {
            var c = (long)(far / TheVoid.Sector);
            var there = new List<StarWorld>();
            for (var i = c - 4; i <= c + 4; i++)
                for (var j = -4; j <= 4; j++)
                    for (var k = -4; k <= 4; k++)
                        if (TheVoid.In(i, j, k) is { } w) there.Add(w);
            return there.Count(w => w.Kind is StarWorldKind.Colonised or StarWorldKind.Imperial) / (double)there.Count;
        }
        Assert.True(Held(400_000) > Held(26_000) + 0.1, $"{Held(26_000):0.00} near, {Held(400_000):0.00} far");
    }

    [Fact]
    public void A_colony_s_strongbox_fills_by_the_day_and_holds_a_month()
    {
        var c = new StarColony { Kind = StarWorldKind.Inhabited, Founded = 10, Collected = 10 };
        Assert.Equal(0, TheVoid.Takings(c, 10));
        Assert.Equal(TheVoid.Income(StarWorldKind.Inhabited) * 7, TheVoid.Takings(c, 17));
        Assert.Equal(TheVoid.Income(StarWorldKind.Inhabited) * TheVoid.MostDays, TheVoid.Takings(c, 500));
        Assert.True(TheVoid.Income(StarWorldKind.Imperial) > TheVoid.Income(StarWorldKind.Colonised) && TheVoid.Income(StarWorldKind.Colonised) > TheVoid.Income(StarWorldKind.Barren));
        Assert.Equal(0, TheVoid.ColonyCost(StarWorldKind.Imperial)); // not for sale
        var book = new VoidBook();
        Assert.Equal(0, TheVoid.OrbitalTakings(book, 50));
        (book.Orbital, book.OrbitalCounted) = (true, 45);
        Assert.Equal(TheVoid.OrbitalIncome * 5, TheVoid.OrbitalTakings(book, 50));
    }

    [Fact]
    public void Caches_are_the_same_for_everyone_and_hold_things_from_the_dark()
    {
        var w = TheVoid.Neighbours[0];
        for (var n = 0; n < 3; n++)
        {
            var (crowns, items) = TheVoid.Cache(w, n);
            Assert.Equal((crowns, items.Length), (TheVoid.Cache(w, n).Crowns, TheVoid.Cache(w, n).Items.Length));
            Assert.True(crowns >= 600 && items.Length > 0);
            Assert.All(items, i => Assert.NotNull(Tristinwold.Gameplay.Items.Get(i.Id)));
        }
        foreach (var kind in Enum.GetValues<StarWorldKind>())
            Assert.All(TheVoid.Dwellers(kind), id => Assert.NotNull(Tristinwold.Gameplay.Bestiary.Get(id)));
        Assert.NotNull(Tristinwold.Gameplay.Bestiary.Get(TheVoid.Legate));
    }
}
