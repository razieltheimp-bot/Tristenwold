using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// The hero's own halls and colonies on the shared world, kept (see <see cref="HallBook"/>): the city is the server's,
/// and whatever it sends replaces ours, so a colony founded a moment before the server's next word, founded before its
/// first word came in at all, never got to it, or was lost by it would simply vanish. The hero's save keeps their own,
/// and each time the server's city comes in, anything of theirs it's missing is held up here and sent again; what the
/// server won't take at all is paid back.
/// </summary>
public partial class Main
{
    /// <summary>What was done to the city before the server's first word came in: it goes to the server, and onto its city, once that's here.</summary>
    readonly List<CityAction> _unshared = [];
    const int MostUnshared = 200;

    /// <summary>When each hall last went to the server: until the server's had a fair chance to show it, a city without it is only out of date.</summary>
    readonly Dictionary<string, double> _hallSentAt = [];
    const double HallWait = 20;

    /// <summary>Whether the server can put a lost hall back as it stood (see <see cref="Wire.HallFeature"/>); an older one has it founded again.</summary>
    bool _serverHalls;

    /// <summary>Something done to the city with the link up but the server's city not yet in: kept, to go with the first word.</summary>
    void HoldForServer(CityAction a)
    {
        if (_unshared.Count < MostUnshared) _unshared.Add(a);
    }

    /// <summary>Sends one thing done to the city, and notes when a hall went.</summary>
    void SendCity(CityAction a)
    {
        _client?.Send(new CityTrade(a));
        if (a.Kind is "hall_found" or "hall_restore" && a.Contract is { } key) _hallSentAt[key] = _clock;
    }

    /// <summary>With the server's first word in: what was done before it, done to its city and sent.</summary>
    void SendHeld()
    {
        foreach (var a in _unshared)
        {
            _city.Apply(a);
            SendCity(a);
        }
        _unshared.Clear();
    }

    bool HallOnItsWay(string key) => _hallSentAt.TryGetValue(key, out var at) && _clock - at < HallWait || _unshared.Any(a => a.Contract == key);

    /// <summary>With the server's city just in: the hero's own halls looked for in it, and anything missing held up and sent again, or paid back.</summary>
    void KeepOwnHalls()
    {
        var changed = false;
        foreach (var (own, fate) in _pursuits.Halls.Check(_city, _player.Company, HallOnItsWay))
        {
            var key = own.Hall.Key;
            switch (fate)
            {
                case HallFate.Waiting: // the server's word was older than the founding: it stays up meanwhile
                    _city.Halls[key] = HallBook.Copy(own.Hall);
                    break;
                case HallFate.Refound or HallFate.Restore:
                    var again = HallBook.Rebuild(own, _city, restore: fate == HallFate.Restore && _serverHalls);
                    _city.Halls[key] = HallBook.Copy(own.Hall);
                    foreach (var a in again.Skip(1)) _city.Apply(a); // grown again, here as well as there
                    foreach (var a in again) SendCity(a);
                    if (fate == HallFate.Restore) _hud.Log($"{own.Hall.Name} had gone from the shared world. It's being put back up as you left it.");
                    break;
                case HallFate.Refused:
                    _player.Crowns += own.Paid;
                    var said = $"{own.Hall.Name} never took with the rest of the world: the server wouldn't have it there.{(own.Paid > 0 ? $" The {own.Paid} crowns it cost are back in your purse." : "")}";
                    _hud.Toast(said, 12);
                    _hud.Log(said);
                    changed = true;
                    break;
                case HallFate.Gone:
                    _hud.Log($"{own.Hall.Name} is gone from the shared world, and someone else has settled where it stood.");
                    changed = true;
                    break;
            }
        }
        if (changed)
        {
            TendHallFronts();
            Save();
        }
    }

    /// <summary>For the self-test: as if every hall had gone to the server long ago.</summary>
    public void OverdueHallsForTest() { foreach (var key in _hallSentAt.Keys.ToList()) _hallSentAt[key] = double.MinValue; }
    public HallBook OwnHallsForTest => _pursuits.Halls;
    public void ServerHallsForTest(bool knows) => _serverHalls = knows;
    public void UnsharedForTest() => _sharedCity = false;
}
