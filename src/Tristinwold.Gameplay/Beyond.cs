namespace Tristinwold.Gameplay;

/// <summary>
/// Where a hero stands on the ventures past the edge of the map (the deep sea, and the sky beyond the sky): the walled
/// city whose council they'd launch it from, what's in its till, and what they have a hand on besides it.
/// </summary>
/// <param name="Seat">The council they'd launch it from (a town's, or their own colony's), or null if they sit on none.</param>
/// <param name="Till">What's in it: the council's purse, and for a colony what's in its hall's till as well.</param>
/// <param name="Walled">Every place they have a hand on besides the seat that has its stone wall: other councils they sit on, their colonies, lands taken by raid.</param>
/// <param name="Unwalled">The places they have a hand on besides the seat that haven't, yet.</param>
/// <param name="Councils">Of the walled ones, the other cities whose councils they sit on.</param>
/// <param name="SeatWalled">Whether the seat itself has its stone wall.</param>
public sealed record BeyondStanding(string? Seat, string SeatName, int Till, IReadOnlyList<string> Walled, IReadOnlyList<string> Unwalled,
    IReadOnlyList<string> Councils, bool SeatWalled)
{
    public bool Seated => Seat is not null;
    public bool Rich => Till >= Beyond.TillNeeded;
    /// <summary>Two more walled cities' councils, or three more walled places of any kind.</summary>
    public bool Holds => Councils.Count >= Beyond.CouncilsNeeded || Walled.Count >= Beyond.WalledNeeded;
    public bool Open => Seated && SeatWalled && Rich && Holds;

    /// <summary>What's still wanting, said plainly; or that nothing is.</summary>
    public string Said()
    {
        if (!Seated) return "A venture like that is a city's undertaking, not one company's. Sit on a council of a walled city (a colony of your own will do, once it has its stone wall), "
            + $"with {Beyond.TillNeeded:N0} crowns in its till. And besides it, either sit on the councils of {Beyond.CouncilsNeeded} more walled cities, "
            + $"or hold {Beyond.WalledNeeded} more places, colonies or lands taken by raid, built up to their stone walls.";
        var wants = new List<string>();
        if (!SeatWalled) wants.Add($"{SeatName}'s own stone wall raised");
        if (!Rich) wants.Add($"{Beyond.TillNeeded - Till:N0} more crowns in {SeatName}'s till (it has {Till:N0} of {Beyond.TillNeeded:N0})");
        if (!Holds)
        {
            var (seats, more) = (Beyond.CouncilsNeeded - Councils.Count, Beyond.WalledNeeded - Walled.Count);
            wants.Add($"either {(seats == 1 ? "a seat on one more walled city's council" : $"seats on {seats} more walled cities' councils")}, "
                + $"or {more} more walled {(more == 1 ? "place" : "places")} held besides {SeatName}, colonies or lands taken by raid "
                + $"({(Walled.Count == 0 ? "none yet" : string.Join(", ", Walled))}"
                + (Unwalled.Count > 0 ? $"; {string.Join(", ", Unwalled)} {(Unwalled.Count == 1 ? "wants its" : "want their")} stone wall" : "") + ")");
        }
        return wants.Count == 0
            ? $"{SeatName} can stand behind it: {Till:N0} crowns in the till, and "
                + (Councils.Count >= Beyond.CouncilsNeeded ? $"your seats at {string.Join(", ", Councils)} besides." : $"{string.Join(", ", Walled)} held and walled.")
            : $"{SeatName} can't stand behind a venture like that yet. It wants {string.Join(", and ", wants)}.";
    }
}

/// <summary>
/// The ventures past the edge of the map are a city's undertaking: a hero has to sit on the council of a walled city (a
/// town's, or their own colony's once it's walled) with a hundred thousand crowns in its till; and besides it, either sit
/// on two more walled cities' councils, or hold three more walled places (colonies, or lands taken by raid). A place
/// counts once it has its stone wall: a town or a city has one already; a colony or a refuge has to be grown to it.
/// </summary>
public static class Beyond
{
    public const int TillNeeded = 100_000, WalledNeeded = 3, CouncilsNeeded = 2;
    /// <summary>How big a market a place on the roads has to be to have walls of its own: a town or a city, not a hamlet.</summary>
    public const double WalledSize = 0.3;
    /// <summary>The most a hero can pay into a council's purse at once.</summary>
    public const int MostPaid = 1_000_000;
}

public sealed partial class CityEconomy
{
    /// <summary>The day the land past the sunken gate was first reached, and by whom (-1: nobody's been).</summary>
    public int ElderwildDay { get; set; } = -1;
    public string ElderwildBy { get; set; } = "";
    /// <summary>The day the first ship left the sky behind, and whose she was (-1: none has).</summary>
    public int VoidDay { get; set; } = -1;
    public string VoidBy { get; set; } = "";
    /// <summary>The worlds out in the dark that heroes have planted colonies on, and whose each is.</summary>
    public Dictionary<string, string> VoidClaims { get; set; } = [];
    /// <summary>The orbital colonies hung over the home world: whose, and the day each was raised.</summary>
    public Dictionary<string, int> Orbitals { get; set; } = [];

    /// <summary>What's in a place's till: its council's purse, and for a colony what's in the hall's till too.</summary>
    public int TillOf(string town) => (Councils.TryGetValue(town, out var c) ? c.Purse : 0) + (ColonyAt(town)?.Till ?? 0);

    /// <summary>Whether a place has its stone wall: a colony or a refuge grown to it; a town or a city on the roads; the capital.</summary>
    public bool Walled(string town) =>
        town == Capital || GrownOf(town) >= Settling.Walls
        || !Settling.IsColony(town) && !Growth.ContainsKey(town) && Roads.Towns.TryGetValue(town, out var m) && m.Size >= Beyond.WalledSize;

    /// <summary>The councils a hero sits on: towns that gave them a seat, and their own colonies.</summary>
    public IEnumerable<string> SeatsOf(string hero) =>
        Councils.Where(c => c.Value.Heroes.Contains(hero) && c.Value.Warlord is null).Select(c => c.Key).Order(StringComparer.Ordinal);

    /// <summary>Where a hero stands on the ventures past the map's edge (see <see cref="Beyond"/>).</summary>
    public BeyondStanding BeyondFor(string hero)
    {
        var seats = SeatsOf(hero).ToList();
        if (seats.Count == 0) return new(null, "", 0, [], [], [], false);
        // Everything they have a hand on: the places they sit, and what those councils hold.
        var lands = seats.Concat(seats.SelectMany(s => Councils[s].Holds)).Distinct().Order(StringComparer.Ordinal).ToList();
        // The seat is a walled one with the till for it if there is one; failing that, the fullest till they sit over.
        var seat = seats.OrderByDescending(s => Walled(s) && TillOf(s) >= Beyond.TillNeeded).ThenByDescending(TillOf).ThenByDescending(Walled)
            .ThenByDescending(s => lands.Count(l => l != s && Walled(l))).First();
        var others = lands.Where(l => l != seat).ToList();
        return new(seat, TownName(seat), TillOf(seat), [.. others.Where(Walled).Select(TownName)], [.. others.Where(l => !Walled(l)).Select(TownName)],
            [.. seats.Where(s => s != seat && Walled(s) && !Settling.IsColony(s)).Select(TownName)], Walled(seat));
    }

    /// <summary>A hero at a council's table pays crowns into its purse.</summary>
    bool PayPurse(string town, string hero, int crowns)
    {
        if (crowns <= 0 || !Councils.TryGetValue(town, out var c) || !c.Heroes.Contains(hero)) return false;
        c.Purse = (int)Math.Min(int.MaxValue, (long)c.Purse + Math.Min(crowns, Beyond.MostPaid));
        return true;
    }

    bool BeyondAct(CityAction a)
    {
        switch (a.Kind)
        {
            case "council_pay" when a.Town is not null && a.Item is { Length: > 0 and <= 60 } payer: return PayPurse(a.Town, payer, a.N);
            case "elderwild_found" when ElderwildDay < 0 && a.Item is { Length: > 0 and <= 60 } first:
                (ElderwildDay, ElderwildBy) = (Day, first);
                News.Add($"{first} has come up through the Sunken Gate onto a shore nobody has ever stood on: the Elderwild, where the great beasts walk. There's not a hearth in it. There will be.");
                return true;
            case "void_reached" when VoidDay < 0 && a.Item is { Length: > 0 and <= 60 } flown:
                (VoidDay, VoidBy) = (Day, flown);
                News.Add($"{flown} has taken a ship up past the sky and into the dark between the worlds. There are other worlds out there. Some of them have lights on.");
                return true;
        }
        switch (a.Kind)
        {
            case "void_claim" when a.Town is { Length: > 0 and <= 60 } world && a.Item is { Length: > 0 and <= 60 } owner && a.Contract is { Length: > 0 and <= 60 } called && !VoidClaims.ContainsKey(world):
                VoidClaims[world] = owner;
                News.Add(a.N == 1
                    ? $"{owner} has thrown down the imperial seat on {called}, out in the dark between the worlds, and raised their own banner over it."
                    : $"{owner} has planted a colony on {called}, a world out in the dark. Its first ship home is expected within the month.");
                return true;
            case "void_orbital" when a.Item is { Length: > 0 and <= 60 } raiser && !Orbitals.ContainsKey(raiser):
                Orbitals[raiser] = Day;
                News.Add($"There's a new star over Tristinwold that doesn't set with the others: {raiser}'s orbital colony, a ring of lit halls hung over the world.");
                return true;
        }
        return false;
    }
}
