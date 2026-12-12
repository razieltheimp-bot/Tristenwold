namespace Tristinwold.Gameplay;

/// <summary>
/// A hero's own chests out in the world: the one at home, a sea chest aboard their ship, a strongbox on their trade
/// wagon, one in the yard of each colony they founded, one at every hall they founded or whose guild they've joined,
/// one in the yard of the town guild that counts them a member, and one at a hold in the Hells or a colony on another
/// world. A hero with none of those has no chest anywhere: there's no bank. The shared world keeps them, so a chest is
/// there with its things in it whether its owner's playing or not, and only its owner puts anything in or takes anything out.
/// Another hero standing at one can break into it: as when one hero puts another down, they make off with a copy of
/// what's in it (weapons and armour as their worth in crowns, never the pieces), and the owner loses nothing by it.
/// The same hero can only do it to the same owner once an hour, and the owner is told who it was.
/// </summary>
public static class HeroChests
{
    /// <summary>Where a hero keeps a chest: at home, aboard, on the wagon, and in a colony's yard (see <see cref="Keeping.ColonyPlace"/>).</summary>
    public const string Home = Keeping.Home, Ship = Keeping.Ship, Wagon = Keeping.Wagon;
    /// <summary>The most kinds of thing one chest holds, and the most of any one.</summary>
    public const int MostKinds = 200, MostEach = 100_000;
    /// <summary>How a break-in's haul is told from a fall's, when the server hands it over (see <see cref="SpoilsFrom"/>).</summary>
    public const string SpoilsMark = "chest:";
    /// <summary>
    /// Crowns kept in a chest, under this name beside the things in it: safe from a death on the road (whatever a hero
    /// carries, they can lose), and never copied by a break-in. One chest holds at most <see cref="MostEach"/> of them.
    /// </summary>
    public const string Crowns = "crowns";

    /// <summary>What a line of a chest's contents says: "2,400 crowns", "3 iron bars".</summary>
    public static string Tell(string id, int n) => id == Crowns ? $"{n:N0} crown{(n == 1 ? "" : "s")}" : Items.Count(id, n);

    /// <summary>How many more crowns this chest takes.</summary>
    public static int CrownRoom(IReadOnlyDictionary<string, int>? chest) => Math.Max(0, MostEach - (chest?.GetValueOrDefault(Crowns) ?? 0));

    /// <summary>A chest as the shared world files it: whose, and where.</summary>
    public static string Key(string owner, string place) => $"{owner}|{place}";

    /// <summary>
    /// The places a chest came to be kept later (a server says it keeps them with <c>chests2</c>): at a hall ("hall:"
    /// and the hall's key, its founder's or a guild member's alike), in a town guild's yard ("guild:" and the guild),
    /// at a hold in the Hells ("hold:" and the level), and at a colony on another world ("star:" and the world).
    /// </summary>
    public const string HallMark = "hall:", GuildMark = "guild:", HoldMark = "hold:", StarMark = "star:";
    static readonly string[] LaterMarks = [HallMark, GuildMark, HoldMark, StarMark];

    public static string HallPlace(Hall h) => HallMark + h.Key;
    public static string GuildPlace(string guild) => GuildMark + guild;
    public static string HoldPlace(int level) => $"{HoldMark}{level}";
    public static string StarPlace(string world) => StarMark + world;

    /// <summary>One of the later places: its mark, something after it, no bar in it (see <see cref="Key"/>), and not too long.</summary>
    public static bool Later(string? place) => place is { Length: <= 100 } && !place.Contains('|') && LaterMarks.Any(m => place.Length > m.Length && place.StartsWith(m, StringComparison.Ordinal));

    /// <summary>A place a chest can be kept in the book of chests: aboard, on the wagon, in a colony's yard, or one of the <see cref="Later"/> places. The chest at home is the house's own (see <see cref="CityEconomy.ChestOf"/>).</summary>
    public static bool Kept(string? place) => place is Ship or Wagon || Keeping.IsColony(place) && place!.Length <= 12 || Later(place);

    /// <summary>The town guilds count a hero one of their own, and give them a chest in the yard, from this standing: a Member, not an Initiate.</summary>
    public const int GuildChestStanding = 25;

    /// <summary>Any place a hero has a chest, home included.</summary>
    public static bool IsPlace(string? place) => place == Home || Kept(place);

    /// <summary>What it's called there.</summary>
    public static string Name(string place) => place switch
    {
        Home => "chest",
        Ship => "lockbox",
        Wagon => "strongbox",
        _ => "chest",
    };

    /// <summary>Whose and which, in words: "Mira's sea chest", "the chest in Mira's colony".</summary>
    /// <summary>
    /// A ship's lockbox is never broken into: it opens for her owner and whoever of theirs is aboard keeping her, and
    /// for nobody else, whoever's made off with the ship.
    /// </summary>
    public static bool Forced(string place) => place != Ship && !Later(place);

    public static string Called(string owner, string place) => Keeping.IsColony(place) ? $"the chest in {owner}'s colony" : place == Wagon ? $"{owner}'s strongbox on the wagon" : $"{owner}'s {Name(place)}";

    /// <summary>
    /// Only a hero's own chests at the first places are drawn for other heroes and can be forced: a chest at a hall, a
    /// guild yard, a hold or another world's colony is seen by its owner alone.
    /// </summary>
    public static bool Seen(string place) => !Later(place);

    /// <summary>
    /// What breaking into a chest is worth: a copy of everything in it, except that weapons and armour come as their
    /// worth in crowns (as a fall between heroes pays), and anything bound to its owner isn't copied at all.
    /// </summary>
    public static Spoils.Haul Copy(IReadOnlyDictionary<string, int>? chest)
    {
        var items = new List<(string, int)>();
        long gear = 0;
        foreach (var (id, n) in chest ?? new Dictionary<string, int>())
        {
            if (n <= 0 || id == Crowns || Items.Get(id) is not { } item) continue; // crowns in a chest are the owner's alone
            if (item.Kind == ItemKind.Gear) gear += (long)item.Value * n;
            else if (!item.Bound) items.Add((id, Math.Min(n, MostEach)));
        }
        return new Spoils.Haul(items, 0, (int)Math.Min(int.MaxValue, gear));
    }

    /// <summary>Who a break-in's haul came from, as the server tells it: "chest:Mira|ship".</summary>
    public static string SpoilsFrom(string owner, string place) => $"{SpoilsMark}{Key(owner, place)}";

    /// <summary>Whose chest a haul came from, if it came from one.</summary>
    public static (string Owner, string Place)? FromSpoils(string? from)
    {
        if (from is null || !from.StartsWith(SpoilsMark, StringComparison.Ordinal)) return null;
        var rest = from[SpoilsMark.Length..];
        var bar = rest.LastIndexOf('|');
        return bar <= 0 || bar == rest.Length - 1 ? null : (rest[..bar], rest[(bar + 1)..]);
    }

    /// <summary>Something put in a hero's chest.</summary>
    public static CityAction Put(string owner, string place, string item, int n) => new("chest_put", item, Contract: owner, Town: place, N: n);
    /// <summary>Something taken out of it.</summary>
    public static CityAction Take(string owner, string place, string item, int n) => new("chest_take", item, Contract: owner, Town: place, N: n);
    /// <summary>A whole chest as its owner has it, for one the shared world hasn't got (a new server, or the first time).</summary>
    public static CityAction Set(string owner, string place, IReadOnlyDictionary<string, int> chest) => new("chest_set", Contract: owner, Town: place, Items: Pack(chest));
    /// <summary>A hero breaks into another's chest (the server works out what it's worth, and tells the owner).</summary>
    public static CityAction Break(string owner, string place, string by) => new("chest_break", by, Contract: owner, Town: place);

    /// <summary>A whole chest as a city action carries it: "iron_ingot=3".</summary>
    public static IReadOnlyList<string> Pack(IReadOnlyDictionary<string, int> chest) =>
        [.. chest.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key, StringComparer.Ordinal).Take(MostKinds).Select(kv => $"{kv.Key}={kv.Value}")];

    public static Dictionary<string, int> Unpack(IEnumerable<string> packed)
    {
        var chest = new Dictionary<string, int>();
        foreach (var line in packed.Take(MostKinds))
        {
            var eq = line.LastIndexOf('=');
            if (eq <= 0 || eq > 80 || !int.TryParse(line[(eq + 1)..], out var n) || n <= 0) continue;
            var id = line[..eq];
            chest[id] = Math.Min(MostEach, chest.GetValueOrDefault(id) + n);
        }
        return chest;
    }
}

public sealed partial class CityEconomy
{
    /// <summary>The heroes' chests aboard their ships, on their wagons and in their colonies' yards, by owner and place (see <see cref="HeroChests.Key"/>): what's in each.</summary>
    public Dictionary<string, Dictionary<string, int>> Chests { get; set; } = [];

    /// <summary>A hero's chest there, if they have one: at home, the house's own chest (its shop's shelves and its people's stores too).</summary>
    public Dictionary<string, int>? ChestOf(string owner, string place) =>
        place == HeroChests.Home ? StoreOf(owner)?.House.Chest : Chests.GetValueOrDefault(HeroChests.Key(owner, place));

    /// <summary>
    /// Whether this player may do this: only a chest's owner puts in, takes out of or sets it, and only a shop's owner
    /// sets it up or shuts it (their home, wagon, ship or colony stall); a hero breaks into someone else's chest, never
    /// their own, and only in their own name. Anything else isn't a chest's or a shop's business.
    /// </summary>
    public static bool ChestActionAllowed(string player, CityAction a)
    {
        bool Mine(string? owner) => owner is not null && (owner.Equals(player, StringComparison.OrdinalIgnoreCase)
            || owner.StartsWith(player + "#", StringComparison.OrdinalIgnoreCase));
        return a.Kind switch
        {
            "chest_put" or "chest_take" or "chest_set" => a.Contract?.Equals(player, StringComparison.OrdinalIgnoreCase) == true,
            "chest_break" => a.Item?.Equals(player, StringComparison.OrdinalIgnoreCase) == true && a.Contract is { Length: > 0 } owner && !owner.Equals(player, StringComparison.OrdinalIgnoreCase),
            "store_set" => Mine(a.Store?.Owner),
            "store_shut" => Mine(a.Contract),
            _ => true,
        };
    }

    /// <summary>A chest's owner put something in, took something out, or set the whole of it.</summary>
    bool ChestAct(CityAction a)
    {
        if (a.Contract is not { Length: > 0 and <= 60 } owner || !HeroChests.Kept(a.Town)) return false;
        var key = HeroChests.Key(owner, a.Town!);
        if (a.Kind == "chest_set")
        {
            Chests[key] = HeroChests.Unpack(a.Items ?? []);
            return true;
        }
        if (a.Item is not { Length: > 0 and <= 80 } id || a.N <= 0) return false;
        var n = Math.Min(a.N, HeroChests.MostEach);
        if (a.Kind == "chest_put")
        {
            var chest = Chests.TryGetValue(key, out var c) ? c : Chests[key] = [];
            if (!chest.ContainsKey(id) && chest.Count >= HeroChests.MostKinds) return false;
            chest[id] = Math.Min(HeroChests.MostEach, chest.GetValueOrDefault(id) + n);
            return true;
        }
        // Taking out: only what's there.
        if (!Chests.TryGetValue(key, out var from) || from.GetValueOrDefault(id) < n) return false;
        if ((from[id] -= n) <= 0) from.Remove(id);
        return true;
    }
}
