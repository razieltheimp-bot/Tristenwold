using Tristinwold.Deviant;

namespace Tristinwold.Shared;

/// <summary>
/// The deviants every game on the server shares (see <see cref="Wire.DeviantsFeature"/>): one health for each, worn down by
/// whoever's fighting it in whatever game, and where the roaming ones walk. A deviant dropped into one hero's fight isn't
/// dropped into anyone else's while that lasts: there's only one of it.
/// </summary>
public sealed partial class ServerCore
{
    /// <summary>The games that know the shared deviants: only they are told of their wounds.</summary>
    readonly HashSet<string> _deviantKnowers = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Deviants put into a hero's fight, whose, and when (until that fight's reported, the hero goes, or it's been a while).</summary>
    readonly Dictionary<Guid, (string Player, DateTime At)> _planted = [];
    /// <summary>How long a deviant dropped into a fight stays that fight's, if nothing's heard of it.</summary>
    public static readonly TimeSpan PlantedFor = TimeSpan.FromMinutes(10);
    /// <summary>The furthest out a roaming deviant can be sent (the world is far smaller).</summary>
    const double FarthestRoam = 100_000;

    void KnowsDeviants(string player, Hello hello)
    {
        if (hello.Knows?.Contains(Wire.DeviantsFeature) == true) _deviantKnowers.Add(player);
        else _deviantKnowers.Remove(player);
    }

    void ForgetDeviants(string player)
    {
        _deviantKnowers.Remove(player);
        foreach (var id in _planted.Where(kv => kv.Value.Player.Equals(player, StringComparison.OrdinalIgnoreCase)).Select(kv => kv.Key).ToList()) _planted.Remove(id);
    }

    /// <summary>Whether a deviant is in another hero's fight just now.</summary>
    bool BusyElsewhere(Guid id, string player) =>
        _planted.TryGetValue(id, out var p) && !p.Player.Equals(player, StringComparison.OrdinalIgnoreCase) && _online.Contains(p.Player) && _clock() - p.At < PlantedFor;

    /// <summary>
    /// Harm done to a deviant in a hero's game: it's worn down for everyone, and every other game that knows is told what's
    /// left. Brought to nothing, it falls: everyone is told whose blow it was, the world hears of it, and what it carried is
    /// that hero's.
    /// </summary>
    IReadOnlyList<Outgoing> OnStrikeDeviant(string player, StrikeDeviant s)
    {
        if (!_deviantKnowers.Contains(player)) return [];
        var events = new List<WorldEvent>();
        var area = State.Groups.TryGetValue(player, out var g) && g.Area.Length > 0 ? g.Area : null;
        if (World.Strike(s.Id, s.Share, player, area, events) is not { } hit) return [];
        Dirty = true;
        var outgoing = _deviantKnowers.Where(p => hit.Fell || !p.Equals(player, StringComparison.OrdinalIgnoreCase))
            .Select(p => new Outgoing(p, new DeviantHurt(s.Id, hit.Health, hit.Fell ? player : null))).ToList();
        if (!hit.Fell) return outgoing;
        _planted.Remove(s.Id);
        outgoing.AddRange(WorldChanged(events));
        foreach (var r in World.TakeRecovered()) outgoing.Add(new(player, new HoardRecovered(r.Name, r.Hoard.Crowns, r.Hoard.Items)));
        return outgoing;
    }

    /// <summary>A deviant goes roaming (or to ground somewhere new): it walks from there by the server's clock, and every game is told.</summary>
    IReadOnlyList<Outgoing> OnDeviantRoams(string player, DeviantRoams r)
    {
        if (!_deviantKnowers.Contains(player) || !double.IsFinite(r.X) || !double.IsFinite(r.Z) || Math.Abs(r.X) > FarthestRoam || Math.Abs(r.Z) > FarthestRoam) return [];
        var raid = r.RaidId is { Length: > 0 } id ? Clip(id, 80) : null;
        if (!World.SetRoam(r.Id, new RoamPath(r.X, r.Z, r.Seed, State.CitySeconds, raid))) return [];
        _planted.Remove(r.Id);
        return WorldChanged([]);
    }
}
