namespace Tristinwold.Gameplay;

/// <summary>One of the gangs that run Tristinwold's outer ring: its id, what it's called, what its people are, and who leads it.</summary>
public sealed record Gang(string Id, string Name, string House, string Kind, string Member, string Leader);

/// <summary>
/// The gangs of Tristinwold's outer ring. Each has a house there, and now and then two of them fight in the streets.
/// The Watch keeps the docks, the market and the inner ring; the rest is the gangs', till heroes do the Watch's work and
/// push one out (see <see cref="CityEconomy.GangsOut"/>): it goes to a refugee camp outside the walls, and its house is a
/// Watch barracks from then on, for every hero on the server.
/// <para>A gang's house is its base: a long hall, with a trap door in its floor down to cellars of several rooms where
/// more of the gang keep, and at the far end the table of the one who leads it. The leader is only there one day in
/// four, the same day for everyone, and is far harder to beat than anything else in the city.</para>
/// </summary>
public static class Gangs
{
    public static readonly Gang LanternBoys = new("lantern_boys", "the Lantern Boys", "The Lantern Boys' Den", "lantern_boy", "Lantern Boy", "Tallow Jack");
    public static readonly Gang Ravenscrew = new("ravenscrew", "the Ravenscrew", "Ravenscrew House", "dock_thug", "Ravenscrew Knife", "Mother Corbie");
    public static readonly Gang DrownedHand = new("drowned_hand", "the Drowned Hand", "The Drowned Hand's Lodge", "drowned_hand", "Drowned Hand Smuggler", "Old Fathom");

    public static IReadOnlyList<Gang> All { get; } = [LanternBoys, Ravenscrew, DrownedHand];

    public static Gang? Get(string? id) => All.FirstOrDefault(g => g.Id == id);

    /// <summary>
    /// Every other place with a stone wall round it has a gang of its own: the walled towns and cities out in the
    /// world, and a hero's colony once its wall is up. Which gang is settled by the place, the same for everyone: what
    /// it's called, what its people are, and who leads it. It keeps a hall inside the wall, with the same trap door and
    /// cellars under it as Tristinwold's gangs keep, and the same sort of leader at the far end.
    /// </summary>
    public const string TownPrefix = "gang:";

    static readonly (string Name, string Member)[] TownNames =
    [
        ("the Ash Dogs", "Ash Dog"), ("the Gutter Saints", "Gutter Saint"), ("the Tallymen", "Tallyman"), ("the Red Laces", "Red Lace"),
        ("the Millrace Lads", "Millrace Lad"), ("the Quiet Hand", "Quiet Hand"), ("the Cinder Wives", "Cinder Wife"), ("the Nine Fingers", "Nine Finger"),
        ("the Low Bridge Boys", "Low Bridge Boy"), ("the Salt Rats", "Salt Rat"), ("the Candlemen", "Candleman"), ("the Hobnails", "Hobnail"),
        ("the Black Aprons", "Black Apron"), ("the Wicker Crowns", "Wicker Crown"), ("the Penny Knives", "Penny Knife"), ("the Mudlarks", "Mudlark"),
    ];

    static readonly string[] TownLeaders =
    [
        "Gallows Meg", "Nan Thimble", "Brother Rook", "One-Ear Halloran", "The Widow Sark", "Dunmow the Clerk", "Auld Peg", "Silas Wren",
        "Cutter Bray", "Mama Tench", "Lord Ha'penny", "Grey Tobias", "Sister Nettle", "Jack Marrow", "The Ferryman", "Hester Coyle",
    ];

    static readonly string[] TownKinds = ["lantern_boy", "dock_thug", "drowned_hand"];

    /// <summary>The gang of a walled place, by the place's id: always the same one for the same place.</summary>
    public static Gang ForTown(string town)
    {
        var h = Hash(town);
        var (name, member) = TownNames[h % (uint)TownNames.Length];
        var leader = TownLeaders[h / 16 % (uint)TownLeaders.Length];
        var kind = TownKinds[h / 256 % (uint)TownKinds.Length];
        return new Gang(TownPrefix + town, name, $"{char.ToUpper(name[0])}{name[1..]}{(name.EndsWith('s') ? "'" : "'s")} Hall", kind, member, leader);
    }

    /// <summary>Whether a gang is a walled place's own, rather than one of Tristinwold's three.</summary>
    public static bool OfATown(Gang gang) => gang.Id.StartsWith(TownPrefix, StringComparison.Ordinal);

    /// <summary>Any gang by its id: one of Tristinwold's, or a walled place's own.</summary>
    public static Gang? Find(string? id) =>
        Get(id) ?? (id is not null && id.Length > TownPrefix.Length && id.StartsWith(TownPrefix, StringComparison.Ordinal) ? ForTown(id[TownPrefix.Length..]) : null);

    /// <summary>A number from a name, the same on every machine.</summary>
    public static uint Hash(string text)
    {
        unchecked
        {
            var h = 2166136261u;
            foreach (var ch in text) h = (h ^ ch) * 16777619u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            return h;
        }
    }

    /// <summary>What Captain Vale pays for a gang house cleared, and the reputation it's worth with the city.</summary>
    public const int ClearPay = 150, ClearDeed = 4;

    /// <summary>The days in a hundred a gang's leader is down in the cellars, and how many days one who's been beaten lies low.</summary>
    public const int LeaderPercent = 25, LeaderLiesLow = 12;
    /// <summary>A leader's health and blow before the hero's level is counted: a Sin's, not a street thug's.</summary>
    public const double LeaderHealth = 1000, LeaderDamage = 32;
    /// <summary>A leader stands this many levels over the hero who comes down, and never under the least.</summary>
    public const int LeaderLevelsOver = 5, LeaderLeastLevel = 20;

    /// <summary>Whether a gang's leader is in the cellars that day: one day in four, each gang on its own days, the same for every hero.</summary>
    public static bool LeaderIn(string gang, int day)
    {
        unchecked
        {
            var h = 2166136261u;
            foreach (var ch in gang) h = (h ^ ch) * 16777619u;
            h = (h ^ (uint)day) * 16777619u;
            h ^= h >> 15;
            h *= 2246822519u;
            h ^= h >> 13;
            h *= 3266489917u;
            h ^= h >> 16;
            return h % 100 < LeaderPercent;
        }
    }

    /// <summary>What a beaten leader had on them, by the level of the hero who beat them.</summary>
    public static int LeaderPurse(int level) => 400 + 25 * level;
    /// <summary>What's in the strongbox by the leader's table, once a day.</summary>
    public static int StrongboxCrowns(int level) => 100 + 8 * level;

    /// <summary>The marks a hero keeps: the cellars cleared that day, the strongbox emptied that day, and the day (plus one) a leader was beaten.</summary>
    public static string CellarClearedKey(string gang, int day) => $"gang-cellar:{gang}:{day}";
    public static string StrongboxKey(string gang, int day) => $"gang-chest:{gang}:{day}";
    public static string LeaderBeatenKey(string gang) => $"gang-leader:{gang}";

    /// <summary>Whether a leader beaten on the day that mark holds is still lying low.</summary>
    public static bool LyingLow(int mark, int day) => mark > 0 && day >= mark - 1 && day < mark - 1 + LeaderLiesLow;
}

public sealed partial class CityEconomy
{
    /// <summary>The gangs pushed out of Tristinwold to the refugee camps (see <see cref="Gangs"/>): their houses are the Watch's.</summary>
    public List<string> GangsOut { get; set; } = [];

    public bool GangOut(string id) => GangsOut.Contains(id);

    bool PushedOut(string? id)
    {
        if (Gangs.Get(id) is not { } gang || GangsOut.Contains(gang.Id)) return false;
        GangsOut.Add(gang.Id);
        News.Add($"The Watch has taken {gang.House} in Tristinwold: {gang.Name} have been driven out of the city, to the refugee camps outside the walls. A squad of the Watch keeps the house now.");
        return true;
    }
}
