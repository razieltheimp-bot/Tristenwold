using Godot;
using Tristinwold.Deviant;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// The deviants every hero on the server shares. Each has one health, kept by the server: whatever harm it takes in this
/// game (the hero's blows, their company's, a spell, a fire) goes to the server as a share of its whole health
/// (<see cref="StrikeDeviant"/>), and whatever it takes in anyone else's comes back (<see cref="DeviantHurt"/>) and is
/// taken off its body here too, so two heroes fighting it wear down the same beast, and it falls for everyone at once.
/// A body of one just come out (dropped into a fight, come hunting, met in the wilds) is as hurt as the shared world
/// has it. Turlin, each hero's own rival, isn't the shared world's: he's left out of it. Against an older server, a
/// game keeps its deviants to itself, as before.
/// </summary>
public partial class Main
{
    /// <summary>The server keeps the deviants' health and where the roaming ones walk (see <see cref="Wire.DeviantsFeature"/>).</summary>
    bool _serverDeviants;
    /// <summary>The server's city clock as last told, and this game's clock when it was.</summary>
    (double Seconds, double At)? _cityClock;
    /// <summary>What this game has told the server each deviant out here has left (0 to 1), and what the server has said of others since its last roster.</summary>
    readonly Dictionary<Guid, double> _toldHealth = [], _sharedHealth = [];
    double _deviantTick;
    (string Json, DeviantWorld World)? _roster;

    /// <summary>
    /// How long a dropped link is waited on before the shared world's deviants are let go. A link that drops for a moment
    /// and comes back (a sync the server was slow to answer) used to take the beast out from under the hero in the middle
    /// of the fight, and put it back seconds later; now it stays, and the blows landed meanwhile go when the link's back.
    /// </summary>
    public const double LinkGrace = 30;
    double? _linkLostAt;

    /// <summary>On a server that shares its deviants: their health is its, and the roaming ones walk where it says. Holds through a short drop.</summary>
    public bool SharesDeviants
    {
        get
        {
            if (!_serverDeviants || _client is null) return false;
            if (_client.Status == ClientStatus.Connected) { _linkLostAt = null; return true; }
            if (_client.Status == ClientStatus.Rejected) return false;
            _linkLostAt ??= _clock;
            return _clock - _linkLostAt < LinkGrace;
        }
    }

    /// <summary>The server's own clock (its city's), as near as this game can tell: the same moment for every game on it.</summary>
    public double ServerSeconds => _cityClock is { } c ? c.Seconds + (_clock - c.At) : 0;

    /// <summary>The shared world's deviants as the server last told it, read once for as long as it's the same.</summary>
    public DeviantWorld? Roster
    {
        get
        {
            if (_deviantJson is not { } json) return null;
            if (_roster is not { } r || !ReferenceEquals(r.Json, json)) _roster = r = (json, DeviantWorld.FromJson(json));
            return r.World;
        }
    }

    /// <summary>How much fight a deviant has left, by the server's last word.</summary>
    double SharedHealth(Guid id) => _sharedHealth.TryGetValue(id, out var h) ? h : Roster?.Find(id)?.Health ?? 1;

    /// <summary>A deviant's body whose health is the shared world's: not a hero's own rival, a companion, a sparring partner or a stand-in.</summary>
    static bool Shares(Enemy e) => IsInstanceValid(e) && e.DeviantId is not null && !e.HeroesRival && e.Hero is null && e.Bond is null && !e.Sparring;

    /// <summary>A few times a second: harm done here goes to the server, and a body just out takes the shared world's health.</summary>
    void TendSharedDeviants(double delta)
    {
        if ((_deviantTick -= delta) > 0) return;
        _deviantTick = 0.25;
        if (SharesCreatures) TendSharedCreatures(); // the wild's creatures, shared the same way
        if (!SharesDeviants) return;
        var here = new HashSet<Guid>();
        foreach (var e in Enemies().Where(Shares))
        {
            var id = e.DeviantId!.Value;
            if (!here.Add(id)) continue; // one body to a deviant
            var max = Math.Max(1, e.Stats.MaxHealth);
            var now = e.State == EnemyState.Dead ? 0 : e.Stats.Health / max;
            if (!_toldHealth.TryGetValue(id, out var told))
            {
                // Just out: as hurt as it is in the shared world.
                var shared = SharedHealth(id);
                if (e.State != EnemyState.Dead && shared < now - 1e-6) { e.Stats.Lose((now - shared) * max); e.RefreshPlate(); now = shared; }
                _toldHealth[id] = now;
                continue;
            }
            if (now < told - 1e-4)
            {
                _client?.Send(new StrikeDeviant(id, told - now));
                _toldHealth[id] = now;
            }
            else if (now > told + 0.02 && e.State is not (EnemyState.Dead or EnemyState.Fleeing))
            {
                // Healed here (grown stronger, or a draught of its own): the shared world's word on it stands.
                e.Stats.Lose((now - told) * max);
                e.RefreshPlate();
            }
        }
        foreach (var gone in _toldHealth.Keys.Where(k => !here.Contains(k)).ToList()) _toldHealth.Remove(gone);
    }

    /// <summary>A deviant took harm in somebody's game: its body here takes it too, and at nothing it falls, the bounty to whoever's blow did it.</summary>
    void DeviantHurtHere(DeviantHurt h)
    {
        _sharedHealth[h.Id] = h.Health;
        foreach (var e in Enemies().Where(e => Shares(e) && e.DeviantId == h.Id && e.State != EnemyState.Dead).ToList())
        {
            if (h.Health <= 0) { e.FallForGood(byCompany: string.Equals(h.Killer, _player.Company, StringComparison.OrdinalIgnoreCase)); continue; }
            var told = _toldHealth.GetValueOrDefault(h.Id, 1);
            if (h.Health >= told) continue;
            var max = Math.Max(1, e.Stats.MaxHealth);
            // Others' harm on top of any of this game's own not yet told.
            e.Stats.Lose((told - h.Health) * max);
            e.RefreshPlate();
            e.Figure.Hurt();
            _toldHealth[h.Id] = h.Health;
            if (e.Stats.Health <= 0.5)
            {
                _client?.Send(new StrikeDeviant(h.Id, h.Health)); // the last of it, here: the blow that brought it down was this hero's
                _toldHealth[h.Id] = 0;
                e.FallForGood(byCompany: true);
            }
        }
        if (h.Health <= 0) _toldHealth.Remove(h.Id);
    }

    /// <summary>For the self-test.</summary>
    public bool ServerDeviantsForTest { get => _serverDeviants; set => _serverDeviants = value; }
    public void ServerSecondsForTest(double seconds) => _cityClock = (seconds, _clock);
    public void TendSharedDeviantsForTest() { _deviantTick = 0; TendSharedDeviants(0); }
    /// <summary>As if the link had dropped this long ago (and were still down).</summary>
    public void LinkLostForTest(double secondsAgo) => _linkLostAt = _clock - secondsAgo;
}
