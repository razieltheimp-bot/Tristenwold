using Tristinwold.Deviant;

namespace Tristinwold.Gameplay;

/// <summary>
/// One of the six Sins still under the Rift (Pride, Ronacse, is already out): who they are, the colour of them, the two
/// bodies they fight in, the move they're known for, and what they do to a town they come down on.
/// </summary>
public sealed record SinOf(string Id, string Name, string Sin, string Colour, string Unbound, string Signature, bool Hunts, bool ShutsTrade, string Lair,
    string Released, string Rises, string Falls, string Takes, string Harms)
{
    /// <summary>The bestiary kind of each of the two forms, and the look each is built on.</summary>
    public string Kind => $"sin_{Id}";
    public string UnboundKind => $"sin_{Id}_unbound";
    /// <summary>The trophy taken off Duragon the day this one climbed out.</summary>
    public string Sigil => $"sigil_{Id}";
    /// <summary>What the city calls it, holding a town (see <see cref="Assault.By"/>).</summary>
    public string By => Sins.Mark + Id;

    public string Plate(int level, bool unbound) => unbound ? $"{Name}, {Unbound} (level {level})" : $"{Name}, the Sin of {Sin} (level {level})";
}

/// <summary>
/// The six Sins that Duragon keeps under the Rift. Every time Duragon is killed (by anyone, the whole server agreeing),
/// the next of them climbs out, in their order: Wrath, Envy, Greed, Sloth, Gluttony, Lust. They're incomplete immortals
/// like their brother Pride: ten levels to start, and one more for every seal Pride has broken when they come out; two
/// more for each hero they beat, one more each time they're killed; no ceiling. Killed, they're back the next day.
/// </summary>
public static class Sins
{
    public const string Mark = "sin:";
    /// <summary>A killed one is back after this many days.</summary>
    public const int Down = 1;
    /// <summary>The days between one Sin's descents on a town; they go in turn, a day apart, so a town isn't hit by all of them at once.</summary>
    public const int Every = 6;
    /// <summary>The most heroes the city keeps track of as having struck Duragon in one fight.</summary>
    public const int MostFoes = 12;

    public static readonly IReadOnlyList<SinOf> All =
    [
        new("wrath", "Vharak", "Wrath", "#d8402a", "Wrath Molten", "Splitting Fury", Hunts: true, ShutsTrade: true, Lair: "crags",
            "Out of the Rift, under Duragon's falling body, climbs Vharak, the Sin of Wrath: horned, huge, in black iron that glows red at the seams. He has gone to the Crags, to his forges.",
            "The iron on him splits and runs. What stands up out of it is a giant of cooling rock with lava in every crack, and the ground smokes where he steps.",
            "Vharak goes down, and the red in his seams goes out one by one. He'll be back. Wrath always is.",
            "Vharak, the Sin of Wrath, has come down on {0} with his cleavers, and the streets are burning. The market's shut.",
            "Vharak's fires burn on in {0}."),
        new("envy", "Sythra", "Envy", "#4fb06a", "the Mirror Serpent", "Mirror Theft", Hunts: true, ShutsTrade: false, Lair: "marsh",
            "Out of the Rift slides Sythra, the Sin of Envy: long and thin in a green veil, a serpent's tail where her legs should be, and a mirror where her face should be. Nobody has seen where she went. Nobody would know her if they did.",
            "The veil tears, and the mirror shatters, and every shard of it is a scale: she uncoils a serpent of broken mirror as long as a street, the shards she has left wheeling about her, and in every piece of her is you.",
            "Sythra falls apart into shards, and every shard shows someone else. She'll be back, wearing a face you know.",
            "One of the council of {0} isn't who they were yesterday. Their face is right, and their voice. Their eyes are a mirror's. Sythra, the Sin of Envy, sits at the table.",
            "In {0}, the council does what the face at the end of the table wants, and the heroes' good name there slips a little more."),
        new("greed", "Aurgoth", "Greed", "#d9a93a", "the Golden Hoard", "The Tithe", Hunts: true, ShutsTrade: false, Lair: "hills",
            "Out of the Rift waddles Aurgoth, the Sin of Greed, broad as a strongbox in gilded plate, a lock where his heart should be and a crown of coins on his head, swinging a flail of iron keys. He has gone to count something.",
            "His hoard rises up round him and over him and melts, and what crawls out of it is a dragon of molten gold, crowned in coins and studded with stolen gems, dripping gold wherever it goes.",
            "Aurgoth goes down, and his hoard bursts out of him all over the ground: everything he took, and more besides. He'll be back for it.",
            "Aurgoth, the Sin of Greed, leans on the caravans and the market of {0}: a tithe on everything that's sold, paid to him, in gold.",
            "Aurgoth takes his tithe of {0}'s market again."),
        new("sloth", "Morvane", "Sloth", "#8a93a8", "the Fog Colossus", "The Lull", Hunts: false, ShutsTrade: true, Lair: "marsh",
            "Out of the Rift drifts Morvane, the Sin of Sloth, lying on a bed of smoke, moth-winged, eyes half closed. He went a little way, and then lay down. He won't come to you. You'll have to go to him.",
            "The smoke gathers and stands up: a colossus of fog, as tall as a house, on moth wings as wide as one, and everything near it wants very badly to sleep.",
            "Morvane sighs, and the smoke he lay on drifts apart, and he with it. He'll be back. He's in no hurry.",
            "A fog has settled over {0} and won't lift. Nobody works, nobody trades; they sit in their doorways and yawn. Morvane, the Sin of Sloth, lies over the roofs.",
            "{0} sleeps on under Morvane's fog."),
        new("gluttony", "Gorrumaw", "Gluttony", "#9c6b3c", "the Maw", "Devour", Hunts: true, ShutsTrade: false, Lair: "woods",
            "Out of the Rift heaves Gorrumaw, the Sin of Gluttony: a vast bloated ogre-thing with a little head and a second mouth across his belly, hung with chains of meat hooks. He's hungry. He's always hungry.",
            "He opens. There's no other way to say it: the mouth in his belly splits him in two, and out of him comes down on all fours a crocodile-thing as long as a barn, hung with his meat hooks, and what comes at you now is mostly maw.",
            "Gorrumaw goes down like a burst sack, and the smell is terrible. He'll be back. He'll be hungry.",
            "Gorrumaw, the Sin of Gluttony, has come down on the granaries and smokehouses of {0}, and he's eating everything. Bread's dear there now, and meat dearer.",
            "Gorrumaw eats {0}'s stores bare again; its prices soar."),
        new("lust", "Lysandre", "Lust", "#b05ad0", "the Thorn Storm", "Heartsnare", Hunts: true, ShutsTrade: false, Lair: "woods",
            "Out of the Rift steps Lysandre, the Sin of Lust, tall and lovely in violet, black horns for a crown and thorned wings folded at her back, a rose vine about one wrist and a gold-guarded rapier on her hip. She smiles at everyone she passes. Everyone smiles back.",
            "Her wings open, and she goes down on all fours and grows: a great violet cat with thorns down her spine, her bat wings wide, and a storm of thorns and petals turning about her that cuts.",
            "Lysandre falls, and the petals go on falling a while after. She'll be back. They always come back to her.",
            "The council of {0} has fallen in love. Lysandre, the Sin of Lust, sits among them, and they vote however she smiles.",
            "In {0}, the charmed council votes her way again, and the heroes' good name there slips."),
    ];

    public static SinOf? Get(string? id) => All.FirstOrDefault(s => s.Id == id);
    public static SinOf? OfKind(string? kind) => All.FirstOrDefault(s => s.Kind == kind || s.UnboundKind == kind);
    public static SinOf? OfAssault(Assault a) => a.By.StartsWith(Mark, StringComparison.Ordinal) ? Get(a.By[Mark.Length..]) : null;

    // ---- Duragon, who keeps them -------------------------------------------------------------------------------------

    /// <summary>
    /// What Duragon has become after so many deaths, each stage keeping all of those before it: the Lord of the Seven;
    /// the Risen (dusky red skin, burning eyes); the Horned (huge horns, and a second pair); the Towering (bigger, spiked
    /// bone at his shoulders); the Burning (aflame, his cloak smouldering); the Winged (great bat wings); the Hellborn
    /// (skin cracked with lava, and a burning crown).
    /// </summary>
    public static readonly string[] DuragonTitles =
        ["Duragon, Lord of the Seven", "Duragon the Risen", "Duragon the Horned", "Duragon the Towering", "Duragon the Burning", "Duragon the Winged", "Duragon the Hellborn"];

    public static int DuragonStage(int deaths) => Math.Clamp(deaths, 0, DuragonTitles.Length - 1);
    public static string DuragonTitle(int deaths) => DuragonTitles[DuragonStage(deaths)];
    /// <summary>His health and his blows, against the first time: a step more for every death, with no end to it.</summary>
    public static double DuragonMight(int deaths) => 1 + 0.15 * Math.Max(0, deaths);
    /// <summary>How much bigger he's drawn: a step at the Towering, and a little more for every death after.</summary>
    public static float DuragonScale(int deaths) => 1.45f + (deaths >= 3 ? 0.3f + 0.03f * Math.Min(10, deaths - 3) : 0);

    // ---- his chest -----------------------------------------------------------------------------------------------------

    public const string RiftForge = "deep:rift";
    static readonly string[] Pieces = ["steel_greatsword", "steel_greataxe", "dragonbone_sword", "heavy_crossbow", "steel_plate", "steel_helm", "kipine_cloak", "steel_shield"];
    static readonly (string Id, int Least, int Most)[] Riches = [("sapphire", 2, 4), ("garnet", 2, 5), ("gold_ingot", 3, 6), ("steel_ingot", 4, 8)];

    /// <summary>The crowns in it: a great many, and more the stronger he was.</summary>
    public static int ChestCrowns(int level) => 2500 + 150 * Math.Max(1, level);

    /// <summary>
    /// What's in his chest besides the crowns: sapphires, garnets, gold and steel ingots; three or four pieces off the
    /// Rift's own forge, of his level; and the sigil of the Sin his death let out, if it let one out.
    /// </summary>
    public static List<(string Id, int N)> ChestSpoils(Rng rng, int level, string? sigil)
    {
        var loot = Riches.Select(r => (r.Id, r.Least + rng.Next(r.Most - r.Least + 1))).ToList();
        for (var n = 3 + rng.Next(2); n > 0; n--)
            loot.Add((Forging.Serial(rng.Pick(Pieces), rng.NextULong(), RiftForge, "The Rift Forge", 10, level, "Duragon"), 1));
        if (sigil is not null) loot.Add((sigil, 1));
        return loot;
    }
}

/// <summary>A share of Duragon's chest owed to a hero who struck him in the fight that killed him, until they take it.</summary>
public sealed class DuragonSpoil
{
    public string Hero { get; set; } = "";
    /// <summary>Which of his deaths it's from, his level then, and the sigil of the Sin it let out ("" if none).</summary>
    public int Fall { get; set; }
    public int Level { get; set; }
    public string Sigil { get; set; } = "";
}

public sealed partial class CityEconomy
{
    /// <summary>How many of the six are out of the Rift: one more each time Duragon dies.</summary>
    public int SinsReleased { get; set; }
    /// <summary>The seals Pride had broken the day each came out: a level each, for good.</summary>
    public Dictionary<string, int> SinSeals { get; set; } = [];
    public Dictionary<string, int> SinDeaths { get; set; } = [];
    public Dictionary<string, int> SinWins { get; set; } = [];
    public Dictionary<string, int> SinBack { get; set; } = [];
    /// <summary>The day each next comes down on a town.</summary>
    public Dictionary<string, int> SinNext { get; set; } = [];
    /// <summary>Greed's hoard: every crown he's taken off a hero, until somebody kills him and it spills.</summary>
    public int SinHoard { get; set; }
    /// <summary>The heroes who've struck Duragon since he last died, and the shares of his chest not yet taken.</summary>
    public List<string> DuragonFoes { get; set; } = [];
    public List<DuragonSpoil> DuragonSpoils { get; set; } = [];

    public bool SinOut(string id) => Sins.All.Take(SinsReleased).Any(s => s.Id == id);
    public bool SinDown(string id) => SinBack.GetValueOrDefault(id) > Day;
    public int SinLevel(string id) => Drifters.Level(SinWins.GetValueOrDefault(id), SinDeaths.GetValueOrDefault(id)) + SinSeals.GetValueOrDefault(id);
    public IEnumerable<SinOf> SinsOut => Sins.All.Take(Math.Clamp(SinsReleased, 0, Sins.All.Count));
    /// <summary>Off holding a town: not at home, and not hunting.</summary>
    public Assault? SinAssault(string id) => Assaults.FirstOrDefault(a => a.By == Sins.Mark + id);

    /// <summary>The next of them out of the Rift, one level stronger for every seal Pride has broken.</summary>
    SinOf? ReleaseSin()
    {
        if (SinsReleased >= Sins.All.Count) return null;
        var s = Sins.All[SinsReleased++];
        SinSeals[s.Id] = SealsBroken;
        SinNext[s.Id] = Day + 1 + SinsReleased; // a day to find their feet, and then in turn
        News.Add(s.Released + (SealsBroken > 0 ? $" Pride had broken {SealsBroken} of the seals, and {s.Name} comes out the stronger for each." : ""));
        return s;
    }

    bool DuragonStruck(string? hero)
    {
        if (DuragonDown || hero is not { Length: > 0 and <= 60 } || DuragonFoes.Contains(hero) || DuragonFoes.Count >= Sins.MostFoes) return false;
        DuragonFoes.Add(hero);
        return true;
    }

    /// <summary>A share of the chest taken: it's gone from the city's books.</summary>
    bool SpoilsTaken(string? hero, int fall) => hero is not null && DuragonSpoils.RemoveAll(s => s.Hero == hero && s.Fall == fall) > 0;

    bool SinFell(string? id, string? by)
    {
        if (Sins.Get(id) is not { } s || !SinOut(s.Id) || SinDown(s.Id)) return false;
        SinDeaths[s.Id] = SinDeaths.GetValueOrDefault(s.Id) + 1;
        SinBack[s.Id] = Day + Sins.Down;
        if (s.Id == "greed") SinHoard = 0; // it spilled
        News.Add($"{by ?? "Someone"} has brought down {s.Name}, the Sin of {s.Sin}. {s.Falls}");
        return true;
    }

    bool SinWon(string? id, string? who)
    {
        if (Sins.Get(id) is not { } s || !SinOut(s.Id)) return false;
        SinWins[s.Id] = SinWins.GetValueOrDefault(s.Id) + 1;
        News.Add($"{s.Name}, the Sin of {s.Sin}, has beaten {(who is { Length: > 0 and <= 60 } ? who : "a hero")}, and grows the stronger for it.");
        return true;
    }

    /// <summary>Crowns off a hero into Greed's hoard (a blow, or his tithe).</summary>
    bool Tithed(int crowns)
    {
        if (!SinOut("greed") || crowns <= 0) return false;
        SinHoard = Math.Min(10_000_000, SinHoard + Math.Min(crowns, 5000));
        return true;
    }

    /// <summary>
    /// The Sins' turn at the towns, in with the rest of the day's assaults: each that's out, alive and not already at one
    /// comes down on a town in its turn (only while someone's playing). Wrath besieges like his brother; the rest work
    /// their own harm on the place, every day they're there, till someone drives them off or they've had their fill.
    /// </summary>
    void TendSinAssaults(int strongest)
    {
        foreach (var a in Assaults.Where(a => Sins.OfAssault(a) is not null).ToList())
        {
            var s = Sins.OfAssault(a)!;
            if (SinDown(s.Id)) { Assaults.Remove(a); continue; }
            if (Day > a.Burned) { a.Burned = Day; SinHarm(s, a.Town, false); }
        }
        if (strongest <= 0) return;
        foreach (var s in SinsOut)
        {
            if (SinDown(s.Id) || SinAssault(s.Id) is not null || Day < SinNext.GetValueOrDefault(s.Id) || TownToAssault(3 + (ulong)s.Id.Length) is not { } town) continue;
            var a = Begin(town, s.By, $"{s.Name}, the Sin of {s.Sin}", s.Kind, SinLevel(s.Id), 0);
            SinNext[s.Id] = Day + Sins.Every;
            var place = AssaultPlace(town);
            News.Add(string.Format(s.Takes, place.Name) + $" It'll be {Gameplay.Assaults.Days} days at it, if nobody drives {(s.Id is "envy" or "lust" ? "her" : "him")} out.");
            if (s.Id == "greed" && KorrinHolds)
            {
                Tithed(500);
                News.Add("Aurgoth has struck a bargain with Korrin, who holds Tristinwold: a share of everything the Emperor takes goes into the Sin of Greed's hoard.");
            }
            SinHarm(s, town, true);
            Told(a, "begun", string.Format(s.Takes, place.Name), place);
        }
    }

    /// <summary>What one does to a town it holds, each day: a small thing, but plain to see.</summary>
    void SinHarm(SinOf s, string town, bool first)
    {
        var place = AssaultPlace(town);
        switch (s.Id)
        {
            case "wrath": FabricOf(town).Burnt += SiegeBurns; break;
            case "envy" or "lust": CouncilOf(town).Standing = Math.Max(-5, CouncilOf(town).Standing - 0.5); break;
            case "greed":
                if (town == Capital) Treasury = Math.Max(0, Treasury - 100);
                else Roads.Adjust(town, Good.Precious, -10);
                Tithed(200);
                break;
            case "gluttony":
                foreach (var g in new[] { Good.Bread, Good.Meat, Good.Fish, Good.Ale })
                    if (town == Capital) Stock[g] = 0;
                    else Roads.Adjust(town, g, -60);
                break;
        }
        if (!first) News.Add(string.Format(s.Harms, place.Name));
    }

    /// <summary>A Sin's hold on a town run its course: it's had what it came for, and goes.</summary>
    void SinLeft(Assault a, SinOf s)
    {
        if (s.Id == "wrath") FabricOf(a.Town).Burnt += SackBurns;
        News.Add($"{s.Name} has had {(s.Id is "envy" or "lust" ? "her" : "his")} fill of {AssaultPlace(a.Town).Name}, and gone. Nobody drove {(s.Id is "envy" or "lust" ? "her" : "him")} out.");
    }
}
