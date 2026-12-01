using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.World;

/// <summary>
/// What lies under a place: a barrow's own tomb, or something bigger. A small tomb is two low rooms; the rest are
/// warrens of rooms and passages with something waiting at the far end.
/// </summary>
public enum DungeonKind { Tomb, Catacombs, Hideout, Warren, DwarfHall }

/// <summary>One who keeps a dungeon: what it is, which room it waits in, and whether it's the master of the place.</summary>
public sealed record DungeonFoe(string KindId, string Room, bool Boss = false);

/// <summary>
/// How a dungeon is cut: its floor (wide, deep, high, in metres), its grid of cells, the rooms every one of its kind
/// has (the way in and the room at the end), how many side rooms and how big, and how low the passages' roof is.
/// </summary>
public sealed record DungeonPlan(float Wide, float Deep, float High, int Cols, int Rows, IReadOnlyList<WarrenRoom> Kept, int Side, int SideW, int SideH, float Roof);

/// <summary>A dungeon laid out: its plan, its passages and its side rooms.</summary>
public sealed record DungeonLayout(DungeonKind Kind, DungeonPlan Plan, Warren Maze, IReadOnlyList<WarrenRoom> Sides)
{
    /// <summary>Every room in it, the way in first and the room at the end last.</summary>
    public IReadOnlyList<WarrenRoom> Rooms => [.. Plan.Kept.Where(r => r.Id is "door" or "ante"), .. Sides, .. Plan.Kept.Where(r => r.Id is not ("door" or "ante"))];
}

/// <summary>
/// The dungeons of the world. Nothing is added to the map to make them: they're found under places that are already
/// there, chosen by the world's seed, so every company and the shared server agree on where they are. Every barrow
/// has its tomb (and some far out sit over whole catacombs); some bandit camps keep a hideout in old cellars under
/// them; some beasts' dens open into a goblin warren; and a few mines far out broke into an old dwarf hall.
/// </summary>
public static class Dungeons
{
    /// <summary>A dungeon cleared stays quiet this many days, then something moves back in.</summary>
    public const int Refill = 3;
    /// <summary>The share of fetch quests that go to a barrow when there's one among the giver's lairs.</summary>
    public const double FetchShare = 0.7;
    /// <summary>The share of bandit camps over a hideout, of dens over a goblin warren.</summary>
    public const double HideoutShare = 0.4, WarrenShare = 0.35;
    /// <summary>How far out (in the wilds' levels) barrows can sit over catacombs, and mines over a dwarf hall, and how many do.</summary>
    public const double CatacombLevel = 5, CatacombShare = 0.4, HallLevel = 6, HallShare = 0.35;

    public static DungeonKind? Of(WorldGen world, Settlement s) => Of(world.Seed, s);

    public static DungeonKind? Of(ulong seed, Settlement s)
    {
        var roll = Noise.Unit(Noise.Hash(seed, 0xD06E0, WorldGen.StableHash(s.Id)));
        var level = WorldGen.LevelAt(s.X, s.Z);
        return s.Kind switch
        {
            SettlementKind.Barrow => level >= CatacombLevel && roll < CatacombShare ? DungeonKind.Catacombs : DungeonKind.Tomb,
            SettlementKind.BanditCamp => roll < HideoutShare ? DungeonKind.Hideout : null,
            SettlementKind.Den => roll < WarrenShare ? DungeonKind.Warren : null,
            SettlementKind.Mine => level >= HallLevel && roll < HallShare ? DungeonKind.DwarfHall : null,
            _ => null,
        };
    }

    /// <summary>Whether the place's own lair has gone below (a barrow's dead keep to their tomb), rather than standing about outside.</summary>
    public static bool LairBelow(Settlement s) => s.Kind == SettlementKind.Barrow;

    /// <summary>Whether a fetch quest's find is kept below (in a barrow's burial chamber), not left out on the grass.</summary>
    public static bool FindBelow(Settlement s) => s.Kind == SettlementKind.Barrow;

    /// <summary>The kind of room the game builds for it (see Indoors), and back.</summary>
    public static string Indoor(DungeonKind k) => k switch
    {
        DungeonKind.Tomb => "barrow", DungeonKind.Catacombs => "catacombs", DungeonKind.Hideout => "hideout",
        DungeonKind.Warren => "goblinwarren", _ => "dwarfhall",
    };

    public static DungeonKind? FromIndoor(string kind) => kind switch
    {
        "barrow" => DungeonKind.Tomb, "catacombs" => DungeonKind.Catacombs, "hideout" => DungeonKind.Hideout,
        "goblinwarren" => DungeonKind.Warren, "dwarfhall" => DungeonKind.DwarfHall, _ => null,
    };

    /// <summary>"barrow", "catacombs": what it's called, after "the".</summary>
    public static string Called(DungeonKind k) => k switch
    {
        DungeonKind.Tomb => "barrow", DungeonKind.Catacombs => "catacombs", DungeonKind.Hideout => "old cellars",
        DungeonKind.Warren => "goblin warren", _ => "dwarf hall",
    };

    /// <summary>What the map writes after the place's name.</summary>
    public static string Mark(DungeonKind k) => k switch
    {
        DungeonKind.Tomb => "tomb", DungeonKind.Catacombs => "catacombs", DungeonKind.Hideout => "hideout",
        DungeonKind.Warren => "goblin warren", _ => "dwarf hall",
    };

    /// <summary>What E says at the way in.</summary>
    public static string Verb(DungeonKind k) => k switch
    {
        DungeonKind.Tomb => "go down into the barrow", DungeonKind.Catacombs => "go down into the catacombs",
        DungeonKind.Hideout => "climb down into the cellars", DungeonKind.Warren => "crawl into the goblin warren",
        _ => "open the old dwarf door",
    };

    /// <summary>Where its way in is, on the ground: a stone door in a barrow's mound, a hatch in a camp, a hole in a den's rocks, a dwarf door off to the side of a mine.</summary>
    public static (double X, double Z) Door(Settlement s, DungeonKind k) => k switch
    {
        DungeonKind.Tomb or DungeonKind.Catacombs => (s.X + s.Radius * 0.5, s.Z - s.Radius * 0.27),
        DungeonKind.Hideout => (s.X + s.Radius * 0.35, s.Z + s.Radius * 0.3),
        DungeonKind.Warren => (s.X + s.Radius * 0.35, s.Z + s.Radius * 0.05),
        _ => (s.X - s.Radius * 0.6, s.Z + s.Radius * 0.35),
    };

    /// <summary>A whole number to build it by, the same for everyone.</summary>
    public static int Seed(Settlement s) => (int)(WorldGen.StableHash(s.Id) & 0x3FFFFFFF);

    public static DungeonPlan Plan(DungeonKind k) => k switch
    {
        // Two low vaults, one behind the other: the antechamber you come down into, the burial chamber behind.
        DungeonKind.Tomb => new(12, 20, 3.4f, 5, 6, [new("ante", 0, 3, 5, 3), new("burial", 0, 0, 5, 3)], 0, 0, 0, 0),
        DungeonKind.Catacombs => new(28, 40, 4.4f, 7, 10, [new("door", 2, 9, 3, 1), new("boss", 1, 0, 5, 2)], 4, 2, 2, 3),
        DungeonKind.Hideout => new(26, 34, 3.8f, 7, 9, [new("door", 2, 8, 3, 1), new("boss", 1, 0, 5, 2)], 3, 2, 2, 2.8f),
        DungeonKind.Warren => new(26, 36, 4.4f, 7, 9, [new("door", 3, 8, 1, 1), new("boss", 1, 0, 5, 2)], 4, 2, 2, 2.6f),
        _ => new(32, 44, 7, 8, 11, [new("door", 3, 10, 2, 1), new("boss", 1, 0, 6, 3)], 5, 2, 2, 4.5f),
    };

    /// <summary>Cuts it: the side rooms, then the passages between everything (the same cut Indoors makes of it).</summary>
    public static DungeonLayout Lay(DungeonKind k, int seed)
    {
        var p = Plan(k);
        var side = p.Side > 0 ? Warren.SideRooms(p.Cols, p.Rows, p.Kept, p.Side, p.SideW, p.SideH, (ulong)Math.Abs(seed) + 0x77) : [];
        var maze = Warren.Carve(p.Cols, p.Rows, [.. p.Kept, .. side], (ulong)Math.Abs(seed) + 0x4D17);
        return new DungeonLayout(k, p, maze, side);
    }

    /// <summary>Who it's kept by: what each kind breeds, and what it's ruled by.</summary>
    public static (string[] Minions, string Boss) Roster(DungeonKind k) => k switch
    {
        DungeonKind.Tomb => (["draugr"], "draugr_overlord"),
        DungeonKind.Catacombs => (["draugr", "hollow_soldier", "hollow_soldier"], "draugr_overlord"),
        DungeonKind.Hideout => (["bandit"], "bandit_chief"),
        DungeonKind.Warren => (["goblin", "goblin", "goblin_tinker"], "goblin_king"),
        _ => (["hollow_soldier", "crystal_rat", "crystal_rat", "draugr"], "forge_golem"),
    };

    /// <summary>How much harder it is than the wilds over it: a dwarf hall's things are old and strong.</summary>
    public static double Toughness(DungeonKind k) => k switch { DungeonKind.DwarfHall => 1.35, DungeonKind.Catacombs => 1.15, _ => 1 };

    /// <summary>
    /// Who's down there, room by room. A barrow's tomb holds the barrow's own dead, half in the antechamber and the
    /// rest (with their overlord, if it has one) in the burial chamber. The bigger places have two or three in every
    /// side room, nobody in the way in, and their master with two guards in the room at the end; a barrow's own dead
    /// go down into its catacombs first.
    /// </summary>
    public static List<DungeonFoe> Foes(DungeonKind k, Settlement s, IReadOnlyList<WarrenRoom> sides, int seed)
    {
        var list = new List<DungeonFoe>();
        if (k == DungeonKind.Tomb)
        {
            var lair = s.Lair ?? new SiteLair("draugr", 2);
            var front = lair.Count / 2;
            for (var i = 0; i < lair.Count; i++) list.Add(new DungeonFoe(lair.KindId, i < front ? "ante" : "burial"));
            if (lair.BossKindId is { } lord) list.Add(new DungeonFoe(lord, "burial", true));
            return list;
        }
        var rng = new Rng((ulong)Math.Abs(seed) + 0xF0E5);
        var (minions, boss) = Roster(k);
        var own = new Queue<string>(k == DungeonKind.Catacombs && s.Lair is { } dead ? Enumerable.Repeat(dead.KindId, dead.Count) : []);
        string Next() => own.Count > 0 ? own.Dequeue() : rng.Pick(minions);
        foreach (var room in sides)
            for (var i = 2 + (rng.Chance(0.35) ? 1 : 0); i > 0; i--) list.Add(new DungeonFoe(Next(), room.Id));
        while (own.Count > 0) list.Add(new DungeonFoe(own.Dequeue(), "boss"));
        list.Add(new DungeonFoe(rng.Pick(minions), "boss"));
        list.Add(new DungeonFoe(rng.Pick(minions), "boss"));
        list.Add(new DungeonFoe(boss, "boss", true));
        return list;
    }

    /// <summary>What's in the chest at the end: crowns by how far out it is, and what that kind of place hoards.</summary>
    public static (int Crowns, (string Id, int N)[] Items) Hoard(DungeonKind k, double level) => k switch
    {
        DungeonKind.Tomb => (20 + (int)(5 * level), [("ancient_coin", 2), ("bone_dust", 1)]),
        DungeonKind.Catacombs => (60 + (int)(12 * level), [("ancient_coin", 4), ("ectoplasm", 2), ("bone_dust", 2), ("greater_healing", 1)]),
        DungeonKind.Hideout => (90 + (int)(14 * level), [("steel_ingot", 2), ("iron_nails", 6), ("healing_draught", 2)]),
        DungeonKind.Warren => (50 + (int)(10 * level), [("goblin_trinket", 3), ("scrap_iron", 4), ("rough_garnet", 2)]),
        _ => (140 + (int)(18 * level), [("gold_ingot", 2), ("silver_ingot", 3), ("rough_sapphire", 2), ("steel_ingot", 2)]),
    };

    /// <summary>The marks a company keeps of a place it's cleared, and of the chest it's emptied, for the days until it fills again.</summary>
    public static string ClearedKey(string siteId, int day) => $"dungeon:{siteId}:{day / Refill}";
    public static string ChestKey(string siteId, int day) => $"dungeon-chest:{siteId}:{day / Refill}";

    /// <summary>
    /// Where a fetch quest goes: when there's a barrow among the giver's lairs, most go to it (the nearest), since a
    /// tomb is where old things are; the rest go where the dice first sent them, or to some other lair.
    /// </summary>
    public static Settlement FetchSite(ulong seed, string npcId, IReadOnlyList<Settlement> lairs, Settlement picked)
    {
        if (lairs.FirstOrDefault(s => s.Kind == SettlementKind.Barrow) is not { } barrow) return picked;
        if (Noise.Unit(Noise.Hash(seed, 0xBA770, WorldGen.StableHash(npcId))) < FetchShare) return barrow;
        return picked.Kind != SettlementKind.Barrow ? picked : lairs.FirstOrDefault(s => s.Kind != SettlementKind.Barrow) ?? picked;
    }
}
