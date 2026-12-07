using System.Text.Json.Serialization;
using Tristinwold.Deviant;

namespace Tristinwold.Gameplay;

/// <summary>What a town raids another for: its stores, a tribute that forces trade its way, or the place itself.</summary>
public enum RaidAim { Supplies, Trade, Land }

/// <summary>
/// The people who run a place, for everyone on the server: its members, who's fallen, the heroes who've won a seat,
/// what the other towns make of it, what's in its purse, and what it holds over its neighbours.
/// </summary>
public sealed class TownCouncil
{
    public string Name { get; set; } = "";
    /// <summary>Its own members, by id: names, for the news.</summary>
    public Dictionary<string, string> Members { get; set; } = [];
    public HashSet<string> Fallen { get; set; } = [];
    /// <summary>The companies that have won a seat.</summary>
    public List<string> Heroes { get; set; } = [];
    /// <summary>The companies the council voted off its table: a seat lost that way isn't claimed back (see <see cref="SeatBook"/>), only asked for again.</summary>
    public HashSet<string> VotedOff { get; set; } = [];
    /// <summary>What the other towns make of this one, from -5 to 5. Raiding costs it; quiet weeks mend it.</summary>
    public double Standing { get; set; }
    public int Purse { get; set; }
    /// <summary>The places it's taken: they pay it a share of what they earn.</summary>
    public HashSet<string> Holds { get; set; } = [];
    /// <summary>The towns forced to trade its way, and the last day each one pays.</summary>
    public Dictionary<string, int> Tribute { get; set; } = [];
    public int LastRaid { get; set; } = -99;
    public int LastBanded { get; set; } = -99;
    /// <summary>A deviant at the table (see <see cref="Gameplay.Warlord"/>): scheming, or ruling.</summary>
    public Warlord? Warlord { get; set; }
    /// <summary>A deviant killed the whole council before anyone from outside had met it: whoever's named to it later is dead already.</summary>
    public bool Emptied { get; set; }
    /// <summary>The motions before it (see <see cref="Motion"/>), the last one's number, and the crowns it's voted heroes that they've still to collect.</summary>
    public List<Motion> Motions { get; set; } = [];
    public int LastMotion { get; set; }
    public Dictionary<string, int> Owed { get; set; } = [];
    /// <summary>A hero's colony: there's nobody at its table but whoever founded it (and whoever they let sit), so its founder rules it from the first day.</summary>
    public bool Colony { get; set; }
    /// <summary>It has sent raiders out. A colony that never has is left alone; one that has is fair game.</summary>
    public bool Raider { get; set; }
    /// <summary>The last few raids it sent or suffered, and how they went, newest last ("Day 12: ...").</summary>
    public List<string> Raids { get; set; } = [];

    [JsonIgnore] public IEnumerable<string> Living => Members.Where(m => !Fallen.Contains(m.Key)).Select(m => m.Value);

    /// <summary>The hero who rules here: the only one left at the table, with no deviant at it.</summary>
    [JsonIgnore] public string? Ruler => Warlord is null && Heroes.Count == 1 && (Members.Count > 0 || Emptied || Colony) && Members.Keys.All(Fallen.Contains) ? Heroes[0] : null;

    /// <summary>The raids remembered, at most this many.</summary>
    public const int RaidsKept = 6;

    public void Remember(int day, string raid)
    {
        Raids.Add($"Day {day}: {raid}");
        if (Raids.Count > RaidsKept) Raids.RemoveRange(0, Raids.Count - RaidsKept);
    }
}

public sealed partial class CityEconomy
{
    public const string Capital = "city:tristinwold";
    /// <summary>What a town has to think of a hero to hear them out, and what they have to have done there to be given a seat.</summary>
    public const double SpeakAt = 2, SeatAt = 3;
    /// <summary>The chance, each carpenters' week, that one town raids another on its own: they're mostly busy with raiders from outside.</summary>
    public const double TownRaidChance = 0.1;
    /// <summary>What a raid costs a town's name, how low a name draws the others down on it, and how much a quiet week mends.</summary>
    public const double RaidShame = 1.5, BadName = -3, QuietWeek = 0.1;
    public const double RaidKillsMember = 0.25, BandKillsMember = 0.5;
    public const int RaidEvery = 5, BandEvery = 30, TributeDays = 30, Bandmates = 3, BandBurns = 2;

    public Dictionary<string, TownCouncil> Councils { get; set; } = [];

    public TownCouncil CouncilOf(string town) => Councils.TryGetValue(town, out var c) ? c : Councils[town] = new TownCouncil();

    string TownName(string town) => Councils.TryGetValue(town, out var c) && c.Name.Length > 0 ? c.Name : Roads.Towns.TryGetValue(town, out var m) ? m.Name : PlaceName(town);

    /// <summary>What a place is called, as its council and the news call it.</summary>
    public string PlaceCalled(string town) => TownName(town);

    /// <summary>The council a place answers to (holds it), and the one it pays tribute to, if any.</summary>
    public string? Overlord(string town) => Councils.Where(c => c.Value.Holds.Contains(town)).Select(c => c.Key).Order(StringComparer.Ordinal).FirstOrDefault();
    public string? TributeTo(string town) => Councils.Where(c => c.Value.Tribute.ContainsKey(town)).Select(c => c.Key).Order(StringComparer.Ordinal).FirstOrDefault();

    /// <summary>Days before a council's raiders can go out again (0: ready).</summary>
    public int RaidWait(string town) => Math.Max(0, RaidEvery - (Day - CouncilOf(town).LastRaid));

    /// <summary>A place's council, the first time anyone comes to it: members as "id|name".</summary>
    bool Meet(string town, string? name, IEnumerable<string> members)
    {
        var c = CouncilOf(town);
        if (c.Members.Count > 0) return false;
        if (name is { Length: > 0 and <= 60 }) c.Name = name;
        foreach (var m in members.Select(m => m.Split('|', 2)).Where(m => m.Length == 2)) c.Members[m[0]] = m[1];
        // A deviant got to the head of the table before anyone from outside came: the rest of it is dead already.
        if (c.Warlord is { Rules: true } || c.Emptied) c.Fallen.UnionWith(c.Members.Keys);
        return c.Members.Count > 0;
    }

    /// <summary>A company takes a seat at a place's table.</summary>
    public bool SeatHero(string town, string hero)
    {
        var c = CouncilOf(town);
        if (c.Heroes.Contains(hero) || c.Warlord is not null) return false;
        c.Heroes.Add(hero);
        c.VotedOff.Remove(hero);
        News.Add($"{hero} has taken a seat on the council of {TownName(town)}.");
        return true;
    }

    /// <summary>A member of a council is dead. If that leaves one hero at the table, they rule.</summary>
    public bool MemberFalls(string town, string id)
    {
        var c = CouncilOf(town);
        if (!c.Members.TryGetValue(id, out var name) || !c.Fallen.Add(id)) return false;
        News.Add($"{name}, of the council of {TownName(town)}, is dead.");
        if (c.Ruler is { } ruler) News.Add($"{ruler} is the last of the council of {TownName(town)} left standing, and rules it now.");
        return true;
    }

    void FallsAtRandom(string town, Rng rng, double chance)
    {
        if (!rng.Chance(chance)) return;
        var living = Councils.GetValueOrDefault(town)?.Members.Keys.Where(k => !CouncilOf(town).Fallen.Contains(k)).Order(StringComparer.Ordinal).ToList();
        if (living is { Count: > 0 }) MemberFalls(town, rng.Pick(living));
    }

    /// <summary>A hero's colony, by the town its council is kept under.</summary>
    public Hall? ColonyAt(string town) => Settling.IsColony(town) ? Halls.Values.FirstOrDefault(h => h.Kind == HallKind.Colony && h.Town == town) : null;

    double TownSize(string town) => town == Capital ? 1 : Roads.Towns.TryGetValue(town, out var m) ? m.Size
        : ColonyAt(town) is { } h ? Math.Min(0.6, 0.15 + 0.02 * h.Members + 0.03 * GrownOf(town)) : 0.15;

    /// <summary>How much a town can put in the field: its size, and how well it's doing; a deviant's band, when one rules it; a colony's guards and walls.</summary>
    double Strength(string town) => TownSize(town) * (1.5 + Prosperity(town))
        + (Councils.GetValueOrDefault(town)?.Warlord is { Rules: true } lord ? 0.25 + 0.03 * Math.Min(lord.Level, 30) : 0)
        + (ColonyAt(town) is { } h ? 0.06 * h.Guards + (GrownOf(town) >= Settling.Walls ? 0.15 : 0) : 0);

    /// <summary>Where a place is: a town on the roads, the capital, or a hero's colony.</summary>
    (double X, double Z) WhereIs(string town) => Roads.Towns.TryGetValue(town, out var m) ? (m.X, m.Z) : ColonyAt(town) is { } h ? (h.X, h.Z) : (0, 0);

    /// <summary>Whether a colony can be raided: only once it's sent raiders out itself.</summary>
    public bool FairGame(string town) => !Settling.IsColony(town) || Councils.GetValueOrDefault(town)?.Raider == true;

    /// <summary>Its stores carried off. What's taken goes to the raiders' stores, as much as they can carry; a colony's raiders sell theirs, into its purse.</summary>
    void Sack(string from, string on)
    {
        var loot = new Dictionary<Good, double>();
        if (on == Capital)
            foreach (var g in Stock.Keys.ToList()) { loot[g] = Stock[g] * 0.25; Stock[g] -= loot[g]; }
        else if (Roads.Towns.TryGetValue(on, out var m))
        {
            m.Catch(Day);
            foreach (var g in m.Stock.Keys.ToList()) { loot[g] = m.Stock[g] * 0.45; m.Stock[g] -= loot[g]; }
            m.Raided++;
        }
        else if (ColonyAt(on) is { } colony)
        {
            // A colony's stores: near half of what's in its chest, and of its till.
            foreach (var (id, n) in colony.Chest.ToList())
                if (n - n * 55 / 100 is var taken and > 0 && (colony.Chest[id] -= taken) <= 0) colony.Chest.Remove(id);
            var till = colony.Till * 45 / 100;
            colony.Till -= till;
            CouncilOf(from).Purse += till / 2;
        }
        foreach (var (g, n) in loot)
            if (from == Capital) Stock[g] = Stock.GetValueOrDefault(g) + n / 2;
            else if (Roads.Towns.TryGetValue(from, out var theirs)) theirs.Stock[g] = theirs.Stock.GetValueOrDefault(g) + n / 2;
            else CouncilOf(from).Purse += (int)(n / 2 * (Goods.FirstOrDefault(i => i.Good == g)?.Worth ?? 3));
    }

    /// <summary>
    /// Whoever a deviant threw off a council gets their seat back, once the deviant's town no longer holds the place:
    /// it was freed, or taken by someone else, or set free by a vote. (Its death gives every seat back; see WarlordFell.)
    /// </summary>
    void ReturnSeats()
    {
        foreach (var (lordTown, c) in Councils.Where(c => c.Value.Warlord is not null).OrderBy(c => c.Key, StringComparer.Ordinal).ToList())
            foreach (var on in c.Warlord!.Thrown.Keys.Concat(c.Warlord.Ousted.Keys).Distinct().Where(t => !c.Holds.Contains(t)).Order(StringComparer.Ordinal).ToList())
            {
                var there = CouncilOf(on);
                if (there.Warlord is not null) continue; // another deviant at that table now: they wait
                var heroes = c.Warlord.ThrownOff(on).ToList();
                foreach (var hero in heroes.Where(h => !there.Heroes.Contains(h))) there.Heroes.Add(hero);
                c.Warlord.Thrown.Remove(on);
                c.Warlord.Ousted.Remove(on);
                News.Add($"{TownName(on)} is out of {c.Warlord.Name}'s hands: {string.Join(", ", heroes)} {(heroes.Count == 1 ? "has a seat" : "have their seats")} on its council back.");
            }
    }

    /// <summary>Whether a town can send out raiders yet.</summary>
    public bool MayRaid(string town) => Day - CouncilOf(town).LastRaid >= RaidEvery;

    /// <summary>One town raids another, and what came of it, for the news. Null if it can't go.</summary>
    public string? Raid(string from, string on, RaidAim aim, Rng rng, string? by = null)
    {
        if (from == on || !MayRaid(from) || TownSize(on) <= 0 || !FairGame(on)) return null;
        var (raiders, target) = (CouncilOf(from), CouncilOf(on));
        raiders.LastRaid = Day;
        raiders.Standing = Math.Max(-5, raiders.Standing - RaidShame);
        raiders.Raider = true; // a colony that sends raiders out is fair game from now on
        var (us, them) = (TownName(from), TownName(on));
        var led = by is null ? us : $"{by}, of {us},";
        string told;
        if (Strength(from) * (0.7 + rng.NextDouble() * 0.6) < Strength(on) * (0.7 + rng.NextDouble() * 0.6))
        {
            FallsAtRandom(from, rng, RaidKillsMember / 2);
            told = $"{led} sent raiders against {them} and they were beaten back.";
        }
        else
        {
            FallsAtRandom(on, rng, RaidKillsMember);
            // A place that beats the town it answers to, or pays, is out from under it.
            var thrownOff = target.Holds.Remove(from) | target.Tribute.Remove(from);
            told = aim switch
            {
                RaidAim.Trade => $"{led} raided {them} and forced a tribute out of it: {them} trades on {us}'s terms now.",
                RaidAim.Land => $"{led} raided {them} and took it: {them} answers to {us} now.",
                _ => $"{led} raided {them} and carried off its stores.",
            };
            switch (aim)
            {
                case RaidAim.Trade:
                    raiders.Tribute[on] = Day + TributeDays;
                    break;
                case RaidAim.Land:
                    foreach (var c in Councils.Values) c.Holds.Remove(on);
                    raiders.Holds.Add(on);
                    break;
                default:
                    Sack(from, on);
                    raiders.Purse += target.Purse / 2;
                    target.Purse -= target.Purse / 2;
                    break;
            }
            if (thrownOff) told += $" {us} answers to {them} no more.";
            ReturnSeats();
        }
        raiders.Remember(Day, told);
        target.Remember(Day, told);
        return told;
    }

    /// <summary>The places near a town, nearest first: the towns on the roads, the capital, and any hero's colony that's fair game.</summary>
    public IEnumerable<string> Neighbours(string town)
    {
        var (x, z) = WhereIs(town);
        var others = Roads.Towns.Values.Select(o => (o.Id, D: o.DistanceTo(x, z)))
            .Append((Id: Capital, D: Math.Sqrt(x * x + z * z)))
            .Concat(Halls.Values.Where(h => h.Kind == HallKind.Colony && FairGame(h.Town)).Select(h => (Id: h.Town, D: Math.Sqrt((h.X - x) * (h.X - x) + (h.Z - z) * (h.Z - z)))));
        return others.Where(o => o.Id != town).OrderBy(o => o.D).ThenBy(o => o.Id, StringComparer.Ordinal).Select(o => o.Id).Distinct();
    }

    /// <summary>A town with a bad name, and its neighbours have had enough: they band together and come for it.</summary>
    string? Bands(Rng rng)
    {
        foreach (var (town, c) in Councils.Where(c => c.Value.Standing <= BadName && Day - c.Value.LastBanded >= BandEvery).OrderBy(c => c.Key, StringComparer.Ordinal).ToList())
        {
            var band = Neighbours(town).Where(n => CouncilOf(n).Ruler is null).Take(Bandmates).ToList();
            if (band.Count < 2) continue;
            c.LastBanded = Day;
            c.Standing = Math.Min(5, c.Standing + 1);
            Sack(band[0], town);
            FabricOf(town).Burnt += BandBurns;
            FallsAtRandom(town, rng, BandKillsMember);
            return $"{string.Join(", ", band.Select(TownName))} have banded together against {TownName(town)}, and come down on it for what it's done.";
        }
        return null;
    }

    /// <summary>Every town's week: what each earns and owes, a run-down place getting worse, a neighbour with a grudge, or a bad name called in.</summary>
    IEnumerable<string> TownsTurn(Rng rng)
    {
        var told = new List<string>();
        TendColonyCouncils();
        var colonies = Halls.Values.Where(h => h.Kind == HallKind.Colony).Select(h => h.Town);
        foreach (var town in Roads.Towns.Keys.Append(Capital).Concat(colonies).Distinct().Order(StringComparer.Ordinal).ToList())
        {
            var c = CouncilOf(town);
            var earned = (int)(100 * TownSize(town) * Math.Max(0, 1 + Prosperity(town)));
            if (Councils.Values.FirstOrDefault(o => o.Holds.Contains(town)) is { } lord) { lord.Purse += earned / 4; earned -= earned / 4; }
            c.Purse += earned;
            c.Standing += Math.Sign(-c.Standing) * Math.Min(QuietWeek, Math.Abs(c.Standing));
            if (!c.Colony && Prosperity(town) <= Fails && FabricOf(town).Derelict < DerelictCap)
            {
                FabricOf(town).Derelict++;
                told.Add($"Times are hard in {TownName(town)}: another home's been left to the mould.");
            }
        }
        foreach (var (over, c) in Councils.OrderBy(c => c.Key, StringComparer.Ordinal))
            foreach (var (under, last) in c.Tribute.OrderBy(t => t.Key, StringComparer.Ordinal).ToList())
            {
                if (Day > last) { c.Tribute.Remove(under); continue; }
                var due = CouncilOf(under).Purse / 5;
                CouncilOf(under).Purse -= due;
                c.Purse += due;
            }
        ReturnSeats();
        if (Bands(rng) is { } banded) told.Add(banded);
        if (rng.Chance(TownRaidChance))
        {
            var towns = Roads.Towns.Keys.Where(t => CouncilOf(t).Heroes.Count == 0 && MayRaid(t)).Order(StringComparer.Ordinal).ToList();
            if (towns.Count > 0 && rng.Pick(towns) is var from && Neighbours(from).FirstOrDefault() is { } on
                && Raid(from, on, rng.Pick(Enum.GetValues<RaidAim>()), rng) is { } raid) told.Add(raid);
        }
        return told;
    }

    /// <summary>Every colony's council is a colony's: kept under its name, its founder ruling it (colonies founded before councils knew it, too).</summary>
    public void TendColonyCouncils()
    {
        foreach (var h in Halls.Values.Where(h => h.Kind == HallKind.Colony))
        {
            var c = CouncilOf(h.Town);
            c.Colony = true;
            if (c.Name.Length == 0) c.Name = h.Name;
        }
    }
}
