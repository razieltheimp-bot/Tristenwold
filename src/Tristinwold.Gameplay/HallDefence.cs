namespace Tristinwold.Gameplay;

/// <summary>What one of the townsfolk (or a colony's settlers) does when trouble comes into the street.</summary>
public enum Defender
{
    /// <summary>Grabs a tool or a blade and goes at it, if it's close; throws whatever's to hand if not.</summary>
    Fights,
    /// <summary>Throws stones, bottles, whatever's to hand, from a safe way off; runs if it comes for them.</summary>
    Throws,
    /// <summary>Patches the hero up while they fight.</summary>
    Heals,
    /// <summary>Takes cover: the young, the old, the captive.</summary>
    Cowers,
    /// <summary>A guard on the beat: runs straight at it and stays on it.</summary>
    Guards,
}

/// <summary>Who stands in a hero's hall when trouble comes: what they're called, how they look, and what they fight like.</summary>
/// <param name="Kind">What they fight as (see <see cref="Bestiary"/>): a pupil's fists, an apprentice's fire, a squire's blade.</param>
/// <param name="Look">How they're dressed.</param>
/// <param name="Title">What they're called ("Disciple of Mira's Monastery").</param>
/// <param name="How">How they go at it, for the news.</param>
public sealed record HallFighter(string Kind, string Look, string Title, string How);

/// <summary>
/// A hero's hall keeps its own ground. Every hall but a colony (which has its guards and its settlers) has people
/// in it who can fight, each in its own way: a monastery's disciples with their fists and staves, a spire's
/// apprentices casting fire, a fight club's brawlers, a thieves' guild's knives, a lodge's bows, a chapel's
/// acolytes in mail, a playhouse's players with whatever's in the props box. Anything that comes onto its grounds,
/// or comes after its founder or one of its guild there, they go at; and its founder or its guild can take one of
/// them along for a while, to fight at their side.
/// </summary>
public static class HallDefence
{
    /// <summary>How far past its fence a hall's people go after something.</summary>
    public const double Range = 16;
    /// <summary>How many of its people stand ready to fight, at most.</summary>
    public const int MostFighters = 4;
    /// <summary>How long one of them goes along with a hero (seconds); how long before another can be asked.</summary>
    public const double EscortSeconds = 600, EscortRest = 240;
    /// <summary>How long before a fallen fighter's place is filled again (seconds).</summary>
    public const double Replace = 120;
    /// <summary>How near the hall a hero has to be to come to its people's help, or theirs to them.</summary>
    public const double BesideRange = 45;

    /// <summary>How many of a hall's people stand ready to fight: one for every two who work there (a colony has guards instead).</summary>
    public static int Fighters(Hall h) => h.Kind == HallKind.Colony || h.Members <= 0 ? 0 : Math.Clamp((h.Members + 1) / 2, 1, MostFighters);

    /// <summary>Who a hall's fighters are, by the kind of hall.</summary>
    public static HallFighter Fighter(HallKind kind) => kind switch
    {
        HallKind.Monastery => new("pupil", "priest", "Disciple", "with fists and staves"),
        HallKind.Spire => new("apprentice", "scholar", "Apprentice", "with fire from their hands"),
        HallKind.FightClub => new("watchman", "warmaster", "Brawler", "with their bare fists"),
        HallKind.ThievesGuild => new("protege", "velvet", "Knife", "with knives, quick and low"),
        HallKind.HuntingLodge => new("understudy", "hunter", "Hunter", "with bows from the yard"),
        HallKind.Chapel => new("squire", "priest", "Acolyte", "in mail, with maces"),
        HallKind.Playhouse => new("understudy", "drinker", "Player", "with whatever's in the props box"),
        _ => new("watchman", "worker", "Hand", "with whatever's to hand"),
    };

    /// <summary>How tough a hall's fighters are: as the hero they fight beside, and the better for a monastery's teaching or a fight club's bouts.</summary>
    public static double Danger(Hall h, int heroLevel) =>
        (1 + (Math.Max(1, heroLevel) - 1) * 0.12) * (1 + (h.Kind is HallKind.Monastery or HallKind.FightClub ? 0.05 : 0.02) * Math.Clamp(h.Prowess, 0, 10));

    /// <summary>How tough one of the founder's own company is, posted on watch at their hall: by their own level, and a little over the hall's hands for it.</summary>
    public static double WatchDanger(int level) => (1 + (Math.Max(1, level) - 1) * 0.12) * 1.15;

    /// <summary>How far past a hall's fence its watch takes notice of an armed hero; and how far off they have to get to be let be.</summary>
    public const double WatchNotice = 12, WatchLetsGo = 45;

    /// <summary>
    /// Whether a hall's watch goes for a hero: never one of its own; another hero who's ready to fight other players (or
    /// has a feud on with its founder) and is on its grounds; and, once they've turned, till that hero's put the fight
    /// away or got well clear.
    /// </summary>
    public static bool WatchTurnsOn(Hall h, string who, bool fighting, double away, double yard, bool roused) =>
        h.Kind != HallKind.Colony && !OneOfUs(h, who) && fighting && away < yard + (roused ? WatchLetsGo : WatchNotice);

    /// <summary>Whether a hall's people count a hero as one of their own: its founder, or one on its guild's rolls.</summary>
    public static bool OneOfUs(Hall h, string who) =>
        h.Owner.Equals(who, StringComparison.OrdinalIgnoreCase) || PlayerGuilds.OnRolls(h, who);

    /// <summary>Whether a hero can take one of a hall's fighters along: one of its own, with one left behind to keep it, and not again too soon.</summary>
    public static bool MayEscort(Hall h, string who, int standing, double now, double lastSent) =>
        h.Kind != HallKind.Colony && OneOfUs(h, who) && standing >= 2 && now >= lastSent + EscortRest;
}
