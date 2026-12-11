using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The hero's people on watch (see <see cref="Watch"/>): an apprentice or a squire posted, from the company (P), to a
/// place the hero rules (one of their colonies, or a town whose table they hold alone) or to one of the hero's own halls
/// (a monastery, a spire, a fight club, any of them). They go there and stand about its heart, out of the hero's fights
/// and safe from whatever the hero meets on the road, till the hero brings them back (a word to them there, or from the
/// company). At a hall they stand with its own fighters by the gate and go at whatever comes onto its grounds (see
/// HallKeep). A place the hero loses sends them home. Opt-in: nobody's posted unless the hero posts them.
/// </summary>
public partial class Main
{
    readonly Dictionary<string, Person> _watchers = [];

    /// <summary>The places the hero can post someone to, by council key: what each is called, and its heart.</summary>
    IEnumerable<(string Place, string Called, Vector3 At)> WatchPlaces()
    {
        foreach (var key in Watch.Posts(_city, _player.Company).ToList())
            if (WatchPlace(key) is { } w) yield return (key, w.Called, w.At);
    }

    /// <summary>A place the hero rules, by its council's key: a colony's yard, or a town's heart.</summary>
    (string Called, Vector3 At)? WatchPlace(string key)
    {
        if (WatchHall(key) is { } hall) return (hall.Name, new Vector3((float)hall.X, 0, (float)hall.Z));
        if (_city.ColoniesOf(_player.Company).FirstOrDefault(h => h.Town == key) is { } colony) return (colony.Name, new Vector3((float)colony.X, 0, (float)colony.Z));
        if (_world.Find(key) is { } town) return (_city.CouncilOf(key).Name is { Length: > 0 } n ? n : town.Name, new Vector3((float)town.X, 0, (float)town.Z));
        return null;
    }

    public string WatchCalled(string key) => TheVoid.IsCrewPost(key) ? CrewCalled(key) : WatchPlace(key)?.Called ?? "a place of yours";

    /// <summary>The hall a watch place stands for, if it's one of the hero's halls and not a town or a colony.</summary>
    Hall? WatchHall(string key) => key.StartsWith(Watch.HallMark, StringComparison.Ordinal) && _city.Halls.TryGetValue(key[Watch.HallMark.Length..], out var h) ? h : null;

    /// <summary>Where the n-th of the watch at a place stands: round a colony's yard on the side away from its stall, or in a ring a little out from a town's heart.</summary>
    Vector3? WatchSpot(string key, int n)
    {
        if (WatchHall(key) is not null || WatchPlace(key) is not { } w) return null; // at a hall they stand with its fighters (see HallKeep), not as folk to talk to
        var centre = w.At;
        var colony = _city.ColoniesOf(_player.Company).Any(h => h.Town == key);
        var gate = Mathf.Atan2(-centre.Z, -centre.X); // the side facing home, as a colony's laid out (see HallCompound)
        var a = gate + (colony ? 0.6f : 0) + n * (colony ? 0.55f : 0.45f);
        var spot = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (colony ? 3.6f : 10f);
        return spot with { Y = City.FloorAt(spot) };
    }

    /// <summary>One of the company posted on watch at a place of the hero's: off the road, and drawn there when the hero's near.</summary>
    public bool PostOnWatch(Bond bond, string place)
    {
        if (!Watch.CanPost(bond) || !Watch.Posts(_city, _player.Company).Contains(place)) return false;
        var hall = WatchHall(place);
        if (hall is not null && !Watch.RoomAtHall(_bonds, place))
        {
            Sound.Ui("error");
            _hud.Toast($"{hall.Name} has {Watch.MostAtHall} of yours on watch already, and that's as many as its yard wants. Bring one back first.", 7);
            return false;
        }
        bond.Posted = place;
        bond.Following = false;
        if (BodyOf(bond) is { } body) { _companions.Remove(body); body.QueueFree(); }
        StableSpareMounts();
        TendWatchers();
        TellHallWatch(force: true); // the hall keeps who's on its watch, for every other player to see
        KeepHalls(); // at a hall, they take their place at its gate at once
        Sound.Ui("quest", -6);
        _hud.Toast(hall is not null ? $"{bond.Name} goes to keep watch at {hall.Name}: they'll stand with its {hall.Plan.Members} and fight for it, out of your fights till you send for them."
            : $"{bond.Name} goes to keep watch at {WatchCalled(place)}, out of your fights till you send for them.", 7);
        _hud.Log($"{bond.Name} went to keep watch at {WatchCalled(place)}.");
        Save();
        return true;
    }

    /// <summary>Back from the watch: at the hero's side if there's room, else waiting at home.</summary>
    public void BringFromWatch(Bond bond)
    {
        if (bond.Posted is not { } place) return;
        bond.Posted = null;
        if (_watchers.Remove(bond.Id, out var p) && IsInstanceValid(p)) Dismiss(p);
        var crew = TheVoid.IsCrewPost(place);
        if (crew) LeftTheCrew(bond, place);
        TellHallWatch(force: true);
        KeepHalls(); // off a hall's gate
        bond.Following = MayFollow(bond);
        if (bond.Following) BringCompanion(bond);
        var from = crew ? $"the crew of {CrewCalled(place)}" : $"the watch at {WatchCalled(place)}";
        _hud.Toast(bond.Following ? $"{bond.Name} comes back from {from}." : $"{bond.Name} comes off {from}, and waits at {WaitsAt}: no room at your side.", 6);
        Save();
    }

    /// <summary>One of the company not at the hero's side any more, and waiting at home.</summary>
    public void SendHome(Bond bond)
    {
        bond.Following = false;
        if (BodyOf(bond) is { } body) { _companions.Remove(body); body.QueueFree(); }
        StableSpareMounts();
        Save();
    }

    /// <summary>The party's watch options for one of the company: post them to each place of the hero's, or bring them back.</summary>
    IEnumerable<(string, Action)> WatchOptions(Bond bond)
    {
        foreach (var aboard in GuardOptions(bond)) yield return aboard; // or left aboard the skyboat or the ship
        if (bond.Posted is { } place)
        {
            if (VesselGuards.IsPlace(place)) yield break;
            yield return (TheVoid.IsCrewPost(place) ? $"Bring {bond.Name} back from the crew of {CrewCalled(place)}" : $"Bring {bond.Name} back from the watch at {WatchCalled(place)}", () => { BringFromWatch(bond); ShowParty(); });
            yield break;
        }
        if (!Watch.CanPost(bond)) yield break;
        foreach (var (key, called, _) in WatchPlaces().ToList())
            yield return ($"Post {bond.Name} on watch at {called}", () => { PostOnWatch(bond, key); ShowParty(); });
        foreach (var o in CrewOptions(bond)) yield return o; // or sent up to crew the ring, or a colony on another world
    }

    /// <summary>The watch drawn where they stand when the hero's near, and sent home from a place that isn't the hero's any more.</summary>
    void TendWatchers()
    {
        var ours = Watch.Posts(_city, _player.Company).ToHashSet();
        foreach (var post in CrewPosts()) ours.Add(post.Place); // the ring and the colonies past the sky are the hero's too (see StarCrewLife)
        foreach (var b in _bonds.Where(b => b.Posted is { } at && !VesselGuards.IsPlace(at) && !ours.Contains(at)).ToList())
        {
            _hud.Log($"{b.Name} comes home from the watch: {WatchCalled(b.Posted!)} isn't yours any more.");
            b.Posted = null;
            b.Following = false;
        }
        TellHallWatch();
        var pos = _player.GlobalPosition;
        var spots = new Dictionary<string, Vector3>();
        foreach (var g in _bonds.Where(b => b.Posted is not null).GroupBy(b => b.Posted!))
        {
            var n = 0;
            foreach (var b in g) if (WatchSpot(g.Key, n++) is { } at) spots[b.Id] = at;
        }
        foreach (var id in _watchers.Keys.ToList())
        {
            var p = _watchers[id];
            if (!IsInstanceValid(p) || !spots.TryGetValue(id, out var at) || at.DistanceTo(pos) > 180)
            {
                if (IsInstanceValid(p)) Dismiss(p);
                _watchers.Remove(id);
            }
        }
        foreach (var b in _bonds.Where(b => b.Posted is not null && !_watchers.ContainsKey(b.Id)).ToList())
        {
            if (!spots.TryGetValue(b.Id, out var at) || at.DistanceTo(pos) > 160) continue;
            var sex = WorldGen.StableHash(b.Id) % 2 == 0 ? Sex.Female : Sex.Male;
            var npc = new Npc($"{Watch.NpcMark}{b.Id}", b.Name, sex, (int)Math.Max(13, b.JoinAge), $"on watch at {WatchCalled(b.Posted!)}", "city:tristinwold", "Tristinwold",
                "One of your company, keeping watch here for you.", ["the watch"], "steady", "All quiet. Mostly.", at.X, at.Z, Race: b.Race ?? "human");
            _watchers[b.Id] = MeetAt(npc, "guard", at.Y);
        }
    }

    /// <summary>What one of the watch can do for the hero.</summary>
    IEnumerable<(string, Action)> WatchTalk(Person person)
    {
        if (_bonds.FirstOrDefault(b => Watch.NpcMark + b.Id == person.Npc.Id) is not { Posted: { } place } bond) yield break;
        if (TheVoid.IsCrewPost(place))
            yield return ("How is it out here?", () => Say(person, $"A long way from a tavern. But {CrewCalled(place)} runs better for having hands on it: {CrewAt(place)} of us here, and the books show it. Level {bond.Level}, if you're asking: send for me when you want me."));
        else
        yield return ("How's the watch?", () => Say(person, $"Quiet enough. I walk the place morning and night, and nobody gets in that {WatchCalled(place)} doesn't want in. Level {bond.Level}, if you're asking: send for me when you want me."));
        yield return ("Come back with me.", () =>
        {
            _hud.EndTalk();
            BringFromWatch(bond);
        });
    }

    /// <summary>Who of the company is on watch at a hall of the hero's just now, as the hall keeps them.</summary>
    List<string> HallWatchNow(Hall h) => [.. _bonds.Where(b => b.Posted == Watch.HallPlace(h)).Take(Watch.MostAtHall).Select(b => Halls.Watcher(b.Name, b.Level))];

    readonly Dictionary<string, double> _hallWatchTold = [];
    const double HallWatchEvery = 30;

    /// <summary>
    /// Each of the hero's halls told who of the company is on watch at it, whenever what it keeps isn't what's so (one
    /// posted or brought back, a level gained, a server come back without it): that's what other players' games draw.
    /// Only on a world that keeps it (playing alone, or a server that says so), and not over and over.
    /// </summary>
    void TellHallWatch(bool force = false)
    {
        if (!ManyHalls) return; // out of touch with the server, it's kept here and goes with the link when it's back (see Share)
        foreach (var h in _city.HallsOf(_player.Company).ToList())
        {
            var now = HallWatchNow(h);
            if (now.SequenceEqual(h.Watch)) continue;
            if (!force && _clock - _hallWatchTold.GetValueOrDefault(h.Key, double.NegativeInfinity) < HallWatchEvery) continue;
            _hallWatchTold[h.Key] = _clock;
            DoCity(CityAction.HallWatch(h.Key, now));
        }
    }

    /// <summary>What a hall's steward offers its founder about the watch: one of the company posted here, or sent back to the hero's side.</summary>
    IEnumerable<(string, Action)> HallWatchTalk(Person person, Hall h)
    {
        if (h.Kind == HallKind.Colony || h.Owner != _player.Company) yield break;
        var place = Watch.HallPlace(h);
        foreach (var b in _bonds.Where(b => b.Posted == place).ToList())
            yield return ($"Send {b.Name} back to my side (on watch here)", () => { _hud.EndTalk(); BringFromWatch(b); });
        if (!Watch.RoomAtHall(_bonds, place)) yield break;
        foreach (var b in _bonds.Where(b => b.Following && Watch.CanPost(b)).ToList())
            yield return ($"Post {b.Name} on watch here (level {b.Level}; they'll fight for the place till you send for them)", () =>
            {
                if (PostOnWatch(b, place)) Say(person, $"We'll find {b.Name} a bed and a place at the gate. Nothing gets in here that we don't want in.");
            });
    }

    /// <summary>For the self-test.</summary>
    public Person? WatcherForTest(Bond bond) { TendWatchers(); return _watchers.GetValueOrDefault(bond.Id); }
    public List<string> WatchPlacesForTest() => [.. WatchPlaces().Select(w => w.Place)];
}
