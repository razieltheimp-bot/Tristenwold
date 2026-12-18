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

/// <summary>A place in the Regent's legions: fodder for the front of the line, a legionary, a hellblade, and a warden of the Hells.</summary>
public enum LegionRank { None, Fodder, Legionary, Hellblade, Warden, Captain }

/// <summary>How a raid the legion sent the hero on came out, and (a captain's to say) what's done with the town it fell on.</summary>
public enum RaidEnd { Burned, Tithed, CalledOff }

/// <summary>A muster the legion has sent the hero on: the level the rebels are camped on, and whether they've been put down.</summary>
public sealed class HellMuster
{
    public int Level { get; set; }
    public bool Done { get; set; }
}

/// <summary>A hold of the hero's own in the Hells: a colony raised on one of the nine levels.</summary>
public sealed class HellHold
{
    public int Level { get; set; }
    public string Name { get; set; } = "";
    public int Founded { get; set; }
    /// <summary>The day its strongbox was last emptied.</summary>
    public int Collected { get; set; }
}

/// <summary>A hero's dealings with the Nine Hells: their Demi-crowns, how deep they've been, and what they've done down there.</summary>
public sealed class HellsBook
{
    /// <summary>
    /// What the Hells think of the hero, from -5 to +5 (see <see cref="ReputationBook"/>). Nobody down there likes a
    /// living soul who walked in through the Rift: it starts at the bottom, and is built up from there.
    /// </summary>
    public double Regard { get; set; } = Hells.StrangerRegard;
    /// <summary>The price on the hero's head in the Hells, in Demi-crowns: nothing until they draw blood down there.</summary>
    public long Wanted { get; set; }
    /// <summary>They've been told, once, how the Hells take them (heroes who went down before any of this are told on their next visit).</summary>
    public bool Met { get; set; }
    /// <summary>Service in the Regent's legions: the rank, the musters served, and the one they're on now.</summary>
    public LegionRank Rank { get; set; }
    public int Musters { get; set; }
    public int Dismissals { get; set; }
    public HellMuster? Muster { get; set; }
    /// <summary>A captain's platoon: whether it's formed up behind them (theirs to call up or stand down).</summary>
    public bool PlatoonOut { get; set; }
    /// <summary>The raid on the land above the legion has sent them on (its id; "" for none), and a captain's orders for the town it falls on.</summary>
    public string Raid { get; set; } = "";
    public RaidEnd RaidOrder { get; set; }
    /// <summary>Raids marched on the land above, and how many of them as their captain.</summary>
    public int Raids { get; set; }
    public int RaidsLed { get; set; }
    /// <summary>Seats on the councils of the Hells' colonies: the colony, and the day its share was last drawn.</summary>
    public Dictionary<string, int> Seats { get; set; } = [];
    /// <summary>The holds the hero has raised, one to a level at most.</summary>
    public List<HellHold> Holds { get; set; } = [];
    /// <summary>The day tribute was last left at each demon colony's fire, by colony id.</summary>
    public Dictionary<string, int> Tribute { get; set; } = [];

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
/// demon colonies.
///
/// Nobody down there likes a living soul who walked in through the Rift (the hero stands at -5 with all of them from
/// the first step), but nobody goes for them either: nothing living has ever come in that way, and they don't know
/// what to make of it. From there it's the hero's to build. They can take the brand and serve in the Regent's legions
/// against the Unbowed, the colonies that have risen against him; leave tribute at a colony's fire; and raise a hold
/// of their own on any level they've reached. Or they can draw blood: every demon put down puts a price on the
/// hero's head in Demi-crowns, and from then on every demon in the nine comes for it, and hunters with them, until
/// it's paid off or collected.
/// </summary>
public static class Hells
{
    public const int Levels = 9;
    /// <summary>Sins out in the world (Pride not counted) before the Rift lets anyone through.</summary>
    public const int SinsToOpen = 2;
    /// <summary>Where a living soul stands with the Hells the moment they step through.</summary>
    public const double StrangerRegard = ReputationBook.Least;
    /// <summary>The price a demon's death puts on the hero: so many times what it carried. And a colony's coffers, so many times over.</summary>
    public const int PriceTimes = 10, SackTimes = 5;
    /// <summary>What a death costs the hero in the Hells' regard: one of the many, a warden, a colony robbed.</summary>
    public const double KillRegard = -0.25, WardenRegard = -1, SackRegard = -2;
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

    /// <summary>The price on the hero's head in the Hells: nothing, until they draw blood down there.</summary>
    public static long Bounty(HellsBook b) => Math.Max(0, b.Wanted);
    /// <summary>There's a price on them: every demon in the nine is after it.</summary>
    public static bool Hunted(HellsBook b) => b.Wanted > 0;
    /// <summary>What putting down a demon of this kind adds to the price.</summary>
    public static long PriceFor(string kind, int level) => (long)DemiFrom(kind, level) * PriceTimes;

    public static void Move(HellsBook b, double by) => b.Regard = Math.Clamp(b.Regard + by, ReputationBook.Least, ReputationBook.Most);

    /// <summary>How the Hells take the hero, in a few words.</summary>
    public static string Standing(HellsBook b) => $"{ReputationBook.Word(b.Regard)} here ({ReputationBook.Number(b.Regard)})";

    /// <summary>A price put on the hero: the legion strikes its own off the rolls for it. Whether it did.</summary>
    static bool Price(HellsBook b, long demi)
    {
        if (demi <= 0) return false;
        b.Wanted += demi;
        b.Seats.Clear(); // no council keeps a seat for someone with a price on them
        if (b.Rank == LegionRank.None) return false;
        (b.Rank, b.Muster, b.Raid, b.PlatoonOut) = (LegionRank.None, null, "", false);
        b.Dismissals++;
        return true;
    }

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

    /// <summary>The words on the posters nailed up all over the gate, once there's a price to put on them.</summary>
    public static string Poster(string name, HellsBook b) => $"WANTED in all Nine Hells: {name}, who came up through the Rift and drew blood. {Bounty(b):N0} Demi-crowns to whoever brings them down.";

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

    /// <summary>A demon down: its Demi-crowns, a price on the hero's head (or a higher one), and the Hells think the worse of them.</summary>
    public static int Slain(HellsBook b, string kind, int level)
    {
        if (kind == "hell_warden") b.WardensKilled++;
        else b.Kills++;
        var got = DemiFrom(kind, level);
        b.Demi += got;
        Price(b, PriceFor(kind, level));
        Move(b, kind == "hell_warden" ? WardenRegard : KillRegard);
        return got;
    }

    /// <summary>One of the Unbowed down, on a muster: its Demi-crowns, and no price for it. The Regent wants them dead.</summary>
    public static int RebelSlain(HellsBook b, string kind, int level)
    {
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
        Price(b, (long)got * SackTimes);
        Move(b, SackRegard);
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
        Price(b, PriceFor("hell_regent", Levels));
        b.Regard = ReputationBook.Least;
        return got;
    }

    // ---- the price, paid or collected ----

    /// <summary>What Skrell takes to make a price go away: the price, and a fifth on top for the clerk he knows.</summary>
    public const double TurncoatsCut = 0.2;
    public static long BloodPrice(HellsBook b) => (long)Math.Ceiling(Bounty(b) * (1 + TurncoatsCut));

    /// <summary>Pays the price off through Skrell, if there are the Demi-crowns for it: what it cost, or null.</summary>
    public static long? PayBloodPrice(HellsBook b)
    {
        if (!Hunted(b)) return null;
        var cost = BloodPrice(b);
        if (b.Demi < cost) return null;
        b.Demi -= cost;
        b.Wanted = 0;
        return cost;
    }

    /// <summary>
    /// The hero brought down in the Hells with a price on them: whoever did it takes the Demi-crowns off them, up to
    /// the price, and the price comes down by what was taken. What they took.
    /// </summary>
    public static long Collected(HellsBook b)
    {
        if (!Hunted(b)) return 0;
        var took = Math.Min(b.Demi, b.Wanted);
        b.Demi -= took;
        b.Wanted -= took;
        return took;
    }

    /// <summary>What Skrell gives for a crown when he's selling Demi-crowns: half what he asks when he's buying them.</summary>
    public const int DemiForCrown = DemiPerCrown / 2;

    // ---- the legions ----

    public const int ToLegionary = 2, ToHellblade = 5, ToWarden = 9, ToCaptain = 14;
    /// <summary>The demons a captain of the legions has at their back.</summary>
    public const int PlatoonSize = 6;
    /// <summary>What a muster moves the Hells' regard, and what tribute at a colony's fire does (and costs).</summary>
    public const double MusterRegard = 0.5, TributeRegard = 0.25;
    /// <summary>What comes out of a colony's fire when one of the hero's own is given to it for a seat: the least of demons, at the first level.</summary>
    public const string FireBorn = "imp";
    public const int TributeCost = 2_000;

    public static bool Sworn(HellsBook b) => b.Rank != LegionRank.None;

    /// <summary>Why the legions won't have the hero, or null if they will. They take anything that'll swing a blade, liked or not.</summary>
    public static string? WhyNotLegion(HellsBook b) => Sworn(b) ? "you carry the brand already"
        : Hunted(b) ? "there's a price on your head down here, and the legion would sooner collect it"
        : null;

    public static bool Enlist(HellsBook b)
    {
        if (WhyNotLegion(b) is not null) return false;
        b.Rank = LegionRank.Fodder;
        return true;
    }

    /// <summary>What walking out on the legions costs in the Hells' regard.</summary>
    public const double DesertRegard = -1;

    /// <summary>The brand burned off: out of the legions, the muster dropped, and remembered for it.</summary>
    public static bool LeaveLegion(HellsBook b)
    {
        if (!Sworn(b)) return false;
        (b.Rank, b.Muster, b.Raid, b.PlatoonOut) = (LegionRank.None, null, "", false);
        Move(b, DesertRegard);
        return true;
    }

    /// <summary>The level the next muster is on: the gate to begin with, and a level deeper for every two served.</summary>
    public static int MusterLevel(HellsBook b) => Math.Min(Levels, 1 + b.Musters / 2);

    public static HellMuster? TakeMuster(HellsBook b)
    {
        if (!Sworn(b) || b.Muster is not null) return null;
        return b.Muster = new HellMuster { Level = MusterLevel(b) };
    }

    /// <summary>A muster's pay in Demi-crowns: more the deeper it was and the higher the rank, and a tenth over for one they think well of.</summary>
    public static int MusterPay(HellsBook b, int level) => ReputationBook.Reward(600 + 250 * level + 300 * Math.Max(0, (int)b.Rank - 1), b.Regard);

    /// <summary>The muster reported done: the pay, the Hells' regard up, and a promotion if one's due.</summary>
    public static (int Pay, LegionRank? Promoted) Report(HellsBook b)
    {
        if (!Sworn(b) || b.Muster is not { Done: true } m) return (0, null);
        var pay = MusterPay(b, m.Level);
        b.Demi += pay;
        b.Musters++;
        b.Muster = null;
        Move(b, MusterRegard);
        return (pay, Promote(b));
    }

    /// <summary>The next rank, if the musters served have earned it (one step at a time): the rank given, or null.</summary>
    static LegionRank? Promote(HellsBook b)
    {
        var next = b.Rank switch
        {
            LegionRank.Fodder when b.Musters >= ToLegionary => LegionRank.Legionary,
            LegionRank.Legionary when b.Musters >= ToHellblade => LegionRank.Hellblade,
            LegionRank.Hellblade when b.Musters >= ToWarden => LegionRank.Warden,
            LegionRank.Warden when b.Musters >= ToCaptain => LegionRank.Captain,
            _ => b.Rank,
        };
        if (next == b.Rank) return null;
        b.Rank = next;
        return next;
    }

    /// <summary>A captain: a platoon of their own, and the legion's raids on the land above are theirs to lead.</summary>
    public static bool Captain(HellsBook b) => b.Rank == LegionRank.Captain;

    /// <summary>A captain forms their platoon up behind them, or stands it down. Whether it's out now.</summary>
    public static bool Platoon(HellsBook b, bool @out) => b.PlatoonOut = @out && Captain(b);

    // ---- the legion's raids on the land above ----

    /// <summary>What a raid moves the Hells' regard, and what calling one off does: the legion doesn't forgive a captain who marches it home.</summary>
    public const double RaidRegard = 0.5, TitheRegard = 0.25, CalledOffRegard = -1;

    /// <summary>Whether the legion has the hero on this raid (they asked to be sent, and still carry the brand).</summary>
    public static bool OnRaid(HellsBook b, string? raid) => Sworn(b) && raid is { Length: > 0 } && (b.Raid == raid || b.Raid == EveryRaid);

    /// <summary>Standing orders: sent up with every raid that goes, until they say otherwise.</summary>
    public const string EveryRaid = "*";

    /// <summary>Sent up with a raid on the land above. A captain has it to lead, and says what's done with the town; anyone else marches, and the town burns.</summary>
    public static bool JoinRaid(HellsBook b, string raid, RaidEnd order = RaidEnd.Burned)
    {
        if (!Sworn(b) || raid.Length == 0) return false;
        (b.Raid, b.RaidOrder) = (raid, Captain(b) && order == RaidEnd.Tithed ? RaidEnd.Tithed : RaidEnd.Burned);
        return true;
    }

    /// <summary>The raid's over without them (somebody else broke it, or it ran its course): nothing owed either way.</summary>
    public static void RaidOver(HellsBook b) => b.Raid = "";

    /// <summary>A raid's pay in Demi-crowns: more for rank, half as much again for the one who led it, half for a town left standing.</summary>
    public static int RaidPay(HellsBook b, RaidEnd how) => how == RaidEnd.CalledOff ? 0
        : ReputationBook.Reward((int)((2_000 + 500 * (int)b.Rank) * (Captain(b) ? 1.5 : 1) * (how == RaidEnd.Tithed ? 0.5 : 1)), b.Regard);

    /// <summary>
    /// The raid they were sent on, done: the town burned, or (a captain's choice) bled of a tithe and left standing, or
    /// marched home with nothing. A raid that took its town counts as a muster served. The pay, and a promotion if one's due.
    /// </summary>
    public static (int Pay, LegionRank? Promoted) RaidDone(HellsBook b, RaidEnd how)
    {
        if (!Sworn(b) || b.Raid.Length == 0) return (0, null);
        if (how != RaidEnd.Burned && !Captain(b)) how = RaidEnd.Burned;
        var pay = RaidPay(b, how);
        if (b.Raid != EveryRaid) b.Raid = "";
        if (how == RaidEnd.CalledOff)
        {
            Move(b, CalledOffRegard);
            return (0, null);
        }
        b.Demi += pay;
        b.Raids++;
        if (Captain(b)) b.RaidsLed++;
        b.Musters++;
        Move(b, how == RaidEnd.Tithed ? TitheRegard : RaidRegard);
        return (pay, Promote(b));
    }

    // ---- the councils of the colonies ----

    /// <summary>How the Hells have to think of someone before a colony's council will seat them: well.</summary>
    public const double SeatRegard = 1;
    /// <summary>The most days of a seat's share a council keeps by for whoever holds it.</summary>
    public const int SeatDays = 30;

    public static bool Seated(HellsBook b, string colony) => b.Seats.ContainsKey(colony);

    /// <summary>
    /// Why a colony's council won't seat the hero, or null if it will: thought well of in the Hells, and with one of
    /// their own to give to this colony's fire. The seat's price is an apprentice or a squire, sacrificed there; what
    /// comes out of the fire is a demon, new-made, that serves whoever gave it.
    /// </summary>
    public static string? WhyNoSeat(HellsBook b, string colony, int apprentices = 1) => Seated(b, colony) ? "You sit at this table already."
        : Hunted(b) ? "No council seats someone with a price on their head."
        : b.Sacked.Contains(colony) ? "You emptied this colony's coffers. Its council remembers."
        : b.Regard < SeatRegard ? $"A council seats those the Hells think well of ({ReputationBook.Number(SeatRegard)} or better). You're {Standing(b)}."
        : apprentices <= 0 ? "A seat at this fire is paid for in the living: an apprentice or a squire of yours, given to it. You've none with you."
        : null;

    public static bool TakeSeat(HellsBook b, string colony, int day)
    {
        if (WhyNoSeat(b, colony) is not null) return false;
        b.Seats[colony] = day;
        return true;
    }

    /// <summary>A seat's share of the colony's tithe, a day: a twentieth of what its coffers hold.</summary>
    public static int SeatShare(int level, int index) => Coffers(level, index) / 20;

    /// <summary>What the council has by for the hero: their share for every day since they last drew it, a month of it at most.</summary>
    public static long SeatOwed(HellsBook b, int level, int index, int day) =>
        b.Seats.TryGetValue(ColonyId(level, index), out var last) ? (long)SeatShare(level, index) * Math.Clamp(day - last, 0, SeatDays) : 0;

    public static long DrawSeat(HellsBook b, int level, int index, int day)
    {
        var owed = SeatOwed(b, level, index, day);
        if (owed <= 0) return 0;
        b.Seats[ColonyId(level, index)] = day;
        b.Demi += owed;
        return owed;
    }

    static readonly string[] Elders = ["Morrgh", "Ysska", "Old Vetch", "Krauln", "Thessit", "Burr-of-Ash", "Dram", "Ixol", "Hagra", "Sull the Lesser", "Venn", "Oghma Split-Horn"];

    /// <summary>The three who sit on a colony's council, the same for everyone.</summary>
    public static IReadOnlyList<string> Council(int level, int index)
    {
        var first = (level * 5 + index * 3) % Elders.Length;
        return [Elders[first], Elders[(first + 4) % Elders.Length], Elders[(first + 7) % Elders.Length]];
    }

    public static string RankTitle(LegionRank rank) => rank switch
    {
        LegionRank.Fodder => "fodder of the legions",
        LegionRank.Legionary => "a legionary of the Hells",
        LegionRank.Hellblade => "a hellblade of the legions",
        LegionRank.Warden => "a warden of the Hells",
        LegionRank.Captain => "a captain of the Regent's legions",
        _ => "",
    };

    public static string NextStep(HellsBook b) => b.Rank switch
    {
        LegionRank.None => "The legions take anything that will swing a blade. See the muster-captain at the gate.",
        LegionRank.Fodder => $"{ToLegionary} musters served make a legionary ({b.Musters} so far).",
        LegionRank.Legionary => $"{ToHellblade} musters make a hellblade ({b.Musters} so far).",
        LegionRank.Hellblade => $"{ToWarden} musters make a warden of the Hells ({b.Musters} so far).",
        LegionRank.Warden => $"{ToCaptain} musters make a captain, with a platoon at your back and the raids on the land above to lead ({b.Musters} so far).",
        _ => "There's no rank above captain but the Regent's.",
    };

    /// <summary>Why tribute can't be left at this colony's fire today, or null if it can.</summary>
    public static string? WhyNoTribute(HellsBook b, string colony, int day) => Hunted(b) ? "Nobody takes tribute from someone with a price on them."
        : b.Sacked.Contains(colony) ? "You emptied their coffers. They'll take nothing more from you."
        : b.Tribute.TryGetValue(colony, out var last) && last >= day ? "They've had your tribute today. Come back tomorrow."
        : b.Demi < TributeFor(b, colony) ? $"Tribute is {TributeCost:N0} Demi-crowns, and you have {b.Demi:N0}."
        : null;

    /// <summary>What tribute costs at this colony's fire: nothing where the hero sits on the council, which speaks for its own.</summary>
    public static int TributeFor(HellsBook b, string colony) => Seated(b, colony) ? 0 : TributeCost;

    public static bool GiveTribute(HellsBook b, string colony, int day)
    {
        if (WhyNoTribute(b, colony, day) is not null) return false;
        b.Demi -= TributeFor(b, colony);
        b.Tribute[colony] = day;
        Move(b, TributeRegard);
        return true;
    }

    // ---- a hold of the hero's own ----

    /// <summary>The most days' takings a hold's strongbox keeps.</summary>
    public const int HoldDays = 30;
    /// <summary>How much of a hold's takings each point of the Hells' regard is worth, either way.</summary>
    public const double HoldPerPoint = 0.06;

    public static HellHold? HoldOn(HellsBook b, int level) => b.Holds.FirstOrDefault(h => h.Level == level);

    /// <summary>What the ground and the building of a hold cost in Demi-crowns: more the deeper, and more for someone the Hells think little of.</summary>
    public static int HoldCost(int level, double regard) => (int)Math.Round((100_000 + 20_000 * Math.Clamp(level, 1, Levels)) * ReputationBook.BuyFactor(regard) / 100) * 100;

    /// <summary>What a hold on this level takes in a day, in Demi-crowns, before what the Hells think of its owner.</summary>
    public static int HoldIncome(int level) => 2_000 + 400 * Math.Clamp(level, 1, Levels);

    public static string? WhyNoHold(HellsBook b, int level) => HoldOn(b, level) is not null ? "You've a hold on this level already."
        : Hunted(b) ? "Nobody will sell ground to someone with a price on their head. Settle it first."
        : b.Demi < HoldCost(level, b.Regard) ? $"The ground and the building of it come to {HoldCost(level, b.Regard):N0} Demi-crowns, and you have {b.Demi:N0}."
        : null;

    public static HellHold? FoundHold(HellsBook b, int level, string company, int day)
    {
        if (WhyNoHold(b, level) is not null) return null;
        b.Demi -= HoldCost(level, b.Regard);
        var hold = new HellHold { Level = level, Name = HoldName(company, level), Founded = day, Collected = day };
        b.Holds.Add(hold);
        return hold;
    }

    /// <summary>What's waiting in a hold's strongbox: a day's takings for every day since it was emptied, as the Hells think of its owner now.</summary>
    public static long HoldTakings(HellHold h, double regard, int day) =>
        (long)Math.Round(HoldIncome(h.Level) * (double)Math.Clamp(day - h.Collected, 0, HoldDays) * (1 + HoldPerPoint * Math.Clamp(regard, ReputationBook.Least, ReputationBook.Most)));

    /// <summary>The strongbox emptied into the hero's purse: what was in it. Nothing while there's a price on them: the wardens sit on it.</summary>
    public static long CollectHold(HellsBook b, HellHold h, int day)
    {
        if (Hunted(b)) return 0;
        var got = HoldTakings(h, b.Regard, day);
        b.Demi += got;
        h.Collected = day;
        return got;
    }

    /// <summary>A hold's name: the kind of name the demons give their own, picked by whose it is.</summary>
    public static string HoldName(string company, int level)
    {
        uint h = 2166136261;
        foreach (var c in company) h = (h ^ c) * 16777619;
        return ColonyName(level, 100 + (int)(h % 900));
    }
}
