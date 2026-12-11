using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.World;

/// <summary>Who's out on the open water looking for a ship to take: pirates, bandits gone to sea, and barbarian raiders.</summary>
public enum RoverKind { Pirates, Bandits, Barbarians, Marines }

/// <summary>
/// A crew roaming the open sea, all of them aboard one great ship: her name, her captain, and how many hands she carries.
/// The pirates among them are the small crews of the sea-lanes (see <see cref="PirateCrew"/>), out on the open water
/// between their runs; the bandits and the barbarians are their own. The further a ship roams from Tristinwold, the
/// harder the crew aboard her, and the more there is in the captain's chest.
/// </summary>
public sealed record SeaRover(string Id, RoverKind Kind, string Crew, string Ship, string Captain, int Hands, int Level, string? PirateCrewId = null, bool Aloft = false)
{
    // ---- sky pirates -------------------------------------------------------------------------------------------------

    /// <summary>
    /// Sky pirates (<see cref="Aloft"/>): a crew in a great airship, a ship's hull slung under a gas-bag. They come for
    /// anyone flying, away from the city: a flying ship they lay alongside and board, in the air, as a crew at sea would;
    /// a skyboat's too small to board, so they shoot at her instead, and she can outrun them or put her swivel gun
    /// through their gas-bag. This many of them at most are about at once, and each second there's this chance another shows.
    /// </summary>
    public const int MostAloft = 2;
    public const double AloftOdds = 1.0 / 40;
    /// <summary>How high over the country they cruise, how fast they chase, and how fast they climb or drop to their quarry's height.</summary>
    public const float AloftCruise = 75, AloftChase = 13, AloftClimb = 6;
    /// <summary>Their guns, at a skyboat: how far they carry, how often they fire, and how often a ball goes home.</summary>
    public const double SkyShotReach = 95, SkyShotEvery = 3.5, SkyShotHits = 0.45;
    public double SkyShot => 3 + Level * 0.12;

    public static SeaRover OfTheSky(Rng rng, int heroLevel, double fromTristinwold)
    {
        var level = Math.Min(60, LevelFor(heroLevel, fromTristinwold) + 1);
        return new SeaRover($"sky:{rng.NextULong():x}", RoverKind.Pirates, rng.Pick(SkyCrews), rng.Pick(SkyShips), rng.Pick(SkyCaptains), HandsFor(level, rng), level, Aloft: true);
    }

    static readonly string[] SkyCrews = ["the Cloud Reavers", "the Gale Wolves", "the Thunder Tithe", "the High Road Company", "the Kestrels", "the Windfall Crew"];
    static readonly string[] SkyShips = ["the Thunderhead", "the Gale Widow", "the Stormcrow", "the High Gallows", "the Mare's Tail", "the Anvil Cloud", "the Long Fall", "the Wind's Ransom"];
    static readonly string[] SkyCaptains = ["Captain Ysolde Varrick", "Black-Sky Harlan", "Captain Odo Fenwright", "Mother Tempest", "Captain Ruk the Featherless", "Jessamy High-Hand", "Captain Corvane Dusk"];

    /// <summary>How many of them are about the hero at once, how far off they show, and how far off they're lost.</summary>
    public const int MostAbout = 6;
    public const double SpawnNear = 220, SpawnFar = 420, LoseAt = 650, Apart = 140;
    /// <summary>How close the hero's ship comes before a lookout sees her, and how far she has to get away to be let go.</summary>
    public const double Spots = 150, GivesUp = 280;
    /// <summary>The fewest and the most hands aboard one of them.</summary>
    public const int FewestHands = 6, MostHands = 12;

    /// <summary>A named captain's own ship, out on the water like any other (see <see cref="Seas.Flagships"/>).</summary>
    public const string FlagPrefix = "flag:";
    public string? FlagId => Id.StartsWith(FlagPrefix) ? Id[FlagPrefix.Length..] : null;

    /// <summary>One of the worst names on the water, come out in person: their own ship, and a full crew aboard her.</summary>
    public static SeaRover Under(Flagship f, int heroLevel, double fromTristinwold) =>
        new(FlagPrefix + f.Id, RoverKind.Pirates, $"{f.Captain}'s crew", f.Ship, f.Captain, MostHands, LevelFor(heroLevel, fromTristinwold));

    /// <summary>
    /// How many of them come over the rail of a crew's ship the hero's only a hand aboard (or an officer of): her own
    /// crew hold the rest at the rail.
    /// </summary>
    public int Boarders => Math.Clamp(Hands / 2, 3, 6);

    /// <summary>What they fight as: the hands, and their captain.</summary>
    public string HandKind => Kind switch { RoverKind.Pirates => "pirate", RoverKind.Bandits => "bandit", RoverKind.Marines => "marine", _ => "raider" };
    public string CaptainKind => Kind switch { RoverKind.Pirates => "pirate_captain", RoverKind.Bandits => "bandit_chief", RoverKind.Marines => "marine", _ => "raider_chief" };

    /// <summary>How they're called, said plainly: "pirates", "sea-bandits", "barbarian raiders", "company marines".</summary>
    public string Sort => Aloft ? "sky pirates" : Kind switch { RoverKind.Pirates => "pirates", RoverKind.Bandits => "sea-bandits", RoverKind.Marines => "company marines", _ => "barbarian raiders" };

    // ---- the company's marines, and Soren's own -----------------------------------------------------------------

    /// <summary>Outside the law: every crew out here but the company's marines, who hunt the rest.</summary>
    public bool Lawless => Kind != RoverKind.Marines;

    /// <summary>One of the Dread Pirate Soren's own crews: harder than the small crews of the lanes, and thick on the far water.</summary>
    public const string SorensPrefix = "soren:";
    public bool Sorens => Id.StartsWith(SorensPrefix);

    /// <summary>How many of the company's patrol ships are kept about the hero on the open sea, out of <see cref="MostAbout"/>.</summary>
    public const int Patrols = 2;
    /// <summary>How far off a patrol sees a lawless crew's ship and goes for her, how close she has to come to lay her aboard, how long the two of them fight it out, and how often it's the marines who win.</summary>
    public const double PatrolSees = 320, PatrolBoards = 18, PatrolFight = 25, PatrolWins = 0.65;
    /// <summary>The price put on the head of anyone who cuts down a patrol's crew.</summary>
    public const int MarineBounty = 300;

    /// <summary>
    /// How thick the pirates are on a stretch of sea (0 in home waters, 1 on the far water): the further from
    /// Tristinwold and the company's guns, the more of it is Soren's.
    /// </summary>
    public static double Infested(double fromTristinwold) => Math.Clamp((fromTristinwold - InfestedFrom) / (InfestedBy - InfestedFrom), 0, 1);
    public const double InfestedFrom = 1500, InfestedBy = 4500;

    /// <summary>How likely a ship met out there is one of Soren's own: now and then near home, most of them on the far water.</summary>
    public static double SorensOdds(double fromTristinwold) => 0.12 + 0.5 * Infested(fromTristinwold);

    /// <summary>One of Soren's crews, under one of the dozen captains who answer to him: two years harder than anyone else on that water, and a full crew.</summary>
    public static SeaRover OfSorens(Rng rng, int heroLevel, double fromTristinwold)
    {
        var level = Math.Min(60, LevelFor(heroLevel, fromTristinwold) + 2);
        return new SeaRover($"{SorensPrefix}{rng.NextULong():x}", RoverKind.Pirates, "Soren's reavers", rng.Pick(SorenShips), rng.Pick(SorenCaptains), Math.Clamp(HandsFor(level, rng) + 2, FewestHands, MostHands), level);
    }

    /// <summary>A patrol ship of the Brine Company: marines aboard her, out after anyone with a price on their head and every lawless crew on the water.</summary>
    public static SeaRover Patrol(Rng rng, int heroLevel, double fromTristinwold)
    {
        var level = Math.Min(60, LevelFor(heroLevel, fromTristinwold) + 1);
        return new SeaRover($"marines:{rng.NextULong():x}", RoverKind.Marines, "the Brine Company's marines", rng.Pick(PatrolShips), rng.Pick(PatrolCaptains), HandsFor(level, rng), level);
    }

    static readonly string[] SorenShips = ["the Black Tithe", "the Red Widow", "the Gibbet Crow", "the Last Bargain", "the Carrion Tide", "the Hanged Queen", "the Drowned Bell", "the Bloody Ledger", "the Reckoner's Hound", "the Salt Grave", "the Cold Mercy", "the Empty Sleeve"];
    static readonly string[] SorenCaptains = ["Red Maudlin", "Gideon Scarrow", "Mad Tamsin Vane", "One-Hand Orrick", "Silas Crowe", "Bess Gallowglass", "The Tallyman", "Jory Blackwater", "Nan Cutlass", "Dunstan the Quiet", "Old Barnaby Flense", "Kestrel Marr"];
    static readonly string[] PatrolShips = ["the Vigilant", "the Resolute", "the Company's Hand", "the Steadfast", "the Warrant", "the Harbour Queen", "the Assize", "the Long Arm", "the Unsleeping", "the Brine Justice"];
    static readonly string[] PatrolCaptains = ["Captain Aldous Pryce", "Captain Ione Harrowgate", "Captain Tobias Wren", "Captain Mercy Standish", "Captain Corwin Ashby", "Captain Petra Lund", "Captain Hale the Younger", "Captain Rosamund Keel"];

    /// <summary>How hard the crew are: the hero's own years, and more for every stretch of open water past home.</summary>
    public static int LevelFor(int heroLevel, double fromTristinwold) =>
        Math.Clamp((int)Math.Round(Math.Max(1, heroLevel) * 0.8 + Math.Max(0, fromTristinwold - 600) / 250), 1, 60);

    /// <summary>How many hands: a full crew for a great ship, and more of them the harder they are.</summary>
    public static int HandsFor(int level, Rng rng) => Math.Clamp(FewestHands + level / 4 + rng.Next(3), FewestHands, MostHands);

    /// <summary>How hard each of them hits and how much they take, for the bestiary.</summary>
    public double Danger => Northwood.DangerFor(Level);

    /// <summary>The captain's chest: crowns by the crew and their years, and a few goods off what they've taken before.</summary>
    public (int Crowns, List<(string Id, int N)> Goods) Chest(Rng rng)
    {
        var crowns = (int)Math.Round((60 + 25 * Hands + 20 * Level) * (0.8 + 0.4 * rng.NextDouble()));
        string[] stores = Kind switch
        {
            RoverKind.Pirates => ["ancient_coin", "linen", "ale", "healing_draught", "iron_dagger"],
            RoverKind.Bandits => ["linen", "leather", "bread", "healing_draught", "iron_dagger"],
            RoverKind.Marines => ["linen", "bread", "ale", "healing_draught", "iron_dagger"],
            _ => ["leather", "raw_meat", "ancient_coin", "healing_draught", "iron_dagger"],
        };
        var goods = new List<(string, int)>();
        var picks = 2 + Math.Min(3, Level / 6);
        foreach (var id in stores.OrderBy(_ => rng.NextULong()).Take(picks)) goods.Add((id, 1 + rng.Next(1 + Level / 5)));
        if (Level >= 8) goods.Add((rng.Chance(0.5) ? "rough_sapphire" : "rough_garnet", 1 + Level / 12)); // a far crew's chest has stones in it
        return (crowns, goods);
    }

    /// <summary>What she'd be as a ship of the hero's, taken as a prize: a sloop with a small crew, a pinnace, a galleon with a full one.</summary>
    public ShipSize PrizeSize => Hands <= 7 ? ShipSize.Small : Hands <= 10 ? ShipSize.Medium : ShipSize.Large;

    /// <summary>
    /// What's in her hold, off the ships they've taken: loads of goods by her crew's sort, more the harder they are (and
    /// something precious, more on a far crew's ship), and never more than she holds.
    /// </summary>
    public Dictionary<Good, int> Hold(Rng rng)
    {
        Good[] goods = Kind switch
        {
            RoverKind.Pirates => [Good.Ale, Good.Iron, Good.Leather, Good.Potions, Good.Timber],
            RoverKind.Bandits => [Good.Bread, Good.Leather, Good.Iron, Good.Ale, Good.Herbs],
            _ => [Good.Meat, Good.Fish, Good.Leather, Good.Ore, Good.Timber],
        };
        var room = SeaBook.Hulls[PrizeSize].Hold;
        var hold = new Dictionary<Good, int>();
        var loads = Math.Min(room, 6 + Level + rng.Next(6));
        hold[Good.Precious] = Math.Min(loads / 3, 1 + Level / 6); // silver, gold and gems off the ships they've taken
        for (var n = hold.Values.Sum(); n < loads; n++)
        {
            var g = goods[rng.Next(goods.Length)];
            hold[g] = hold.GetValueOrDefault(g) + 1;
        }
        return hold;
    }

    /// <summary>The strongbox below decks: the crew's share of what they've taken, which the captain's chest isn't.</summary>
    public int Plunder(Rng rng) => (int)Math.Round((80 + 30 * Level + 10 * Hands) * (0.8 + 0.4 * rng.NextDouble()));

    static readonly string[] BanditShips = ["the Gallows Bride", "the Hangman's Purse", "the Turnpike", "the Cut Purse", "the Highwayman's Widow", "the Toll-Taker", "the Black Ledger", "the Broken Wheel"];
    static readonly string[] BanditCrews = ["the Roadless Men", "the Salt Thieves", "the Sea-Footpads", "the Wet Highwaymen", "the Bilge Brotherhood", "the Tollmen of the Deep"];
    static readonly string[] BanditCaptains = ["Gentleman Harrow", "Mother Scathe", "Jack Ledgerless", "Wenna Two-Knives", "Old Dunmore", "Silas Crowe", "Red Bettony", "Ambrose the Toll"];
    static readonly string[] RaiderShips = ["the Wave-Wolf", "the Skull-Splitter", "the Grey Raven", "the Storm's Daughter", "the Iron Gull", "the Whale-Road", "the Bone-Breaker", "the Ice Maiden"];
    static readonly string[] RaiderCrews = ["the Frostmark raiders", "the Sons of Ulfgar", "the Northmen of the Skerries", "the Red Shields", "the Wolfcoats", "the Seal-Eaters"];
    static readonly string[] RaiderCaptains = ["Hrolf Ironbrow", "Sigrun Bloodaxe", "Ketil Flatnose", "Asa the Grim", "Bjarni Wolfson", "Thora Seal-Hide", "Ulf the Unwashed", "Gunnhild Stormborn"];

    /// <summary>
    /// A ship put out on the open water, by the dice: its crew, its captain, how hard they are and how many. A pirate
    /// ship is one of the small crews of the lanes that's out and about (not one licking its wounds, nor one already on
    /// the water near the hero); with none of those to hand, it's bandits or barbarians.
    /// </summary>
    public static SeaRover Muster(Rng rng, int heroLevel, double fromTristinwold, IReadOnlyCollection<string> busy, Func<PirateCrew, bool>? quiet = null)
    {
        var level = LevelFor(heroLevel, fromTristinwold);
        var hands = HandsFor(level, rng);
        var id = $"rover:{rng.NextULong():x}";
        var kind = (RoverKind)rng.Next(3);
        if (kind == RoverKind.Pirates)
        {
            var free = PirateCrew.Small.Where(c => !busy.Contains(c.Id) && quiet?.Invoke(c) != true).ToList();
            if (free.Count > 0)
            {
                var crew = rng.Pick(free);
                return new SeaRover(id, kind, crew.Name, crew.Ship, crew.Captain, hands, level, crew.Id);
            }
            kind = rng.Chance(0.5) ? RoverKind.Bandits : RoverKind.Barbarians;
        }
        return kind == RoverKind.Bandits
            ? new SeaRover(id, kind, rng.Pick(BanditCrews), rng.Pick(BanditShips), rng.Pick(BanditCaptains), hands, level)
            : new SeaRover(id, kind, rng.Pick(RaiderCrews), rng.Pick(RaiderShips), rng.Pick(RaiderCaptains), hands, level);
    }
}

/// <summary>What knocks a hull about, beyond boarders: running her aground, ramming, and coming down hard.</summary>
public static class Knocks
{
    /// <summary>A hull's left with this much when she's wrecked and towed home, or comes down in a crash.</summary>
    public const double Wrecked = 15;
    /// <summary>What the crew aboard a ship do to her hull, each of them, every second they're on her deck.</summary>
    public const double BoarderHarm = 0.35;
    /// <summary>A grappling ship coming alongside hard.</summary>
    public const double Grapple = 4;

    /// <summary>Running onto a shoal or a pier: nothing at a crawl, and more the faster she was going.</summary>
    public static double Aground(double speed) => speed <= 5 ? 0 : (speed - 5) * 1.6;

    /// <summary>Running into another ship.</summary>
    public static double Ram(double speed) => speed <= 3 ? 0 : (speed - 3) * 1.2;

    /// <summary>A skyboat coming down hard, by how fast she was falling or skidding along the ground.</summary>
    public static double Landing(double falling, double skidding) => Math.Max(falling <= 6.2 ? 0 : (falling - 6.2) * 4, skidding <= 14 ? 0 : (skidding - 14) * 2);

    /// <summary>What a crash landing costs the hero: a quarter of their health, never the last of it.</summary>
    public static double CrashHurt(double health, double most) => Math.Max(0, Math.Min(most * 0.25, health - 1));
}
