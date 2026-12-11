using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The open sea under the hero's own hand: a ship of their own taken out from the harbour, steered anywhere on the
/// water, to the islands and the far coasts. Every place they come close to is found, as it is on land, and joins their
/// trade. Stepped off at a shore or a pier, she waits there; the harbour master's crew will always bring her home.
/// </summary>
public partial class Main
{
    OwnVessel? _vessel;
    public static readonly Vector3 ShipBerth = new(148, 0, 5);
    public bool AboardShip => _vessel is { Aboard: true };

    IEnumerable<(string, Action)> SailTalk(Person person)
    {
        foreach (var o in CallHomeTalk(person)) yield return o;
        if (person.Npc.Id != HarbourMaster || !_sea.OwnShip || _sea.Voyage is not null || AboardShip || OwnHidden(SeaBook.ShipKind) || _borrowed is { Kind: SeaBook.ShipKind }) yield break;
        yield return ($"I'll take {_sea.ShipName} out myself, on the open sea.", () =>
        {
            _hud.EndTalk();
            if (_sea.Hull < SeaBook.Seaworthy) { Say(person, $"Not in that state. Get {_sea.ShipName} mended first."); return; }
            (_sea.ShipX, _sea.ShipZ) = (ShipBerth.X, ShipBerth.Z);
            _vessel?.QueueFree();
            _vessel = null;
            TendVessel();
            BoardVessel();
        });
        foreach (var o in FleetTalk(person)) yield return o;
        if (_sea.ShipX != ShipBerth.X || _sea.ShipZ != ShipBerth.Z)
            yield return ($"Have the crew bring {_sea.ShipName} home.", () => { (_sea.ShipX, _sea.ShipZ) = (ShipBerth.X, ShipBerth.Z); _vessel?.QueueFree(); _vessel = null; Save(); Say(person, "She'll be alongside the middle pier by morning."); });
    }

    /// <summary>The hero's own things left about the world, for the map: the colony, the ship, the wagon and the skyboat, wherever they are now.</summary>
    IEnumerable<(double X, double Z, string Name, string Kind)> Belongings()
    {
        foreach (var colony in _city.ColoniesOf(_player.Company)) yield return (colony.X, colony.Z, colony.Name, "colony");
        if (_sea.OwnShip && !AboardShip && _sea.Voyage is null && !OwnHidden(SeaBook.ShipKind))
            yield return _vessel is { } v ? (v.GlobalPosition.X, v.GlobalPosition.Z, _sea.ShipName, "ship") : (_sea.ShipX, _sea.ShipZ, _sea.ShipName, "ship");
        if (_trade.OwnWagon && _ridden is null)
        {
            if (_wagon is { } w) yield return (w.GlobalPosition.X, w.GlobalPosition.Z, "Your wagon", "wagon");
            else if (_trade is { WagonOut: true, WagonX: { } x, WagonZ: { } z }) yield return (x, z, "Your wagon", "wagon");
            else yield return (YardAt.X, YardAt.Z, "Your wagon (at the yard)", "wagon");
        }
        if (_sea.Skyboat && !AboardSkyboat && !OwnHidden(SeaBook.SkyboatKind)) yield return (_sea.SkyX, _sea.SkyZ, "Your skyboat", "skyboat");
        if (Isle.Found) yield return (Brasswake.X, Brasswake.Z, Brasswake.Name, "isle"); // seen out of her steam: she's on the map
        foreach (var s in _city.Shrines.Where(s => s.Owner.Equals(_player.Company, StringComparison.OrdinalIgnoreCase))) yield return (s.X, s.Z, $"Your shrine ({s.Faith})", "shrine");
        // One somebody's made off with: a beacon wherever they take her.
        foreach (var s in StolenVessels().Where(s => s.Kind == "stolen")) yield return (s.X, s.Z, s.Name, s.Kind);
    }

    /// <summary>For the self-test.</summary>
    public IReadOnlyList<(double X, double Z, string Name, string Kind)> BelongingsForTest => [.. Belongings()];

    /// <summary>Every colony that isn't the hero's own, for everyone's map: where it is, its name, and whose it is.</summary>
    IEnumerable<(double X, double Z, string Name, string Whose)> OtherColonies() =>
        _city.Halls.Values.Where(h => h.Kind == HallKind.Colony && h.Owner != _player.Company).OrderBy(h => h.Name, StringComparer.Ordinal)
            .Select(h => (h.X, h.Z, h.Name, ColonyWhose(h.Hero, h.Owner)));

    /// <summary>"Chadan's colony (the Far Riders)."</summary>
    internal static string ColonyWhose(string hero, string company) =>
        hero.Length == 0 ? $"A colony of {company}." : company.Length == 0 || company == hero ? $"{hero}'s colony." : $"{hero}'s colony ({company}).";

    /// <summary>For the self-test.</summary>
    public IReadOnlyList<(double X, double Z, string Name, string Whose)> OtherColoniesForTest => [.. OtherColonies()];

    /// <summary>The hero's ship drawn where they left her, when they're near.</summary>
    void TendVessel()
    {
        if (!_sea.OwnShip || OwnHidden(SeaBook.ShipKind)) { _vessel?.QueueFree(); _vessel = null; return; }
        if (_vessel is { Aboard: true }) return;
        if (InVoid && _vessel is not null) return; // out in the dark she's all there is to stand on, wheel in hand or not
        var at = new Vector3((float)_sea.ShipX, 0, (float)_sea.ShipZ);
        var near = new Vector2(at.X - _player.GlobalPosition.X, at.Z - _player.GlobalPosition.Z).Length() < 300 && _indoors is null && _cave is null;
        if (!near || at == ShipBerth && _sea.Voyage is not null) { _vessel?.QueueFree(); _vessel = null; return; }
        if (_vessel is not null) return;
        _vessel = new OwnVessel(this);
        AddChild(_vessel);
        _vessel.GlobalPosition = at with { Y = (float)WorldGen.WaterLevel };
        _vessel.Hands(_sea.Hands); // her hired hands about her deck
    }

    (string Verb, Action Act)? VesselAction(Vector3 pos)
    {
        if (_vessel is not { Aboard: false } ship) return null;
        if (InVoid) return null; // out there she's lived in and driven from below decks (see ShipInsideLife)
        if (ship.OnDeck(pos))
            return ship.Closed
                ? pos.DistanceTo(ship.HatchAt) < 1.8f ? ($"go below, down {_sea.ShipName}'s hatch", () => GoBelow()) : ("step ashore", LeaveVessel) // her wheel's below, on her bridge
                : pos.DistanceTo(ship.WheelAt) < 2.4f ? ("take the wheel", BoardVessel)
                : pos.DistanceTo(ship.HatchAt) < 1.8f ? ($"go below, down {_sea.ShipName}'s hatch", () => GoBelow()) // her hands' beds and the captain's quarters
                : ("step ashore", LeaveVessel);
        if (pos.DistanceTo(ship.GlobalPosition with { Y = pos.Y }) > 9) return null;
        return ($"go aboard {_sea.ShipName}", GoAboard);
    }

    /// <summary>Your company aboard while she sails: each at their place on her deck, going where she goes.</summary>
    public void CrewAboard(OwnVessel ship)
    {
        var i = 0;
        foreach (var c in _companions.Where(c => IsInstanceValid(c) && c.State != EnemyState.Dead && c != _player.Mount))
        {
            c.Carried = true;
            if (InVoid && _inside is { } below) // out in the dark they're below decks with everyone else, not out on her planks
            {
                c.GlobalPosition = below.CrewSpot(i++);
                c.Visible = below.Shown;
                continue;
            }
            c.GlobalPosition = ship.GlobalTransform * OwnVessel.CrewSpots[i++ % OwnVessel.CrewSpots.Length];
            c.Rotation = new Vector3(0, ship.Rotation.Y + (i % 2 == 0 ? 0.6f : -0.6f), 0);
        }
    }

    /// <summary>The wheel let go: they're free about her deck again, on their own feet.</summary>
    void CrewAtEase()
    {
        foreach (var c in _companions.Where(IsInstanceValid)) c.Carried = false;
    }

    /// <summary>Your company over the side with you: onto the deck going aboard, or ashore beside you going ashore.</summary>
    void CrewTo(Vector3 at, OwnVessel? ship)
    {
        var i = 0;
        foreach (var c in _companions.Where(c => IsInstanceValid(c) && c.State != EnemyState.Dead && c != _player.Mount))
        {
            c.Carried = false;
            var spot = ship is not null ? ship.GlobalTransform * OwnVessel.CrewSpots[i % OwnVessel.CrewSpots.Length] + Vector3.Up * 0.3f
                : at + new Vector3(Mathf.Cos(i * 1.3f) * 2.2f, 0, Mathf.Sin(i * 1.3f) * 2.2f) with { Y = 0 };
            if (ship is null) spot.Y = City.FloorAt(spot) + 0.4f;
            c.GlobalPosition = spot;
            c.ResetPhysicsInterpolation();
            i++;
        }
    }

    /// <summary>Up the side and onto her deck, amidships: walk about her, and take the wheel when you want her to go.</summary>
    void GoAboard()
    {
        if (_vessel is not { } ship || _player.Mount is not null) return;
        ship.Halt();
        _player.GlobalPosition = ship.DeckSpot;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewTo(ship.DeckSpot, ship); // and your company with you
        _hud.Toast(ship.Closed
            ? $"Aboard {_sea.ShipName}. Her hatch is just forward of you: E at it to go below, where her wheel is. E anywhere else on her deck to step ashore."
            : $"Aboard {_sea.ShipName}. Walk about her deck; E at the wheel, up on the quarterdeck, to take her out, E at the hatch amidships to go below, or E at the rail to step ashore.", 7);
    }

    /// <summary>E at the wheel: let go of it and stand up on the quarterdeck. She drifts to a stop and waits.</summary>
    void LeaveWheel()
    {
        if (_vessel is not { } ship) return;
        if (ship.Closed) { LeaveWheelBelow(ship); return; } // her wheel's on her bridge: letting go of it leaves them standing there
        ship.Aboard = false;
        ship.Halt();
        (_sea.ShipX, _sea.ShipZ) = (ship.GlobalPosition.X, ship.GlobalPosition.Z);
        _player.StandUp(ship.BesideWheel);
        CrewAtEase();
        ShipShopUnderWay(false);
        _hud.Toast($"You let go of the wheel and {_sea.ShipName} drifts to a stop. Walk about her deck; E at the wheel to take her again, or at the rail to step ashore.", 6);
        Save();
    }

    void BoardVessel()
    {
        if (_vessel is not { } ship || _player.Mount is not null) return;
        if (ship.Grappled) { _hud.Toast("Grapples in her and boarders on her deck: there's no sailing her off till they're beaten.", 4); return; }
        ship.Aboard = true;
        ShipShopUnderWay(true); // the shop aboard shuts while she sails
        // At the wheel she's seen from behind and above her stern, the hero standing at it: the whole of her, and the water ahead under her sail.
        // V at the wheel swaps that for the hero's own eyes, and back.
        // A ship with a closed hull is driven from her bridge, below: nobody's standing out on her, and "your own eyes" are her brass eye, at her bow.
        _player.Unseen = ship.Closed;
        _player.SitAt(() => ship.Closed && HelmEyes ? ship.EyeAt : ship.HelmAt, behind: HelmEyes ? null : OwnVessel.HelmView);
        _player.LookToward(ship.Rotation.Y, HelmEyes ? 0 : OwnVessel.HelmPitch);
        _hud.Toast(ship.Closed
            ? $"At {_sea.ShipName}'s wheel, on her bridge. W and S for her {(_sea.Voids ? "rockets" : "screw")}, A and D to bring her round{(_sea.Flies ? ", Space to take her up and C to bring her down" : "")}{(_sea.Dives ? ". Over deep water, C takes her under" : "")}. V swaps the view between her brass eye and behind her stern. E to let go of the wheel: you stay below, on her bridge."
            : $"At {_sea.ShipName}'s wheel. W and S for the sails, A and D to bring her round{(_sea.Flies ? ", Space to take her up and C to bring her down: with fire in her she flies anywhere" : "")}. Whatever you come close to is found. V swaps the view between your own eyes and behind her stern. E to let go of the wheel and walk her deck.", 10);
    }

    /// <summary>Ashore, if there's a shore or a pier to step onto close by; she waits where she is.</summary>
    void LeaveVessel()
    {
        if (_vessel is not { } ship) return;
        if (AlongsideIsle(ship)) { TieUpAtIsle(ship); return; }
        var dry = ShoreBeside(ship);
        if (ship.OnLand) dry = ship.GlobalPosition + ship.GlobalTransform.Basis.X * 4;
        if (dry is not { } step) { _hud.Toast(ship.GlobalPosition.Y > OwnVessel.Floor(ship.GlobalPosition) + 1 ? "Bring her down first (C)." : "No shore or pier close enough to step onto. Bring her in alongside.", 4); return; }
        ship.Aboard = false;
        ship.Halt();
        (_sea.ShipX, _sea.ShipZ) = (ship.GlobalPosition.X, ship.GlobalPosition.Z);
        var ashore = step with { Y = City.FloorAt(step) + 0.3f };
        if (_player.Seat is not null) _player.StandUp(ashore);
        else { _player.GlobalPosition = ashore; _player.Velocity = Vector3.Zero; _player.ResetPhysicsInterpolation(); }
        CrewTo(ashore, null); // they come ashore with you
        ShipShopUnderWay(false);
        Save();
    }

    /// <summary>Close in under Brasswake's Strangers' Dock, near enough to get her lines ashore.</summary>
    bool AlongsideIsle(OwnVessel ship) => _isle is not null && Flat(ship.GlobalPosition, new Vector3((float)Brasswake.Berth.X, 0, (float)Brasswake.Berth.Z)) < 40;

    /// <summary>Her lines ashore at the Strangers' Dock: she's warped in alongside it, and the hero's up onto the dock.</summary>
    void TieUpAtIsle(OwnVessel ship)
    {
        ship.Aboard = false;
        MoorAtIsle();
        Isle.Berthed = true;
        Isle.PacketBerthed = false;
        if (_player.Seat is not null) _player.StandUp(TheIsle.Gangway);
        else _player.GlobalPosition = TheIsle.Gangway;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewTo(TheIsle.Gangway, null);
        ShipShopUnderWay(false);
        _hud.Toast($"Lines ashore. The dockmaster's crew warp {_sea.ShipName} in alongside the Strangers' Dock, and she'll wait there for you.", 7);
        Save();
    }

    /// <summary>The nearest pier or dry ground beside a ship, to step ashore onto, if there's any close.</summary>
    Vector3? ShoreBeside(OwnVessel ship)
    {
        for (var r = 4f; r <= 12; r += 2)
            for (var a = 0; a < 16; a++)
            {
                var probe = ship.GlobalPosition + new Vector3(Mathf.Cos(a * Mathf.Tau / 16), 0, Mathf.Sin(a * Mathf.Tau / 16)) * r;
                if (City.OnPier(probe) || _world.Height(probe.X, probe.Z) > WorldGen.WaterLevel + 0.3) return probe;
            }
        return null;
    }

    /// <summary>For the self-test.</summary>
    public OwnVessel? VesselNode => _vessel;
    public void BoardVesselForTest() { TendVessel(); BoardVessel(); }
    public void LeaveVesselForTest() => LeaveVessel();
    public void LeaveWheelForTest() => LeaveWheel();
    public IEnumerable<Enemy> CrewForTest => _companions.Where(IsInstanceValid);
    public Bond AdoptForTest(string kind) => Adopt(kind, dragon: false, _player.GlobalPosition + Vector3.Back * 2, level: 6);
    public void GoAboardForTest() { TendVessel(); GoAboard(); }
    public string? VesselVerbForTest => VesselAction(_player.GlobalPosition)?.Verb;
    public bool UninhabitedIslandForTest(Vector3 at) => UninhabitedIsland(at);
    public string? NoRoomForColonyForTest(Vector3 at) => NoRoomForColony(at);
    public double ColonySpacingForTest => ColonySpacing;
    public void FoundColonyForTest() => FoundHall(Halls.PlanOf(HallKind.Colony));
}

/// <summary>
/// The hero's own ship on the open water: a planked hull with a pointed bow and a bowsprit, bulwarks with a cap rail
/// all round, a hatch and her cargo amidships, a mast with its yards, crow's nest, shrouds and stays, a square sail, and
/// a raised quarterdeck at the stern with stairs up to it, the cabin door and stern windows under it, a lantern, and
/// the ship's wheel on its post. Her deck is solid: the hero can let go of the wheel and walk about her, and take the
/// wheel again. A boiler, if she has one and it's lit, drives her faster.
/// </summary>
public partial class OwnVessel(Main main) : Node3D
{
    public bool Aboard { get; set; }
    /// <summary>Another hero's ship, tied up with a shop aboard: her own name, and nobody at her wheel.</summary>
    public string? Called { get; init; }
    public bool Moored { get; init; }
    /// <summary>Another hero's ship as she sails, drawn only to be looked at: nothing of her to stand on or bump into (she'd shove whoever she passed).</summary>
    public bool Ghost { get; init; }
    /// <summary>Set down on another world, or tied up at an orbital colony: drawn as she is out in the dark, her sail struck.</summary>
    public bool Dark { get; init; }
    /// <summary>
    /// A closed hull: sealed for the dark, or made over for the deep. She has no mast, sail or rigging and no wheel on
    /// deck: a hatch amidships goes down to a hall, rooms and her bridge, and she's driven from there (see ShipInside).
    /// </summary>
    public bool Closed => Dark || !Moored && !Ghost && (main.Sea.Voids || main.Sea.Dives);
    bool _closed;
    /// <summary>Her mast and all that hangs on it, the wheel on her quarterdeck and the wooden grating over her hold: what a closed hull does without.</summary>
    Node3D? _masting, _helm, _grating;
    CollisionShape3D? _mastSolid, _postSolid;
    Label3D? _nameOver;
    public bool Masted => _masting is not null;
    /// <summary>Her hatch, amidships; her brass eye at her bow, and what it sees.</summary>
    public Vector3 HatchAt => GlobalPosition + GlobalTransform.Basis * new Vector3(0, DeckTop + 0.4f, -3.2f);
    public Vector3 EyeAt => GlobalPosition + GlobalTransform.Basis * new Vector3(0, DeckTop + 0.2f, -8.6f);
    public Transform3D EyeView => GlobalTransform * new Transform3D(Basis.Identity, new Vector3(0, DeckTop + 1.25f, -9.2f));
    /// <summary>Her sail, its yard and its boom.</summary>
    Node3D? _rig;
    /// <summary>The fire out of her rockets (one pair to each: the flame and its white heart), and the light it throws.</summary>
    readonly List<(MeshInstance3D Flame, float From, float Wide)> _flames = [];
    OmniLight3D? _burn;
    double _flicker;
    /// <summary>Whether she's rigged for the dark here: rockets burning (or cold, set down), and no sail.</summary>
    public bool InTheDark => Dark || !Moored && !Ghost && main.InVoid;
    public bool HasRockets => _flames.Count > 0;
    public bool SailSet => _rig is not null;
    public float RocketFire => _flames.Count > 0 && _flames[0].Flame.Visible ? _flames[0].Flame.Scale.Y : 0;
    float _speed;
    double _aground;
    MeshInstance3D? _sail;
    Node3D? _wheel;
    float _spin;

    public const float MostSpeed = 13;
    /// <summary>Her main deck and her quarterdeck, above the waterline.</summary>
    public const float DeckTop = 1.7f, QuarterTop = 2.7f;

    public Vector3 SeatAt => GlobalPosition + GlobalTransform.Basis * new Vector3(0, 3.1f, 4.6f);
    /// <summary>Where the hero stands at her wheel, on the quarterdeck just behind it.</summary>
    public Vector3 HelmAt => GlobalPosition + GlobalTransform.Basis * new Vector3(0, QuarterTop + 0.05f, 4.6f);
    /// <summary>The view from her wheel: the camera this far behind the hero and this far over their head, looking a little down.</summary>
    public static readonly (float Back, float Up) HelmView = (13, 2.2f);
    public const float HelmPitch = -0.12f;
    /// <summary>How far her mast was raised, so the foot of her sail is over the helm's line of sight.</summary>
    const float Raised = 4.6f;
    /// <summary>The foot of her sail (the boom), above her waterline.</summary>
    public const float SailFoot = 4.9f + Raised;
    /// <summary>The wheel, and where the hero stands up from it (just behind, on the quarterdeck).</summary>
    public Vector3 WheelAt => GlobalPosition + GlobalTransform.Basis * new Vector3(0, QuarterTop + 0.9f, 3.75f);
    public Vector3 BesideWheel => GlobalPosition + GlobalTransform.Basis * new Vector3(0.9f, QuarterTop + 0.2f, 4.8f);
    /// <summary>Amidships, where a hero coming aboard over the side stands.</summary>
    public Vector3 DeckSpot => GlobalPosition + GlobalTransform.Basis * new Vector3(1.1f, DeckTop + 0.2f, -1.5f);

    /// <summary>Standing on her: inside her rails, on her deck or her quarterdeck.</summary>
    public bool OnDeck(Vector3 at)
    {
        var l = ToLocal(at);
        return Mathf.Abs(l.X) < 2.1f && l.Z > -8.4f && l.Z < 6.2f && l.Y > DeckTop - 0.6f && l.Y < QuarterTop + 2.5f;
    }

    /// <summary>Way off her: she stops where she is.</summary>
    public void Halt() => (_speed, _climb) = (0, 0);

    /// <summary>Where her hired hands stand about her deck: forward, at the rails, by the mast, clear of where the company stand.</summary>
    public static readonly Vector3[] HandSpots =
    [
        new(-1.4f, DeckTop + 0.05f, 2.4f), new(1.4f, DeckTop + 0.05f, -3.3f), new(-1.3f, DeckTop + 0.05f, -2.6f), new(0.2f, DeckTop + 0.05f, -8.0f),
        new(1.4f, DeckTop + 0.05f, 2.6f), new(-1.5f, DeckTop + 0.05f, -5.6f),
    ];
    readonly List<Node3D> _hands = [];
    public int HandsAboard => _hands.Count;

    /// <summary>Her hired hands drawn about her deck: ordinary sailors, as many as she has (up to six seen).</summary>
    public void Hands(int n)
    {
        foreach (var h in _hands) if (IsInstanceValid(h)) h.QueueFree();
        _hands.Clear();
        for (var i = 0; i < Math.Min(n, HandSpots.Length); i++)
            if (Body.For("sailor") is { } sailor)
            {
                AddChild(sailor);
                sailor.Position = HandSpots[i];
                sailor.Rotation = new Vector3(0, i * 1.7f, 0);
                _hands.Add(sailor);
            }
    }

    /// <summary>Where the hero's company stand on her deck while she sails, clear of the mast, the hatch, the cargo and the wheel.</summary>
    public static readonly Vector3[] CrewSpots =
    [
        new(1.0f, DeckTop + 0.05f, -1.7f), new(-0.6f, DeckTop + 0.05f, -0.2f), new(0.9f, DeckTop + 0.05f, 1.3f), new(-0.8f, DeckTop + 0.05f, -4.6f),
        new(0.7f, DeckTop + 0.05f, -5.9f), new(-0.3f, DeckTop + 0.05f, -7.0f), new(1.2f, QuarterTop + 0.05f, 5.2f), new(-1.2f, QuarterTop + 0.05f, 5.2f),
    ];

    static StandardMaterial3D Mat(string hex, float rough = 0.8f) => new() { AlbedoColor = new Color(hex), Roughness = rough };

    StaticBody3D? _solid;

    /// <summary>Every ship of these lines about the world (the hero's own, her fleet, a shop tied up, a pirate's at anchor, a rover's).</summary>
    public static readonly HashSet<OwnVessel> Afloat = [];
    public override void _EnterTree() => Afloat.Add(this);
    public override void _ExitTree() => Afloat.Remove(this);

    public override void _Ready()
    {
        var hull = Mat("#5e3e24");
        var strake = Mat("#3e2816");
        var plank = Mat("#a07a52");
        var seam = Mat("#6a4e32");
        var rail = Mat("#4a3420");
        var cap = Mat("#8a6440");
        var spar = Mat("#5a4028");
        var rope = Mat("#8c7a58", 1);
        var brass = new StandardMaterial3D { AlbedoColor = new Color("#c49a3a"), Metallic = 0.8f, Roughness = 0.35f };
        var iron = Mat("#2e2e32", 0.5f);
        var glow = new StandardMaterial3D { AlbedoColor = new Color("#ffd27a"), EmissionEnabled = true, Emission = new Color("#ffb040"), EmissionEnergyMultiplier = 1.6f };
        // Her solid parts, to stand on and bump into: a body that goes where she goes.
        AddChild(_solid = new StaticBody3D());

        MeshInstance3D Box(Node3D on, Vector3 at, Vector3 size, Material m, float yaw = 0, float pitch = 0)
        {
            var b = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = at, Rotation = new Vector3(pitch, yaw, 0) };
            on.AddChild(b);
            return b;
        }
        void Solid(Vector3 at, Vector3 size, float yaw = 0, float pitch = 0) =>
            _solid!.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at, Rotation = new Vector3(pitch, yaw, 0) });
        void Rod(Node3D on, Vector3 a, Vector3 b, float r, Material m)
        {
            var mid = (a + b) / 2;
            var len = a.DistanceTo(b);
            var rod = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = len, RadialSegments = 6 }, MaterialOverride = m, Position = mid };
            on.AddChild(rod);
            var dir = (b - a).Normalized();
            if (Mathf.Abs(dir.Dot(Vector3.Up)) < 0.999f) rod.Basis = new Basis(new Quaternion(Vector3.Up, dir));
        }
        void Cyl(Node3D on, Vector3 at, float r, float h, Material m, Vector3 rot = default) =>
            on.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = h, RadialSegments = 12 }, MaterialOverride = m, Position = at, Rotation = rot });

        // ---- the hull: planked, a wale of brass-painted trim, a keel, and a pointed bow ----
        Box(this, new Vector3(0, 0.6f, 0), new Vector3(4, 2.2f, 12), hull);
        foreach (var side in new[] { -1f, 1f })
        {
            foreach (var y in new[] { -0.2f, 0.35f, 0.9f }) Box(this, new Vector3(side * 2.01f, y, 0), new Vector3(0.04f, 0.07f, 12), strake);
            Box(this, new Vector3(side * 2.03f, 1.45f, 0), new Vector3(0.06f, 0.16f, 12), brass); // the wale
        }
        Box(this, new Vector3(0, -0.55f, -0.5f), new Vector3(0.3f, 0.3f, 13.5f), strake); // the keel
        var bow = new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(4, 2.6f, 2.2f) }, MaterialOverride = hull, Position = new Vector3(0, 0.6f, -7.3f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) };
        AddChild(bow);
        Rod(this, new Vector3(0, 1.6f, -8.5f), new Vector3(0, 3.2f, -12f), 0.11f, spar); // the bowsprit
        Box(this, new Vector3(0, 1.1f, -8.45f), new Vector3(0.25f, 0.9f, 0.2f), brass); // a little figurehead plate

        // ---- the deck: light planks with their seams, a hatch amidships ----
        Box(this, new Vector3(0, DeckTop + 0.01f, -0.6f), new Vector3(3.8f, 0.03f, 11.2f), plank);
        for (var i = -3; i <= 3; i++) Box(this, new Vector3(i * 0.52f, DeckTop + 0.03f, -0.6f), new Vector3(0.02f, 0.01f, 11.2f), seam);
        var bowDeck = new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(3.6f, 2.3f, 0.03f) }, MaterialOverride = plank, Position = new Vector3(0, DeckTop + 0.01f, -7.3f), Rotation = new Vector3(-Mathf.Pi / 2, 0, 0) };
        AddChild(bowDeck);
        AddChild(_grating = new Node3D());
        Box(_grating, new Vector3(0, DeckTop + 0.08f, -3.2f), new Vector3(1.4f, 0.14f, 1.4f), seam); // the hatch
        for (var i = -2; i <= 2; i++) Box(_grating, new Vector3(i * 0.28f, DeckTop + 0.16f, -3.2f), new Vector3(0.06f, 0.03f, 1.4f), rail);
        Solid(new Vector3(0, DeckTop - 0.25f, -0.6f), new Vector3(3.9f, 0.5f, 11.4f));
        // Her bow deck out to its point, all of it, so not even a cat goes down through the corners of it; and her hull
        // and her bow below it, so a swimmer fetches up against her sides rather than swimming through her.
        var point = new ConvexPolygonShape3D
        {
            Points = [new(-1.95f, -0.5f, -6.1f), new(1.95f, -0.5f, -6.1f), new(0, -0.5f, -8.55f), new(-1.95f, DeckTop, -6.1f), new(1.95f, DeckTop, -6.1f), new(0, DeckTop, -8.55f)],
        };
        _solid.AddChild(new CollisionShape3D { Shape = point });
        Solid(new Vector3(0, 0.6f, 0), new Vector3(4, 2.2f, 12));

        // ---- the bulwarks: plank sides, posts, and a cap rail all round ----
        foreach (var side in new[] { -1f, 1f })
        {
            Box(this, new Vector3(side * 1.95f, DeckTop + 0.3f, -0.6f), new Vector3(0.12f, 0.6f, 11.2f), rail);
            Box(this, new Vector3(side * 1.95f, DeckTop + 0.63f, -0.6f), new Vector3(0.24f, 0.06f, 11.3f), cap);
            for (var z = -5.8f; z <= 5f; z += 1.4f) Box(this, new Vector3(side * 1.86f, DeckTop + 0.3f, z), new Vector3(0.1f, 0.6f, 0.1f), strake);
            Solid(new Vector3(side * 1.97f, DeckTop + 0.45f, -0.6f), new Vector3(0.2f, 0.9f, 11.4f));
            // Along the bow, to its point.
            var from = new Vector3(side * 1.95f, 0, -6.2f);
            var to = new Vector3(0, 0, -8.5f);
            var along = to - from;
            var yaw = Mathf.Atan2(-along.X, -along.Z);
            var mid = (from + to) / 2;
            Box(this, mid with { Y = DeckTop + 0.3f }, new Vector3(0.12f, 0.6f, along.Length()), rail, yaw);
            Box(this, mid with { Y = DeckTop + 0.63f }, new Vector3(0.24f, 0.06f, along.Length()), cap, yaw);
            Solid(mid with { Y = DeckTop + 0.45f }, new Vector3(0.2f, 0.9f, along.Length()), yaw);
        }

        // ---- the quarterdeck: raised at the stern, stairs up to it, its own rail, the cabin door and windows under it ----
        Box(this, new Vector3(0, 2.2f, 4.6f), new Vector3(3.9f, 1, 2.8f), hull);
        Box(this, new Vector3(0, QuarterTop + 0.01f, 4.6f), new Vector3(3.8f, 0.03f, 2.7f), plank);
        for (var i = -3; i <= 3; i++) Box(this, new Vector3(i * 0.52f, QuarterTop + 0.03f, 4.6f), new Vector3(0.02f, 0.01f, 2.7f), seam);
        Solid(new Vector3(0, 2.2f, 4.6f), new Vector3(3.9f, 1, 2.8f));
        Box(this, new Vector3(0.6f, 2.15f, 3.19f), new Vector3(0.8f, 0.9f, 0.04f), strake); // the cabin door
        Cyl(this, new Vector3(0.9f, 2.15f, 3.16f), 0.04f, 0.04f, brass, new Vector3(Mathf.Pi / 2, 0, 0));
        foreach (var x in new[] { -0.9f, 0f, 0.9f }) Box(this, new Vector3(x, 2.1f, 6.02f), new Vector3(0.5f, 0.4f, 0.04f), glow); // the stern windows
        Box(this, new Vector3(0, 1.4f, 6.03f), new Vector3(3.6f, 0.12f, 0.04f), brass);
        var name = Called ?? main.Sea.ShipName;
        var label = new Label3D { Text = name, Position = new Vector3(0, 1.0f, 6.06f), FontSize = 64, OutlineSize = 6, PixelSize = 0.006f, Modulate = new Color("#e8c060"), Rotation = new Vector3(0, 0, 0) };
        AddChild(label); // her name across her stern
        // Stairs up from the main deck, on the port side: steps to look at, a slope underfoot.
        for (var k = 0; k < 3; k++) Box(this, new Vector3(-1.4f, DeckTop + (k + 1) * 0.165f, 2.2f + k * 0.33f), new Vector3(0.9f, (k + 1) * 0.33f, 0.33f), plank);
        Solid(new Vector3(-1.4f, (DeckTop + QuarterTop) / 2, 2.6f), new Vector3(0.9f, 0.1f, 1.55f), 0, -Mathf.Atan2(QuarterTop - DeckTop, 1.15f));
        // Its rail: across the front (leaving the stairs a gap), down both sides and across the stern.
        void QRail(Vector3 at, Vector3 size)
        {
            Box(this, at with { Y = QuarterTop + 0.45f }, size with { Y = 0.06f }, cap);
            Box(this, at with { Y = QuarterTop + 0.22f }, size with { Y = 0.05f }, rail);
            Solid(at with { Y = QuarterTop + 0.45f }, size with { Y = 0.9f });
            var long_ = size.X > size.Z;
            var n = (int)((long_ ? size.X : size.Z) / 0.45f);
            for (var k = 0; k <= n; k++)
            {
                var t = n == 0 ? 0 : (float)k / n - 0.5f;
                Box(this, (at + (long_ ? new Vector3(t * size.X, 0, 0) : new Vector3(0, 0, t * size.Z))) with { Y = QuarterTop + 0.22f }, new Vector3(0.06f, 0.45f, 0.06f), rail);
            }
        }
        QRail(new Vector3(0.45f, 0, 3.25f), new Vector3(2.9f, 0, 0.1f));
        foreach (var side in new[] { -1f, 1f }) QRail(new Vector3(side * 1.9f, 0, 4.6f), new Vector3(0.1f, 0, 2.8f));
        QRail(new Vector3(0, 0, 5.95f), new Vector3(3.9f, 0, 0.1f));
        // A lantern on its post at the stern.
        Rod(this, new Vector3(0, QuarterTop, 5.95f), new Vector3(0, QuarterTop + 1.6f, 6.3f), 0.05f, iron);
        Box(this, new Vector3(0, QuarterTop + 1.55f, 6.35f), new Vector3(0.3f, 0.4f, 0.3f), glow);
        Box(this, new Vector3(0, QuarterTop + 1.8f, 6.35f), new Vector3(0.36f, 0.08f, 0.36f), iron);

        // ---- the wheel: on its post at the front of the quarterdeck, eight spokes and their handles, a brass hub ----
        AddChild(_helm = new Node3D());
        Box(_helm, new Vector3(0, QuarterTop + 0.45f, 3.95f), new Vector3(0.22f, 0.9f, 0.22f), rail); // the post
        Box(_helm, new Vector3(0, QuarterTop + 0.92f, 3.95f), new Vector3(0.3f, 0.12f, 0.36f), cap);
        _solid.AddChild(_postSolid = new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.3f, 0.9f, 0.3f) }, Position = new Vector3(0, QuarterTop + 0.45f, 3.95f) });
        _helm.AddChild(_wheel = new Node3D { Position = new Vector3(0, QuarterTop + 0.95f, 3.72f) });
        Cyl(_wheel, Vector3.Zero, 0.09f, 0.22f, brass, new Vector3(Mathf.Pi / 2, 0, 0)); // the hub
        _wheel.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.46f, OuterRadius = 0.54f, Rings = 28, RingSegments = 8 }, MaterialOverride = cap, Rotation = new Vector3(Mathf.Pi / 2, 0, 0) });
        _wheel.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.2f, OuterRadius = 0.25f, Rings = 18, RingSegments = 6 }, MaterialOverride = cap, Rotation = new Vector3(Mathf.Pi / 2, 0, 0) });
        for (var i = 0; i < 8; i++)
        {
            var spoke = new Node3D { Rotation = new Vector3(0, 0, i * Mathf.Pi / 4) };
            _wheel.AddChild(spoke);
            Cyl(spoke, new Vector3(0, 0.3f, 0), 0.025f, 0.6f, cap);
            spoke.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.045f, Height = 0.2f, RadialSegments = 8 }, MaterialOverride = rail, Position = new Vector3(0, 0.68f, 0) }); // a handle
        }

        // ---- the mast: yards, a crow's nest, a pennant, the shrouds and stays ----
        AddChild(_masting = new Node3D());
        _masting.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.2f, Height = 11 + Raised }, MaterialOverride = spar, Position = new Vector3(0, 6.5f + Raised / 2, -0.5f) });
        _solid.AddChild(_mastSolid = new CollisionShape3D { Shape = new CylinderShape3D { Radius = 0.2f, Height = 3 }, Position = new Vector3(0, DeckTop + 1.5f, -0.5f) });
        Cyl(_masting, new Vector3(0, DeckTop + 0.15f, -0.5f), 0.32f, 0.3f, rail); // its step on the deck
        _masting.AddChild(_rig = new Node3D());
        Rod(_rig, new Vector3(-3.3f, 9.9f + Raised, -0.4f), new Vector3(3.3f, 9.9f + Raised, -0.4f), 0.08f, spar); // the yard, the sail hung from it
        Rod(_rig, new Vector3(-3f, SailFoot, -0.4f), new Vector3(3f, SailFoot, -0.4f), 0.07f, spar); // and the boom under it
        Cyl(_masting, new Vector3(0, 10.7f + Raised, -0.5f), 0.6f, 0.5f, rail); // the crow's nest
        Cyl(_masting, new Vector3(0, 11f + Raised, -0.5f), 0.62f, 0.06f, cap);
        Box(_masting, new Vector3(0.45f, 12.3f + Raised, -0.5f), new Vector3(0.8f, 0.35f, 0.02f), Mat("#a8302a")); // a pennant
        _rig.AddChild(_sail = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(6, 5, 0.08f) }, MaterialOverride = Mat("#e8dcc0", 1), Position = new Vector3(0, 7.4f + Raised, -0.3f) });
        foreach (var side in new[] { -1f, 1f })
            for (var k = 0; k < 3; k++) Rod(_masting, new Vector3(0, 10.4f + Raised, -0.5f), new Vector3(side * 1.95f, DeckTop + 0.65f, -1.6f + k * 1.1f), 0.02f, rope); // the shrouds
        Rod(_masting, new Vector3(0, 11.8f + Raised, -0.5f), new Vector3(0, 3.2f, -12f), 0.025f, rope); // the forestay, to the bowsprit
        Rod(_masting, new Vector3(0, 11.8f + Raised, -0.5f), new Vector3(0, QuarterTop + 0.5f, 5.9f), 0.025f, rope); // the backstay

        // ---- her cargo: barrels and crates lashed by the rails ----
        var barrel = Mat("#7a5634");
        var crate = Mat("#8a6a44");
        foreach (var (x, z) in new[] { (1.3f, -4.8f), (1.3f, -4.1f), (-1.3f, -1.8f) })
        {
            Cyl(this, new Vector3(x, DeckTop + 0.42f, z), 0.3f, 0.8f, barrel);
            foreach (var y in new[] { 0.15f, 0.7f }) Cyl(this, new Vector3(x, DeckTop + y, z), 0.315f, 0.05f, iron);
            Solid(new Vector3(x, DeckTop + 0.42f, z), new Vector3(0.6f, 0.8f, 0.6f));
        }
        foreach (var (x, z, s) in new[] { (-1.25f, 0.8f, 0.7f), (-1.25f, 1.45f, 0.55f) })
        {
            Box(this, new Vector3(x, DeckTop + s / 2, z), new Vector3(s, s, s), crate);
            Solid(new Vector3(x, DeckTop + s / 2, z), new Vector3(s, s, s));
        }

        if (!Moored && main.Sea.Steam)
        {
            Cyl(this, new Vector3(1.0f, DeckTop + 1.6f, 1.6f), 0.28f, 3.2f, iron); // the funnel
            Cyl(this, new Vector3(1.0f, DeckTop + 3.2f, 1.6f), 0.34f, 0.12f, brass);
            Solid(new Vector3(1.0f, DeckTop + 1.6f, 1.6f), new Vector3(0.6f, 3.2f, 0.6f));
        }
        if (Dark || !Moored && !Ghost && main.Sea.Voids) FitRockets();
        AddChild(_nameOver = new Label3D { Text = name, Position = new Vector3(0, 13.4f + Raised, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 48, OutlineSize = 10, PixelSize = 0.012f, Modulate = new Color("#ffd27a") });
        _timber = [hull, strake, plank, seam, rail, cap, spar, barrel, crate];
        if (Closed) Close();
        if (Ghost) (_solid.CollisionLayer, _solid.CollisionMask) = (0, 0);
    }

    public override void _PhysicsProcess(double delta)
    {
        var d = (float)delta;
        var dark = InTheDark;
        if (!_closed && Closed) Close(); // the yard's just done with her
        if (_flames.Count == 0 && !Moored && !Ghost && main.Sea.Voids) FitRockets();
        // Her rockets burn out in the dark, and whenever she's under way at home: with no sail, they're what moves her.
        TendRockets(!Moored && (dark || Aboard && (Mathf.Abs(_speed) > 0.5f || Mathf.Abs(_climb) > 0.5f)), delta, dark);
        if (_closed && _hands.Count > 0 && IsInstanceValid(_hands[0]) && _hands[0].Visible == dark)
            foreach (var h in _hands.Where(IsInstanceValid)) h.Visible = !dark; // her hands are below with the rest, out there
        if (_sail is not null)
        {
            // The sail fills: let down from the yard as she gathers way, never lower than its boom.
            var full = 0.55f + 0.45f * Mathf.Clamp(_speed / MostSpeed, 0, 1);
            _sail.Scale = new Vector3(1, full, 1);
            _sail.Position = _sail.Position with { Y = 9.9f + Raised - 2.5f * full };
        }
        if (!Aboard || Moored) return;
        var talking = main.HudNode.Talking;
        var arrows = Player.ArrowSteer; // the arrow keys work her too, if the player has them on
        var forward = !talking && (Keys.Held("move_forward") || arrows && Keys.Held("arrow_up"));
        var back = !talking && (Keys.Held("move_back") || arrows && Keys.Held("arrow_down"));
        var turn = talking ? 0 : (Keys.Held("move_left") || arrows && Keys.Held("arrow_left") ? 1 : 0) - (Keys.Held("move_right") || arrows && Keys.Held("arrow_right") ? 1 : 0);
        if (main.InVoid) { VoidSteer(d, talking, forward, back, turn); return; } // out past the sky she's flown another way (see VoidLife)
        var most = MostSpeed * (float)(forward && main.Sea.Steam && main.Sea.Fuel > 0 ? Engines.SteamPace : 1);
        if (forward && main.Sea.Steam && main.Sea.Fuel > 0) main.Sea.Fuel = Math.Max(0, main.Sea.Fuel - delta);
        _speed = Mathf.Clamp(_speed + (forward ? 5 : back ? -6 : -0.6f) * d, -2, most); // like a wagon's box: W pushes her on, S pulls her up
        Rotation += new Vector3(0, turn * d * 0.7f, 0); // and A and D put her wherever you like
        if (main.PlayerNode is { Seat: not null } helm)
        {
            helm.RotateY(turn * d * 0.7f); // the view comes round with her (the mouse still looks about)
            if (helm.SeenSeated) helm.Figure.GlobalRotation = new Vector3(0, Rotation.Y, 0); // and the hero faces her bow, hands on the wheel
        }
        _spin = turn != 0 ? Mathf.Clamp(_spin + turn * d * 3, -2.5f, 2.5f) : Mathf.MoveToward(_spin, 0, d * 1.5f);
        if (_wheel is not null) _wheel.Rotation = new Vector3(0, 0, _spin); // the wheel goes round under your hands
        // A ship with a lift goes up with fire in her, and flies anywhere, over land or sea, till the fire's out.
        var lift = main.Sea.Flies && main.Sea.Fuel > 0;
        var up = !talking && Keys.Held("jump") && lift;
        var down = !talking && Keys.Held("descend");
        // A ship made over for the deep goes down on C, if she's on the water and there's the depth under her (see DeepSeaLife).
        if (down && !_wasDown && main.Sea.Dives && GlobalPosition.Y <= Floor(GlobalPosition) + 1) { _wasDown = true; main.TryDive(this); return; }
        _wasDown = down;
        var at = GlobalPosition - GlobalTransform.Basis.Z * _speed * d;
        var floor = Floor(at);
        var aloft = GlobalPosition.Y > Floor(GlobalPosition) + 1;
        if (aloft || up) main.Sea.Fuel = Math.Max(0, main.Sea.Fuel - delta * 1.5);
        _climb = Mathf.Lerp(_climb, up ? 7 : down ? -7 : aloft && !lift ? -2.5f : 0, d * 2);
        var ahead = at - GlobalTransform.Basis.Z * Mathf.Sign(_speed) * 6.5f;
        var blocked = aloft || up
            ? Floor(ahead) > GlobalPosition.Y - 1.5f // a hillside in her way
            : main.World.Height(ahead.X, ahead.Z) > WorldGen.WaterLevel - 1.2 || City.OnPier(ahead) || Brasswake.Blocks(ahead.X, ahead.Z); // shoal water, a pier, or Brasswake's side
        if (blocked)
        {
            main.RanAground(this, Mathf.Abs(_speed)); // hard onto it at speed, and her timbers go
            _speed = 0;
            at = GlobalPosition;
            if ((_aground -= delta) <= 0) { _aground = 6; main.HudNode.Toast(aloft ? "High ground ahead. Take her up, or bring her about." : main.Sea.Flies ? "Shoal water ahead. Bring her about, or take her up (Space)." : "Shoal water ahead. Bring her about.", 3); }
        }
        var y = Mathf.Clamp(GlobalPosition.Y + _climb * d, floor, floor + Skyboat.MostHeight);
        var afloat = y <= floor + 0.05f && main.World.Height(at.X, at.Z) <= WorldGen.WaterLevel;
        GlobalPosition = at with { Y = afloat ? (float)WorldGen.WaterLevel + Mathf.Sin((float)Time.GetTicksMsec() / 900f) * 0.12f : y };
        main.CrewAboard(this); // the company on her deck, not swimming after her
        // A ship sealed for the dark, held at the top of the sky with Space still down: up she goes, and out of it.
        if (up && main.Sea.Voids && y >= floor + Skyboat.MostHeight - 0.5f)
        {
            if ((_atCeiling += d) > 1.5f) { _atCeiling = 0; main.TryAscend(this); }
        }
        else _atCeiling = 0;
    }

    /// <summary>Out in the dark: W and S for her rockets, A and D to bring her round, Space and C to rise and sink. She stays where she is and the dark goes by (see VoidLife).</summary>
    void VoidSteer(float d, bool talking, bool forward, bool back, int turn)
    {
        _speed = Mathf.Clamp(_speed + (forward ? 70 : back ? -90 : _speed > 0 ? -22 : 22) * d, -25, Main.VoidSpeed);
        if (!forward && !back && Mathf.Abs(_speed) < 1) _speed = 0;
        Rotation = new Vector3(0, Rotation.Y + turn * d * 0.7f, 0);
        if (main.PlayerNode is { Seat: not null } helm)
        {
            helm.RotateY(turn * d * 0.7f);
            if (helm.SeenSeated) helm.Figure.GlobalRotation = new Vector3(0, Rotation.Y, 0);
        }
        _spin = turn != 0 ? Mathf.Clamp(_spin + turn * d * 3, -2.5f, 2.5f) : Mathf.MoveToward(_spin, 0, d * 1.5f);
        if (_wheel is not null) _wheel.Rotation = new Vector3(0, 0, _spin);
        var up = !talking && Keys.Held("jump");
        var down = !talking && Keys.Held("descend");
        if (down && !_wasDown && main.VoidSetDown()) { _wasDown = true; return; } // C by a world sets her down on it
        _wasDown = down;
        _climb = Mathf.Lerp(_climb, up ? 70 : down ? -70 : 0, d * 2);
        if (!main.VoidMove(-GlobalTransform.Basis.Z * _speed * d + Vector3.Up * _climb * d)) (_speed, _climb) = (0, 0);
        GlobalPosition = Indoors.StageAt;
        main.CrewAboard(this);
    }

    /// <summary>
    /// A closed hull (as she's built, or the moment the yard's done with her): her mast, sail and rigging unstepped, the
    /// wheel off her quarterdeck, and the grating over her hold changed for an iron hatch with a hand-wheel to dog it
    /// down. A brass eye on a stalk at her bow is what her bridge sees through. One made over for the deep has a screw
    /// under her stern and planes at her bow besides.
    /// </summary>
    /// <summary>Everything of hers that's timber on a sailing ship, in the order Plate() takes them: hull, strakes, deck, seams, bulwarks, rail caps, spars, casks, crates.</summary>
    StandardMaterial3D[]? _timber;

    /// <summary>A closed hull is metal: riveted plate for timber, bright steel and brass on a ship for the dark, dark sea-green iron and bronze on one for the deep.</summary>
    public bool Plated { get; private set; }
    public float HullMetal => _timber is { Length: > 0 } t ? t[0].Metallic : 0;

    void Plate()
    {
        if (Plated || _timber is not { } timber) return;
        Plated = true;
        var deep = !Dark && !main.Sea.Voids;
        (string Hex, float Metal, float Rough)[] plate = deep
            ?
            [
                ("#56686a", 0.7f, 0.42f), ("#2c3638", 0.7f, 0.45f), ("#66767a", 0.6f, 0.55f), ("#39464a", 0.6f, 0.5f), ("#44535a", 0.7f, 0.42f),
                ("#b48a3e", 0.8f, 0.38f), ("#44535a", 0.7f, 0.42f), ("#5a686c", 0.65f, 0.45f), ("#4c5a5e", 0.65f, 0.5f),
            ]
            :
            [
                ("#a3acb6", 0.75f, 0.3f), ("#5d6670", 0.75f, 0.38f), ("#8a929c", 0.65f, 0.48f), ("#515962", 0.65f, 0.45f), ("#727b86", 0.75f, 0.34f),
                ("#c49a3a", 0.8f, 0.35f), ("#727b86", 0.75f, 0.34f), ("#8f98a2", 0.7f, 0.38f), ("#7a838d", 0.7f, 0.42f),
            ];
        for (var i = 0; i < timber.Length && i < plate.Length; i++)
            (timber[i].AlbedoColor, timber[i].Metallic, timber[i].Roughness) = (new Color(plate[i].Hex), plate[i].Metal, plate[i].Rough);
        // Her plates' edges down her sides and round her quarter, and the rivets that hold them.
        var edge = new StandardMaterial3D { AlbedoColor = new Color(deep ? "#283032" : "#4a525c"), Metallic = 0.7f, Roughness = 0.45f };
        var rivet = new StandardMaterial3D { AlbedoColor = new Color(deep ? "#8a7446" : "#d0d6dc"), Metallic = 0.85f, Roughness = 0.3f };
        var heads = new List<Vector3>();
        foreach (var side in new[] { -1f, 1f })
        {
            for (var z = -5f; z <= 5.01f; z += 2)
            {
                AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.03f, 1.9f, 0.05f) }, MaterialOverride = edge, Position = new Vector3(side * 2.01f, 0.5f, z) });
                foreach (var y in new[] { -0.3f, 0.08f, 0.62f, 1.15f })
                    foreach (var off in new[] { -0.13f, 0.13f }) heads.Add(new Vector3(side * 2.02f, y, z + off));
            }
            for (var z = -5.5f; z <= 5.51f; z += 0.5f) heads.Add(new Vector3(side * 2.02f, 1.62f, z)); // a row under her wale
            foreach (var z in new[] { 3.6f, 4.6f, 5.6f })
                foreach (var y in new[] { 1.95f, 2.45f }) heads.Add(new Vector3(side * 1.97f, y, z)); // her quarter
        }
        for (var x = -1.5f; x <= 1.51f; x += 0.5f) heads.Add(new Vector3(x, 1.7f, 6.03f)); // across her stern
        var studs = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new SphereMesh { Radius = 0.045f, Height = 0.06f, RadialSegments = 6, Rings = 3, Material = rivet },
            InstanceCount = heads.Count,
        };
        for (var i = 0; i < heads.Count; i++) studs.SetInstanceTransform(i, new Transform3D(Basis.Identity, heads[i]));
        AddChild(new MultiMeshInstance3D { Multimesh = studs });
    }

    void Close()
    {
        _closed = true;
        Plate();
        // Whoever's at her wheel as it's done is at the one on her bridge from now on: not seen standing out on her.
        if (Aboard && main.PlayerNode is { Seat: not null } helm)
        {
            helm.Unseen = true;
            helm.SeatView(Main.HelmEyes ? null : HelmView);
        }
        foreach (var gone in new Node?[] { _masting, _helm, _grating, _mastSolid, _postSolid })
            if (gone is not null && IsInstanceValid(gone)) gone.QueueFree();
        (_masting, _helm, _grating, _mastSolid, _postSolid, _rig, _sail, _wheel) = (null, null, null, null, null, null, null, null);
        if (_nameOver is not null) _nameOver.Position = new Vector3(0, 6.2f, 0);
        var brass = new StandardMaterial3D { AlbedoColor = new Color("#c49a3a"), Metallic = 0.8f, Roughness = 0.35f };
        var iron = Mat("#2e2e32", 0.5f);
        var glass = new StandardMaterial3D { AlbedoColor = new Color("#bfe8ff"), EmissionEnabled = true, Emission = new Color("#8fd0ff"), EmissionEnergyMultiplier = 1.8f };
        void Part(Mesh mesh, Material m, Vector3 at, Vector3 rot = default) => AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, Position = at, Rotation = rot });
        CylinderMesh Round(float top, float bottom, float h) => new() { TopRadius = top, BottomRadius = bottom, Height = h, RadialSegments = 16 };
        // The hatch: an iron coaming, a round lid on it, and the hand-wheel that dogs it down.
        Part(new BoxMesh { Size = new Vector3(1.5f, 0.2f, 1.5f) }, iron, new Vector3(0, DeckTop + 0.1f, -3.2f));
        Part(Round(0.66f, 0.66f, 0.1f), brass, new Vector3(0, DeckTop + 0.25f, -3.2f));
        Part(Round(0.58f, 0.58f, 0.06f), iron, new Vector3(0, DeckTop + 0.31f, -3.2f));
        Part(new TorusMesh { InnerRadius = 0.2f, OuterRadius = 0.26f, Rings = 20, RingSegments = 6 }, brass, new Vector3(0, DeckTop + 0.42f, -3.2f));
        Part(Round(0.05f, 0.05f, 0.14f), brass, new Vector3(0, DeckTop + 0.37f, -3.2f));
        foreach (var a in new[] { 0f, Mathf.Pi / 2 }) Part(new BoxMesh { Size = new Vector3(0.46f, 0.03f, 0.04f) }, brass, new Vector3(0, DeckTop + 0.42f, -3.2f), new Vector3(0, a, 0));
        Part(new BoxMesh { Size = new Vector3(0.5f, 0.08f, 0.16f) }, iron, new Vector3(0, DeckTop + 0.26f, -2.5f)); // its hinge
        // Where her mast stood: a plate over the step, and a short post with her riding light.
        Part(Round(0.36f, 0.36f, 0.06f), brass, new Vector3(0, DeckTop + 0.04f, -0.5f));
        Part(Round(0.05f, 0.07f, 1.5f), iron, new Vector3(0, DeckTop + 0.8f, -0.5f));
        Part(new SphereMesh { Radius = 0.16f, Height = 0.32f }, glass, new Vector3(0, DeckTop + 1.62f, -0.5f));
        // Her eye: brass, on an iron stalk at her bow, its glass looking ahead.
        Part(Round(0.06f, 0.09f, 1.0f), iron, new Vector3(0, DeckTop + 0.7f, -8.0f));
        Part(new SphereMesh { Radius = 0.34f, Height = 0.68f }, brass, new Vector3(0, DeckTop + 1.25f, -8.0f));
        Part(Round(0.24f, 0.24f, 0.1f), glass, new Vector3(0, DeckTop + 1.25f, -8.32f), new Vector3(Mathf.Pi / 2, 0, 0));
        Part(new TorusMesh { InnerRadius = 0.22f, OuterRadius = 0.29f, Rings = 20, RingSegments = 6 }, brass, new Vector3(0, DeckTop + 1.25f, -8.33f), new Vector3(Mathf.Pi / 2, 0, 0));
        if (!Dark && main.Sea.Dives)
        {
            // Made over for the deep: a three-bladed screw and its guard under her stern, and a plane out each side of her bow.
            Part(Round(0.14f, 0.14f, 0.9f), iron, new Vector3(0, -0.25f, 6.4f), new Vector3(Mathf.Pi / 2, 0, 0));
            for (var i = 0; i < 3; i++) Part(new BoxMesh { Size = new Vector3(0.16f, 0.7f, 0.05f) }, brass, new Vector3(Mathf.Sin(i * Mathf.Tau / 3) * 0.38f, -0.25f + Mathf.Cos(i * Mathf.Tau / 3) * 0.38f, 6.8f), new Vector3(0.35f, 0, -i * Mathf.Tau / 3));
            Part(new TorusMesh { InnerRadius = 0.78f, OuterRadius = 0.84f, Rings = 24, RingSegments = 6 }, iron, new Vector3(0, -0.25f, 6.8f), new Vector3(Mathf.Pi / 2, 0, 0));
            foreach (var side in new[] { -1f, 1f }) Part(new BoxMesh { Size = new Vector3(1.3f, 0.08f, 0.8f) }, brass, new Vector3(side * 2.6f, 0.2f, -5.2f));
        }
    }

    /// <summary>
    /// Sealed for the dark: a rocket on each quarter, slung low against her hull and reaching past her stern. (Fitted as
    /// she's built, or the moment the yard's done with her.)
    /// </summary>
    void FitRockets()
    {
        if (_flames.Count > 0) return;
        var brass = new StandardMaterial3D { AlbedoColor = new Color("#c49a3a"), Metallic = 0.8f, Roughness = 0.35f };
        var iron = Mat("#2e2e32", 0.5f);
        var flame = new StandardMaterial3D { AlbedoColor = new Color("#ff8a2a"), EmissionEnabled = true, Emission = new Color("#ff7a20"), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var heart = new StandardMaterial3D { AlbedoColor = new Color("#fff4d0"), EmissionEnabled = true, Emission = new Color("#fff0c0"), EmissionEnergyMultiplier = 5, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var aft = new Vector3(Mathf.Pi / 2, 0, 0); // a cylinder laid along her, its top to her stern
        void Part(Mesh mesh, Material m, Vector3 at, Vector3 rot = default) => AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, Position = at, Rotation = rot });
        CylinderMesh Round(float top, float bottom, float h) => new() { TopRadius = top, BottomRadius = bottom, Height = h, RadialSegments = 12 };
        foreach (var side in new[] { -1f, 1f })
        {
            var x = side * 2.85f;
            const float y = 0.15f;
            Part(Round(0.75f, 0.75f, 5.4f), iron, new Vector3(x, y, 4.6f), aft); // the rocket's body
            foreach (var z in new[] { 2.5f, 4.6f, 6.7f }) Part(Round(0.79f, 0.79f, 0.22f), brass, new Vector3(x, y, z), aft); // banded in brass
            Part(Round(0.02f, 0.75f, 1.7f), brass, new Vector3(x, y, 1.05f), -aft); // its nose
            Part(Round(1.0f, 0.5f, 1.1f), brass, new Vector3(x, y, 7.85f), aft); // the bell the fire comes out of
            Part(Round(0.42f, 0.42f, 0.2f), iron, new Vector3(x, y, 8.3f), aft); // its throat, black inside
            Part(new BoxMesh { Size = new Vector3(1.0f, 0.1f, 1.8f) }, iron, new Vector3(x + side * 0.95f, y, 6.2f)); // a fin out to the side
            Part(new BoxMesh { Size = new Vector3(0.1f, 1.0f, 1.8f) }, iron, new Vector3(x, y - 0.95f, 6.2f)); // and one down
            foreach (var z in new[] { 3.2f, 5.9f }) Part(new BoxMesh { Size = new Vector3(0.5f, 0.3f, 0.35f) }, iron, new Vector3(side * 2.2f, y + 0.5f, z)); // the brackets that hold it to her
            foreach (var (m, wide) in new[] { (flame, 0.8f), (heart, 0.4f) })
            {
                var fire = new MeshInstance3D { Mesh = Round(0.03f, wide, 1), MaterialOverride = m, Rotation = aft, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
                AddChild(fire);
                _flames.Add((fire, x, wide));
            }
        }
        AddChild(_burn = new OmniLight3D { Position = new Vector3(0, 0.6f, 10), LightColor = new Color("#ff9a40"), OmniRange = 14, LightEnergy = 0, Visible = false });
    }

    /// <summary>
    /// The fire out of her rockets: a pilot flame while she hangs in the dark, long tongues of it as she's given her
    /// head (or climbs, or sinks). Cold at sea, in the sky, and set down.
    /// </summary>
    void TendRockets(bool lit, double delta, bool dark)
    {
        if (_flames.Count == 0) return;
        if (!lit)
        {
            if (!_flames[0].Flame.Visible) return;
            foreach (var (f, _, _) in _flames) f.Visible = false;
            if (_burn is not null) _burn.Visible = false;
            return;
        }
        _flicker += delta * 31;
        var push = Mathf.Clamp(dark ? Mathf.Max(Mathf.Abs(_speed) / Main.VoidSpeed, Mathf.Abs(_climb) / 70) : Mathf.Max(Mathf.Abs(_speed) / MostSpeed, Mathf.Abs(_climb) / 7) * 0.6f, 0, 1);
        for (var i = 0; i < _flames.Count; i++)
        {
            var (f, x, wide) = _flames[i];
            var core = wide < 0.6f;
            var len = ((core ? 0.5f : 0.9f) + (core ? 3.2f : 6f) * push) * (1 + 0.08f * Mathf.Sin((float)_flicker + i * 1.9f));
            f.Visible = true;
            f.Scale = new Vector3(1 + 0.25f * push, len, 1 + 0.25f * push);
            f.Position = new Vector3(x, 0.15f, 8.35f + len / 2);
        }
        if (_burn is not null) (_burn.Visible, _burn.LightEnergy) = (true, 0.6f + 2.4f * push);
    }

    float _atCeiling;

    float _climb;
    bool _wasDown;

    /// <summary>What she comes down on: the water, or the land (a ship that flies can set down anywhere).</summary>
    public static float Floor(Vector3 at) => Mathf.Max(City.FloorAt(at), (float)WorldGen.WaterLevel);

    /// <summary>Set down on dry land, where her crew can climb down beside her.</summary>
    public bool OnLand => GlobalPosition.Y - Floor(GlobalPosition) < 1.2f && Floor(GlobalPosition) > WorldGen.WaterLevel + 0.2f;
}
