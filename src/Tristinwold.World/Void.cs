using Tristinwold.Deviant;

namespace Tristinwold.World;

/// <summary>What a world out in the dark is, when a ship first comes to it.</summary>
public enum StarWorldKind
{
    /// <summary>Dust and rock and nothing else: anyone's for the taking.</summary>
    Barren,
    /// <summary>People of its own live there, and beasts.</summary>
    Inhabited,
    /// <summary>Somebody else's spacefarers got there first and have a port on it.</summary>
    Colonised,
    /// <summary>An empire's seat: a legate, legions, tariffs.</summary>
    Imperial,
}

/// <summary>One world in the dark: where it hangs, how big it is, and what's on it.</summary>
public sealed record StarWorld(string Id, string Name, double X, double Y, double Z, double Radius, StarWorldKind Kind, int Seed, int Level, string Ground, string Sky, string Sea)
{
    public double DistanceTo(double x, double y, double z) => Math.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y) + (Z - z) * (Z - z));

    /// <summary>What it is, in a few words (for the label that hangs by it).</summary>
    public string What => Kind switch
    {
        StarWorldKind.Barren => "a barren waste",
        StarWorldKind.Inhabited => "inhabited",
        StarWorldKind.Colonised => "colonised",
        _ => "an imperial seat",
    };
}

/// <summary>A colony a hero has planted on another world.</summary>
public sealed class StarColony
{
    public string World { get; set; } = "";
    public string Name { get; set; } = "";
    public StarWorldKind Kind { get; set; }
    public int Founded { get; set; }
    /// <summary>The day its takings were last brought away.</summary>
    public int Collected { get; set; }
    /// <summary>How many of the founder's company crew it now, and what was in the strongbox the last time that number changed.</summary>
    public int Crew { get; set; }
    public int Banked { get; set; }
}

/// <summary>A hero's own dealings with the dark between the worlds.</summary>
public sealed class VoidBook
{
    public int Flights { get; set; }
    /// <summary>Where the ship left the sky, to come down again at.</summary>
    public double UpX { get; set; }
    public double UpZ { get; set; }
    /// <summary>Where she is in the dark (the home world's at the middle of it).</summary>
    public double X { get; set; }
    public double Y { get; set; } = TheVoid.HomeRadius + 160;
    public double Z { get; set; }
    /// <summary>The worlds this hero has set foot on.</summary>
    public List<string> Landed { get; set; } = [];
    /// <summary>The caches they've emptied (world:number).</summary>
    public List<string> Opened { get; set; } = [];
    /// <summary>Tariffs paid, gifts given and charters bought, by world: what the people there have agreed to.</summary>
    public List<string> Welcome { get; set; } = [];
    /// <summary>Imperial seats this hero has thrown down.</summary>
    public List<string> Seats { get; set; } = [];
    public Dictionary<string, StarColony> Colonies { get; set; } = [];
    /// <summary>Whether they've raised an orbital colony over the home world, and the day its takings were last counted.</summary>
    public bool Orbital { get; set; }
    public int OrbitalCounted { get; set; }
    /// <summary>How many of the company crew the orbital colony, and what its books held the last time that number changed.</summary>
    public int OrbitalCrew { get; set; }
    public int OrbitalBanked { get; set; }
    /// <summary>The reavers' hulks this hero has beaten, and the day each was.</summary>
    public Dictionary<string, int> Reaved { get; set; } = [];
}

/// <summary>A reavers' hulk adrift in the dark: a dead ship with a nest of raiders' fighters in her.</summary>
public sealed record Hulk(string Id, string Name, double X, double Y, double Z, int Level)
{
    public double DistanceTo(double x, double y, double z) => Math.Sqrt((X - x) * (X - x) + (Y - y) * (Y - y) + (Z - z) * (Z - z));
    /// <summary>How many fighters she puts out: three near home, more the further out, never more than eight.</summary>
    public int Reavers => Math.Clamp(3 + (Level - TheVoid.BaseLevel) / 5, 3, 8);
}

/// <summary>
/// Fighting in the dark. Reavers' hulks drift out there, and leave a ship alone unless she closes with one on purpose.
/// A sloop is small enough to be her own fighter: she's fought from her wheel, and there's no getting up from it out
/// there. A pinnace carries two fighters slung at her sides and a galleon four: they cast off to do her fighting, and
/// come back to their bays when it's done (or when they're too shot up to go on).
/// </summary>
public static class Reaving
{
    /// <summary>A hulk beaten has a new crew this many days on.</summary>
    public const int Back = 5;
    /// <summary>How close a ship has to be to close with a hulk; and how far off she's left it astern.</summary>
    public const double HailWithin = 450, LeftAstern = 1400;
    /// <summary>The lowest a ship's hull is ever shot down to: reavers want her hold, not her wreck.</summary>
    public const double HullFloor = 10;

    public static int FightersFor(ShipSize size) => size switch { ShipSize.Small => 0, ShipSize.Medium => 2, _ => 4 };
    /// <summary>Whether there's deck enough to get up from the wheel and walk about, out in the dark.</summary>
    public static bool WalksAbout(ShipSize size) => size != ShipSize.Small;

    public static double ReaverHull(int level) => 140 + 5 * level;
    public static double ReaverShot(int level) => 5 + level / 5.0;
    public static double FighterHull(int heroLevel) => 120 + 3 * heroLevel;
    public static double FighterShot(int heroLevel) => 10 + heroLevel / 2.0;
    /// <summary>A sloop's bow chasers, laid by the hero at her wheel.</summary>
    public static double ChaserShot(int heroLevel) => FighterShot(heroLevel) * 1.5;

    /// <summary>What's in a beaten hulk's hold.</summary>
    public static (int Crowns, (string Id, int N)[] Items) Prize(Hulk h, int day)
    {
        var rng = new Rng(Noise.Hash(0x9A12E, WorldGen.StableHash(h.Id), day / Back));
        return (h.Reavers * (500 + h.Level * 12) + rng.Next(600), [("star_metal", 1 + h.Reavers / 3), .. rng.Chance(0.5) ? new[] { ("void_relic", 1) } : []]);
    }

    public static int Xp(Hulk h) => h.Reavers * (60 + h.Level * 4);
}

/// <summary>
/// The dark between the worlds. The home world hangs at the middle of it; four worlds are near enough to see from its
/// sky (a dead moon, a green world with people of its own, another power's port, and an empire's seat), and past them
/// it goes on for ever, in every direction, a world or none to every stretch of it, stranger and harder the further
/// out. Some are barren, some inhabited, some colonised already, some an empire's. Any of them can be walked on, and
/// any of them, one way or another, can be made a colony.
/// </summary>
public static class TheVoid
{
    /// <summary>The dark is dealt out in cubes this wide: a world, or none, to each.</summary>
    public const double Sector = 5200;
    public const double HomeRadius = 900;
    /// <summary>How close a ship has to be to a world's surface to set down on it.</summary>
    public const double LandWithin = 220;
    /// <summary>What a hero wants to be to go out there at all.</summary>
    public const int BaseLevel = 35;
    public const double LevelEvery = 1500;
    /// <summary>A colony's takings wait this many days at most before the strongbox is full.</summary>
    public const int MostDays = 30;
    /// <summary>What it costs to land at an imperial seat without a fight.</summary>
    public const int Tariff = 500;
    /// <summary>What an orbital colony earns its founder a day.</summary>
    public const int OrbitalIncome = 150;

    /// <summary>The four worlds that can be seen from the home world's sky: one of each kind.</summary>
    public static readonly IReadOnlyList<StarWorld> Neighbours =
    [
        new("near:cinder", "Cinder", 1500, 700, -1300, 160, StarWorldKind.Barren, 0x1001, BaseLevel, "#8a8078", "#0a0a10", "#5a5048"),
        new("near:verdance", "Verdance", -2100, -300, 1500, 320, StarWorldKind.Inhabited, 0x1002, BaseLevel + 1, "#4a8a4a", "#6aa8d8", "#2a5a9a"),
        new("near:halcyon", "Port Halcyon", 2300, 500, 1900, 280, StarWorldKind.Colonised, 0x1003, BaseLevel + 2, "#b89a68", "#d8b890", "#3a7a8a"),
        new("near:lumen", "the Lumen Seat", -2200, 1100, -2000, 380, StarWorldKind.Imperial, 0x1004, BaseLevel + 4, "#c8c0a8", "#f0e0b0", "#8a6a2a"),
    ];

    /// <summary>The world in one cube of the dark, if there's one. The cube at the middle holds the home world and its neighbours.</summary>
    public static StarWorld? In(long i, long j, long k)
    {
        if (i == 0 && j == 0 && k == 0) return null;
        var rng = new Rng(Noise.Hash(0x51A2D, i, j, k));
        if (!rng.Chance(0.55)) return null;
        var radius = 150 + rng.NextDouble() * 300;
        var room = Sector / 2 - radius - 400; // never touching the next cube's
        var (x, y, z) = (i * Sector + (rng.NextDouble() * 2 - 1) * room, j * Sector + (rng.NextDouble() * 2 - 1) * room, k * Sector + (rng.NextDouble() * 2 - 1) * room);
        var far = Math.Sqrt(x * x + y * y + z * z);
        // Near home most of what's out there is nobody's; the further out, the more of it somebody already holds.
        var held = Math.Min(1, far / 250_000);
        var kind = rng.PickWeighted<StarWorldKind>(
        [
            (StarWorldKind.Barren, 4 - held * 3), (StarWorldKind.Inhabited, 3), (StarWorldKind.Colonised, 1.5 + held * 3), (StarWorldKind.Imperial, 0.8 + held * 4),
        ]);
        var seed = (int)(rng.NextULong() & 0x3FFFFFFF);
        var (ground, sky, sea) = kind switch
        {
            StarWorldKind.Barren => rng.Pick<(string, string, string)>([("#8a8078", "#0a0a10", "#5a5048"), ("#a06a4a", "#2a1410", "#6a3a2a"), ("#c8d0d8", "#0c1018", "#8a98a8"), ("#5a5a6a", "#08080c", "#3a3a48")]),
            StarWorldKind.Inhabited => rng.Pick<(string, string, string)>([("#4a8a4a", "#6aa8d8", "#2a5a9a"), ("#8a5a9a", "#d8a0c8", "#4a2a7a"), ("#3a8a8a", "#a0e0d0", "#1a5a6a"), ("#b8a040", "#e8d890", "#6a8a2a")]),
            StarWorldKind.Colonised => rng.Pick<(string, string, string)>([("#b89a68", "#d8b890", "#3a7a8a"), ("#7a9a6a", "#b8d0e0", "#3a5a8a"), ("#9a7a7a", "#e0b0a0", "#5a3a4a")]),
            _ => rng.Pick<(string, string, string)>([("#c8c0a8", "#f0e0b0", "#8a6a2a"), ("#a8a8c0", "#d0d0f0", "#4a4a8a"), ("#c0a0a0", "#f0c8c0", "#8a3a3a")]),
        };
        return new($"w:{i}:{j}:{k}", Name(rng, kind), x, y, z, radius, kind, seed, LevelAt(x, y, z), ground, sky, sea);
    }

    /// <summary>Every world within reach of a point in the dark, the neighbours among them.</summary>
    public static IEnumerable<StarWorld> Near(double x, double y, double z, double radius)
    {
        foreach (var n in Neighbours)
            if (n.DistanceTo(x, y, z) <= radius + n.Radius) yield return n;
        var (i0, i1) = (Cell(x - radius), Cell(x + radius));
        var (j0, j1) = (Cell(y - radius), Cell(y + radius));
        var (k0, k1) = (Cell(z - radius), Cell(z + radius));
        for (var i = i0; i <= i1; i++)
            for (var j = j0; j <= j1; j++)
                for (var k = k0; k <= k1; k++)
                    if (In(i, j, k) is { } w && w.DistanceTo(x, y, z) <= radius + w.Radius) yield return w;
    }

    /// <summary>The reavers' hulk that can be seen from the home world's neighbours: the first anyone meets.</summary>
    public static readonly Hulk NearHulk = new("hulk:near", "the Gallows Light", 300, 1700, 2300, BaseLevel);

    /// <summary>The reavers' hulk adrift in one cube of the dark, if there's one: well clear of any world there.</summary>
    public static Hulk? HulkIn(long i, long j, long k)
    {
        if (i == 0 && j == 0 && k == 0) return null;
        var rng = new Rng(Noise.Hash(0x4EA7E, i, j, k));
        if (!rng.Chance(0.4)) return null;
        var world = In(i, j, k);
        for (var tries = 0; tries < 6; tries++)
        {
            var (x, y, z) = (i * Sector + (rng.NextDouble() * 2 - 1) * (Sector / 2 - 300), j * Sector + (rng.NextDouble() * 2 - 1) * (Sector / 2 - 300), k * Sector + (rng.NextDouble() * 2 - 1) * (Sector / 2 - 300));
            if (world is not null && world.DistanceTo(x, y, z) < world.Radius + 900) continue;
            string[] names = ["the Black Lantern", "the Widow's Share", "the Rust Crown", "the Long Hunger", "the Hanged Star", "the Bone Tithe", "the Last Mercy", "the Cold Purse", "the Gutted Saint", "the Ninth Knot"];
            return new($"hulk:{i}:{j}:{k}", names[rng.Next(names.Length)], x, y, z, LevelAt(x, y, z));
        }
        return null;
    }

    /// <summary>Every reavers' hulk within reach of a point in the dark.</summary>
    public static IEnumerable<Hulk> HulksNear(double x, double y, double z, double radius)
    {
        if (NearHulk.DistanceTo(x, y, z) <= radius) yield return NearHulk;
        var (i0, i1) = (Cell(x - radius), Cell(x + radius));
        var (j0, j1) = (Cell(y - radius), Cell(y + radius));
        var (k0, k1) = (Cell(z - radius), Cell(z + radius));
        for (var i = i0; i <= i1; i++)
            for (var j = j0; j <= j1; j++)
                for (var k = k0; k <= k1; k++)
                    if (HulkIn(i, j, k) is { } h && h.DistanceTo(x, y, z) <= radius) yield return h;
    }

    /// <summary>A world by its id, wherever it is.</summary>
    public static StarWorld? Find(string id)
    {
        if (Neighbours.FirstOrDefault(n => n.Id == id) is { } near) return near;
        var parts = id.Split(':');
        return parts.Length == 4 && parts[0] == "w" && long.TryParse(parts[1], out var i) && long.TryParse(parts[2], out var j) && long.TryParse(parts[3], out var k) ? In(i, j, k) : null;
    }

    static long Cell(double v) => (long)Math.Floor(v / Sector + 0.5);

    public static int LevelAt(double x, double y, double z) => BaseLevel + (int)(Math.Sqrt(x * x + y * y + z * z) / LevelEvery);

    static string Name(Rng rng, StarWorldKind kind)
    {
        string[] fore = ["Ar", "Bel", "Cor", "Dra", "El", "Fen", "Gal", "Hes", "Ith", "Jor", "Kal", "Lor", "Mor", "Nys", "Or", "Pel", "Quil", "Rho", "Sar", "Tal", "Um", "Vel", "Wen", "Xan", "Yr", "Zeth"];
        string[] mid = ["a", "e", "i", "o", "u", "ae", "ia", "y", "ou"];
        string[] aft = ["dis", "ra", "non", "th", "mar", "vex", "lia", "rin", "tor", "sis", "phon", "gard", "nar", "bos", "ine"];
        var bare = fore[rng.Next(fore.Length)] + mid[rng.Next(mid.Length)] + aft[rng.Next(aft.Length)];
        return kind switch
        {
            StarWorldKind.Barren => rng.Pick<string>([$"{bare}", $"{bare}'s Husk", $"the {bare} Waste", $"Dead {bare}"]),
            StarWorldKind.Inhabited => bare,
            StarWorldKind.Colonised => rng.Pick<string>([$"Port {bare}", $"New {bare}", $"{bare} Landing", $"{bare} Freehold"]),
            _ => rng.Pick<string>([$"the {bare} Seat", $"{bare} Imperial", $"the Throne of {bare}"]),
        };
    }

    /// <summary>What a colony on a world of this kind earns its founder a day.</summary>
    public static int Income(StarWorldKind kind) => kind switch { StarWorldKind.Barren => 60, StarWorldKind.Inhabited => 110, StarWorldKind.Colonised => 160, _ => 400 };

    /// <summary>What planting a colony costs: stores for a waste, a gift to the people of a living world, a charter from a port's governor. An empire's seat isn't for sale.</summary>
    public static int ColonyCost(StarWorldKind kind) => kind switch { StarWorldKind.Barren => 5_000, StarWorldKind.Inhabited => 8_000, StarWorldKind.Colonised => 20_000, _ => 0 };

    /// <summary>What's waiting in a colony's strongbox: a day's takings for every day since it was last emptied, up to a month.</summary>
    public static int Takings(StarColony c, int day) => Math.Min(Most(Income(c.Kind), MostColonyCrew), c.Banked + Earned(Income(c.Kind), day - c.Collected, Math.Min(c.Crew, MostColonyCrew)));

    public static int OrbitalTakings(VoidBook book, int day) => book.Orbital
        ? Math.Min(Most(OrbitalIncome, MostOrbitalCrew), book.OrbitalBanked + Earned(OrbitalIncome, day - book.OrbitalCounted, Math.Min(book.OrbitalCrew, MostOrbitalCrew))) : 0;

    // ---- the company's people crewing what the hero holds out here ----

    /// <summary>How a place past the sky is told from a town or a hall, as somewhere one of the company is posted (see Bond.Posted).</summary>
    public const string CrewMark = "star:";
    /// <summary>The orbital colony as a place to be posted to, and a colony on a world.</summary>
    public const string OrbitalPost = CrewMark + "orbital";
    public static string ColonyPost(string world) => CrewMark + world;
    public static bool IsCrewPost(string? place) => place is not null && place.StartsWith(CrewMark, StringComparison.Ordinal);
    /// <summary>How many of the company a colony on a world has work for, and how many the ring has.</summary>
    public const int MostColonyCrew = 4, MostOrbitalCrew = 6;
    /// <summary>What each of the company crewing a place adds to its day's takings.</summary>
    public const double CrewShare = 0.15;

    static int Earned(int income, int days, int crew) => (int)Math.Round(income * Math.Clamp(days, 0, MostDays) * (1 + CrewShare * Math.Max(0, crew)));
    /// <summary>The most a strongbox holds: a month's takings with a full crew.</summary>
    static int Most(int income, int crew) => Earned(income, MostDays, crew);

    /// <summary>The crew of a colony changed: what it had earned is banked at the old rate, and it earns at the new one from today.</summary>
    public static void Crewed(StarColony c, int day, int crew)
    {
        (c.Banked, c.Collected) = (Takings(c, day), day);
        c.Crew = Math.Clamp(crew, 0, MostColonyCrew);
    }

    public static void OrbitalCrewed(VoidBook book, int day, int crew)
    {
        if (!book.Orbital) return;
        (book.OrbitalBanked, book.OrbitalCounted) = (OrbitalTakings(book, day), day);
        book.OrbitalCrew = Math.Clamp(crew, 0, MostOrbitalCrew);
    }

    /// <summary>A strongbox emptied: nothing banked, and it fills from today.</summary>
    public static void Emptied(StarColony c, int day) => (c.Banked, c.Collected) = (0, day);
    public static void OrbitalEmptied(VoidBook book, int day) => (book.OrbitalBanked, book.OrbitalCounted) = (0, day);

    /// <summary>What's in the caches left on a world (three to each).</summary>
    public static (int Crowns, (string Id, int N)[] Items) Cache(StarWorld w, int n)
    {
        var rng = new Rng((ulong)w.Seed * 131 + (ulong)n + 0x57A2);
        (string, int)[][] finds = [[("star_metal", 1 + rng.Next(2))], [("star_metal", 1), ("void_relic", 1)], [("void_relic", 1)], [("star_metal", 2), ("gold_ingot", 1)]];
        return (600 + rng.Next(900) + w.Level * 10, finds[rng.Next(finds.Length)]);
    }

    /// <summary>What walks a world, by its kind: nothing much on a waste; beasts on a living one; an empire's legions at its seat.</summary>
    public static IReadOnlyList<string> Dwellers(StarWorldKind kind) => kind switch
    {
        StarWorldKind.Barren => ["dust_crawler"],
        StarWorldKind.Inhabited => ["void_stalker", "void_stalker", "dust_crawler"],
        StarWorldKind.Imperial => ["star_legionary"],
        _ => [],
    };
    public const string Legate = "star_legate";
}
