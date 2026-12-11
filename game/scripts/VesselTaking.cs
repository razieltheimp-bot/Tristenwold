using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Boats and aircraft, made off with (see <see cref="Wire.VesselsFeature"/>). Every hero's skyboat and ship lies where they
/// left it for every game to see, and another hero who walks up to one can take her: she's theirs to drive till they leave
/// her, and then she lies where they left her. She's still her owner's: the harbour master will have her called home, at
/// once if nobody's in her, and otherwise the moment whoever took her steps out of her, wherever that leaves them.
/// At her own berth she's in the harbour master's keeping: nobody takes her from there, and other games don't draw her.
/// While a hero has a taken vessel, she sits in their book where their own of that kind was, and their own is put by
/// (<see cref="SeaBook.PutBy"/>). Against an older server every hero's vessels are their own business.
/// </summary>
public partial class Main
{
    bool _serverVessels, _vesselsHeard;
    IReadOnlyList<Vessel> _vessels = [];
    /// <summary>For each kind of the hero's own: how often the server says someone else has moved her, as last heard, and what was last told of her.</summary>
    readonly Dictionary<string, int> _vesselRev = [];
    readonly Dictionary<string, string> _vesselTold = [];
    /// <summary>The hero's own that someone's made off with, by kind: who has her.</summary>
    readonly Dictionary<string, string> _takenFromMe = [];
    /// <summary>Other heroes' vessels lying near, drawn.</summary>
    readonly Dictionary<(string Owner, string Kind), Node3D> _lying = [];
    /// <summary>The one this hero has taken, while they have her.</summary>
    Vessel? _borrowed;

    public bool SharesVessels => _serverVessels && _client is { Status: ClientStatus.Connected };
    bool MyOwn(Vessel v) => v.Owner.Equals(_player.Company, StringComparison.OrdinalIgnoreCase);
    /// <summary>The hero's own vessel of this kind is in someone else's hands (and isn't drawn, boarded or told of here).</summary>
    public bool OwnHidden(string kind) => _takenFromMe.ContainsKey(kind) && _borrowed?.Kind != kind;
    static float FlatGap(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
    static string Whose(Vessel v) => v.Kind == SeaBook.SkyboatKind ? $"{v.Owner}'s skyboat" : v.Name.Length > 0 ? $"{v.Name}, {v.Owner}'s ship" : $"{v.Owner}'s ship";

    /// <summary>A new server: nothing's been heard of anyone's vessels yet, and nothing told.</summary>
    void VesselsWelcome(bool server)
    {
        (_serverVessels, _vesselsHeard) = (server, false);
        _vesselTold.Clear();
        _takenFromMe.Clear();
        _vessels = [];
    }

    /// <summary>The hero's own skyboat, if she's lying somewhere with nobody in her.</summary>
    Vessel? SkyLying() => _sea.Skyboat && !AboardSkyboat && _borrowed?.Kind != SeaBook.SkyboatKind && !_takenFromMe.ContainsKey(SeaBook.SkyboatKind)
        ? new Vessel(_player.Company, SeaBook.SkyboatKind, "", SeaBook.SkyboatKind, (float)_sea.SkyX, (float)_sea.SkyZ, _skyboat?.Rotation.Y ?? 0, SkyboatBerth.X, SkyboatBerth.Z,
            _sea.SkyFuel, _sea.SkyHull, _vesselRev.GetValueOrDefault(SeaBook.SkyboatKind), Guards: GuardsTold(SeaBook.SkyboatKind)) : null;

    /// <summary>Their own ship, the same: not on a voyage, not out in the dark, and the hero not at her wheel, below, or stood on her deck.</summary>
    Vessel? ShipLying() => _sea.OwnShip && _sea.Voyage is null && !AboardShip && !InVoid && !BelowDecks && _borrowed?.Kind != SeaBook.ShipKind && !_takenFromMe.ContainsKey(SeaBook.ShipKind)
        && !(_vessel is { } mine && mine.OnDeck(_player.GlobalPosition))
        ? new Vessel(_player.Company, SeaBook.ShipKind, _sea.ShipName, _sea.ShipLook, (float)_sea.ShipX, (float)_sea.ShipZ, _vessel?.Rotation.Y ?? 0, ShipBerth.X, ShipBerth.Z,
            _sea.Fuel, _sea.Hull, _vesselRev.GetValueOrDefault(SeaBook.ShipKind), Guards: GuardsTold(SeaBook.ShipKind)) : null;

    void TellOfOwn(string kind, Vessel? v)
    {
        var key = v is null ? "gone" : $"{v.X:0.0}|{v.Z:0.0}|{v.Name}|{v.Look}|{v.Fuel:0}|{v.Hull:0}|{v.Guards}";
        if (_vesselTold.GetValueOrDefault(kind) == key) return;
        if (v is null)
        {
            if (_takenFromMe.ContainsKey(kind)) return; // whoever has her says where she is
            if (_vessels.Any(o => MyOwn(o) && o.Kind == kind) || _vesselTold.ContainsKey(kind)) _client?.Send(new VesselGone(kind));
        }
        else _client?.Send(new VesselAt(v));
        _vesselTold[kind] = key;
    }

    /// <summary>Once a second: the hero's own vessels told of, the one they've taken given up if they've left her, and other heroes' drawn where they lie.</summary>
    void TendVessels()
    {
        TendVesselGuards();
        // A game that ended in a taken vessel: the hero's own is back where it was.
        if (_sea.PutBy is not null && _borrowed is null) { _sea.GiveBack(); _skyboat?.QueueFree(); _skyboat = null; _vessel?.QueueFree(); _vessel = null; Save(); }
        if (!SharesVessels || !_vesselsHeard)
        {
            if (_borrowed is not null && !SharesVessels) GiveUpVessel(tell: false, "The line to the server's gone, and so is she.");
            if (!SharesVessels) ClearLying();
            return;
        }
        TellOfOwn(SeaBook.SkyboatKind, SkyLying());
        TellOfOwn(SeaBook.ShipKind, ShipLying());
        if (_borrowed is { } b)
        {
            var left = b.Kind == SeaBook.SkyboatKind
                ? !AboardSkyboat && (_skyboat is null || _skyboat.Landed)
                : !AboardShip && !InVoid && !BelowDecks && (_vessel is null || !_vessel.OnDeck(_player.GlobalPosition) && FlatGap(_player.GlobalPosition, _vessel.GlobalPosition) > 16);
            if (left) GiveUpVessel(tell: true, null);
        }
        DrawLying();
    }

    /// <summary>Every hero's vessel as it lies, from the server.</summary>
    void VesselsHeard(Vessels all)
    {
        (_vessels, _vesselsHeard) = (all.All ?? [], true);
        foreach (var kind in ServerCore.VesselKinds)
        {
            if (_vessels.FirstOrDefault(v => MyOwn(v) && v.Kind == kind) is not { } mine) { _takenFromMe.Remove(kind); continue; }
            var taken = _takenFromMe.ContainsKey(kind);
            if (mine.Slain is not null) GuardsSlain(mine);
            if (_vesselRev.GetValueOrDefault(kind) == mine.Rev && (mine.Holder is not null) == taken) continue;
            _vesselRev[kind] = mine.Rev;
            if (mine.Holder is { } holder)
            {
                _takenFromMe[kind] = holder;
                if (_borrowed?.Kind != kind) DropOwnNode(kind);
            }
            else
            {
                if (_takenFromMe.Remove(kind, out var thief) && !mine.AtHome) _toRecover[kind] = thief; // lying where they left her: go and get her
                PlaceOwn(mine);
            }
        }
        var held = _vessels.FirstOrDefault(v => !MyOwn(v) && _player.Company.Equals(v.Holder, StringComparison.OrdinalIgnoreCase));
        if (_borrowed is null && held is not null) TakeUp(held);
        else if (_borrowed is { } b && (held is null || held.Kind != b.Kind || !held.Owner.Equals(b.Owner, StringComparison.OrdinalIgnoreCase)))
            GiveUpVessel(tell: false, $"{Whose(b)} is gone from under you: her owner has her.");
        DrawLying();
    }

    void DropOwnNode(string kind)
    {
        if (kind == SeaBook.SkyboatKind && !AboardSkyboat) { _skyboat?.QueueFree(); _skyboat = null; }
        if (kind == SeaBook.ShipKind && !AboardShip) { _vessel?.QueueFree(); _vessel = null; }
    }

    /// <summary>The hero's own vessel is where the server says she is (someone's moved her, or she's been called home).</summary>
    void PlaceOwn(Vessel v)
    {
        if (_sea.PutBy is { } put && put.Kind == v.Kind) (put.X, put.Z, put.Fuel, put.Hull) = (v.X, v.Z, v.Fuel, v.Hull); // their own's put by: that's the one
        else if (v.Kind == SeaBook.SkyboatKind && _sea.Skyboat && !AboardSkyboat) (_sea.SkyX, _sea.SkyZ, _sea.SkyFuel, _sea.SkyHull) = (v.X, v.Z, v.Fuel, v.Hull);
        else if (v.Kind == SeaBook.ShipKind && _sea.OwnShip && !AboardShip && _sea.Voyage is null) (_sea.ShipX, _sea.ShipZ, _sea.Fuel, _sea.Hull) = (v.X, v.Z, v.Fuel, v.Hull);
        else return;
        if (_borrowed?.Kind != v.Kind) DropOwnNode(v.Kind); // drawn again where she is now
        _vesselTold.Remove(v.Kind);
        Save();
    }

    /// <summary>The server's let this hero have her: she's in their book, drawn where she lay, and they're in her.</summary>
    void TakeUp(Vessel v)
    {
        var at = new Vector3(v.X, 0, v.Z);
        if (!_sea.Borrow(v.Kind, v.Owner, v.Name, v.Look, v.X, v.Z, v.Fuel, v.Hull)) { _client?.Send(new LeaveVessel(v.Owner, v.Kind, v.X, v.Z, v.Yaw, v.Fuel, v.Hull)); return; }
        _borrowed = v;
        GuardsPaidFor(v);
        if (_lying.Remove((v.Owner, v.Kind), out var shown) && IsInstanceValid(shown)) shown.QueueFree();
        if (v.Kind == SeaBook.SkyboatKind)
        {
            _skyboat?.QueueFree();
            _skyboat = new Skyboat(this);
            AddChild(_skyboat);
            _skyboat.GlobalPosition = at with { Y = Skyboat.Floor(at) };
            _skyboat.Rotation = new Vector3(0, v.Yaw, 0);
            BoardSkyboat();
        }
        else
        {
            _vessel?.QueueFree();
            _vessel = null;
            TendVessel();
            if (_vessel is not null) { _vessel.Rotation = new Vector3(0, v.Yaw, 0); GoAboard(); }
        }
        _hud.Toast($"{Whose(v)} is yours while you're in her. Leave her, and she lies where you left her: and if {v.Owner} has called her home, she's gone.", 8);
        Save();
    }

    /// <summary>Out of the taken vessel (or she's gone from under the hero): the server's told where she lies, and the hero's own is back in their book.</summary>
    void GiveUpVessel(bool tell, string? why)
    {
        if (_borrowed is not { } b) return;
        _borrowed = null;
        var sky = b.Kind == SeaBook.SkyboatKind;
        Node3D? node = sky ? _skyboat : _vessel;
        var at = node is not null && IsInstanceValid(node) ? node.GlobalPosition : sky ? new Vector3((float)_sea.SkyX, 0, (float)_sea.SkyZ) : new Vector3((float)_sea.ShipX, 0, (float)_sea.ShipZ);
        var yaw = node is not null && IsInstanceValid(node) ? node.Rotation.Y : b.Yaw;
        // Still in her (she's been taken back from under them): out, where they are.
        if (sky && _skyboat is { Aboard: true } boat)
        {
            (boat.Aboard, boat.AtHelm, boat.Pilot, boat.Bound) = (false, true, null, null);
            SkyCrewDown(boat);
            _player.StandUp(_player.GlobalPosition);
        }
        else if (!sky && _vessel is { Aboard: true } ship)
        {
            ship.Aboard = false;
            _player.Unseen = false;
            _player.StandUp(_player.GlobalPosition);
            CrewAtEase();
        }
        if (_sea.GiveBack() is { } left && tell && SharesVessels) _client?.Send(new LeaveVessel(b.Owner, b.Kind, at.X, at.Z, yaw, left.Fuel, left.Hull));
        if (sky) { _skyboat?.QueueFree(); _skyboat = null; } else { _vessel?.QueueFree(); _vessel = null; }
        _vesselTold.Remove(b.Kind);
        if (why is not null) _hud.Toast(why, 6);
        Save();
    }

    void ClearLying()
    {
        foreach (var node in _lying.Values.Where(IsInstanceValid)) node.QueueFree();
        _lying.Clear();
    }

    /// <summary>Other heroes' vessels, lying with nobody in them: drawn when the hero's near, and gone when they're far or she's been taken.</summary>
    void DrawLying()
    {
        var here = _player.GlobalPosition;
        var outside = _indoors is null && _cave is null;
        var wanted = _vessels.Where(v => !MyOwn(v) && v.Holder is null && !v.AtHome && outside && new Vector2(v.X - here.X, v.Z - here.Z).Length() < 300).ToDictionary(v => (v.Owner, v.Kind));
        foreach (var key in _lying.Keys.Where(k => !wanted.ContainsKey(k)).ToList())
        {
            if (IsInstanceValid(_lying[key])) _lying[key].QueueFree();
            _lying.Remove(key);
        }
        foreach (var (key, v) in wanted)
        {
            var at = new Vector3(v.X, 0, v.Z);
            if (!_lying.TryGetValue(key, out var node) || !IsInstanceValid(node))
            {
                if (v.Kind == SeaBook.SkyboatKind && !_terrain.HasGround(at)) continue;
                node = v.Kind == SeaBook.SkyboatKind ? new Skyboat(this) { Name = "Lying" } : new OwnVessel(this) { Name = "Lying", Called = v.Name, Moored = true, Ghost = true };
                AddChild(node);
                _lying[key] = node;
            }
            node.GlobalPosition = at with { Y = v.Kind == SeaBook.SkyboatKind ? Skyboat.Floor(at) : OwnVessel.Floor(at) };
            node.Rotation = new Vector3(0, v.Yaw, 0);
        }
    }

    /// <summary>E beside another hero's vessel: look her over, and make off with her.</summary>
    (string Verb, Action Act)? LyingAction(Vector3 pos)
    {
        if (!SharesVessels || _borrowed is not null || _player.Mount is not null) return null;
        foreach (var (key, node) in _lying)
        {
            if (!IsInstanceValid(node) || FlatGap(pos, node.GlobalPosition) > (key.Kind == SeaBook.ShipKind ? 16 : 4.5f)) continue;
            if (_vessels.FirstOrDefault(v => v.Owner == key.Owner && v.Kind == key.Kind && v.Holder is null) is not { } v) continue;
            if (v.Kind == SeaBook.SkyboatKind ? AboardSkyboat : AboardShip || _sea.Voyage is not null || BelowDecks) continue;
            var standing = GuardsStanding(v).ToList();
            if (standing.Count > 0)
            {
                if (_guardBodies.ContainsKey(key)) return null; // the fight's on
                var who = string.Join(" and ", standing);
                return ($"look over {Whose(v)}", () => _hud.Talk(Whose(v),
                    $"She's {v.Owner}'s, and {who} {(standing.Count == 1 ? "is" : "are")} aboard guarding her. Nobody takes her while {(standing.Count == 1 ? "they stand" : "one of them stands")}. "
                    + $"Kill {(standing.Count == 1 ? "them" : "them all")} and she's yours to make off with: but that's murder for a theft, with {VesselGuards.Bounty} crowns on your head for each, and her lockbox stays shut to you whatever you do.",
                    ($"Go at {(standing.Count == 1 ? "her guard" : "her guards")}", () => { _hud.EndTalk(); FightGuards(v, node); }),
                    ("Leave her be", _hud.EndTalk)));
            }
            var killed = _guardsDown.GetValueOrDefault(key) is { Count: > 0 } down ? string.Join(';', down) : null;
            if (killed is not null)
                return ($"make off with {Whose(v)}", () => _hud.Talk(Whose(v),
                    $"Nobody's left aboard her. Take her, and she's yours while you're in her: and there's {_guardsDown[key].Count * VesselGuards.Bounty} crowns on your head for the killing. {v.Owner}'s map will show where you take her.",
                    ("Make off with her", () => { _hud.EndTalk(); _client?.Send(new TakeVessel(v.Owner, v.Kind, killed)); }),
                    ("Leave her be", _hud.EndTalk)));
            return ($"look over {Whose(v)}", () => _hud.Talk(Whose(v),
                (v.Kind == SeaBook.SkyboatKind ? $"A lifeboat under a gas-bag, {v.Fuel:0} seconds of steam in her. " : "She lies there with nobody aboard. ")
                + $"She's {v.Owner}'s, and nobody's watching her. Take her, and she's yours while you're in her; {v.Owner} will hear of it, and can call her home the moment you leave her.",
                ("Make off with her", () => { _hud.EndTalk(); _client?.Send(new TakeVessel(v.Owner, v.Kind)); }),
                ("Leave her be", _hud.EndTalk)));
        }
        return null;
    }

    /// <summary>At the harbour master's: the hero's own called home. One nobody's in comes at once; one somebody's made off with comes the moment they leave her.</summary>
    IEnumerable<(string, Action)> CallHomeTalk(Person person) => person.Npc.Id == HarbourMaster ? CallHomeOptions(text => Say(person, text)) : [];

    IEnumerable<(string, Action)> CallHomeOptions(Action<string> say)
    {
        foreach (var kind in ServerCore.VesselKinds)
        {
            if (!OwnHidden(kind)) continue;
            var holder = _takenFromMe[kind];
            var name = kind == SeaBook.SkyboatKind ? "my skyboat" : _sea.ShipName.Length > 0 ? _sea.ShipName : "my ship";
            yield return ($"Call {name} home. ({holder} has her.)", () =>
            {
                _client?.Send(new CallVessel(kind));
                say($"The word's out. The moment {holder} sets foot out of her she comes home, and they can walk.");
            });
        }
        if (_sea.Skyboat && !AboardSkyboat && _borrowed?.Kind != SeaBook.SkyboatKind && !OwnHidden(SeaBook.SkyboatKind) && (_sea.SkyX != SkyboatBerth.X || _sea.SkyZ != SkyboatBerth.Z))
            yield return ("Have my skyboat brought home.", () =>
            {
                (_sea.SkyX, _sea.SkyZ) = (SkyboatBerth.X, SkyboatBerth.Z);
                _skyboat?.QueueFree();
                _skyboat = null;
                Save();
                say("She'll be at the end of the north pier by morning.");
            });
    }

    /// <summary>For the self-test.</summary>
    public bool ServerVesselsForTest { get => _serverVessels; set => VesselsWelcome(value); }
    public void TendVesselsForTest() => TendVessels();
    public Vessel? BorrowedForTest => _borrowed;
    public int LyingForTest => _lying.Values.Count(IsInstanceValid);
    public string? LyingVerbForTest => LyingAction(_player.GlobalPosition)?.Verb;
    public IReadOnlyList<(string Says, Action Act)> CallHomeForTest => [.. CallHomeOptions(_ => { })];
    public void LookOverForTest() => LyingAction(_player.GlobalPosition)?.Act();
}
