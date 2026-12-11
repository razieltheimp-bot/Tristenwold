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
    public void A_crew_of_the_company_raises_a_colony_s_takings_from_the_day_they_arrive()
    {
        var income = TheVoid.Income(StarWorldKind.Barren);
        var c = new StarColony { Kind = StarWorldKind.Barren, Founded = 10, Collected = 10 };
        // Ten days with nobody there, then two of the company go out to it: what was earned stays as it was.
        TheVoid.Crewed(c, 20, 2);
        Assert.Equal((2, income * 10), (c.Crew, TheVoid.Takings(c, 20)));
        // Ten more days, each worth a day and three tenths now.
        Assert.Equal(income * 10 + (int)Math.Round(income * 10 * (1 + 2 * TheVoid.CrewShare)), TheVoid.Takings(c, 30));
        // No more of them than it has work for, and the strongbox still has a top to it.
        TheVoid.Crewed(c, 30, 99);
        Assert.Equal(TheVoid.MostColonyCrew, c.Crew);
        Assert.Equal((int)Math.Round(income * TheVoid.MostDays * (1 + TheVoid.MostColonyCrew * TheVoid.CrewShare)), TheVoid.Takings(c, 5000));
        TheVoid.Emptied(c, 40);
        Assert.Equal(0, TheVoid.Takings(c, 40));
        // The ring the same way, with room for more of them.
        var book = new VoidBook { Orbital = true, OrbitalCounted = 0 };
        TheVoid.OrbitalCrewed(book, 4, TheVoid.MostOrbitalCrew);
        Assert.Equal(TheVoid.OrbitalIncome * 4, TheVoid.OrbitalTakings(book, 4));
        Assert.Equal(TheVoid.OrbitalIncome * 4 + (int)Math.Round(TheVoid.OrbitalIncome * 2 * (1 + TheVoid.MostOrbitalCrew * TheVoid.CrewShare)), TheVoid.OrbitalTakings(book, 6));
        Assert.True(TheVoid.IsCrewPost(TheVoid.OrbitalPost) && TheVoid.IsCrewPost(TheVoid.ColonyPost("w1")) && !TheVoid.IsCrewPost("hall:x") && !TheVoid.IsCrewPost(null));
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

    [Fact]
    public void A_reavers_hulk_drifts_near_home_and_there_s_no_end_of_them_further_out()
    {
        var near = TheVoid.NearHulk;
        Assert.True(near.DistanceTo(0, 0, 0) > TheVoid.HomeRadius + 1000);
        Assert.All(TheVoid.Neighbours, n => Assert.True(n.DistanceTo(near.X, near.Y, near.Z) > n.Radius + 900, $"clear of {n.Name}"));
        Assert.Contains(near, TheVoid.HulksNear(0, TheVoid.HomeRadius + 160, 0, 16_000));
        Assert.Equal(3, near.Reavers);
        Assert.Null(TheVoid.HulkIn(0, 0, 0));
        foreach (var (x, y, z) in new[] { (40_000.0, -12_000.0, 9_000.0), (-3e6, 2e6, 5e6) })
        {
            var there = TheVoid.HulksNear(x, y, z, 16_000).ToList();
            Assert.NotEmpty(there);
            Assert.Equal(there.Select(h => (h.Id, h.Name, h.X, h.Level)), TheVoid.HulksNear(x, y, z, 16_000).Select(h => (h.Id, h.Name, h.X, h.Level)));
            Assert.Equal(there.Count, there.Select(h => h.Id).Distinct().Count());
            foreach (var h in there)
            {
                Assert.InRange(h.Reavers, 3, 8);
                Assert.Equal(TheVoid.LevelAt(h.X, h.Y, h.Z), h.Level);
                // Never on top of a world.
                Assert.All(TheVoid.Near(h.X, h.Y, h.Z, 3000), w => Assert.True(w.DistanceTo(h.X, h.Y, h.Z) > w.Radius + 500, $"{h.Name} is clear of {w.Name}"));
            }
        }
        // Further out they put out more fighters, up to eight.
        Assert.True(new Hulk("h", "h", 0, 0, 0, TheVoid.BaseLevel + 10).Reavers > near.Reavers);
        Assert.Equal(8, new Hulk("h", "h", 0, 0, 0, TheVoid.BaseLevel + 500).Reavers);
    }

    [Fact]
    public void A_sloop_is_her_own_fighter_and_bigger_ships_carry_theirs()
    {
        Assert.Equal(0, Reaving.FightersFor(ShipSize.Small));
        Assert.Equal(2, Reaving.FightersFor(ShipSize.Medium));
        Assert.Equal(4, Reaving.FightersFor(ShipSize.Large));
        Assert.False(Reaving.WalksAbout(ShipSize.Small));
        Assert.True(Reaving.WalksAbout(ShipSize.Medium) && Reaving.WalksAbout(ShipSize.Large));
        // A hero fit to be out there has the better of a reaver, craft for craft; and a sloop's chasers hit harder than a fighter's guns.
        var level = TheVoid.BaseLevel;
        Assert.True(Reaving.FighterShot(level) > Reaving.ReaverShot(level));
        Assert.True(Reaving.ChaserShot(level) > Reaving.FighterShot(level));
        Assert.True(Reaving.ReaverHull(level + 30) > Reaving.ReaverHull(level));
    }

    [Fact]
    public void A_beaten_hulk_pays_a_prize_and_more_for_a_bigger_nest()
    {
        var near = TheVoid.NearHulk;
        var (crowns, items) = Reaving.Prize(near, 12);
        Assert.True(crowns >= near.Reavers * 500);
        Assert.Contains(items, i => i.Id == "star_metal" && i.N >= 1);
        Assert.Equal((crowns, items.Length), (Reaving.Prize(near, 12).Crowns, Reaving.Prize(near, 12).Items.Length));
        var far = new Hulk("far", "far", 0, 0, 0, TheVoid.BaseLevel + 25);
        Assert.True(Reaving.Prize(far, 12).Crowns > crowns + 2000);
        Assert.True(Reaving.Xp(far) > Reaving.Xp(near));
        Assert.True(Reaving.Back > 0 && Reaving.HullFloor > 0 && Reaving.LeftAstern > Reaving.HailWithin);
    }
}
