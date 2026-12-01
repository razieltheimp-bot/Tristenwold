using System.Text.Json.Serialization;

namespace Tristinwold.Gameplay;

/// <summary>The six marks of what a hero is made of, as the old books have them.</summary>
public enum AbilityScore { Strength, Dexterity, Constitution, Intelligence, Wisdom, Charisma }

/// <summary>
/// A hero's ability scores. Each starts at 10, with a few more where their class leans (a barbarian's arm, a wizard's
/// head), and every level brings two points to put where the hero likes. Every point over 10 does a little: never
/// much, but it tells over a long road. Points spent are kept with the hero; what's left is worked out from the level,
/// so a hero from before there were scores has two for every level they'd already reached.
/// </summary>
public static class AbilityScores
{
    public const int Base = 10, PointsPerLevel = 2;

    public static readonly IReadOnlyList<AbilityScore> All = Enum.GetValues<AbilityScore>();

    /// <summary>Three letters for each, as on a character sheet.</summary>
    public static string Short(AbilityScore s) => s.ToString()[..3].ToUpperInvariant();

    /// <summary>
    /// What a class starts with over 10, five points in all for every class: the scores its way of fighting leans on.
    /// The first named is its main one, the second the next (the order a hero who doesn't choose spends in).
    /// </summary>
    public static IReadOnlyList<(AbilityScore Score, int By)> Spread(string discipline) => discipline switch
    {
        "MartialArtist" => [(AbilityScore.Dexterity, 2), (AbilityScore.Wisdom, 2), (AbilityScore.Strength, 1)],
        "Barbarian" => [(AbilityScore.Strength, 3), (AbilityScore.Constitution, 2)],
        "Paladin" => [(AbilityScore.Strength, 2), (AbilityScore.Charisma, 2), (AbilityScore.Constitution, 1)],
        "Ranger" => [(AbilityScore.Dexterity, 3), (AbilityScore.Wisdom, 2)],
        "Thief" => [(AbilityScore.Dexterity, 3), (AbilityScore.Intelligence, 2)],
        "Assassin" => [(AbilityScore.Dexterity, 3), (AbilityScore.Intelligence, 2)],
        "Wizard" => [(AbilityScore.Intelligence, 3), (AbilityScore.Wisdom, 2)],
        "Warlock" => [(AbilityScore.Charisma, 3), (AbilityScore.Intelligence, 2)],
        "Sorcerer" => [(AbilityScore.Intelligence, 3), (AbilityScore.Charisma, 2)],
        "Poet" => [(AbilityScore.Charisma, 3), (AbilityScore.Dexterity, 2)],
        "Scribe" => [(AbilityScore.Intelligence, 3), (AbilityScore.Charisma, 2)],
        "Musician" => [(AbilityScore.Charisma, 3), (AbilityScore.Dexterity, 2)],
        "Alchemist" => [(AbilityScore.Intelligence, 3), (AbilityScore.Constitution, 2)],
        "EtherAeronaut" => [(AbilityScore.Intelligence, 2), (AbilityScore.Dexterity, 2), (AbilityScore.Constitution, 1)],
        "Saboteur" => [(AbilityScore.Dexterity, 2), (AbilityScore.Intelligence, 2), (AbilityScore.Constitution, 1)],
        "Stormdruid" => [(AbilityScore.Wisdom, 3), (AbilityScore.Intelligence, 2)],
        "Shapeshifter" => [(AbilityScore.Wisdom, 2), (AbilityScore.Strength, 2), (AbilityScore.Constitution, 1)],
        "Spiritcaller" => [(AbilityScore.Wisdom, 3), (AbilityScore.Charisma, 2)],
        _ => [(AbilityScore.Strength, 2), (AbilityScore.Constitution, 2), (AbilityScore.Wisdom, 1)],
    };

    /// <summary>The two scores a class leans on most, main one first.</summary>
    public static (AbilityScore Main, AbilityScore Next) Leans(string discipline) => (Spread(discipline)[0].Score, Spread(discipline)[1].Score);

    /// <summary>What it costs to have a class's guild master unpick every point spent, and start again: more, the further along the hero is.</summary>
    public static int RespecFee(int level) => 30 * Math.Max(1, level);

    // ---- what each point does -------------------------------------------------------------------------------------
    // Each is worked out from the points over 10 (a score under 10 takes as much away), in one place each.

    static double Pct(Hero h, AbilityScore s, double each, double least = 0.25) => Math.Max(least, 1 + each * h.Over(s));

    /// <summary>Strength: 3% harder with a weapon in hand, blade or fist.</summary>
    public static double Melee(Hero h) => Pct(h, AbilityScore.Strength, 0.03);
    /// <summary>Dexterity: 3% harder with a bow or crossbow, a point more chance of a critical, and a point of chance to slip a blow entirely.</summary>
    public static double Bow(Hero h) => Pct(h, AbilityScore.Dexterity, 0.03);
    public static double Crit(Hero h) => h.Over(AbilityScore.Dexterity);
    public static double Dodge(Hero h) => Math.Clamp(h.Over(AbilityScore.Dexterity) / 100.0, 0, 0.3);
    /// <summary>And quieter on the feet: what would notice the hero has to be this much nearer (2% a point, to at most two fifths nearer).</summary>
    public static double Noticed(Hero h) => Math.Clamp(1 - 0.02 * h.Over(AbilityScore.Dexterity), 0.6, 1.2);
    /// <summary>Constitution: 4% more health, and 3% quicker getting the wind back.</summary>
    public static double Health(Hero h) => Pct(h, AbilityScore.Constitution, 0.04);
    public static double StaminaBack(Hero h) => Pct(h, AbilityScore.Constitution, 0.03);
    /// <summary>Intelligence: 3% harder spells, and 3% more mana.</summary>
    public static double Spells(Hero h) => Pct(h, AbilityScore.Intelligence, 0.03);
    public static double Mana(Hero h) => Pct(h, AbilityScore.Intelligence, 0.03);
    /// <summary>Wisdom: 3% quicker mana back, 3% more from every heal, 2 points of magic turned aside, and an eye for what hides (5% further).</summary>
    public static double ManaBack(Hero h) => Pct(h, AbilityScore.Wisdom, 0.03);
    public static double Healing(Hero h) => Pct(h, AbilityScore.Wisdom, 0.03);
    public static double Ward(Hero h) => 2 * h.Over(AbilityScore.Wisdom);
    public static double Spotting(Hero h) => Pct(h, AbilityScore.Wisdom, 0.05);
    /// <summary>Charisma: a point better at every shop, buying (less asked) and selling (more paid); 3% more from every good word; 3% less to take people on; 2% harder blows from the company.</summary>
    public static double Sells(Hero h) => Pct(h, AbilityScore.Charisma, 0.01, 0.5);
    public static double Buys(Hero h) => Math.Clamp(1 - 0.01 * h.Over(AbilityScore.Charisma), 0.5, 1.5);
    public static double Repute(Hero h) => Pct(h, AbilityScore.Charisma, 0.03);
    public static double Hires(Hero h) => Math.Clamp(1 - 0.03 * h.Over(AbilityScore.Charisma), 0.4, 1.5);
    public static double Company(Hero h) => Pct(h, AbilityScore.Charisma, 0.02);

    /// <summary>A price for taking someone on, with the hero's way with people.</summary>
    public static int Hire(Hero h, int crowns) => Math.Max(1, (int)Math.Round(crowns * Hires(h)));

    /// <summary>What a score does for this hero now, in plain words.</summary>
    public static string Effect(Hero h, AbilityScore s)
    {
        string P(double mult) => $"{(mult >= 1 ? "+" : "")}{Math.Round((mult - 1) * 100):0}%";
        var over = h.Over(s);
        return s switch
        {
            AbilityScore.Strength => $"{P(Melee(h))} damage with a weapon or fists.",
            AbilityScore.Dexterity => $"{P(Bow(h))} damage with a bow or crossbow, {(over >= 0 ? "+" : "")}{Crit(h):0}% chance of a critical, {Dodge(h) * 100:0}% chance to slip a blow, and foes must come {Math.Round((1 - Noticed(h)) * 100):0}% nearer to notice you.",
            AbilityScore.Constitution => $"{P(Health(h))} health, {P(StaminaBack(h))} stamina back.",
            AbilityScore.Intelligence => $"{P(Spells(h))} spell damage, {P(Mana(h))} mana.",
            AbilityScore.Wisdom => $"{P(ManaBack(h))} mana back, {P(Healing(h))} healing, {(over >= 0 ? "+" : "")}{Ward(h):0} magic resistance, and you pick out what hides {P(Spotting(h))} further off.",
            _ => $"{P(Sells(h))} on what shops pay you, {P(Buys(h))} on what they ask, {P(Repute(h))} to every good word, {P(Hires(h))} to take people on, {P(Company(h))} damage from your company.",
        };
    }
}

public sealed partial class Hero
{
    /// <summary>Points put into each ability score by the hero, by its name. Missing in an older save: none yet.</summary>
    public Dictionary<string, int> Trained { get; set; } = [];

    /// <summary>A score as it stands: 10, the class's lean, and what the hero has put in.</summary>
    public int Score(AbilityScore s) =>
        AbilityScores.Base + AbilityScores.Spread(Discipline).Where(x => x.Score == s).Sum(x => x.By) + Trained.GetValueOrDefault(s.ToString());

    /// <summary>How far over 10 a score is (under 10, how far under).</summary>
    public int Over(AbilityScore s) => Score(s) - AbilityScores.Base;

    /// <summary>Ability points spent so far.</summary>
    [JsonIgnore] public int StatSpent => Trained.Values.Where(n => n > 0).Sum();

    /// <summary>Ability points to spend: two for every level past the first, less those spent.</summary>
    [JsonIgnore] public int StatPoints => Math.Max(0, AbilityScores.PointsPerLevel * (Level - 1) - StatSpent);

    /// <summary>A point into a score, if there's one to spend.</summary>
    public bool Train(AbilityScore s)
    {
        if (StatPoints <= 0) return false;
        Trained[s.ToString()] = Trained.GetValueOrDefault(s.ToString()) + 1;
        return true;
    }

    /// <summary>Every point spent back to spend again (a guild master's work). Returns how many came back.</summary>
    public int Untrain()
    {
        var back = StatSpent;
        Trained.Clear();
        return back;
    }

    /// <summary>Spends whatever's to spend by the class's lean: turn and turn about between its two main scores (the bot's rule, and anyone's who'd rather not choose).</summary>
    public int TrainByLean()
    {
        var (main, next) = AbilityScores.Leans(Discipline);
        var spent = 0;
        while (StatPoints > 0)
        {
            var pick = Trained.GetValueOrDefault(main.ToString()) <= Trained.GetValueOrDefault(next.ToString()) ? main : next;
            Train(pick);
            spent++;
        }
        return spent;
    }
}
