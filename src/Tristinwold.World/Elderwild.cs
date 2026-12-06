using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.World;

/// <summary>
/// The deep sea. Out past home waters the ocean floor falls away: deep water, where an ordinary ship can only sail over
/// the top. A ship a Saboteur has made over (a pressure hull, ballast tanks, a brass eye) can go down into it, and at the
/// bottom are the sea trenches: mazes of drowned caves, like the mines under the land, with a pocket of old air in them.
/// At the far end of every one stands the same thing, however far apart they are: the Sunken Gate.
/// </summary>
public static class DeepSea
{
    /// <summary>How far down the floor lies under deep water, against the eighteen metres of the shallows.</summary>
    public const double Floor = -95;
    /// <summary>How deep the water has to be (0 to 1, see <see cref="Deep"/>) for a submarine to go down.</summary>
    public const double DiveAt = 0.6;
    /// <summary>The trenches are cut in squares this wide: dive anywhere in one and it's the same maze.</summary>
    public const double TrenchCell = 1500;
    public const string TrenchKind = "seatrench";
    /// <summary>The thing that keeps the Sunken Gate comes back this many days after it's put down.</summary>
    public const int WardenAway = 2;

    /// <summary>How deep the water is here: 0 on land, in the cove, in home waters and round the islands; 1 over the abyss.</summary>
    public static double Deep(double x, double z)
    {
        if (Elderwild.Strait(x, z) is > 0 and var strait) return Ease((strait - 0.6) / 0.4);
        var d = Math.Sqrt(x * x + z * z);
        if (d < 2300 || d > Northwood.OceanFar + 300) return 0;
        var open = Northwood.OpenSea(x, z);
        return open <= 0.85 ? 0 : Ease((open - 0.85) / 0.15) * Ease((d - 2300) / 500);
    }

    /// <summary>The trench under a stretch of deep water: a number to cut its maze by, the same for everyone.</summary>
    public static int TrenchSeed(double x, double z)
    {
        var (i, j) = ((long)Math.Floor(x / TrenchCell), (long)Math.Floor(z / TrenchCell));
        return (int)(Noise.Hash(0x5EA7, i, j) & 0x3FFFFFFF);
    }

    /// <summary>What a trench is called, by its seed.</summary>
    public static string TrenchName(int seed)
    {
        string[] fore = ["the Lantern", "the Widow's", "the Kraken's", "the Drowned", "the Silent", "the Pearl", "the Black", "the Glass", "the Bell", "the Hollow", "the Mourning", "the Sounding"];
        string[] aft = ["Trench", "Deep", "Cleft", "Chasm", "Reach", "Rift", "Gullet", "Stair"];
        var h = (uint)seed;
        return $"{fore[h % (uint)fore.Length]} {aft[h / 17 % (uint)aft.Length]}";
    }

    /// <summary>What lives in a trench's caves, and what keeps the Gate.</summary>
    public static readonly IReadOnlyList<string> Dwellers = ["trench_crab", "trench_crab", "abyss_eel", "drowned_diver"];
    public const string Warden = "gate_warden";

    /// <summary>How hard a trench is: the sea over it, and then some. Nothing down there has ever been hunted.</summary>
    public static double Level(double x, double z) => Math.Max(22, WorldGen.LevelAt(x, z) + 2);

    /// <summary>What's in the old chests in a trench's side caves.</summary>
    public static (int Crowns, (string Id, int N)[] Items) Chest(int seed, int room)
    {
        var rng = new Rng((ulong)seed * 31 + (ulong)room + 0xC4E5);
        (string, int)[][] finds =
        [
            [("black_pearl", 1 + rng.Next(2)), ("ancient_coin", 3)],
            [("gold_ingot", 1), ("silver_ingot", 2)],
            [("rough_sapphire", 2), ("black_pearl", 1)],
            [("steel_ingot", 3), ("ancient_coin", 2)],
        ];
        return (400 + rng.Next(500), finds[rng.Next(finds.Length)]);
    }

    static double Ease(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
}

/// <summary>A hero's own dealings with the deep sea and what's past it.</summary>
public sealed class DeepBook
{
    /// <summary>Dives made.</summary>
    public int Dives { get; set; }
    /// <summary>Whether they've been through the Sunken Gate: after that they know the dry way to it through any trench.</summary>
    public bool Through { get; set; }
    /// <summary>The day the Gate's warden stands again, after this hero put it down.</summary>
    public int WardenBack { get; set; }
    public int Wardens { get; set; }
    /// <summary>The trench chests this hero has emptied (seed:room).</summary>
    public List<string> Opened { get; set; } = [];
    /// <summary>The great beasts of the Elderwild this hero has brought down, by kind.</summary>
    public Dictionary<string, int> Felled { get; set; } = [];
    /// <summary>Where they left their ship when they last dived, to come up again at.</summary>
    public double UpX { get; set; }
    public double UpZ { get; set; }
}

/// <summary>
/// The Elderwild: the land on the far side of the Sunken Gate. A warm green shore a long, long way south of anywhere
/// with a name, cut off by a strait of deep water, and going on south for ever. The great beasts walk it: the old
/// animals grown to three times their size, and the thunder-lizards that were here before anything else. There is not
/// a hearth, a tribe or a deviant in it until the first hero steps out of the Gate; after that, they come.
/// </summary>
public static class Elderwild
{
    /// <summary>Its northern shore lies along here (the world's z), and the strait in front of it is this wide.</summary>
    public const double Shore = 24_000, StraitWide = 1_800;
    /// <summary>Where the Gate's twin stands, on the beach.</summary>
    public const double GateX = 0, GateZ = Shore + 190;
    /// <summary>What a hero wants to be to walk out of the Gate, and how fast it gets worse going in.</summary>
    public const double BaseLevel = 30, LevelEvery = 400;
    /// <summary>The camps and tribes that come once it's found arrive over this many days.</summary>
    public const int SettlingDays = 30;

    /// <summary>Days since the first hero came through (-1: nobody has). The game fills this in from the shared world; the land has nobody in it till then.</summary>
    public static int Days { get; set; } = -1;

    /// <summary>Where the sea stops and the beach starts at this x: the shore wanders.</summary>
    public static double Coast(double x) => Shore + 170 * Math.Sin(x / 700) + 85 * Math.Sin(x / 233 + 1.3);

    /// <summary>Whether a point is in the Elderwild's country at all: its strait, its shore and everything south.</summary>
    public static bool Region(double x, double z) => z > Shore - StraitWide - 400;

    /// <summary>Whether a point is on its land (the strait and the surf don't count).</summary>
    public static bool Inside(double x, double z) => z > Coast(x) - 30;

    /// <summary>The strait before it: 1 in the middle of it, 0 on the old world's shore and on the beach.</summary>
    public static double Strait(double x, double z)
    {
        if (z < Shore - StraitWide - 300) return 0;
        var coast = Coast(x);
        if (z > coast) return 0;
        return Ease((z - (Shore - StraitWide - 300)) / 300) * (1 - Ease((z - (coast - 180)) / 180));
    }

    /// <summary>The land as the Elderwild has it: a broad flat beach along the shore, and the hills left to themselves inland.</summary>
    public static double Shape(double x, double z, double h)
    {
        var coast = Coast(x);
        if (z < coast - 260) return h;
        var inland = Ease((z - coast - 40) / 520);
        var beach = Math.Clamp(h * 0.15, 1.3, 3.6);
        // Inland it's lower and softer than the cold north, with lagoons where the old land had lakes.
        var land = h > 60 ? 60 + (h - 60) * 0.8 : h;
        return beach + (land - beach) * inland;
    }

    public static double LevelAt(double x, double z) =>
        BaseLevel + Math.Sqrt((x - GateX) * (x - GateX) + (z - GateZ) * (z - GateZ)) / LevelEvery;

    /// <summary>Whether the camp or tribe that will one day stand in a cell has come yet: none before the first hero, then a few more every day for a month.</summary>
    public static bool Settled(long i, long j) => Days > (int)(Noise.Hash(0xE1DE, i, j) % SettlingDays);

    /// <summary>What kind of place people make here, once they come: hunters' camps, refuges that can grow into towns, tribes of raiders, and beasts' dens.</summary>
    public static SettlementKind PickKind(Rng rng) => rng.PickWeighted<SettlementKind>(
    [
        (SettlementKind.HuntingCamp, 3), (SettlementKind.AshbornCamp, 2.5), (SettlementKind.BanditCamp, 2), (SettlementKind.Den, 1.5), (SettlementKind.Shrine, 0.5),
    ]);

    /// <summary>The old animals, grown great: each one's ordinary kin.</summary>
    public static readonly IReadOnlyDictionary<string, string> Grown = new Dictionary<string, string>
    {
        ["elder_bear"] = "bear", ["elder_boar"] = "boar", ["elder_wolf"] = "wolf", ["elder_tiger"] = "tiger", ["elder_croc"] = "crocodile",
        ["elder_aurochs"] = "aurochs", ["elder_stag"] = "deer", ["elder_crab"] = "mud_crab",
    };

    /// <summary>The thunder-lizards.</summary>
    public static readonly IReadOnlySet<string> Saurians = new HashSet<string> { "raptor", "tyrant", "longneck", "threehorn", "plateback", "sailback" };

    public static bool Great(string kind) => Grown.ContainsKey(kind) || Saurians.Contains(kind);

    /// <summary>What lives in one cell of the Elderwild: nothing small, and nothing safe.</summary>
    public static Herd? Herd(WorldGen world, Rng rng, long cx, long cz, double x, double z, double h)
    {
        var shore = z < Coast(x) + 260;
        var wet = h < 6 || world.Height(x + 30, z) < WorldGen.WaterLevel || world.Height(x - 30, z) < WorldGen.WaterLevel
            || world.Height(x, z + 30) < WorldGen.WaterLevel || world.Height(x, z - 30) < WorldGen.WaterLevel;
        var high = h > 45;
        (string, double)[] choices = shore
            ? [("elder_crab", 3), ("elder_stag", 2), ("longneck", 1.5), ("raptor", 0.8), ("elder_croc", 1.2), ("plateback", 1)]
            : high
                ? [("elder_bear", 2), ("elder_tiger", 2), ("raptor", 1.5), ("tyrant", 0.8), ("elder_wolf", 1.5), ("elder_stag", 1)]
                : [("longneck", 2), ("threehorn", 2), ("plateback", 1.6), ("raptor", 2.2), ("tyrant", 0.9), ("elder_boar", 1.6), ("elder_aurochs", 1.6), ("elder_stag", 1.8),
                    ("elder_wolf", 1.2), ("elder_tiger", 1), ("elder_bear", 0.8), ("elder_croc", wet ? 2.5 : 0.2), ("sailback", wet ? 1.6 : 0.1)];
        var kind = rng.PickWeighted(choices);
        var count = kind switch
        {
            "raptor" => 3 + rng.Next(3),
            "elder_wolf" => 3 + rng.Next(2),
            "longneck" => 2 + rng.Next(3),
            "threehorn" or "elder_aurochs" => 2 + rng.Next(3),
            "elder_stag" => 3 + rng.Next(3),
            "plateback" or "elder_boar" or "elder_crab" => 1 + rng.Next(3),
            _ => 1, // a tyrant, a sailback, a great bear or tiger: nothing shares ground with one
        };
        var roam = kind switch { "longneck" => 34, "elder_stag" => 30, "raptor" or "elder_wolf" => 24, "threehorn" or "elder_aurochs" => 26, "tyrant" or "sailback" => 30, "elder_crab" or "elder_croc" => 10, _ => 18 };
        var young = rng.Chance(count > 1 ? 0.4 : 0.2) ? 1 : 0;
        return new Herd($"wild_{cx}_{cz}", kind, x, z, count, roam, Young: young);
    }

    static double Ease(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
}
