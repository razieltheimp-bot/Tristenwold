using Tristinwold.Deviant;

namespace Tristinwold.Gameplay;

/// <summary>
/// A shrine a hero raised, and the faith it's raised to. Any hero, of any class, can raise one on open land and name
/// what it's to: a religion kept in the open, or a cult kept quiet. Other heroes can join it at any of its shrines;
/// the country people drift to it on their own, a few a day, the more for every hero who follows it and every crown
/// left on its altar. Its faithful are blessed there once a day, and what the flock leaves is its founder's.
/// </summary>
public sealed class Shrine
{
    public int Id { get; set; }
    /// <summary>Who raised it (their company's name on the server), and the hero's own name.</summary>
    public string Owner { get; set; } = "";
    public string Hero { get; set; } = "";
    /// <summary>The faith's name ("the Ashen Road"), and who or what it's to ("the Drowned King").</summary>
    public string Faith { get; set; } = "";
    public string To { get; set; } = "";
    /// <summary>A cult, kept quiet, and not a religion kept in the open: its stones are black, and its fire isn't a wholesome colour.</summary>
    public bool Cult { get; set; }
    public double X { get; set; }
    public double Z { get; set; }
    public int Day { get; set; }
    /// <summary>The country people who've come to it.</summary>
    public int Flock { get; set; }
    /// <summary>What's been left on its altar, for its founder.</summary>
    public int Offerings { get; set; }
    /// <summary>The last day each hero was blessed here.</summary>
    public Dictionary<string, int> Blessed { get; set; } = [];
}

public static class Faiths
{
    public const int Cost = 300, MostEach = 3, MostAll = 120, MostName = 40, MostFlock = 60, MostOfferings = 100_000;
    /// <summary>How far apart two shrines stand, and how far from one a hero can be and still be at it.</summary>
    public const double Spacing = 60, Reach = 6;
    /// <summary>What a blessing lasts, in seconds, and how much the stronger it is for every ten of the flock.</summary>
    public const double BlessingSeconds = 600;

    /// <summary>A name as the world keeps it: one line, no markup, not too long.</summary>
    public static string Tidy(string? words)
    {
        var clean = new string([.. (words ?? "").Where(c => !char.IsControl(c) && c is not ('[' or ']' or '|' or '#'))]).Trim();
        return clean.Length > MostName ? clean[..MostName].Trim() : clean;
    }

    /// <summary>How strong its blessing is, 0 to 1: a shrine with nobody at it does little.</summary>
    public static double Strength(Shrine s, int followers) => Math.Clamp(0.25 + s.Flock / 80.0 + followers * 0.1, 0.25, 1);

    /// <summary>The level a hero has to have reached before a faith, a cult or another hero's guild will take them in.</summary>
    public const int JoinLevel = 5;
    /// <summary>
    /// What makes a god of a faith's founder: this many of the country people at its shrines, and this many heroes
    /// following it besides the founder (they can be the founder's own other characters).
    /// </summary>
    public const int GodFlock = 100, GodHeroes = 4;
    /// <summary>What each hero who follows a faith, and each shrine raised to it, adds to its influence; the country people add one each.</summary>
    public const int HeroSway = 10, ShrineSway = 5;

    /// <summary>How strong a faith's blessing is by its influence, 0 to 1; a god's own faith blesses at full strength.</summary>
    public static double StrengthOf(int influence, bool god) => god ? 1 : Math.Clamp(0.3 + influence / 120.0, 0.3, 1);

    /// <summary>What a faith's influence amounts to, in a word.</summary>
    public static string Standing(int influence, bool god) => god ? "a god's own" : influence switch
    {
        >= 150 => "a power in the land",
        >= 90 => "a church",
        >= 45 => "a congregation",
        >= 20 => "a following",
        _ => "a handful",
    };

    /// <summary>Who founded a faith, from its key.</summary>
    public static string FounderOf(string key) => key.IndexOf('|') is var bar and > 0 ? key[..bar] : key;
    public static string NameOf(string key) => key[(key.IndexOf('|') + 1)..];

    public static string What(Shrine s) => s.Cult ? "cult" : "faith";
    public static string Called(Shrine s) => s.To.Length > 0 ? $"{s.Faith}, {(s.Cult ? "sworn" : "raised")} to {s.To}" : s.Faith;
}

public sealed partial class CityEconomy
{
    /// <summary>Every shrine the heroes have raised, for everyone.</summary>
    public List<Shrine> Shrines { get; set; } = [];
    public int NextShrine { get; set; } = 1;
    /// <summary>Which faith each hero follows (by the name of the faith and its founder: "Mira|the Ashen Road").</summary>
    public Dictionary<string, string> Faithful { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static string FaithKey(Shrine s) => $"{s.Owner}|{s.Faith}";
    public Shrine? ShrineOf(int id) => Shrines.FirstOrDefault(s => s.Id == id);
    public Shrine? ShrineAt(double x, double z, double within = Faiths.Reach) =>
        Shrines.Where(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) <= within * within).MinBy(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z));
    /// <summary>The heroes who follow a shrine's faith (its founder among them).</summary>
    public IEnumerable<string> FollowersOf(Shrine s) => Faithful.Where(f => f.Value == FaithKey(s)).Select(f => f.Key).Order(StringComparer.OrdinalIgnoreCase);
    public bool Follows(string hero, Shrine s) => Faithful.GetValueOrDefault(hero) == FaithKey(s);

    /// <summary>The faiths whose founders are held to be gods now (by key): kept so the day it happens, and the day it ends, are news.</summary>
    public List<string> Gods { get; set; } = [];

    /// <summary>The first shrine a hero raised: their faith, if they founded one.</summary>
    public Shrine? FaithFoundedBy(string founder) => Shrines.Where(s => s.Owner.Equals(founder, StringComparison.OrdinalIgnoreCase)).MinBy(s => s.Id);
    public IEnumerable<Shrine> ShrinesOf(string key) => Shrines.Where(s => FaithKey(s) == key);
    /// <summary>The country people at all a faith's shrines.</summary>
    public int FlockOf(string key) => ShrinesOf(key).Sum(s => s.Flock);
    /// <summary>The heroes who follow a faith, its founder apart.</summary>
    public int HeroesOf(string key) => Faithful.Count(f => f.Value == key && !f.Key.Equals(Faiths.FounderOf(key), StringComparison.OrdinalIgnoreCase));
    /// <summary>A faith's influence: its country people, and more for every hero who follows it and every shrine raised to it.</summary>
    public int InfluenceOf(string key) => FlockOf(key) + Faiths.HeroSway * HeroesOf(key) + Faiths.ShrineSway * ShrinesOf(key).Count();
    /// <summary>Whether a faith's founder is a god: enough of the country people, and enough heroes, on their knees to them.</summary>
    public bool Deified(string key) => FlockOf(key) >= Faiths.GodFlock && HeroesOf(key) >= Faiths.GodHeroes;
    /// <summary>Whether a hero is held a god by a faith they founded.</summary>
    public bool IsGod(string hero) => FaithFoundedBy(hero) is { } s && Deified(FaithKey(s));
    /// <summary>How strong the blessing at a shrine is, by its whole faith's influence.</summary>
    public double BlessingOf(Shrine s) => Faiths.StrengthOf(InfluenceOf(FaithKey(s)), Deified(FaithKey(s)));

    /// <summary>The gods made and unmade since this was last looked at: each is news (a cult's without a name to it).</summary>
    void CheckGods()
    {
        var keys = Shrines.Select(FaithKey).Distinct().ToList();
        foreach (var key in keys.Where(k => !Gods.Contains(k) && Deified(k)))
        {
            Gods.Add(key);
            var s = ShrinesOf(key).First();
            News.Add(s.Cult ? "Out in the country a cult has made a god of whoever founded it. Nobody will say who."
                : $"{s.Hero} is prayed to as a god: {FlockOf(key)} of the country people and {HeroesOf(key)} heroes kneel to {s.Faith}.");
        }
        foreach (var key in Gods.Where(k => !keys.Contains(k) || !Deified(k)).ToList())
        {
            Gods.Remove(key);
            if (ShrinesOf(key).FirstOrDefault() is { Cult: false } s) News.Add($"{s.Hero} is a god no longer: the faithful of {s.Faith} have thinned.");
        }
    }

    /// <summary>Why a shrine can't be raised here in this name, if it can't.</summary>
    public string? WhyNoShrine(string owner, string faith, double x, double z)
    {
        if (Faiths.Tidy(faith).Length < 3) return "It wants a name: three letters at least.";
        if (!double.IsFinite(x) || !double.IsFinite(z)) return "Not here.";
        if (Shrines.Count >= Faiths.MostAll) return "The land has all the shrines it will bear.";
        var mine = Shrines.Where(s => s.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mine.Count >= Faiths.MostEach) return $"You've raised {Faiths.MostEach} shrines already. Pull one down first.";
        if (mine.Count > 0 && !mine[0].Faith.Equals(Faiths.Tidy(faith), StringComparison.OrdinalIgnoreCase)) return $"You founded {mine[0].Faith}. Another shrine of yours is another shrine to that.";
        if (Shrines.Any(s => !s.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase) && s.Faith.Equals(Faiths.Tidy(faith), StringComparison.OrdinalIgnoreCase))) return "There's a faith of that name already, and it isn't yours.";
        if (Shrines.Any(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) < Faiths.Spacing * Faiths.Spacing)) return "Too near another shrine. Give it some room.";
        return null;
    }

    /// <summary>Whether a hero may do this to a shrine: its founder alone collects from it and pulls it down, and everyone joins, leaves and prays in their own name only.</summary>
    public bool FaithActionAllowed(string player, CityAction a)
    {
        bool Me(string? who) => who is not null && who.Equals(player, StringComparison.OrdinalIgnoreCase);
        return a.Kind switch
        {
            "faith_found" => Me(a.Contract),
            "faith_restore" => a.Shrine is { } lost && Me(lost.Owner),
            "faith_collect" or "faith_down" => ShrineOf(a.N) is { } s && Me(s.Owner),
            "faith_join" or "faith_leave" or "faith_bless" or "faith_offer" => Me(a.Item),
            _ => true,
        };
    }

    /// <summary>The shrines' business: raised, joined, left, prayed at, given to, collected from, pulled down.</summary>
    bool FaithAct(CityAction a)
    {
        var done = FaithDone(a);
        if (done) CheckGods();
        return done;
    }

    /// <summary>Why a shrine a game sent to be raised, or put back up, can't be; or null if it can.</summary>
    public string? WhyNoShrine(CityAction a) => a switch
    {
        { Kind: "faith_found", Contract: { Length: > 0 and <= 60 } owner } => WhyNoShrine(owner, a.Town ?? "", a.X, a.Z),
        { Kind: "faith_restore", Shrine: { Owner: { Length: > 0 and <= 60 } owner } lost } => WhyNoShrine(owner, lost.Faith, lost.X, lost.Z),
        _ => "Nothing was sent to raise.",
    };

    bool FaithDone(CityAction a)
    {
        switch (a.Kind)
        {
            case "faith_found" when a.Contract is { Length: > 0 and <= 60 } owner && WhyNoShrine(owner, a.Town ?? "", a.X, a.Z) is null:
            {
                var s = new Shrine
                {
                    Id = NextShrine++, Owner = owner, Hero = Faiths.Tidy(a.Item) is { Length: > 0 } hero ? hero : owner, Faith = Faiths.Tidy(a.Town), To = Faiths.Tidy(a.Items?.FirstOrDefault()),
                    Cult = a.N == 1, X = a.X, Z = a.Z, Day = Day, Flock = 0,
                };
                var first = Shrines.All(o => !o.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase));
                Shrines.Add(s);
                Faithful[owner] = FaithKey(s);
                if (first && !s.Cult) News.Add($"{s.Hero} has raised a shrine, and founded {Faiths.Called(s)}."); // a cult doesn't make the news
                return true;
            }
            // A shrine the world lost (a restart from an older save, say), put back as its founder last saw it: its flock with it, though not what lay on its altar.
            case "faith_restore" when a.Shrine is { Owner: { Length: > 0 and <= 60 } owner } lost && WhyNoShrine(a) is null:
            {
                var s = new Shrine
                {
                    Id = NextShrine++, Owner = owner, Hero = Faiths.Tidy(lost.Hero) is { Length: > 0 } hero ? hero : owner, Faith = Faiths.Tidy(lost.Faith), To = Faiths.Tidy(lost.To),
                    Cult = lost.Cult, X = lost.X, Z = lost.Z, Day = Math.Clamp(lost.Day, 0, Day), Flock = Math.Clamp(lost.Flock, 0, Faiths.MostFlock),
                };
                Shrines.Add(s);
                Faithful[owner] = FaithKey(s);
                return true;
            }
            case "faith_join" when ShrineOf(a.N) is { } s && a.Item is { Length: > 0 and <= 60 } who:
                // The founder of a faith doesn't leave it for another while their shrines stand.
                if (Shrines.Any(o => o.Owner.Equals(who, StringComparison.OrdinalIgnoreCase) && FaithKey(o) != FaithKey(s))) return false;
                Faithful[who] = FaithKey(s);
                return true;
            case "faith_leave" when a.Item is { } who && Faithful.TryGetValue(who, out var key):
                if (Shrines.Any(o => o.Owner.Equals(who, StringComparison.OrdinalIgnoreCase) && FaithKey(o) == key)) return false;
                Faithful.Remove(who);
                return true;
            case "faith_bless" when ShrineOf(a.N) is { } s && a.Item is { } who && Follows(who, s) && s.Blessed.GetValueOrDefault(who, -1) != Day:
                s.Blessed[who] = Day;
                foreach (var old in s.Blessed.Where(b => b.Value < Day - 2).Select(b => b.Key).ToList()) s.Blessed.Remove(old);
                return true;
            case "faith_offer" when ShrineOf(a.N) is { } s && a.Crowns is > 0 and <= 100_000:
                s.Offerings = Math.Min(Faiths.MostOfferings, s.Offerings + a.Crowns);
                s.Flock = Math.Min(Faiths.MostFlock, s.Flock + a.Crowns / 100); // word gets round of a shrine with gold on its altar
                return true;
            case "faith_collect" when ShrineOf(a.N) is { Offerings: > 0 } s:
                s.Offerings = 0;
                return true;
            case "faith_down" when ShrineOf(a.N) is { } s:
            {
                Shrines.Remove(s);
                // With its last shrine gone, a faith is gone, and nobody follows it.
                if (Shrines.All(o => FaithKey(o) != FaithKey(s)))
                    foreach (var who in Faithful.Where(f => f.Value == FaithKey(s)).Select(f => f.Key).ToList()) Faithful.Remove(who);
                return true;
            }
            default: return false;
        }
    }

    /// <summary>Each day: the country people drift to the shrines, and leave what they can.</summary>
    public void TendShrines(Rng rng)
    {
        foreach (var s in Shrines)
        {
            var heroes = FollowersOf(s).Count();
            var most = Math.Min(Faiths.MostFlock, 12 + heroes * 12);
            if (s.Flock < most) s.Flock = Math.Min(most, s.Flock + 1 + heroes / 2 + (rng.Chance(0.5) ? 1 : 0));
            s.Offerings = Math.Min(Faiths.MostOfferings, s.Offerings + s.Flock * (s.Cult ? 3 : 2));
        }
        CheckGods();
    }
}
