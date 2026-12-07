namespace Tristinwold.Gameplay;

/// <summary>One council seat the hero holds on a shared world, as their own save keeps it.</summary>
public sealed class OwnSeat
{
    public string Town { get; set; } = "";
    /// <summary>The town's name as last seen, for saying what became of the seat.</summary>
    public string Name { get; set; } = "";
    /// <summary>Which shared world it's on (the server's address): a seat is only claimed back on the world it was held on.</summary>
    public string World { get; set; } = "";
    /// <summary>A motion to vote the hero off was before the council when it was last seen: a seat gone after that was voted away, not lost.</summary>
    public bool Accused { get; set; }
    /// <summary>How many times it's been claimed back without the server's city showing it since.</summary>
    public int Tries { get; set; }
}

/// <summary>What's become of one of the hero's seats, by the server's city as it just came in.</summary>
public enum SeatFate
{
    /// <summary>The hero's at the table.</summary>
    Seated,
    /// <summary>They aren't, but the seat went to the server only a moment ago: the city that came in was made before the server had it.</summary>
    Waiting,
    /// <summary>The server's city has lost it, and nothing in the city says why: it's claimed back.</summary>
    Reclaim,
    /// <summary>A deviant threw the hero off, or sits at the table: the seat's theirs again when it falls, and nothing's to be done till then.</summary>
    Thrown,
    /// <summary>The council voted the hero off: it's theirs no longer.</summary>
    VotedOff,
    /// <summary>The server won't seat them, however often it's asked: it's let go.</summary>
    Refused,
    /// <summary>The place itself is gone (a colony that was shut): the seat went with it.</summary>
    Gone,
}

/// <summary>
/// The council seats a hero holds on a shared world, kept in the hero's own save apart from the city (which is the
/// server's, and is replaced by whatever the server sends). Every time the server's city comes in, each seat is looked
/// for in it, and one that's gone missing for no reason the city gives (the link dropped as it was taken, the server
/// went back to an older save) is claimed back. A seat a deviant took, or the council voted away, is left alone.
/// </summary>
public sealed class SeatBook
{
    public List<OwnSeat> Seats { get; set; } = [];

    /// <summary>How many times a missing seat is claimed back before it's given up for refused.</summary>
    public const int MostTries = 3;

    public OwnSeat? Of(string town, string world) => Seats.FirstOrDefault(s => s.Town == town && s.World == world);

    /// <summary>A seat the hero was just given, on its way to the server.</summary>
    public void Taken(string town, string name, string world)
    {
        Seats.RemoveAll(s => s.Town == town && s.World == world);
        Seats.Add(new OwnSeat { Town = town, Name = name, World = world });
    }

    /// <summary>
    /// With the server's city just in: each of the hero's seats on this world (and any the city shows that this book
    /// didn't have), and what's to be done about each one missing. <paramref name="waiting"/> says whether a seat went
    /// to the server so lately that the city may have been made before it got there.
    /// </summary>
    public List<(OwnSeat Seat, SeatFate Fate)> Check(CityEconomy city, string hero, string world, Func<string, bool> waiting)
    {
        foreach (var (town, c) in city.Councils)
            if (c.Heroes.Contains(hero) && Of(town, world) is null) Seats.Add(new OwnSeat { Town = town, World = world });
        var fates = new List<(OwnSeat, SeatFate)>();
        foreach (var own in Seats.Where(s => s.World == world).ToList())
        {
            var c = city.Councils.GetValueOrDefault(own.Town);
            SeatFate fate;
            if (c is not null && c.Heroes.Contains(hero))
            {
                own.Name = city.NameOfTown(own.Town);
                own.Accused = c.Motions.Any(m => m.Kind == MotionKind.Unseat && m.Target == hero);
                (own.Tries, fate) = (0, SeatFate.Seated);
            }
            else if (waiting(own.Town)) fate = SeatFate.Waiting;
            else if (c?.Warlord is not null || city.ThrewOff(own.Town, hero)) fate = SeatFate.Thrown;
            else if (own.Accused || c?.VotedOff.Contains(hero) == true) fate = SeatFate.VotedOff;
            else if (!city.TownStands(own.Town)) fate = SeatFate.Gone;
            else fate = own.Tries++ < MostTries ? SeatFate.Reclaim : SeatFate.Refused;
            if (fate is SeatFate.VotedOff or SeatFate.Refused or SeatFate.Gone) Seats.Remove(own);
            fates.Add((own, fate));
        }
        return fates;
    }
}

public sealed partial class CityEconomy
{
    /// <summary>A town's name, for anyone outside the city's own workings.</summary>
    public string NameOfTown(string town) => TownName(town);

    /// <summary>Whether a deviant threw a hero off a town's council (the seat's theirs again when the town's free of it).</summary>
    public bool ThrewOff(string town, string hero) => Councils.Values.Any(c => c.Warlord is { } lord && lord.ThrownOff(town).Contains(hero));

    /// <summary>Whether a town is there at all: every town but a colony always is, and a colony while its hall stands.</summary>
    public bool TownStands(string town) => !Settling.IsColony(town) || Halls.Values.Any(h => h.Kind == HallKind.Colony && h.Town == town);
}
