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
    /// <summary>Whether the server keeps more than one hall of a kind for a founder (see <see cref="Wire.ManyHallsFeature"/>).</summary>
    bool _serverManyHalls;
    bool? _manyHallsForced;

    /// <summary>Whether the hero can found another hall of a kind they already have: playing alone, or on a server that keeps each one's number.</summary>
    bool ManyHalls => _manyHallsForced ?? (_client is null || _serverManyHalls);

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
        if (a is { Kind: "council_seat", Town: { } town }) _seatSentAt[town] = _clock;
        if (a.Kind is "faith_found" or "faith_restore") _shrineSentAt[ShrineSpot(a.X, a.Z)] = _clock;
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
                    if (own.Hall.Kind != HallKind.Colony) _city.Halls[key].Watch = HallWatchNow(_city.Halls[key]); // held up from our own record of it, it keeps who we have on watch there
                    break;
                case HallFate.Refound or HallFate.Restore:
                    var again = HallBook.Rebuild(own, _city, restore: fate == HallFate.Restore && _serverHalls);
                    _city.Halls[key] = HallBook.Copy(own.Hall);
                    if (own.Hall.Kind != HallKind.Colony) _city.Halls[key].Watch = HallWatchNow(_city.Halls[key]); // held up from our own record of it, it keeps who we have on watch there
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

    /// <summary>When each council seat last went to the server: a city without it, made before the server had it, is only out of date.</summary>
    readonly Dictionary<string, double> _seatSentAt = [];

    /// <summary>Which shared world this is, for the seats kept on it: the server's address.</summary>
    string SharedWorld => _args.GetValueOrDefault("server", "127.0.0.1:7777");

    bool SeatOnItsWay(string town) =>
        _seatSentAt.TryGetValue(town, out var at) && _clock - at < HallWait || _unshared.Any(a => a.Kind == "council_seat" && a.Town == town);

    /// <summary>
    /// With the server's city just in: the hero's council seats looked for in it (see <see cref="SeatBook"/>). One that's
    /// gone missing with nothing in the city to say why is claimed back; one a deviant took or the council voted away
    /// is left as the city has it.
    /// </summary>
    void KeepOwnSeats()
    {
        var me = _player.Company;
        var changed = false;
        foreach (var (own, fate) in _pursuits.Seats.Check(_city, me, SharedWorld, SeatOnItsWay))
        {
            var name = own.Name.Length > 0 ? own.Name : _city.NameOfTown(own.Town);
            switch (fate)
            {
                case SeatFate.Waiting: // the server's word was older than the seat: it stays theirs meanwhile
                    SitHere(own.Town, me);
                    break;
                case SeatFate.Reclaim:
                    SitHere(own.Town, me);
                    SendCity(CityAction.CouncilSeat(own.Town, me));
                    if (own.Tries == 1) _hud.Log($"Your seat on the council of {name} had gone from the shared world. It's being claimed back.");
                    changed = true;
                    break;
                case SeatFate.VotedOff:
                    _hud.Log($"The council of {name} voted you off its table.");
                    changed = true;
                    break;
                case SeatFate.Refused:
                    _hud.Log($"The council of {name} wouldn't seat you again, however often it was asked. Ask its clerk when you're next there.");
                    changed = true;
                    break;
                case SeatFate.Gone:
                    changed = true;
                    break;
            }
        }
        if (changed) Save();
    }

    /// <summary>The hero at a council's table in our copy of the city, with no news made of it.</summary>
    void SitHere(string town, string hero)
    {
        var c = _city.CouncilOf(town);
        if (!c.Heroes.Contains(hero)) c.Heroes.Add(hero);
    }

    public SeatBook OwnSeatsForTest => _pursuits.Seats;
    /// <summary>For the self-test: as if every seat had gone to the server long ago.</summary>
    public void OverdueSeatsForTest() { foreach (var town in _seatSentAt.Keys.ToList()) _seatSentAt[town] = double.MinValue; }

    /// <summary>For the self-test: as if every hall had gone to the server long ago.</summary>
    public void OverdueHallsForTest() { foreach (var key in _hallSentAt.Keys.ToList()) _hallSentAt[key] = double.MinValue; }
    public HallBook OwnHallsForTest => _pursuits.Halls;
    public void ServerHallsForTest(bool knows) => _serverHalls = knows;
    public void ManyHallsForTest(bool? knows) => _manyHallsForced = knows;
    public void UnsharedForTest() => _sharedCity = false;
}
