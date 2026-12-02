using System.Text.Json;

namespace Tristinwold.Gameplay;

/// <summary>One of the hero's own halls as their save keeps it: the hall as last seen, how far a colony had grown, and whether the shared world ever had it.</summary>
public sealed class OwnHall
{
    public Hall Hall { get; set; } = new();
    /// <summary>How far a colony had grown when the hero last saw it (see <see cref="Settling"/>).</summary>
    public int Grown { get; set; }
    /// <summary>Whether the shared world's city has ever shown it: only then can it have been lost, rather than never taken.</summary>
    public bool Seen { get; set; }
    /// <summary>What founding it cost, handed back if the shared world never takes it.</summary>
    public int Paid { get; set; }
    /// <summary>How many times it's gone to the server without the server's city showing it since.</summary>
    public int Tries { get; set; }
}

/// <summary>What's become of one of the hero's halls, by the server's city as it just came in.</summary>
public enum HallFate
{
    /// <summary>It's there.</summary>
    Standing,
    /// <summary>It isn't, but it went to the server only a moment ago: the city that just came in was made before the server had it.</summary>
    Waiting,
    /// <summary>The server's never shown it: it goes again (it may never have got there).</summary>
    Refound,
    /// <summary>The server had it once and has lost it (a restart from an older save, say): it goes back up as the hero last saw it.</summary>
    Restore,
    /// <summary>The server won't take it, however often it's sent: the hero has what it cost back.</summary>
    Refused,
    /// <summary>Lost, and it won't go back up (someone else has built on the spot since): it's let go.</summary>
    Gone,
}

/// <summary>
/// The halls and colonies a hero founded on the shared world, kept in the hero's own save apart from the city (which is
/// the server's, and is replaced by whatever the server sends). Every time the server's city comes in, each is looked
/// for in it, and anything missing is put back: a colony founded a moment ago that the server's last word didn't have
/// yet, one the server never got, or one the server lost.
/// </summary>
public sealed class HallBook
{
    public List<OwnHall> Halls { get; set; } = [];

    /// <summary>How many times a hall the server's never shown goes to it before it's given up for refused; and one it lost, before it's let go.</summary>
    public const int MostTries = 2, MostRestores = 3;

    public OwnHall? Of(string key) => Halls.FirstOrDefault(h => h.Hall.Key == key);

    /// <summary>A hall the hero just founded (and paid for), on its way to the server.</summary>
    public void Founded(Hall hall, int paid)
    {
        Halls.RemoveAll(h => h.Hall.Key == hall.Key);
        Halls.Add(new OwnHall { Hall = Copy(hall), Paid = paid, Tries = 1 });
    }

    /// <summary>A hall the hero shut: it's no longer theirs to keep.</summary>
    public void Closed(string key) => Halls.RemoveAll(h => h.Hall.Key == key);

    /// <summary>
    /// With the server's city just in: each of the hero's halls standing in it (and any of theirs it has that this book
    /// didn't, founded before it was kept), and what's to be done about each one missing. <paramref name="waiting"/>
    /// says whether a hall went to the server so lately that the city may have been made before it got there.
    /// </summary>
    public List<(OwnHall Own, HallFate Fate)> Check(CityEconomy city, string owner, Func<string, bool> waiting)
    {
        foreach (var h in city.Halls.Values.Where(h => h.Owner == owner && Of(h.Key) is null).ToList())
            Halls.Add(new OwnHall { Hall = Copy(h), Seen = true });
        var fates = new List<(OwnHall, HallFate)>();
        foreach (var own in Halls.ToList())
        {
            var key = own.Hall.Key;
            HallFate fate;
            if (city.Halls.TryGetValue(key, out var there))
            {
                own.Hall = Copy(there);
                if (there.Kind == HallKind.Colony) own.Grown = city.GrownOf(there.Town);
                (own.Seen, own.Paid, own.Tries, fate) = (true, 0, 0, HallFate.Standing);
            }
            else if (waiting(key)) fate = HallFate.Waiting;
            else if (!own.Seen) fate = own.Tries++ < MostTries ? HallFate.Refound : HallFate.Refused;
            else fate = own.Tries++ < MostRestores ? HallFate.Restore : HallFate.Gone;
            if (fate is HallFate.Refused or HallFate.Gone) Halls.Remove(own);
            fates.Add((own, fate));
        }
        return fates;
    }

    /// <summary>
    /// What goes to the server to put a hall back: founded again (as it stood, on a server that knows how), and a colony
    /// grown again to where it had got.
    /// </summary>
    public static List<CityAction> Rebuild(OwnHall own, CityEconomy city, bool restore)
    {
        var actions = new List<CityAction> { restore ? CityAction.HallRestore(Copy(own.Hall)) : CityAction.HallFound(Copy(own.Hall)) };
        if (own.Hall.Kind == HallKind.Colony)
            for (var s = city.GrownOf(own.Hall.Town) + 1; s <= own.Grown; s++) actions.Add(CityAction.Grew(own.Hall.Town, s));
        return actions;
    }

    /// <summary>A hall of its own, not shared with any city it was copied from.</summary>
    public static Hall Copy(Hall h) => JsonSerializer.Deserialize<Hall>(JsonSerializer.Serialize(h))!;
}
