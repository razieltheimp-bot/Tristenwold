using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The company's people crewing what the hero holds past the sky: an apprentice or a squire sent, from the company (P)
/// or by a word to the ring's steward or over a colony's strongbox, to the orbital colony (room for six) or to a colony
/// on another world (room for four). They're posted as the watch is (see <see cref="Watch"/>, <see cref="Bond.Posted"/>):
/// out of the hero's fights, standing at their stations there when the hero comes by, till they're sent for. Each one
/// adds to the place's takings from the day they arrive (see <see cref="TheVoid.CrewShare"/>). Opt-in: nobody goes
/// unless the hero sends them.
///
/// And steam: the ring's ether-boiler, and any colony of the hero's on another world, fills the boilers of the ship
/// the hero came in (and her skyboat's), for nothing: it's the hero's own coal.
/// </summary>
public partial class Main
{
    readonly Dictionary<string, Person> _starCrew = [];

    /// <summary>Everywhere past the sky the hero can send one of the company to crew: what each is called, and how many it has work for.</summary>
    IEnumerable<(string Place, string Called, int Most)> CrewPosts()
    {
        var book = _standing.Void;
        if (book.Orbital) yield return (TheVoid.OrbitalPost, "your orbital colony", TheVoid.MostOrbitalCrew);
        foreach (var c in book.Colonies.Values.OrderBy(c => c.Founded).ToList()) yield return (TheVoid.ColonyPost(c.World), $"your colony on {c.Name}", TheVoid.MostColonyCrew);
    }

    string CrewCalled(string place) => CrewPosts().Where(p => p.Place == place).Select(p => p.Called).FirstOrDefault() ?? "a colony of yours out in the dark";
    int CrewAt(string place) => _bonds.Count(b => b.Posted == place);
    static string CrewGain(int crew) => $"{crew * TheVoid.CrewShare * 100:0}%";

    /// <summary>The place's books told how many crew it now: what it had earned is banked, and it earns at the new rate from today.</summary>
    void CountCrew(string place)
    {
        var (book, day, n) = (_standing.Void, _city.Day, CrewAt(place));
        if (place == TheVoid.OrbitalPost) TheVoid.OrbitalCrewed(book, day, n);
        else if (book.Colonies.TryGetValue(place[TheVoid.CrewMark.Length..], out var c)) TheVoid.Crewed(c, day, n);
    }

    /// <summary>One of the company sent to crew the ring or a colony on another world.</summary>
    public bool PostToCrew(Bond bond, string place)
    {
        if (!Watch.CanPost(bond)) return false;
        var post = CrewPosts().Where(p => p.Place == place).ToList();
        if (post.Count == 0) return false;
        var (_, called, most) = post[0];
        if (CrewAt(place) >= most)
        {
            Sound.Ui("error");
            _hud.Toast($"{char.ToUpperInvariant(called[0])}{called[1..]} has {most} of yours crewing it already, and that's all it has work for. Bring one back first.", 7);
            return false;
        }
        bond.Posted = place;
        bond.Following = false;
        if (BodyOf(bond) is { } body) { _companions.Remove(body); body.QueueFree(); }
        StableSpareMounts();
        CountCrew(place);
        TendStarCrew();
        Sound.Ui("quest", -6);
        var n = CrewAt(place);
        _hud.Toast($"{bond.Name} goes to crew {called}: {n} of {most} there now, and its takings are up by {CrewGain(n)} from today. Out of your fights till you send for them.", 8);
        _hud.Log($"{bond.Name} went to crew {called}.");
        Save();
        return true;
    }

    /// <summary>One of them sent for (see BringFromWatch): off the place's books, and no longer standing there.</summary>
    void LeftTheCrew(Bond bond, string place)
    {
        CountCrew(place);
        if (_starCrew.Remove(bond.Id, out var p) && IsInstanceValid(p)) Dismiss(p);
    }

    /// <summary>The party's crew options for one of the company who's free to go.</summary>
    IEnumerable<(string, Action)> CrewOptions(Bond bond)
    {
        foreach (var (place, called, most) in CrewPosts().ToList())
            if (CrewAt(place) < most)
                yield return ($"Send {bond.Name} to crew {called} ({CrewAt(place)} of {most} there; each adds {CrewGain(1)} to its takings)", () => { PostToCrew(bond, place); ShowParty(); });
    }

    /// <summary>What the ring's steward, or a colony's strongbox, offers about its crew: who's here sent back, whoever's at the hero's side left here.</summary>
    IEnumerable<(string, Action)> CrewTalk(string place)
    {
        var post = CrewPosts().Where(p => p.Place == place).ToList();
        if (post.Count == 0) yield break;
        var (_, called, most) = post[0];
        foreach (var b in _bonds.Where(b => b.Posted == place).ToList())
            yield return ($"Send {b.Name} back to my side. (crewing here, level {b.Level})", () => { _hud.EndTalk(); BringFromWatch(b); });
        if (CrewAt(place) >= most) yield break;
        foreach (var b in _bonds.Where(b => b.Following && Watch.CanPost(b)).ToList())
            yield return ($"{b.Name} stays, to crew {called}. (each adds {CrewGain(1)} to its takings)", () => { _hud.EndTalk(); PostToCrew(b, place); });
    }

    /// <summary>The crew post the hero's standing in just now: the ring, or their own colony on the world they're on.</summary>
    string? CrewPostHere => _indoors is { Kind: OrbitalKind } ? TheVoid.OrbitalPost
        : _indoors is { Kind: FarWorldKind } && _starWorld is { } w && ClaimOn(w) == _player.Company ? TheVoid.ColonyPost(w.Id) : null;

    /// <summary>Where the n-th of a place's crew stands: at a station aboard the ring, or in a line by a colony's strongbox.</summary>
    Vector3 CrewStation(string place, int n) => place == TheVoid.OrbitalPost && _orbitalPosts.Count > 0 ? _orbitalPosts[n % _orbitalPosts.Count]
        : ColonyBoxAt + new Vector3(-3.4f + n * 1.6f, 0, 3.2f);

    /// <summary>The crew of the place the hero's in drawn at their stations, and nobody left standing who isn't crewing it.</summary>
    void TendStarCrew()
    {
        var here = CrewPostHere;
        foreach (var id in _starCrew.Keys.ToList())
            if (!IsInstanceValid(_starCrew[id]) || here is null || _bonds.FirstOrDefault(b => b.Id == id)?.Posted != here)
            {
                if (IsInstanceValid(_starCrew[id])) Dismiss(_starCrew[id]);
                _starCrew.Remove(id);
            }
        if (here is null) return;
        var n = 0;
        foreach (var b in _bonds.Where(b => b.Posted == here).ToList())
        {
            var at = CrewStation(here, n++);
            if (_starCrew.ContainsKey(b.Id)) continue;
            var sex = WorldGen.StableHash(b.Id) % 2 == 0 ? Sex.Female : Sex.Male;
            var npc = new Npc($"{Watch.NpcMark}{b.Id}", b.Name, sex, (int)Math.Max(13, b.JoinAge), $"crewing {CrewCalled(here)}", "city:tristinwold", "Tristinwold",
                "One of your company, crewing this place for you.", ["the crew"], "steady", "All's well here.", at.X, at.Z, Race: b.Race ?? "human");
            _starCrew[b.Id] = MeetAt(npc, "guard", at.Y);
        }
    }

    /// <summary>Nobody's standing at a station in a place the hero has left.</summary>
    void DismissStarCrew()
    {
        foreach (var p in _starCrew.Values.Where(IsInstanceValid)) Dismiss(p);
        _starCrew.Clear();
    }

    /// <summary>Whether there's a boiler of the hero's here to fill: the ship they came in, if she steams, or her skyboat.</summary>
    bool SteamToCharge => (_sea.OwnShip && (_sea.Steam || _sea.Flies) && _sea.Fuel < SteamWorks.MostFuel - 1) || (_sea.Skyboat && _sea.SkyFuel < SteamWorks.MostFuel - 1);

    /// <summary>The ship's boilers (and her skyboat's) filled from the hero's own stores out here.</summary>
    void ChargeSteam(string from)
    {
        _hud.EndTalk();
        if (!SteamToCharge)
        {
            _hud.Toast(_sea.Steam || _sea.Flies || _sea.Skyboat ? $"{_sea.ShipName}'s fire is as high as it goes already." : $"{_sea.ShipName} has no boiler to fill.", 5);
            return;
        }
        if (_sea.OwnShip && (_sea.Steam || _sea.Flies)) _sea.Fuel = SteamWorks.MostFuel;
        if (_sea.Skyboat) _sea.SkyFuel = SteamWorks.MostFuel;
        Sound.Ui("quest", -6);
        _hud.Toast($"{from} {_sea.ShipName} is stoked right up: {SteamWorks.MostFuel / 60:0} minutes of steam in her{(_sea.Skyboat ? ", and her skyboat the same" : "")}.", 7);
        Save();
    }

    // ---- for the self-test ----
    public Person? StarCrewForTest(Bond bond) { TendStarCrew(); return _starCrew.GetValueOrDefault(bond.Id); }
    public List<string> CrewPostsForTest() => [.. CrewPosts().Select(p => p.Place)];
    public IReadOnlyList<(string Name, Vector2 At, Vector2 Size)> OrbitalRoomsForTest => _orbitalRooms;
    public Vector3 OrbitalChargeForTest => _orbitalChargeAt;
}
