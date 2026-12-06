using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.World;

/// <summary>
/// One of the Nine Hells: what it's called, how it looks, what burns there, who walks it, and how many demon colonies
/// stand in it. The first is the gate, crowded with colonies; the ninth is the Regent's.
/// </summary>
/// <param name="Hazard">What its pools do to a hero who wades in: Fire, Poison or Frost, or nothing.</param>
/// <param name="Kinds">The demons that roam it, the commonest first.</param>
public sealed record HellLevel(int N, string Name, string Line, string Floor, string Sky, string Glow, DamageKind? Hazard, IReadOnlyList<string> Kinds, int Colonies, int Wardens);

/// <summary>A hero's dealings with the Nine Hells: their Demi-crowns, how deep they've been, and what they've done down there.</summary>
public sealed class HellsBook
{
    /// <summary>The Hells' own coin, taken off demons and out of their colonies' coffers.</summary>
    public long Demi { get; set; }
    /// <summary>The deepest level the hero has reached (0 for never through the Rift).</summary>
    public int Deepest { get; set; }
    public int Kills { get; set; }
    public int WardensKilled { get; set; }
    /// <summary>The colonies the hero has emptied, by id (level:index).</summary>
    public List<string> Sacked { get; set; } = [];
    /// <summary>Times the hero has struck down the Regent of the Ninth.</summary>
    public int RegentFallen { get; set; }
    /// <summary>The day the Regent stands again on his throne, after he's fallen.</summary>
    public int RegentBack { get; set; }
}

/// <summary>
/// The Nine Hells, through the Rift in Duragon's hall in the Dark Depths. It stays shut until two of the six Sins
/// beside Pride are out in the world (anyone's doing); after that, anyone who reaches the Rift can step through. Nine
/// great levels, one under the next, each a country of its own, and no more of them ever: the gate's crowded with
/// demon colonies, and every demon down there knows the face of whoever came up through the Rift. The hero is the
/// most wanted soul in the Hells, worth seven million Demi-crowns and more for every demon they put down, and the
/// wardens come at them on sight.
/// </summary>
public static class Hells
{
    public const int Levels = 9;
    /// <summary>Sins out in the world (Pride not counted) before the Rift lets anyone through.</summary>
    public const int SinsToOpen = 2;
    public const long BaseBounty = 7_000_000;
    /// <summary>What the Turncoat gives in crowns: one for so many Demi-crowns.</summary>
    public const int DemiPerCrown = 40;
    /// <summary>Days the Regent's throne stands empty after he falls.</summary>
    public const int RegentAway = 3;

    public static readonly IReadOnlyList<HellLevel> All =
    [
        new(1, "the Brimstone Gate", "Plains of cinder and sulphur under a sky like the inside of a furnace, and the demons' colonies crowded right up against the way in.",
            "#3a1a14", "#5a1408", "#ff5a20", DamageKind.Fire, ["imp", "dire_imp", "demon_grunt", "hellhound"], 6, 6),
        new(2, "the Ash Barrens", "Grey ash to the ankle, falling still, and the shapes of burnt things standing in it.",
            "#3c3836", "#3a2a26", "#d06a40", null, ["dire_imp", "hellhound", "flame_serpent", "demon_grunt"], 2, 4),
        new(3, "the Weeping Mire", "A marsh of black water that whispers, with poison in its pools.",
            "#22261a", "#1e2a18", "#8ad060", DamageKind.Poison, ["hellhound", "dire_imp", "demon_grunt"], 2, 4),
        new(4, "the Iron Furnaces", "Forges as big as towns, chained demons at the bellows, and rivers of running metal.",
            "#2a1a12", "#4a1a08", "#ff8a2a", DamageKind.Fire, ["demon_grunt", "flame_serpent", "dire_imp"], 2, 5),
        new(5, "the Bone Orchards", "Trees grown of bone in long rows, and something tending them.",
            "#3a342a", "#2a2018", "#e8d0a0", null, ["hellhound", "demon_grunt", "imp"], 2, 5),
        new(6, "the Glass Desert", "Sand fired to glass, cracked and shining, under a white-hot sky.",
            "#5a4a3a", "#6a3a1a", "#ffd080", DamageKind.Fire, ["flame_serpent", "dire_imp", "demon_grunt"], 1, 5),
        new(7, "the Frozen Spite", "Ice. The cold of a grudge kept a thousand years, and the damned frozen in it to the neck.",
            "#5a6a7a", "#1a2a3a", "#a0d0ff", DamageKind.Frost, ["hellhound", "demon_grunt", "dire_imp"], 1, 6),
        new(8, "the Howling Chasm", "Cliffs on cliffs over nothing, and the wind out of the dark below screaming.",
            "#262230", "#1a1426", "#b080ff", null, ["demon_grunt", "hellhound", "dire_imp"], 1, 7),
        new(9, "the Throne Below", "Black stone and old gold, and at the end of it the Regent's seat, where the Hells are ruled.",
            "#141010", "#2a0a08", "#ffb040", DamageKind.Fire, ["demon_grunt", "hellhound"], 1, 8),
    ];

    public static HellLevel Level(int n) => All[Math.Clamp(n, 1, Levels) - 1];

    /// <summary>The Rift lets heroes through: two Sins beside Pride are loose in the world.</summary>
    public static bool Open(CityEconomy city) => city.SinsReleased >= SinsToOpen;

    /// <summary>What the Rift says to someone who comes to it while it's still shut.</summary>
    public static string Shut(CityEconomy city) =>
        $"The Rift burns, but nothing goes through it yet: it's still sealed against the living. {(city.SinsReleased == 0 ? "Not one" : $"Only {city.SinsReleased}")} of the six Sins {(city.SinsReleased == 1 ? "is" : "are")} out in the world. When {SinsToOpen} are loose, the seal will be thin enough to step through.";

    /// <summary>The price on the hero's head in the Hells: seven million to begin with, and more for every demon they've put down.</summary>
    public static long Bounty(HellsBook b) => BaseBounty + b.Kills * 25_000L + b.WardensKilled * 250_000L + b.Sacked.Count * 1_000_000L + b.RegentFallen * 5_000_000L;

    /// <summary>The Demi-crowns a demon carries, by what it is and how deep it was.</summary>
    public static int DemiFrom(string kind, int level) => (kind switch
    {
        "imp" => 40,
        "dire_imp" or "hellhound" => 120,
        "flame_serpent" => 160,
        "demon_grunt" => 300,
        "hell_warden" => 2_500,
        "hell_regent" => 250_000,
        _ => 60,
    }) * (4 + level) / 5;

    /// <summary>What's in a colony's coffers when it's emptied.</summary>
    public static int Coffers(int level, int index) => 8_000 + 3_000 * level + 1_000 * (index % 3);

    public static string ColonyId(int level, int index) => $"hells:{level}:{index}";

    /// <summary>Demi-crowns into crowns, at the Turncoat's rate.</summary>
    public static int CrownsFor(long demi) => (int)Math.Min(int.MaxValue, demi / DemiPerCrown);

    /// <summary>The words on the posters nailed up all over the gate.</summary>
    public static string Poster(string name, HellsBook b) => $"WANTED, above every soul in the Nine Hells: {name}, who came up through the Rift. {Bounty(b):N0} Demi-crowns to whoever brings them down.";

    /// <summary>A demon colony's name, by its level and place.</summary>
    public static string ColonyName(int level, int index)
    {
        string[] fore = ["Cinder", "Gall", "Brand", "Scald", "Grue", "Hook", "Thorn", "Rack", "Soot", "Ember", "Gnash", "Vile"];
        string[] aft = ["pit", "hold", "warren", "kraal", "spire", "maw", "den", "reach", "hollow", "stack"];
        var h = (uint)(level * 7919 + index * 104729);
        return $"{fore[h % (uint)fore.Length]}{aft[h / 13 % (uint)aft.Length]}";
    }

    /// <summary>A hero stepped onto a level: the deepest they've been goes up if it's further.</summary>
    public static void Reached(HellsBook b, int level) => b.Deepest = Math.Max(b.Deepest, Math.Clamp(level, 1, Levels));

    /// <summary>A demon down: its Demi-crowns, and the price on the hero's head goes up.</summary>
    public static int Slain(HellsBook b, string kind, int level)
    {
        if (kind == "hell_warden") b.WardensKilled++;
        else b.Kills++;
        var got = DemiFrom(kind, level);
        b.Demi += got;
        return got;
    }

    /// <summary>A colony emptied: its coffers are the hero's, once.</summary>
    public static int Sack(HellsBook b, int level, int index)
    {
        var id = ColonyId(level, index);
        if (b.Sacked.Contains(id)) return 0;
        b.Sacked.Add(id);
        var got = Coffers(level, index);
        b.Demi += got;
        return got;
    }

    public static bool RegentSits(HellsBook b, int day) => day >= b.RegentBack;

    /// <summary>The Regent struck down: his treasury, and his throne stands empty a few days.</summary>
    public static int RegentDown(HellsBook b, int day)
    {
        b.RegentFallen++;
        b.RegentBack = day + RegentAway;
        var got = DemiFrom("hell_regent", Levels);
        b.Demi += got;
        return got;
    }
}
