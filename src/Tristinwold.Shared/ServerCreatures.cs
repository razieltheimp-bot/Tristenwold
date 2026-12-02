namespace Tristinwold.Shared;

/// <summary>
/// The wild's creatures, shared (see <see cref="Wire.CreaturesFeature"/>): the land puts every herd in the same place for
/// everyone, so each creature has the same name in every game (its herd and its place in it). Each game moves its own,
/// but what's done to them is the server's: harm from any game wears down the one health, a creature killed in one game is
/// dead in all of them, and a while after (as long as a herd takes to move back in) it's forgotten, whole again.
/// </summary>
public sealed partial class ServerCore
{
    readonly HashSet<string> _creatureKnowers = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Each creature hurt or dead: how much of it is left, and when it was last struck.</summary>
    readonly Dictionary<string, (double Health, DateTime At)> _creatures = [];
    /// <summary>How long a wound, or a death, is remembered: as long as a herd wiped out takes to move back in.</summary>
    public static readonly TimeSpan CreatureMemory = TimeSpan.FromMinutes(10);
    /// <summary>The most creatures remembered at once, and the longest name one may have.</summary>
    const int MostCreatures = 20_000, LongestCreatureKey = 120;

    void KnowsCreatures(string player, Hello hello)
    {
        if (hello.Knows?.Contains(Wire.CreaturesFeature) == true) _creatureKnowers.Add(player);
        else _creatureKnowers.Remove(player);
    }

    /// <summary>The ones whose wounds and deaths have been forgotten go: whole again.</summary>
    void ForgetOldWounds()
    {
        var now = _clock();
        foreach (var key in _creatures.Where(kv => now - kv.Value.At >= CreatureMemory).Select(kv => kv.Key).ToList()) _creatures.Remove(key);
    }

    /// <summary>For a game joining: every creature hurt or dead just now.</summary>
    Creatures? CreaturesFor(string player)
    {
        if (!_creatureKnowers.Contains(player)) return null;
        ForgetOldWounds();
        return new Creatures(_creatures.Select(kv => new CreatureHurt(kv.Key, kv.Value.Health)).ToList());
    }

    /// <summary>
    /// Harm done to a creature in one game: worn down for everyone, the other games told what's left. Killed, everyone's
    /// told whose blow it was (a creature already dead stays dead, and isn't killed twice).
    /// </summary>
    IReadOnlyList<Outgoing> OnStrikeCreature(string player, StrikeCreature s)
    {
        if (!_creatureKnowers.Contains(player) || string.IsNullOrWhiteSpace(s.Key) || s.Key.Length > LongestCreatureKey || !double.IsFinite(s.Share) || s.Share <= 0) return [];
        ForgetOldWounds();
        var left = _creatures.TryGetValue(s.Key, out var was) ? was.Health : 1;
        if (left <= 0) return [];
        if (!_creatures.ContainsKey(s.Key) && _creatures.Count >= MostCreatures) return []; // the wilds are full of wounds: this one's its own game's
        left = Math.Max(0, left - Math.Min(1, s.Share));
        if (left < 1e-9) left = 0;
        _creatures[s.Key] = (left, _clock());
        var fell = left == 0;
        return _creatureKnowers.Where(p => fell || !p.Equals(player, StringComparison.OrdinalIgnoreCase))
            .Select(p => new Outgoing(p, new CreatureHurt(s.Key, left, fell ? player : null))).ToList();
    }
}
