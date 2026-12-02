using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// The wild's creatures, shared with every hero on the server (see <see cref="Wire.CreaturesFeature"/>). The land puts its
/// herds in the same places for everyone, so a wolf of a pack is the same wolf in every game (<see cref="Enemy.SharedKey"/>).
/// Each game still moves its own; what's done to them is shared: harm done here goes to the server, harm done in other
/// games comes off it here, and one killed anywhere is dead here too (and isn't brought back with its herd) until the
/// herd moves back in. Against an older server, every game's wilds are its own, as before.
/// </summary>
public partial class Main
{
    bool _serverCreatures;
    /// <summary>What this game has told the server each creature out here has left, and the server's word on every one hurt or dead (and when it said so).</summary>
    readonly Dictionary<string, double> _toldCreature = [];
    readonly Dictionary<string, (double Health, double At)> _creatureHealth = [];
    /// <summary>How long the server's word on a creature holds: as long as the server remembers it.</summary>
    const double CreatureMemory = 600;

    public bool SharesCreatures => _serverCreatures && _client is { Status: ClientStatus.Connected };

    /// <summary>One of the wild's creatures whose wounds are shared: not one made a deviant (that's the deviants' business), nor tamed, nor a stand-in.</summary>
    static bool SharedCreature(Enemy e) => IsInstanceValid(e) && e.SharedKey is not null && e.DeviantId is null && !e.HeroesRival && e.Hero is null && e.Bond is null && !e.Sparring;

    double CreatureLeft(string key) => _creatureHealth.TryGetValue(key, out var h) && _clock - h.At < CreatureMemory ? h.Health : 1;

    /// <summary>A few times a second (with the deviants): harm done here goes to the server, and one just brought out is as hurt as it is, or not there at all if it's dead.</summary>
    void TendSharedCreatures()
    {
        var here = new HashSet<string>();
        foreach (var e in Enemies().Where(SharedCreature).ToList())
        {
            var key = e.SharedKey!;
            if (!here.Add(key)) continue;
            var max = Math.Max(1, e.Stats.MaxHealth);
            var now = e.State == EnemyState.Dead ? 0 : e.Stats.Health / max;
            if (!_toldCreature.TryGetValue(key, out var told))
            {
                var shared = CreatureLeft(key);
                if (shared <= 0 && e.State != EnemyState.Dead) { e.QueueFree(); continue; } // killed by someone, somewhere: its herd comes back without it
                if (e.State != EnemyState.Dead && shared < now - 1e-6) { e.Stats.Lose((now - shared) * max); e.RefreshPlate(); now = shared; }
                _toldCreature[key] = now;
                continue;
            }
            if (now < told - 1e-4)
            {
                _client?.Send(new StrikeCreature(key, told - now));
                _toldCreature[key] = now;
            }
        }
        foreach (var gone in _toldCreature.Keys.Where(k => !here.Contains(k)).ToList()) _toldCreature.Remove(gone);
    }

    /// <summary>One of the wild's creatures took harm in somebody's game: it takes it here too, and at nothing it falls, the kill to whoever's blow did it.</summary>
    void CreatureHurtHere(CreatureHurt h)
    {
        _creatureHealth[h.Key] = (h.Health, _clock);
        foreach (var e in Enemies().Where(e => SharedCreature(e) && e.SharedKey == h.Key && e.State != EnemyState.Dead).ToList())
        {
            if (h.Health <= 0) { e.FallForGood(byCompany: string.Equals(h.Killer, _player.Company, StringComparison.OrdinalIgnoreCase)); continue; }
            if (!_toldCreature.TryGetValue(h.Key, out var told) || h.Health >= told) continue; // (one not yet looked at takes it when it is)
            e.Stats.Lose((told - h.Health) * Math.Max(1, e.Stats.MaxHealth));
            e.RefreshPlate();
            e.Figure.Hurt();
            _toldCreature[h.Key] = h.Health;
            if (e.Stats.Health <= 0.5)
            {
                _client?.Send(new StrikeCreature(h.Key, h.Health)); // the last of it, here
                _toldCreature[h.Key] = 0;
                e.FallForGood(byCompany: true);
            }
        }
        if (h.Health <= 0) _toldCreature.Remove(h.Key);
    }

    /// <summary>Joining: the server's word on every creature hurt or dead just now, in place of whatever this game heard before.</summary>
    void CreaturesNow(Creatures c)
    {
        _creatureHealth.Clear();
        foreach (var h in c.Hurt) CreatureHurtHere(h);
    }

    /// <summary>For the self-test.</summary>
    public bool ServerCreaturesForTest { get => _serverCreatures; set => _serverCreatures = value; }
}
