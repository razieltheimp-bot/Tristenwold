using System.Text.Json;

namespace Tristinwold.Gameplay;

/// <summary>One of the hero's own shrines as their save keeps it: the shrine as last seen, and whether the shared world ever had it.</summary>
public sealed class OwnShrine
{
    public Shrine Shrine { get; set; } = new();
    /// <summary>Whether the shared world's city has ever shown it: only then can it have been lost, rather than never taken.</summary>
    public bool Seen { get; set; }
    /// <summary>What raising it cost, handed back if the shared world never takes it.</summary>
    public int Paid { get; set; }
    /// <summary>How many times it's gone to the server without the server's city showing it since.</summary>
    public int Tries { get; set; }
}

/// <summary>What's become of one of the hero's shrines, by the server's city as it just came in (as <see cref="HallFate"/>, for a hall).</summary>
public enum ShrineFate { Standing, Waiting, Refound, Restore, Refused, Gone }

/// <summary>
/// The shrines a hero raised on the shared world, and the faith they follow, kept in the hero's own save apart from the
/// city (which is the server's, and is replaced by whatever the server sends). A shrine raised a moment before the
/// server's next word, one the server never got, or one it lost would otherwise simply vanish, and the crowns it cost
/// with it. Every time the server's city comes in, each is looked for in it, and anything missing is put back or paid
/// back; and a faith the hero follows that the city no longer has them down for is joined again while it stands.
/// </summary>
public sealed class ShrineBook
{
    public List<OwnShrine> Shrines { get; set; } = [];
    /// <summary>The faith the hero follows (see <see cref="CityEconomy.FaithKey"/>), as they last left it.</summary>
    public string? Follows { get; set; }
    /// <summary>How many times that's been said to the server again, and the day its shrines were first found gone (0: they stand).</summary>
    public int FollowTries { get; set; }
    public int FollowMissed { get; set; }

    public const int MostTries = 2, MostRestores = 3, MostFollowTries = 3, FollowKeptDays = 5;

    /// <summary>Whether two are the same shrine: the same founder's, on the same spot (the world gives each its own number, so that's no guide).</summary>
    public static bool Same(Shrine a, Shrine b) =>
        a.Owner.Equals(b.Owner, StringComparison.OrdinalIgnoreCase) && (a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z) < 4;

    public OwnShrine? Of(Shrine s) => Shrines.FirstOrDefault(o => Same(o.Shrine, s));

    /// <summary>A shrine the hero just raised (and paid for), on its way to the server.</summary>
    public void Founded(Shrine shrine, int paid)
    {
        Shrines.RemoveAll(o => Same(o.Shrine, shrine));
        Shrines.Add(new OwnShrine { Shrine = Copy(shrine), Paid = paid, Tries = 1 });
    }

    /// <summary>A shrine the hero pulled down: no longer theirs to keep.</summary>
    public void Down(Shrine shrine) => Shrines.RemoveAll(o => Same(o.Shrine, shrine));

    /// <summary>
    /// With the server's city just in: each of the hero's shrines standing in it (and any of theirs it has that this
    /// book didn't), and what's to be done about each one missing. <paramref name="waiting"/> says whether a shrine went
    /// to the server so lately that the city may have been made before it got there.
    /// </summary>
    public List<(OwnShrine Own, ShrineFate Fate)> Check(CityEconomy city, string owner, Func<Shrine, bool> waiting)
    {
        foreach (var s in city.Shrines.Where(s => s.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase) && Of(s) is null).ToList())
            Shrines.Add(new OwnShrine { Shrine = Copy(s), Seen = true });
        var fates = new List<(OwnShrine, ShrineFate)>();
        foreach (var own in Shrines.ToList())
        {
            ShrineFate fate;
            if (city.Shrines.FirstOrDefault(s => Same(s, own.Shrine)) is { } there)
            {
                own.Shrine = Copy(there);
                (own.Seen, own.Paid, own.Tries, fate) = (true, 0, 0, ShrineFate.Standing);
            }
            else if (waiting(own.Shrine)) fate = ShrineFate.Waiting;
            else if (!own.Seen) fate = own.Tries++ < MostTries ? ShrineFate.Refound : ShrineFate.Refused;
            else fate = own.Tries++ < MostRestores ? ShrineFate.Restore : ShrineFate.Gone;
            if (fate is ShrineFate.Refused or ShrineFate.Gone) Shrines.Remove(own);
            fates.Add((own, fate));
        }
        return fates;
    }

    /// <summary>What's to be done about the faith the hero follows, by the server's city as it just came in.</summary>
    public enum Following { Nothing, Rejoin, Forgotten }

    /// <summary>
    /// With the server's city just in: whether the hero's still down as one of their faith. The city's word is taken
    /// when it has one; when it has none but the faith still stands, they're put down for it again (a few times, then
    /// it's let go); and a faith whose shrines stay gone for some days is forgotten.
    /// </summary>
    public Following CheckFollowing(CityEconomy city, string hero, bool waiting)
    {
        if (city.Faithful.TryGetValue(hero, out var now)) { (Follows, FollowTries, FollowMissed) = (now, 0, 0); return Following.Nothing; }
        if (Follows is not { } key) return Following.Nothing;
        if (!city.ShrinesOf(key).Any())
        {
            if (FollowMissed == 0) FollowMissed = Math.Max(1, city.Day);
            if (city.Day - FollowMissed < FollowKeptDays) return Following.Nothing;
            (Follows, FollowTries, FollowMissed) = (null, 0, 0);
            return Following.Forgotten;
        }
        FollowMissed = 0;
        if (waiting) { city.Faithful[hero] = key; return Following.Nothing; }
        if (FollowTries++ >= MostFollowTries) { (Follows, FollowTries) = (null, 0); return Following.Forgotten; }
        city.Faithful[hero] = key;
        return Following.Rejoin;
    }

    /// <summary>A shrine of its own, not shared with any city it was copied from.</summary>
    public static Shrine Copy(Shrine s) => JsonSerializer.Deserialize<Shrine>(JsonSerializer.Serialize(s))!;
}
