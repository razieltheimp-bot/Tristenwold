using System.Collections.Concurrent;
using Tristinwold.Deviant;

namespace Tristinwold.World;

/// <summary>
/// Robbers on the open road. Every few minutes of travel along the roads, out of sight of any town, a band comes out
/// of the trees ahead of the hero or behind them: three to six, with someone at their head. In the cold north and up
/// in the crags it's barbarians, painted and hungry; everywhere else, bandits. The further out from Tristinwold, and
/// the more of a name the hero has, the more of them and the harder they are. A band met, beaten or run from, the
/// road's quiet for a while.
/// </summary>
public static class Brigands
{
    /// <summary>How long on the road before the first band, and between bands (each a little more or less, by chance).</summary>
    public const double FirstAfter = 120, Every = 210, Spread = 90;
    /// <summary>After a band shows itself, none for at least this long, however far the hero goes.</summary>
    public const double Cooldown = 180;
    /// <summary>Only on or near a road, and only well clear of a town's edge (or Tristinwold's walls).</summary>
    public const double RoadWithin = 50, TownClear = 140, CityClear = 320;
    /// <summary>How far ahead or behind they come out, and how far off the road (from the trees beside it).</summary>
    public const float Ahead = 42, Aside = 13;
    public const int Fewest = 3, Most = 6;
    /// <summary>How far past the place's own level a band will follow a hero who's outgrown it.</summary>
    public const double KeepUp = 4;

    /// <summary>Barbarians, not bandits: the frozen north and the crags.</summary>
    public static bool Barbarian(Biome b) => b is Biome.Tundra or Biome.Snowfield or Biome.Crags;

    /// <summary>What its chief and its rank and file are.</summary>
    public static (string Chief, string Man) Kinds(bool barbarian) => barbarian ? ("raider_chief", "raider") : ("bandit_chief", "bandit");

    /// <summary>What level a band is: the place's, or near the hero's if they've outgrown it (but not so far past the place that the road home turns deadly).</summary>
    public static double Level(int heroLevel, double x, double z)
    {
        var area = WorldGen.LevelAt(x, z);
        return Math.Max(area, Math.Min(heroLevel, area + KeepUp));
    }

    /// <summary>How hard they hit, on <see cref="WorldGen.Danger"/>'s scale.</summary>
    public static double Danger(int heroLevel, double x, double z) => Northwood.DangerFor(Level(heroLevel, x, z));

    /// <summary>How many: three at home, more with the level and further out, never more than six.</summary>
    public static int Size(double level, double x, double z, Rng rng)
    {
        var far = Math.Sqrt(x * x + z * z) > WorldGen.HomeCountry * 2.5 ? 1 : 0;
        return Math.Clamp(Fewest + (int)((level - 1) / 5) + far + rng.Next(2), Fewest, Most);
    }

    /// <summary>The next wait on the road, by chance.</summary>
    public static double Wait(Rng rng, bool first = false) => (first ? FirstAfter : Every) + (rng.NextDouble() * 2 - 1) * Spread;

    /// <summary>Whether a band could be out here: on or by a road, and nowhere near a town (or the Northwood, which keeps its own).</summary>
    public static bool Roadside(WorldGen world, double x, double z)
    {
        if (Math.Sqrt(x * x + z * z) < CityClear || Northwood.Inside(x, z)) return false;
        if (world.Highways.Near(x, z) > RoadWithin) return false;
        return !InTown(world, x, z);
    }

    /// <summary>In or right by a town, hamlet or anywhere people live (not a bandit camp or a lair).</summary>
    public static bool InTown(WorldGen world, double x, double z) =>
        Math.Sqrt(x * x + z * z) < CityClear || world.SettlementsNear(x, z, 500).Any(s => !s.Hostile && s.Kind != SettlementKind.BanditCamp && s.DistanceTo(x, z) < s.Radius + TownClear);
}

/// <summary>A pirate crew ashore: their camp on the sand, their ship lying off it, and how many of them.</summary>
public sealed record Cove(string Id, string Name, double X, double Z, double ShipX, double ShipZ, double SeaX, double SeaZ, int Crew)
{
    /// <summary>The yaw that faces out to sea from the camp.</summary>
    public double Seaward => Math.Atan2(SeaX, SeaZ);
    public double DistanceTo(double x, double z) => Math.Sqrt((X - x) * (X - x) + (Z - z) * (Z - z));
}

/// <summary>
/// Pirates come ashore. A few crews at a time have their ship anchored off some beach along the coast and are camped on
/// the sand: tents, a fire, what they've taken stacked in crates and barrels, and the captain's chest. Clear the camp
/// and the chest is yours. They don't stay: every few days they up anchor and make camp somewhere else, the same for
/// everyone in the world (it follows from the world's seed and the day). A camp found goes on the map.
/// </summary>
public static class Coves
{
    public const int Count = 4, DaysEach = 3;
    /// <summary>How far from Tristinwold they'll put in: never within sight of its harbour.</summary>
    public const double Nearest = 900, Furthest = 3600;
    /// <summary>How far apart two crews camp.</summary>
    public const double Apart = 500;
    public const int FewestCrew = 4, MostCrew = 6;
    /// <summary>How close a hero comes before the camp's there to be seen.</summary>
    public const double SeenWithin = 160;

    static readonly ConcurrentDictionary<(ulong Seed, int Period), IReadOnlyList<Cove>> Known = new();

    /// <summary>Which stretch of days it is: camps move when it changes.</summary>
    public static int Period(int day) => Math.Max(0, day) / DaysEach;

    /// <summary>The camps ashore on this day.</summary>
    public static IReadOnlyList<Cove> Camps(WorldGen world, int day) => Known.GetOrAdd((world.Seed, Period(day)), k => Find(world, k.Period));

    public static Cove? Near(WorldGen world, int day, double x, double z, double within) =>
        Camps(world, day).Where(c => c.DistanceTo(x, z) <= within).OrderBy(c => c.DistanceTo(x, z)).FirstOrDefault();

    static IReadOnlyList<Cove> Find(WorldGen world, int period)
    {
        var camps = new List<Cove>();
        for (var slot = 0; slot < Count; slot++)
        {
            var rng = new Rng(world.Seed ^ (ulong)WorldGen.StableHash($"cove:{period}:{slot}"));
            for (var tries = 0; tries < 40; tries++)
            {
                if (Try(world, rng, period, slot) is not { } c) continue;
                if (camps.Any(o => o.DistanceTo(c.X, c.Z) < Apart)) continue;
                camps.Add(c);
                break;
            }
        }
        return camps;
    }

    static readonly (double X, double Z)[] Ways = [.. Enumerable.Range(0, 12).Select(i => (Math.Cos(i * Math.Tau / 12), Math.Sin(i * Math.Tau / 12)))];

    /// <summary>A beach near a spot picked at random: walk out each way until dry land gives onto deep water.</summary>
    static Cove? Try(WorldGen world, Rng rng, int period, int slot)
    {
        var a = rng.NextDouble() * Math.Tau;
        var r = Nearest + rng.NextDouble() * (Furthest - Nearest);
        var (x0, z0) = (Math.Cos(a) * r, Math.Sin(a) * r);
        var first = rng.Next(Ways.Length);
        for (var w = 0; w < Ways.Length; w++)
        {
            var (dx, dz) = Ways[(first + w) % Ways.Length];
            double? landX = null, landZ = null;
            for (var step = 0; step <= 16; step++)
            {
                var (x, z) = (x0 + dx * step * 20, z0 + dz * step * 20);
                var h = world.Height(x, z);
                if (h > WorldGen.WaterLevel + 0.6) { (landX, landZ) = (x, z); continue; }
                if (landX is null || h > WorldGen.WaterLevel - 1.2) continue;
                // Land gives onto water here: the camp a little inland from the waterline, the ship well out.
                var (bx, bz) = (landX.Value, landZ.Value);
                var (cx, cz) = (bx - dx * 9, bz - dz * 9);
                var (sx, sz) = (bx + dx * 46, bz + dz * 46);
                if (Fits(world, cx, cz, sx, sz)) return new Cove($"cove:{period}:{slot}", Name(rng), cx, cz, sx, sz, dx, dz, FewestCrew + rng.Next(MostCrew - FewestCrew + 1));
                break;
            }
        }
        return null;
    }

    /// <summary>Low, dry sand for the camp, not a cliff top; deep water for the ship; nobody living nearby; clear of Tristinwold and the Northwood.</summary>
    static bool Fits(WorldGen world, double cx, double cz, double sx, double sz)
    {
        if (Math.Sqrt(cx * cx + cz * cz) < Nearest * 0.8 || Northwood.Inside(cx, cz)) return false;
        var h = world.Height(cx, cz);
        if (h < WorldGen.WaterLevel + 0.4 || h > WorldGen.WaterLevel + 9) return false;
        // Room for the tents: the ground round about not much higher, nor under water.
        foreach (var (dx, dz) in Ways.Where((_, i) => i % 3 == 0))
        {
            var around = world.Height(cx + dx * 8, cz + dz * 8);
            if (around < WorldGen.WaterLevel + 0.2 || Math.Abs(around - h) > 4) return false;
        }
        if (world.Height(sx, sz) > WorldGen.WaterLevel - 2.5) return false;
        return !world.SettlementsNear(cx, cz, 400).Any(s => s.DistanceTo(cx, cz) < s.Radius + 150);
    }

    static readonly string[] Firsts = ["Smuggler's", "Black", "Gallows", "Wrecker's", "Rum", "Cutlass", "Dead Man's", "Brine"];
    static readonly string[] Lasts = ["Cove", "Strand", "Landing", "Sands", "Beach", "Inlet"];

    static string Name(Rng rng) => $"{rng.Pick(Firsts)} {rng.Pick(Lasts)}";

    /// <summary>
    /// The captain's chest: crowns and plunder by the level of the coast it's on. Always crowns and something taken
    /// off a merchantman; often drink; now and then something precious.
    /// </summary>
    public static (int Crowns, List<(string Id, int N)> Goods) Chest(double level, Rng rng)
    {
        var crowns = (int)Math.Round((60 + 30 * level) * (0.8 + rng.NextDouble() * 0.4));
        var goods = new List<(string, int)> { (rng.Pick(Plunder), 2 + rng.Next(3)) };
        if (rng.Chance(0.7)) goods.Add(("spiced_wine", 1 + rng.Next(3)));
        if (rng.Chance(0.3 + 0.03 * level)) goods.Add((rng.Pick(Precious), 1 + (int)(level / 6)));
        return (crowns, goods);
    }

    static readonly string[] Plunder = ["silver_ingot", "pearl", "healing_draught", "ancient_coin"];
    static readonly string[] Precious = ["gold_ring", "sapphire", "gold_ingot", "pearl"];
}
