using System.Text.Json;
using System.Text.Json.Serialization;

namespace Tristinwold.Gameplay;

/// <summary>A hero's house: whether they own the plot, how far it's built, what's in it.</summary>
public sealed class House
{
    public bool Owned { get; set; }
    /// <summary>How many of <see cref="Housing.Stages"/> are done.</summary>
    public int Built { get; set; }
    /// <summary>How many wings have been added to the finished house: as many as the hero cares to build.</summary>
    public int Rooms { get; set; }
    /// <summary>The hero has listed this house as their home: the ring brings them here, and companions not with them wait and work here.</summary>
    public bool IsHome { get; set; }
    /// <summary>How far along each station's next job is, in seconds, and how many crops the farm plot has brought in.</summary>
    public Dictionary<string, double> Work { get; set; } = [];
    public int Harvests { get; set; }
    /// <summary>The house as a shop, if the hero set one up: what's for sale from the chest, what they've told their company to buy for it, and the crowns in the till.</summary>
    public HashSet<string> ForSale { get; set; } = [];
    public HashSet<string> Buying { get; set; } = [];
    public int Till { get; set; }
    public HashSet<string> Furniture { get; set; } = [];
    public Dictionary<string, int> Chest { get; set; } = [];
    public List<string> Trophies { get; set; } = [];
    public bool Finished => Built >= Housing.Stages.Count;
    public BuildStep? NextStage => Built < Housing.Stages.Count ? Housing.Stages[Built] : null;

    /// <summary>What's changed at home while the hero was out: the work, the till, the chest and the shop's lists, as the shared world has them.</summary>
    public void Mirror(House from)
    {
        (Work, Harvests, ForSale, Buying, Till, Chest, OnlyListed) = (from.Work, from.Harvests, from.ForSale, from.Buying, from.Till, from.Chest, from.OnlyListed);
    }

    /// <summary>The owner has said to buy only what's on their list (and nothing at all, with no list). Otherwise a counter with no list buys anything a town shop would.</summary>
    public bool OnlyListed { get; set; }

    /// <summary>With no list to go by (and not told otherwise), the counter buys anything a town shop would, a crown better.</summary>
    [JsonIgnore] public bool BuysAnything => !OnlyListed && Buying.Count == 0;

    /// <summary>Whether the counter will buy this from a seller: what's on the list, or with no list, anything a town shop would take.</summary>
    public bool Buys(string id) => Buying.Contains(id) || BuysAnything && Items.Get(id) is { Bound: false };

    /// <summary>
    /// Whether the till can pay this much for one of something: anything on the list while the till holds out; anything
    /// else (the counter buying whatever's brought) never more than half what's in it, so it isn't emptied on one sale.
    /// </summary>
    public bool CanPay(string id, int crowns) => crowns <= (Buying.Contains(id) ? Till : Till / 2);

    /// <summary>
    /// The owner's change to their shop, laid over the world's copy rather than over it wholesale: what others did
    /// there since the owner last saw it (a visitor's purchase, a customer's coin, a station's work) stands, and what
    /// the owner did (put in, took out, emptied the till, changed a list) is done on top. <paramref name="seen"/> is the
    /// shop as the owner last had it from the world. The house itself (its building, furniture, trophies) is the owner's.
    /// </summary>
    public static House Merge(House world, House seen, House mine)
    {
        var merged = PlayerStore.Copy(mine);
        merged.Chest = [];
        foreach (var id in world.Chest.Keys.Concat(mine.Chest.Keys).Concat(seen.Chest.Keys).Distinct())
        {
            var n = world.Chest.GetValueOrDefault(id) + mine.Chest.GetValueOrDefault(id) - seen.Chest.GetValueOrDefault(id);
            if (n > 0) merged.Chest[id] = n;
        }
        merged.Till = Math.Max(0, world.Till + mine.Till - seen.Till);
        merged.ForSale = Lists(world.ForSale, seen.ForSale, mine.ForSale);
        merged.Buying = Lists(world.Buying, seen.Buying, mine.Buying);
        merged.Work = new(world.Work);
        merged.Harvests = world.Harvests;
        return merged;

        static HashSet<string> Lists(HashSet<string> world, HashSet<string> seen, HashSet<string> mine) =>
            [.. world.Where(id => mine.Contains(id) || !seen.Contains(id)).Concat(mine.Where(id => !seen.Contains(id)))];
    }
}

/// <summary>
/// A home that runs itself. Companions not travelling with the hero stay at the house, and each one works a station:
/// the farm plot grows food, and the forge, the alchemy bench and the hearth turn what's in the chest into what's made
/// from it, a job at a time, back into the chest. A station with nobody at it, or with nothing to work, stands idle.
/// </summary>
public static class Homestead
{
    /// <summary>How long a companion takes over one job.</summary>
    public const double JobSeconds = 90;

    /// <summary>The stations, by the furniture that makes them, and what's worked at each (none: the farm plot, which grows).</summary>
    public static readonly IReadOnlyList<(string Station, Job? Job)> Stations =
        [("shop_counter", null), ("farm_plot", null), ("home_forge", Job.Smithing), ("alchemy_bench", Job.Herbalism), ("hearth", Job.Cooking)];

    /// <summary>What a customer pays, and what the shop pays a seller: a player's shop beats any local shop by a crown each way.</summary>
    public static int SellsFor(string id) => Math.Max(1, (Items.Get(id)?.Value ?? 1) - 1);
    public static int BuysFor(string id) => Math.Min(SellsFor(id), Math.Max(1, (Items.Get(id)?.Value ?? 1) / 2) + 1);

    /// <summary>
    /// How often a passing customer comes to a counter (one in ten minutes: the counter is for the heroes, mostly), how
    /// many of anything they always leave on the shelves for a hero to find, and the crowns in the till they never
    /// sell it so much as to spend (nor more than half of it), so a hero with something to sell finds coin there.
    /// </summary>
    public const double CustomerSeconds = 600;
    public const int ShelfReserve = 3, TillFloat = 100;

    /// <summary>Whether a passing customer will take one of these off the shelves: never the last few.</summary>
    public static bool CustomerTakes(House h, string id) => h.ForSale.Contains(id) && h.Chest.GetValueOrDefault(id) > ShelfReserve;

    /// <summary>Whether a passing customer can be paid this much out of the till: never below the float, nor more than half the till at once.</summary>
    public static bool CustomerPaid(House h, int crowns) => h.Till - crowns >= Math.Max(TillFloat, h.Till / 2);

    /// <summary>A customer at the counter: one thing sold off the list from the chest into the till, and one thing on the list bought for the chest out of it. False if the hero's told their company to do neither, or neither can be done.</summary>
    static bool Serve(House h)
    {
        var did = false;
        if (h.ForSale.Where(id => CustomerTakes(h, id)).Order(StringComparer.Ordinal).FirstOrDefault() is { } sell)
        {
            if (--h.Chest[sell] <= 0) h.Chest.Remove(sell);
            h.Till += SellsFor(sell);
            did = true;
        }
        if (h.Buying.Where(id => CustomerPaid(h, BuysFor(id))).Order(StringComparer.Ordinal).FirstOrDefault() is { } buy)
        {
            h.Till -= BuysFor(buy);
            h.Chest[buy] = h.Chest.GetValueOrDefault(buy) + 1;
            did = true;
        }
        return did;
    }

    /// <summary>Whether a companion's free to work at home: not at the hero's heels, not in a wagon's shafts, and not keeping shop somewhere else.</summary>
    public static bool Free(Bond b) => !b.Following && !b.Hitched && b.Sails is null && b.Posted is null && b.Keeps is null or Keeping.Home;

    /// <summary>What each worked station does in this much time: what came of it, in the chest now.</summary>
    public static List<(string Id, int N)> Tick(House h, int workers, double seconds)
    {
        var made = new List<(string, int)>();
        if (!h.Finished || !h.IsHome) return made;
        foreach (var (station, job) in Stations.Where(s => h.Furniture.Contains(s.Station)).Take(workers))
        {
            h.Work[station] = h.Work.GetValueOrDefault(station) + seconds;
            var every = station == "shop_counter" ? CustomerSeconds : JobSeconds;
            while (h.Work[station] >= every)
            {
                h.Work[station] -= every;
                if (station == "shop_counter")
                {
                    if (!Serve(h)) { h.Work[station] = 0; break; } // a counter and nothing on it: nobody comes
                }
                else if (job is { } j)
                {
                    var r = Recipes.For(j).Where(r => !Forging.Unique(r) && r.Needs.All(n => h.Chest.GetValueOrDefault(n.Id) >= n.N)).OrderByDescending(r => r.Level).ThenBy(r => r.Makes, StringComparer.Ordinal).FirstOrDefault();
                    if (r is null) { h.Work[station] = 0; break; } // nothing to work: they stand about till there is
                    foreach (var (id, n) in r.Needs)
                        if ((h.Chest[id] -= n) <= 0) h.Chest.Remove(id);
                    h.Chest[r.Makes] = h.Chest.GetValueOrDefault(r.Makes) + r.Count;
                    made.Add((r.Makes, r.Count));
                }
                else
                {
                    var crops = Farming.Crops.Where(c => c.Level <= 3).ToList();
                    var crop = crops[h.Harvests++ % crops.Count];
                    h.Chest[crop.Gives] = h.Chest.GetValueOrDefault(crop.Gives) + crop.Min;
                    made.Add((crop.Gives, crop.Min));
                }
            }
        }
        return made;
    }
}

/// <summary>
/// Gear the hero gives their company. An apprentice or squire carries a weapon and an off-hand and wears a helm and
/// armour, like the hero; a beast, a mount or a machine wears armour, head and body. What it's given adds to theirs:
/// a share more damage, armour, and (forged) a share more health. Given from the hero's pack, and back into it.
/// </summary>
public static class Kit
{
    public static IReadOnlyList<Slot> Slots(Bond b) => PartyRules.IsApprentice(b) ? [Slot.Weapon, Slot.Offhand, Slot.Head, Slot.Body] : [Slot.Head, Slot.Body];

    /// <summary>Whether a piece can be put on this one: something worn, in a slot they have.</summary>
    public static bool Fits(Bond b, Item item) => item.Wearable && Slots(b).Contains(item.Slot) && !item.Bound;

    /// <summary>Puts a piece on them out of the hero's pack; what was in that slot goes back to the pack. A two-handed weapon takes the off-hand's place too.</summary>
    public static bool Give(Bond b, Pack from, string id)
    {
        if (Items.Get(id) is not { } item || !Fits(b, item) || !from.Take(id)) return false;
        TakeBack(b, from, item.Slot);
        if (item.Slot == Slot.Weapon && item.Grip is Grip.TwoHand or Grip.Ranged) TakeBack(b, from, Slot.Offhand);
        if (item.Slot == Slot.Offhand && b.Gear.TryGetValue(Slot.Weapon, out var held) && Items.Get(held) is { Grip: Grip.TwoHand or Grip.Ranged }) TakeBack(b, from, Slot.Weapon);
        b.Gear[item.Slot] = id;
        return true;
    }

    public static void TakeBack(Bond b, Pack to, Slot slot)
    {
        if (b.Gear.Remove(slot, out var id)) to.Add(id);
    }

    /// <summary>What they're wearing adds up to: a share more damage, armour, and a share more health.</summary>
    public static (double Damage, double Armor, double Health) Adds(Bond b) =>
        (b.Gear.Values.Sum(id => Items.Get(id)?.Damage ?? 0), b.Gear.Values.Sum(id => Items.Get(id)?.Armor ?? 0), b.Gear.Values.Sum(id => Items.Get(id)?.Health ?? 0));

    /// <summary>What a piece is worth to whoever wears it: its damage, armour and health, weighed together.</summary>
    public static double Worth(Item? i) => i is null ? 0 : i.Damage * 100 + i.Armor + i.Health * 100;

    static bool BothHands(Item? i) => i?.Grip is Grip.TwoHand or Grip.Ranged;
    static Item? On(Bond b, Slot slot) => b.Gear.TryGetValue(slot, out var id) ? Items.Get(id) : null;

    /// <summary>
    /// How much better off they'd be wearing this piece, as <see cref="Give"/> would put it on (a two-hander takes the
    /// off-hand's place, and an off-hand the two-hander's): above nothing, it's no use to them.
    /// </summary>
    public static double Gain(Bond b, Item item)
    {
        if (!Fits(b, item)) return 0;
        if (item.Slot is not (Slot.Weapon or Slot.Offhand)) return Worth(item) - Worth(On(b, item.Slot));
        var (weapon, offhand) = (On(b, Slot.Weapon), On(b, Slot.Offhand));
        var before = Worth(weapon) + Worth(offhand);
        var after = item.Slot == Slot.Weapon
            ? Worth(item) + (BothHands(item) ? 0 : Worth(offhand))
            : Worth(item) + (BothHands(weapon) ? 0 : Worth(weapon));
        return after - before;
    }

    /// <summary>
    /// The piece in the hero's pack that would do the most for this one of their company, if any would do anything:
    /// a spare they're carrying anyway, kitting out the people who fight beside them. Each one given only ever adds to
    /// what they wear, so nothing goes back and forth.
    /// </summary>
    public static (Item Item, double Gain)? Upgrade(Bond b, Pack from, Func<Item, bool>? keep = null) =>
        from.Contents.Where(c => c.Item.Wearable && keep?.Invoke(c.Item) != true).Select(c => (c.Item, Gain: Gain(b, c.Item))).Where(x => x.Gain > 0)
            .OrderByDescending(x => x.Gain).ThenBy(x => x.Item.Value).Cast<(Item, double)?>().FirstOrDefault();

    /// <summary>
    /// Whether one more of this piece (bought or made) would go to good use: more of the company would be better for it
    /// than there are pieces as good for that slot already spare in the pack.
    /// </summary>
    public static bool Wanted(IEnumerable<Bond> company, Pack pack, Item item)
    {
        if (!item.Wearable) return false;
        var wanting = company.Count(b => Gain(b, item) > 0);
        if (wanting == 0) return false;
        var spare = pack.Contents.Where(c => c.Item.Wearable && c.Item.Slot == item.Slot && Worth(c.Item) >= Worth(item)).Sum(c => c.N);
        return wanting > spare;
    }
}

/// <summary>
/// One of the company keeping shop for the hero: an apprentice or squire sent to mind the counter at home, at the
/// wagon, aboard the ship, or at a market stall in the yard of the hero's colony. They serve one customer at a time, as a home's company does (<see cref="Homestead"/>).
/// </summary>
public static class Keeping
{
    public const string Home = "home", Wagon = "wagon", Ship = "ship", Colony = "colony";
    /// <summary>A colony's market stall, as a place to keep shop: "colony" for the first, "colony2" for the second, and so on.</summary>
    public static bool IsColony(string? place) => place?.StartsWith(Colony) == true;
    public static string ColonyPlace(Hall h) => h.Number > 1 ? $"{Colony}{h.Number}" : Colony;
    /// <summary>How a keeper is told from other folk to talk to.</summary>
    public const string NpcMark = "keeper:";

    /// <summary>Who can keep shop: the hero's people, not their beasts or machines.</summary>
    public static bool CanKeep(Bond b) => b.Role is BondRole.Squire or BondRole.Apprentice;
}

/// <summary>
/// The hero's people on watch: an apprentice or a squire posted to a place the hero rules (a colony of theirs, or a town
/// whose table they hold alone), standing about its heart, out of the hero's fights, till they're brought back.
/// </summary>
public static class Watch
{
    /// <summary>How a watcher is told from other folk to talk to.</summary>
    public const string NpcMark = "watch:";

    /// <summary>Who can be posted: the hero's people, not their beasts or machines, and not anyone keeping shop or at sea.</summary>
    public static bool CanPost(Bond b) => Keeping.CanKeep(b) && b.Sails is null && b.Keeps is null && b.Posted is null;

    /// <summary>The places that are the hero's to post someone to: the councils they rule (a colony's is its founder's from the first day).</summary>
    public static IEnumerable<string> Places(CityEconomy city, string hero) =>
        city.Councils.Where(c => c.Value.Ruler == hero).Select(c => c.Key).Order(StringComparer.Ordinal);

    /// <summary>How one of the hero's halls is told from a town, as somewhere to be posted.</summary>
    public const string HallMark = "hall:";
    /// <summary>How many of the company can stand watch at one hall.</summary>
    public const int MostAtHall = 4;

    /// <summary>One of the hero's halls as a place to be posted to.</summary>
    public static string HallPlace(Hall h) => HallMark + h.Key;

    /// <summary>The hero's own halls they can post someone to: every monastery, spire, fight club and the rest they've founded.</summary>
    public static IEnumerable<string> HallPlaces(CityEconomy city, string hero) => city.HallsOf(hero).Select(HallPlace);

    /// <summary>Everywhere the hero can post someone: the towns and colonies they rule, then their halls.</summary>
    public static IEnumerable<string> Posts(CityEconomy city, string hero) => Places(city, hero).Concat(HallPlaces(city, hero));

    /// <summary>Whether there's room for one more of the company on watch at a hall.</summary>
    public static bool RoomAtHall(IEnumerable<Bond> company, string place) => company.Count(b => b.Posted == place) < MostAtHall;
}

/// <summary>
/// A hero's home as the shared world keeps it, so it goes on working whether they're there or not: the house, how many
/// of their people are there, and where other players find its shop.
/// </summary>
public sealed class PlayerStore
{
    public string Owner { get; set; } = "";
    public string Name { get; set; } = "";
    public double X { get; set; }
    public double Z { get; set; }
    public int Workers { get; set; }
    /// <summary>A steam wagon opened up as a shop, not a shopfront on the row, and which way it stands.</summary>
    public bool Wagon { get; set; }
    public double Yaw { get; set; }
    public House House { get; set; } = new();

    /// <summary>How a company's wagon shop is told from its home, in the book of stores.</summary>
    public const string WagonMark = "#wagon";
    /// <summary>And its ship's: a shop aboard, wherever she's tied up.</summary>
    public const string ShipMark = "#ship";
    /// <summary>A shop aboard a ship, not a shopfront on the row.</summary>
    public bool Ship { get; set; }
    /// <summary>And a colony's: a market stall in its yard, kept by one of the founder's company.</summary>
    public const string ColonyMark = "#colony";
    /// <summary>A market stall in a colony's yard, not a shopfront on the row.</summary>
    public bool Stall { get; set; }

    /// <summary>Whether anyone's minding the counter, and there's a counter to mind.</summary>
    [JsonIgnore] public bool Open => Workers > 0 && House.Furniture.Contains("shop_counter") && (House.ForSale.Count + House.Buying.Count > 0 || House.BuysAnything);

    /// <summary>A copy of a house, so the city's and the hero's don't share a chest.</summary>
    public static House Copy(House h) => JsonSerializer.Deserialize<House>(JsonSerializer.Serialize(h))!;
}

/// <summary>What a steam machine is built from and what it burns. Anything a fire takes will do, and the better the maker, the further it goes.</summary>
public static class SteamWorks
{
    public static readonly IReadOnlyList<(string Id, int N)> Needs = [("iron_ingot", 8), ("iron_nails", 16), ("scrap_iron", 6)];
    /// <summary>How much steam the firebox holds, in seconds.</summary>
    public const double MostFuel = 1800;

    /// <summary>How long one of something keeps a boiler hot, or 0 if it won't burn.</summary>
    public static double Burns(string id, int makerLevel)
    {
        var burn = id == "coal" ? 120.0 : Recipes.Fuels.Contains(id) ? 60 : 0;
        return burn * (1 + 0.1 * Math.Max(0, makerLevel - 1));
    }
}

public sealed partial class CityEconomy
{
    /// <summary>The heroes' homes and shops, by company. They run on a clock of their own, for as long as the server's up, whoever's online.</summary>
    public Dictionary<string, PlayerStore> Stores { get; set; } = [];

    public PlayerStore? StoreOf(string owner) => Stores.GetValueOrDefault(owner);

    /// <summary>What a player's shop asks and pays today: a crown better than any local shop, each way.</summary>
    public int StorePrice(Item item) => Math.Max(1, Price(item) - 1);
    public int StoreOffer(Item item) => Math.Min(StorePrice(item), Offer(item) + 1);

    /// <summary>Time passes at everyone's homes: their people work, and customers come.</summary>
    public void TendStores(double seconds)
    {
        foreach (var s in Stores.Values) Homestead.Tick(s.House, s.Workers, seconds);
    }

    /// <summary>A visitor buys one thing from a shop: out of its chest, the crowns into its till.</summary>
    bool StoreBuy(string owner, string id, int crowns)
    {
        if (StoreOf(owner) is not { Open: true, House: var h } || !h.ForSale.Contains(id) || h.Chest.GetValueOrDefault(id) <= 0) return false;
        if (--h.Chest[id] <= 0) h.Chest.Remove(id);
        h.Till += crowns;
        return true;
    }

    /// <summary>A visitor sells one thing to a shop: into its chest, out of its till.</summary>
    bool StoreSell(string owner, string id, int crowns)
    {
        if (StoreOf(owner) is not { Open: true, House: var h } || !h.Buys(id) || !h.CanPay(id, crowns)) return false;
        h.Till -= crowns;
        h.Chest[id] = h.Chest.GetValueOrDefault(id) + 1;
        return true;
    }
}
