using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Out at sea on somebody else's ship: the Brine Company's, or a pirate crew's. She's a real ship on the real sea
/// (Poly Haven's scanned pinnace, her deck, cabin and hold walkable): she casts off from Tristinwold's harbour, the
/// pilot takes her out through the cove's mouth, and she sails the world's own water to her port and home again, round
/// its headlands and islands (see <see cref="SeaLanes"/>), past whatever else is out there: other crews' ships, the
/// moving island, and what lives in the deep. Aboard there's the crew's work on deck, the pirates who come alongside
/// and board, and the port at the end of the run. Everything of hers hangs on this node, which is the ship: her
/// waterline amidships, her bow to +Z.
/// </summary>
public partial class AtSea(Main main, Voyage voyage) : Node3D
{
    /// <summary>Her main deck above her waterline (the pinnace's waist deck, with her hull set 1.6 m into the water).</summary>
    public const float Deck = 3.85f;
    const float Draught = 1.6f;
    /// <summary>How fast she sails with the bosun at the wheel (metres a second), and how fast she comes round.</summary>
    public const float Cruise = 9, TurnRate = 0.5f;
    /// <summary>Where the company's ship lies at home (off the north pier, by the harbour master's), and where a pirate's lies out in the cove.</summary>
    public static readonly (double X, double Z) CrewBerth = (124, -39.5), Anchorage = (300, -138);
    const float Beam = 3.6f, Length = 15;

    /// <summary>The main deck's height, and where the hero comes aboard: on the planks, aft of the hatch down to her hold.</summary>
    public float DeckY => GlobalPosition.Y + Deck;
    public Vector3 Aboard => OnDeck(0, -3, 0.8f);
    /// <summary>A place on her deck (her own left and right, and fore and aft), wherever she's got to.</summary>
    public Vector3 OnDeck(float x, float z, float up = 0) => GlobalTransform * new Vector3(x, Deck + up, z);
    Vector3 Bow => new(Mathf.Sin(Rotation.Y), 0, Mathf.Cos(Rotation.Y));

    static bool Within(Transform3D her, Vector3 at)
    {
        var l = her.AffineInverse() * at;
        return Mathf.Abs(l.X) < 5.5f && l.Z > -20 && l.Z < 19.5f && l.Y > -3 && l.Y < 18;
    }

    /// <summary>Whether a point is aboard her: on her decks, in her cabin or her hold, or up her rigging.</summary>
    public bool OnHer(Vector3 at) => IsInsideTree() && Within(GlobalTransform, at);
    public bool HeroAboard => OnHer(main.PlayerNode.GlobalPosition);
    /// <summary>Making her passage (not tied up at her port).</summary>
    public bool UnderWay => !voyage.InPort;

    readonly List<Enemy> _boarders = [];
    readonly List<Job> _jobs = [];
    Node3D? _ship, _raider, _port;
    /// <summary>
    /// One of the roaming crews' own ships that's run her down and grappled her (see <see cref="Main.Quarry"/>): the
    /// fight's with that crew, and their ship lies alongside till it's settled.
    /// </summary>
    RoverShip? _rover;
    public RoverShip? Rover => _rover is { } r && IsInstanceValid(r) ? r : null;
    double _respite;
    /// <summary>Out on her passage with nobody on her deck who shouldn't be, and long enough since the last lot were: a ship a roaming crew would come about for.</summary>
    public bool FairGame => !voyage.InPort && _raider is null && !_closing && _respite <= 0;
    /// <summary>How far off her side a roaming crew's ship lays herself, and how long she's left alone after a fight.</summary>
    public const float RoverBerth = 8;
    public const double Respite = 150;

    /// <summary>Where a ship laying herself alongside lies: abeam of her, on that side.</summary>
    public Vector3 AlongsideOf(int side) => (GlobalTransform * new Vector3(side * RoverBerth, 0, 0)) with { Y = (float)WorldGen.WaterLevel };

    /// <summary>
    /// One of the crews roaming this sea has caught her up: grapples in, and they come over the rail. She heaves to,
    /// and the fight is on her deck: what her own crew can't hold at the rail is the hero's, and their company's.
    /// </summary>
    public void Grappled(RoverShip r)
    {
        if (!FairGame) return;
        LeaveHelm();
        (_rover, _raider, _vaulting, FlagSlain) = (r, r, false, false);
        ReachedFlag = Seas.Flag(r.Rover.FlagId) is not null;
        r.Now = RoverShip.Doing.Grappled;
        r.CrewOut = true;
        r.HideFigures();
        HoldAlongside();
        main.Sea.Damage(Knocks.Grapple);
        Board(r.Side, r.Rover);
    }

    void HoldAlongside()
    {
        if (Rover is not { } r) return;
        r.GlobalPosition = AlongsideOf(r.Side);
        r.Rotation = new Vector3(0, Rotation.Y + Mathf.Pi, 0); // her bow the way this one's is (their ships are built bow to -Z)
    }
    double _clock, _nextJob = 6, _nag = 20, _saved, _muster;
    bool _closing;

    /// <summary>Work wanting doing about the deck: done with E where it's marked, or by standing a watch there.</summary>
    sealed class Job(string verb, Node3D marker, double stand, double posted)
    {
        public string Verb => verb;
        public Node3D Marker => marker;
        public double Stand { get; set; } = stand;
        public bool Watch => stand > 0;
        public double Posted => posted;
    }

    /// <summary>The posts about the deck (her bow is +Z) and the work at each, for a hand, an officer, and a pirate.</summary>
    static readonly (string Hand, string Officer, string Pirate, Vector3 At, double Stand)[] Posts =
    [
        ("haul the line", "haul with the hands", "haul the line", new(-2.3f, 0, -6), 0),
        ("haul the line", "haul with the hands", "haul the line", new(2.3f, 0, 3), 0),
        ("scrub the deck", "inspect the deck", "swab the deck", new(0.6f, 0, -1), 0),
        ("man the pump", "sound the well", "man the pump", new(-0.8f, 0, 6), 0),
        ("trim the sail", "trim the sail", "make sail", new(1.4f, 0, -4), 0),
        ("mend the rigging", "check the rigging", "splice the rigging", new(-2.2f, 0, 9), 0),
        ("keep lookout at the bow", "keep lookout at the bow", "watch for prey at the bow", new(0, 0, 11), 20),
        ("take the wheel", "take the helm", "take the helm", new(0, 0, -8), 30),
    ];

    public Person? Agent { get; private set; }
    /// <summary>The port's own shipwright, on its quay while she's tied up there (see DockWrights).</summary>
    Person? _wright;
    public IReadOnlyList<Enemy> Boarders => _boarders;
    double _surge;

    /// <summary>An ether-aeronaut's overdrive: she surges ahead at four times her pace for a while (a pursuer's lost).</summary>
    public void Surge(double seconds)
    {
        _surge = seconds;
        main.HudNode.Toast("The engine screams and she leaps ahead, the sea white at her bow.", 5);
    }
    public int Pending => _jobs.Count;

    /// <summary>
    /// How far along this leg (0 to 1, kept with the voyage). Set (the self-test moves it on), she's put that far along
    /// her course, and whoever's aboard with her.
    /// </summary>
    public double Along
    {
        get => voyage.Along;
        set
        {
            voyage.Along = Math.Clamp(value, 0, 1);
            if (!IsInsideTree()) return;
            var was = GlobalTransform;
            LayCourse();
            Carry(was);
            ResetPhysicsInterpolation();
        }
    }

    /// <summary>The ship a crew sails on a voyage: her hull, masts and sails.</summary>
    public const string HullModel = "ph:pinnace.glb";

    /// <summary>
    /// Her likeness, for the other heroes on the server: the same ship, drawn under whoever's aboard her on a voyage, only
    /// to be looked at (nothing of her to stand on or bump into). She's told about with her bow the way a hero's own
    /// ship has hers (to -Z), so a game too old to know her draws a ship of that sort the right way round.
    /// </summary>
    public static Node3D Likeness()
    {
        var hold = new Node3D();
        if (Models.Scene(HullModel)?.Instantiate() is Node3D model)
        {
            model.Position = new Vector3(0, -Draught, 0);
            model.Rotation = new Vector3(0, Mathf.Pi, 0);
            hold.AddChild(model);
        }
        else
        {
            var wood = new StandardMaterial3D { AlbedoColor = new Color("#6a4a30"), Roughness = 0.9f };
            hold.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Beam * 2, 3, Length * 2) }, MaterialOverride = wood, Position = new Vector3(0, 1.55f - Draught, 0) });
            hold.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.3f, Height = 16 }, MaterialOverride = wood, Position = new Vector3(0, 11 - Draught, 0) });
        }
        // Her crew about the deck.
        foreach (var (x, z, yaw) in new[] { (2.4f, 6f, 0.5f), (-2.2f, -6f, 2.6f), (0f, -9.5f, 3.1f) })
            if (Body.For("sailor") is { } sailor)
            {
                hold.AddChild(sailor);
                sailor.Position = new Vector3(x, Deck, z);
                sailor.Rotation = new Vector3(0, yaw, 0);
            }
        return hold;
    }

    public override void _Ready()
    {
        _ship = Ship(HullModel, new Vector3(0, -Draught, 0), 0, solid: true);
        // The crew about the deck.
        foreach (var (x, z, yaw) in new[] { (-2.4f, -6f, 0.5f), (2.2f, 6f, 2.6f), (0f, 9.5f, 3.1f) })
            if (Body.For("sailor") is { } sailor)
            {
                AddChild(sailor);
                sailor.Position = new Vector3(x, Deck, z);
                sailor.Rotation = new Vector3(0, yaw, 0);
            }
        _homeward = voyage.Homeward;
        LayCourse();
        ResetPhysicsInterpolation();
        // Work left undone when the game was saved is still waiting.
        for (var i = 0; i < Math.Min(5, voyage.ChoresDue - voyage.Chores); i++) Post(count: false);
        if (voyage.InPort) MakePort();
    }

    /// <summary>A ship on the water, rolling a little; the hero's own walkable. Set where she lies by this one (her waterline amidships).</summary>
    Node3D Ship(string file, Vector3 at, float yaw, bool solid)
    {
        var hold = new Node3D { Position = at, Rotation = new Vector3(0, yaw, 0) };
        AddChild(hold);
        if (Models.Scene(file)?.Instantiate() is Node3D model)
        {
            hold.AddChild(model);
            // Walk her real deck, her cabin and her hold, and fetch up against her real sides: her own shape, made solid.
            if (solid) Hulls.SolidHull(hold, model);
            var t = model.CreateTween().SetLoops();
            t.TweenProperty(model, "rotation", new Vector3(0.006f, 0, 0.012f), 4.5).SetTrans(Tween.TransitionType.Sine);
            t.TweenProperty(model, "rotation", new Vector3(-0.006f, 0, -0.012f), 4.5).SetTrans(Tween.TransitionType.Sine);
        }
        else if (solid)
        {
            // No scanned ships on this device: a plain hull and deck that do the same job.
            var body = new StaticBody3D();
            hold.AddChild(body);
            var wood = new StandardMaterial3D { AlbedoColor = new Color("#6a4a30"), Roughness = 0.9f };
            body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(Beam * 2, 3, Length * 2) }, MaterialOverride = wood, Position = new Vector3(0, 1.55f, 0) });
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(Beam * 2, 3, Length * 2) }, Position = new Vector3(0, 1.55f, 0) });
            body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.3f, Height = 16 }, MaterialOverride = wood, Position = new Vector3(0, 11, 0) });
        }
        return hold;
    }

    /// <summary>New work at a free post: there's always more on a ship.</summary>
    void Post(bool count = true)
    {
        var free = Posts.Where(p => _jobs.All(j => j.Marker.Position.DistanceTo(Spot(p.At)) > 0.5f)).ToList();
        if (free.Count == 0) return;
        var post = free[main.LootRng.Next(free.Count)];
        var s = main.Sea;
        var verb = s.Outlaw ? post.Pirate : s.Rank >= SeaRank.FirstMate ? post.Officer : post.Hand;
        var glow = new StandardMaterial3D { AlbedoColor = new Color("#d8c08a"), EmissionEnabled = true, Emission = new Color("#ffd27a"), EmissionEnergyMultiplier = 0.6f };
        var marker = new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = post.Stand > 0 ? 0.9f : 0.25f, OuterRadius = post.Stand > 0 ? 1.05f : 0.5f }, Position = Spot(post.At), MaterialOverride = glow,
        };
        AddChild(marker);
        _jobs.Add(new Job(verb, marker, post.Stand, _clock));
        if (count) voyage.ChoresDue++;
    }

    /// <summary>A post's place on her deck, by her own lines (the marker rides with her).</summary>
    static Vector3 Spot(Vector3 at) => new(at.X, Deck + 0.15f, at.Z);

    void Complete(Job job)
    {
        voyage.Chores++;
        _jobs.Remove(job);
        job.Marker.QueueFree();
        main.HudNode.Toast(_jobs.Count == 0 ? $"The deck's in order ({voyage.Chores}/{voyage.ChoresDue} this voyage). The bosun nods." : $"Done ({voyage.Chores}/{voyage.ChoresDue} this voyage).", 3);
    }

    // ---- her course over the real sea -----------------------------------------------------------------------------

    /// <summary>The turns still ahead of her on this leg (the last is where she's bound), and how long the whole leg is.</summary>
    List<Vector2> _route = [];
    double _legTotal = 1;
    List<(double X, double Z)>? _outward;
    int _pilot;
    (double X, double Z)? _site;
    bool _homeward, _arrived;
    float _speed, _nearest = float.MaxValue;
    double _pace = 1;

    /// <summary>Where she's bound on the real sea: the water off her port, or the hunting ground of a cruise.</summary>
    public (double X, double Z) Site => _site ??= main.PortBerth(voyage);
    /// <summary>Where she is on the real sea, and how fast she's going.</summary>
    public Vector2 SeaPosition => new(GlobalPosition.X, GlobalPosition.Z);
    public float Way => _speed;
    /// <summary>The turns ahead of her, for the self-test.</summary>
    public IReadOnlyList<Vector2> Route => _route;

    /// <summary>
    /// The whole of the outward leg: from her berth, the pilot's way out of the cove, and then her own way over the
    /// open sea to the water off her port. To Brasswake it's the packet's own course.
    /// </summary>
    List<(double X, double Z)> Outward()
    {
        if (_outward is not null) return _outward;
        List<(double X, double Z)> way;
        if (voyage.Port == Brasswake.Port)
        {
            way = [.. Brasswake.Course];
            _pilot = way.Count;
        }
        else
        {
            way = [.. SeaLanes.Pilotage];
            if (voyage.Raid)
            {
                way.RemoveRange(0, 3); // she lies out in the cove, on the way to its mouth
                way.Insert(0, Anchorage);
            }
            else way[0] = CrewBerth;
            if (!voyage.Raid && InCove(V(Site))) way.RemoveRange(4, way.Count - 4); // bound for somewhere on the cove itself: no need of its mouth
            _pilot = way.Count;
            way.AddRange(main.Lanes.Plan(way[^1], Site).Way.Skip(1));
        }
        return _outward = way;
    }

    /// <summary>This leg from end to end, in the order she sails it.</summary>
    List<(double X, double Z)> Leg()
    {
        List<(double X, double Z)> way = [.. Outward()];
        if (voyage.Homeward) way.Reverse();
        return way;
    }

    /// <summary>Where this leg ends: the water off her port, or her berth at home.</summary>
    Vector2 LegEnd
    {
        get
        {
            var end = voyage.Homeward ? Outward()[0] : Outward()[^1];
            return new Vector2((float)end.X, (float)end.Z);
        }
    }

    static Vector2 V((double X, double Z) p) => new((float)p.X, (float)p.Z);

    /// <summary>She's put where the voyage has her on this leg (at its start, or as far along as a saved game had got; in port, at its end), heading as the leg goes.</summary>
    void LayCourse()
    {
        var leg = Leg();
        _legTotal = Math.Max(1, SeaLanes.Length(leg));
        var along = voyage.InPort ? 1 : Math.Clamp(voyage.Along, 0, 1);
        var (x, z, heading, next) = SeaLanes.Along(leg, along * _legTotal);
        _route = [.. leg.Skip(next).Select(V)];
        if (_route.Count == 0 && !voyage.InPort && along < 1) _route.Add(V(leg[^1]));
        (_arrived, _nearest, _speed) = (!voyage.InPort && along >= 1, float.MaxValue, 0);
        GlobalPosition = new Vector3((float)x, (float)WorldGen.WaterLevel, (float)z);
        Rotation = new Vector3(0, (float)heading, 0);
    }

    static bool InCove(Vector2 at) => at.X is > 60 and < 1300 && at.Y is > -700 and < 700;

    /// <summary>
    /// A course shaped from where she lies now to the end of this leg: she's turned for home out at sea, or the wheel's
    /// been given back to the bosun. In the cove (and on the packet's run to Brasswake) she picks up the pilot's way
    /// where she is; out on the open sea she finds her own.
    /// </summary>
    void ShapeCourse(bool fresh)
    {
        var here = SeaPosition;
        var leg = Leg();
        List<Vector2> way;
        if (voyage.Port == Brasswake.Port || InCove(here))
        {
            var nearest = Enumerable.Range(0, leg.Count).MinBy(i => V(leg[i]).DistanceSquaredTo(here));
            way = [.. leg.Skip(nearest).Select(V)]; // by its nearest turn (she may have to come back to it), and on from there
        }
        else if (voyage.Homeward)
        {
            way = [.. main.Lanes.Plan((here.X, here.Y), SeaLanes.Gate).Way.Skip(1).Select(V)];
            way.AddRange(leg.Skip(leg.Count - _pilot + 1).Select(V)); // and in by the pilot's way from the cove's mouth
        }
        else way = [.. main.Lanes.Plan((here.X, here.Y), Site).Way.Skip(1).Select(V)];
        if (way.Count == 0) way.Add(LegEnd);
        _route = way;
        (_arrived, _nearest) = (false, float.MaxValue);
        if (fresh) _legTotal = Math.Max(1, Left());
    }

    /// <summary>How far she's still to go on this leg, in metres: by the turns ahead of her, or straight for it with the hero at the wheel.</summary>
    double Left()
    {
        var at = SeaPosition;
        if (_helm) return at.DistanceTo(LegEnd);
        var left = 0.0;
        foreach (var w in _route)
        {
            left += at.DistanceTo(w);
            at = w;
        }
        return left;
    }

    public override void _PhysicsProcess(double delta)
    {
        var d = (float)delta;
        var was = GlobalTransform;
        if (voyage.Homeward != _homeward && !voyage.InPort)
        {
            // Turned for home out at sea (a prize taken): a course from where she lies.
            _homeward = voyage.Homeward;
            ShapeCourse(fresh: true);
        }
        var making = !voyage.InPort && _raider is null && !_arrived;
        if (!making) _speed = Mathf.MoveToward(_speed, 0, 6 * d); // hove to: in port, come to her journey's end, or with a ship closing on her
        else if (_helm) Steer(d);
        else Follow(d);
        if (voyage.InPort) Settle(d);
        if (_speed != 0) GlobalPosition += Bow * _speed * d;
        GlobalPosition = GlobalPosition with { Y = (float)WorldGen.WaterLevel };
        Carry(was);
        if (_rover is not null && _raider == _rover) HoldAlongside();
        if (making && !_arrived)
        {
            var left = Left();
            if (_helm && left < 80) _arrived = true; // close enough: the bosun takes her in
            // With the bosun at the wheel she only ever gets nearer; with the hero at it, she's as far along as they've really brought her.
            var along = 1 - left / _legTotal;
            voyage.Along = Math.Clamp(_helm ? along : Math.Max(voyage.Along, along), 0, 0.999);
        }
    }

    /// <summary>The bosun's hand on the wheel: she makes for the next turn of her course, comes round to it gently, and slows as she comes up to her berth.</summary>
    void Follow(float d)
    {
        if (_route.Count == 0) { _arrived = true; return; }
        var here = SeaPosition;
        var to = _route[0];
        var far = here.DistanceTo(to);
        var last = _route.Count == 1;
        if (!last && far < 38) { _route.RemoveAt(0); return; }
        if (last)
        {
            if (far < 7 || far < 45 && far > _nearest + 3) { (_arrived, _speed) = (true, 0); return; } // there, or as near as she'll come
            _nearest = Math.Min(_nearest, far);
        }
        var turn = Mathf.Wrap(Mathf.Atan2(to.X - here.X, to.Y - here.Y) - Rotation.Y, -Mathf.Pi, Mathf.Pi);
        var rate = (last && far < 60 ? 1.5f : TurnRate) * Math.Max(1, _speed / Cruise);
        Rotation = new Vector3(0, Rotation.Y + Mathf.Clamp(turn, -rate * d, rate * d), 0);
        var most = Cruise * (float)_pace * (Mathf.Abs(turn) > 1 ? 0.4f : 1) * (last ? Mathf.Clamp(far / 50, 0.3f, 1) : 1);
        _speed = Mathf.MoveToward(_speed, most, 3 * d);
    }

    /// <summary>The pier she lies at in a port that has one of its own on the real shore: where she ties up, how she lies, and where the hero steps ashore.</summary>
    (Vector3 Berth, float Yaw, Vector3 Landing)? _pier;
    Node3D? _gangway;

    /// <summary>Tied up at a real pier: she's warped in to lie alongside it.</summary>
    void Settle(float d)
    {
        if (_pier is not { } pier) return;
        var to = pier.Berth with { Y = GlobalPosition.Y };
        GlobalPosition = GlobalPosition.MoveToward(to, 2.5f * d);
        Rotation = new Vector3(0, Mathf.RotateToward(Rotation.Y, pier.Yaw, 0.35f * d), 0);
    }

    /// <summary>Whoever's aboard goes with her: the hero, their company, and anyone who's come over the rail.</summary>
    void Carry(Transform3D was)
    {
        var now = GlobalTransform;
        if (now.IsEqualApprox(was)) return;
        var move = now * was.AffineInverse();
        var p = main.PlayerNode;
        if (p.Seat is null && Within(was, p.GlobalPosition)) p.GlobalPosition = move * p.GlobalPosition;
        foreach (var c in main.CompanionBodies)
            if (!c.Carried && c != p.Mount && Within(was, c.GlobalPosition)) c.GlobalPosition = move * c.GlobalPosition;
        foreach (var e in _boarders)
            if (IsInstanceValid(e) && !e.Carried && Within(was, e.GlobalPosition)) e.GlobalPosition = move * e.GlobalPosition;
    }

    /// <summary>Where the hero's company stand about her deck.</summary>
    public Vector3 CompanySpot(int i) => OnDeck(i % 2 == 0 ? -1.7f : 1.7f, 0.5f + i / 2 * 1.6f, 0.3f);

    /// <summary>The hero aboard, on her planks aft of the hatch, and their company about them.</summary>
    public void ComeAboard()
    {
        var p = main.PlayerNode;
        p.Dismount();
        if (p.Seat is not null) p.StandUp(Aboard);
        p.GlobalPosition = Aboard;
        p.Velocity = Vector3.Zero;
        p.ResetPhysicsInterpolation();
        main.CompanyTo(CompanySpot);
    }

    /// <summary>Down her gangway onto the pier she's tied up at.</summary>
    void GoAshore()
    {
        if (_pier is not { } pier) return;
        main.StepAshore(pier.Landing);
        main.HudNode.Toast($"Ashore at {voyage.PortName}. She'll wait for you: go back aboard and have a word with the harbour master when you're ready to sail.", 7);
    }

    // ---- at the wheel, on a voyage of exploration ------------------------------------------------------------

    MeshInstance3D? _wheel;
    readonly HashSet<(int, int)> _charted = [];
    bool _helm;
    double _rudder, _sail = 1, _knock;

    public bool AtHelm => _helm;
    /// <summary>Which way her bow points, as a compass (radians: 0 is +Z).</summary>
    public double Heading { get => Rotation.Y; set => Rotation = new Vector3(0, (float)value, 0); }

    /// <summary>The bearing from where she is to where this leg ends.</summary>
    public double Bearing
    {
        get
        {
            var (here, end) = (SeaPosition, LegEnd);
            return Math.Atan2(end.X - here.X, end.Y - here.Y);
        }
    }
    Vector3 WheelAt => OnDeck(0, -8);

    bool CanSteer => voyage.Explore && !voyage.InPort && _raider is null;

    /// <summary>E at the wheel: take her, or give her back.</summary>
    public (string Verb, Action Act)? HelmAction() => _helm ? ("give the wheel back to the bosun", LeaveHelm) : null;

    public void TakeHelm()
    {
        if (!CanSteer || _helm) return;
        _helm = true;
        BuildWheel();
        main.PlayerNode.Face(main.PlayerNode.GlobalPosition + Bow);
        main.PlayerNode.SitAt(() => OnDeck(0, -9.3f, 0.15f));
        main.HudNode.Toast("You take the wheel. A and D steer, W for full sail, S to shorten sail near shoals. Follow the compass in the tracker. E to give her back.", 9);
    }

    public void LeaveHelm()
    {
        if (!_helm) return;
        _helm = false;
        main.PlayerNode.StandUp(OnDeck(0, -9.5f, 0.4f));
        if (_ship is not null) _ship.Rotation = Vector3.Zero;
        if (!voyage.InPort && !_arrived) ShapeCourse(fresh: false); // the bosun shapes a course from wherever you've brought her
    }

    void BuildWheel()
    {
        if (_wheel is not null) return;
        var wood = new StandardMaterial3D { AlbedoColor = new Color("#5a3a22"), Roughness = 0.7f };
        _wheel = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.5f, OuterRadius = 0.6f, Rings = 24, RingSegments = 10 }, MaterialOverride = wood, Position = new Vector3(0, Deck + 1.25f, -8.3f), Rotation = new Vector3(Mathf.Pi / 2, 0, 0) };
        for (var i = 0; i < 4; i++)
            _wheel.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.03f, BottomRadius = 0.03f, Height = 1.1f, RadialSegments = 6 }, MaterialOverride = wood, Rotation = new Vector3(Mathf.Pi / 2, i * Mathf.Pi / 4, 0) });
        AddChild(_wheel);
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.25f, 1.2f, 0.25f) }, MaterialOverride = wood, Position = new Vector3(0, Deck + 0.6f, -8.1f) });
    }

    /// <summary>
    /// A moment at the wheel: she answers the rudder and sails where she's pointed, over the real sea. Shoal water under
    /// her bow stops her dead, and holes her if she met it at speed.
    /// </summary>
    void Steer(float d)
    {
        var talking = main.HudNode.Talking;
        var turn = talking ? 0 : Input.GetAxis("move_right", "move_left");
        _rudder = Mathf.Lerp(_rudder, turn, Math.Min(1, d * 2.5));
        Rotation = new Vector3(0, Mathf.Wrap(Rotation.Y + (float)(_rudder * Helm.TurnRate) * d, -Mathf.Pi, Mathf.Pi), 0);
        if (!talking && Keys.Held("move_back")) _sail = Math.Max(Helm.ReefSail, _sail - d * 0.6);
        else if (!talking && Keys.Held("move_forward")) _sail = Math.Min(1, _sail + d * 0.6);
        if (_wheel is not null) _wheel.Rotation = new Vector3(Mathf.Pi / 2, (float)_rudder * 2.5f, 0);
        if (_ship is not null) _ship.Rotation = new Vector3(0, 0, -(float)_rudder * 0.05f);
        _knock -= d;
        if (main.SeaRoom(GlobalPosition + Bow * 21))
        {
            _speed = Mathf.MoveToward(_speed, (float)(Helm.FullSpeed * _sail * _pace), 4 * d);
            return;
        }
        // Shoal water ahead: she can't be driven onto it. Turn her till her bow's clear.
        if (_speed > 6 && _knock <= 0)
        {
            _knock = 5;
            main.Sea.Damage(main.Sea.Hull > Helm.LowestHull + Helm.ReefDamage ? Helm.ReefDamage : 0);
            main.HudNode.Toast("She grinds on the shoal! The whole ship shudders. Shorten sail and steer clear.", 5);
        }
        _speed = 0;
    }

    /// <summary>With the hero at the wheel past the charts: an island nobody's marked, close aboard, goes down on the chart and on their pay.</summary>
    void ChartIslands()
    {
        var here = SeaPosition;
        for (var a = 0; a < 8; a++)
        {
            var (x, z) = (here.X + Mathf.Cos(a * Mathf.Tau / 8) * (float)Helm.Charting, here.Y + Mathf.Sin(a * Mathf.Tau / 8) * (float)Helm.Charting);
            if (Northwood.Island(x, z) < 0.5 || !_charted.Add(((int)Math.Floor(x / 900), (int)Math.Floor(z / 900)))) continue;
            voyage.Pay += Helm.ChartPay;
            main.HudNode.Toast($"An islet nobody's charted! You mark it down: +{Helm.ChartPay} crowns on your pay.", 5);
        }
    }

    public (string Verb, Action Act)? Action(Vector3 pos)
    {
        if (CanSteer && !_helm && pos.DistanceTo(WheelAt) < 2.6f) return ("take the helm", TakeHelm);
        if (voyage.InPort && _pier is { } pier)
        {
            if (_gangway is not null && pos.DistanceTo(_gangway.GlobalPosition) < 2.8f) return ($"step ashore at {voyage.PortName}", GoAshore);
            if (!OnHer(pos) && (pos.DistanceTo(pier.Landing) < 7 || new Vector2(pos.X - GlobalPosition.X, pos.Z - GlobalPosition.Z).Length() < 26))
                return ($"go aboard {(main.Sea.Outlaw ? main.Sea.Sworn.Ship : main.Sea.Ship)}", ComeAboard);
        }
        var job = _jobs.FirstOrDefault(j => !j.Watch && j.Marker.GlobalPosition.DistanceTo(pos) < 2.5f);
        return job is null || voyage.InPort ? null : (job.Verb, () => Complete(job));
    }

    /// <summary>For the self-test: long enough since her last fight.</summary>
    public void RestedForTest() => _respite = 0;

    /// <summary>For the self-test: every job on deck done.</summary>
    public void WorkForTest()
    {
        foreach (var j in _jobs.ToList()) Complete(j);
    }

    public void Tend(double delta)
    {
        _clock += delta;
        if (_respite > 0) _respite -= delta;
        var p = main.PlayerNode;
        // Over the side on her passage: the crew haul you back. (In port she waits: go where you like.)
        if (!voyage.InPort && (p.GlobalPosition.Y < DeckY - 8 || new Vector2(p.GlobalPosition.X - GlobalPosition.X, p.GlobalPosition.Z - GlobalPosition.Z).Length() > 60)) // below her keel, or well clear of her: not merely below decks
        {
            if (_helm) LeaveHelm();
            ComeAboard();
            main.HudNode.Toast("Man overboard! The crew throw you a line and haul you back aboard.", 5);
        }
        // Their company keep the deck with them: anyone left in her wake is hauled in too.
        if (!voyage.InPort && _raider is null && (_muster -= delta) <= 0)
        {
            _muster = 2;
            var i = 0;
            foreach (var c in main.CompanionBodies)
            {
                if (c.State != EnemyState.Dead && c != p.Mount && !c.Carried && !OnHer(c.GlobalPosition) && c.GlobalPosition.DistanceTo(GlobalPosition) < 250)
                {
                    c.GlobalPosition = CompanySpot(i);
                    c.ResetPhysicsInterpolation();
                }
                i++;
            }
        }
        foreach (var e in _boarders.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead && !e.Carried && e.Swimming).ToList())
            e.QueueFree(); // over the side, and gone in the swell
        _boarders.RemoveAll(e => !IsInstanceValid(e) || e.IsQueuedForDeletion() || e.State == EnemyState.Dead || e.GlobalPosition.Y < DeckY - 6);
        if (_raider is not null)
        {
            WatchLu();
            if (_boarders.Count == 0 && !_closing)
            {
                _respite = Respite;
                if (_rover is { } beaten)
                {
                    (_rover, _raider) = (null, null);
                    main.RoverBeatenOff(beaten, FlagSlain);
                }
                else
                {
                    SailAway(_raider);
                    _raider = null;
                    main.Repelled();
                }
            }
            else
            {
                // Boarders on deck hack at the rigging and hole her. If they win with the hero still on their feet, there's an offer.
                main.Sea.Damage(_boarders.Count * 0.35 * delta);
                if (main.Sea.Hull <= 0 && !p.Downed) { main.ShipTaken(); return; }
            }
            return; // nobody makes way while they're fighting
        }
        if (voyage.InPort)
        {
            if (Agent is null && _made && (Settled || (_settling += delta) > 25)) Welcome();
            return;
        }
        // The work never stops: more comes every half-minute or so, and a watch is kept by standing it.
        if (!_helm && (_nextJob -= delta) <= 0)
        {
            _nextJob = 30 + main.LootRng.NextDouble() * 30;
            if (_jobs.Count < 5) Post();
        }
        foreach (var watch in _jobs.Where(j => j.Watch).ToList())
            if (new Vector2(p.GlobalPosition.X - watch.Marker.GlobalPosition.X, p.GlobalPosition.Z - watch.Marker.GlobalPosition.Z).Length() < 2.2f && Math.Abs(p.GlobalPosition.Y - DeckY) < 2.5f
                && (watch.Stand -= delta) <= 0)
                Complete(watch);
        // Work left undone slows her: slack lines, a foul bottom, water in the well.
        var behind = _jobs.Count(j => _clock - j.Posted > 45);
        _pace = (_helm ? 1 : behind >= 3 ? 0.4 : behind >= 2 ? 0.7 : 1) * ((_surge -= delta) > 0 ? 4 : 1) * main.EnginePace(delta);
        if (!_helm && behind >= 2 && (_nag -= delta) <= 0)
        {
            _nag = 40;
            main.HudNode.Toast(main.Sea.Outlaw ? "The quartermaster: \"She's dragging like a barge! Work, or walk the plank!\"" : "The bosun: \"Slack lines and water in the well, and she's losing way! Get to it!\"", 5);
        }
        if (_helm) ChartIslands();
        if (_arrived) voyage.Along = 1;
        if ((_saved += delta) > 30) { _saved = 0; main.Save(); }
        if (voyage.AttackDue(voyage.Along)) { LeaveHelm(); Attack(); }
        else if (voyage.Along >= 1)
        {
            LeaveHelm();
            if (voyage.Homeward) main.HomePort();
            else if (voyage.Port == Brasswake.Port) main.ReachIsle();
            else if (voyage.Raid) { } // she got away: nothing to do but wait for the ship to turn
            else
            {
                main.Sea.Arrive();
                MakePort();
                main.HudNode.Toast(_pier is not null
                    ? $"Alongside at {voyage.PortName}. Its harbour master comes aboard{(main.Sea.Capacity > 0 ? " to trade" : "")}; the gangway's down (E by the glowing ring) if you want to go ashore. She sails when you tell the harbour master so."
                    : _port is null ? $"At anchor off {voyage.PortName}, as near as the water runs. Its harbour master rows out{(main.Sea.Capacity > 0 ? " to trade" : "")}; talk to them when you're ready to sail home."
                    : $"Land ho: {voyage.PortName}. {(main.Sea.Capacity > 0 ? "Its harbour master comes aboard to trade." : "Its harbour master comes aboard; talk to them when you're ready to sail home.")}", 9);
                main.Save();
            }
        }
        if (voyage.Raid && !voyage.Homeward && voyage.Along >= 1)
        {
            voyage.Homeward = true; // the prize slipped away in the night
            ResetLeg();
        }
    }

    /// <summary>A new leg from where she lies: out of port for home, or turned about at sea.</summary>
    void ResetLeg()
    {
        voyage.Along = 0;
        voyage.Sprung = 0;
        _homeward = voyage.Homeward;
        if (IsInsideTree()) ShapeCourse(fresh: true);
    }

    /// <summary>This boarding is a named captain's, come in person.</summary>
    public bool ReachedFlag { get; private set; }
    /// <summary>The named captain was brought down, and didn't get away.</summary>
    public bool FlagSlain { get; set; }
    bool _vaulting;

    /// <summary>Lu Wukong on a pirate's deck, badly hurt: he goes back over the rail to his own ship, and you've a few seconds to finish him.</summary>
    void WatchLu()
    {
        if (_vaulting || _raider is null || _boarders.FirstOrDefault(e => e.Kind.Id == "lu_wukong") is not { } lu || lu.Stats.Health > lu.Stats.MaxHealth * Legend.WukongFleeAt) return;
        _vaulting = true;
        lu.Carried = true;
        main.HudNode.Toast($"{Legend.WukongOf(main.Economy.WukongChanges).Retreat} Bring him down now, or he's away!", 7);
        var away = lu.CreateTween();
        away.TweenProperty(lu, "global_position", _raider.GlobalPosition + Vector3.Up * 6, Legend.WukongFlightSeconds);
        away.TweenCallback(Callable.From(() =>
        {
            _boarders.Remove(lu);
            lu.QueueFree();
        }));
    }

    /// <summary>A sail on the horizon, then she's alongside and they're over the rail. The ship heaves to and waits for her.</summary>
    void Attack()
    {
        voyage.Sprung++;
        var side = main.LootRng.Chance(0.5) ? 1 : -1;
        // She comes up over the real sea from wherever there's water for her: off either quarter from far off, or (close in under the land) from nearer to.
        var from = new Vector3(side * 160, 0, -120);
        foreach (var (s, x, z) in new[] { (side, 160f, -120f), (-side, 160f, -120f), (side, 90f, -70f), (-side, 90f, -70f), (side, 70f, 110f), (-side, 70f, 110f) })
        {
            if (!main.SeaRoom(GlobalTransform * new Vector3(s * (12.5f + x), 0, z))) continue;
            (side, from) = (s, new Vector3(s * x, 0, z));
            break;
        }
        var to = new Vector3(side * 12.5f, -Draught, 0);
        _raider = Ship("ph:ship_large.glb", to + from, Mathf.Pi / 2, solid: true); // over her rail and onto her deck, if you like
        _closing = true;
        var tween = _raider.CreateTween();
        tween.TweenProperty(_raider, "position", to, 12).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenCallback(Callable.From(() => Board(side)));
        var named = voyage.Raid && !voyage.Homeward ? null : Seas.Flag(voyage.Flag);
        ReachedFlag = named is not null;
        var crew = PirateCrew.Get(voyage.Crew);
        var foe = named?.Hail ?? (voyage.Raid
            ? (voyage.Homeward ? (crew is null ? "A company patrol! Marines over the rail" : $"Pirates! Friends of {crew.Name} have come looking for you") : $"There she is: {voyage.PortName}. Grapples! Her crew's coming to meet you")
            : crew is null ? "Pirates! A ship out of the Teeth is closing" : $"Pirates! {char.ToUpperInvariant(crew.Ship[0])}{crew.Ship[1..]} is closing, {crew.Name} under {crew.Captain}");
        main.HudNode.Toast($"{foe}. All hands!", 7);
    }

    /// <summary>
    /// Over the rail and onto her deck: the crew of the prize she's run down (a cruise's own story), or a crew that's
    /// run her down in their own ship (<paramref name="rover"/>), their captain at their head.
    /// </summary>
    void Board(int side, SeaRover? rover = null)
    {
        _closing = false;
        var flagged = rover is null ? voyage.Flag : rover.FlagId;
        var roaming = rover is { FlagId: null }; // a crew off the open sea, and not a named captain's
        var marines = rover is null && voyage.Marines;
        var kind = roaming ? rover!.HandKind : marines ? "marine" : flagged == "wukong" ? "monkey_hand" : "pirate";
        var crew = PirateCrew.Get(rover is null ? voyage.Crew : rover.PirateCrewId);
        var danger = roaming ? rover!.Danger : WorldGen.Danger(voyage.Leagues * 900, 0) * (1 + 0.05 * main.PlayerNode.Hero.Level);
        var count = rover?.Boarders ?? voyage.Pirates;
        for (var i = 0; i < count; i++)
        {
            var leader = i == 0 && (roaming || !marines && kind == "pirate" && (crew is not null || count >= 5));
            var spot = OnDeck(side * 2.6f, -8 + i * 16f / Math.Max(1, count - 1), 0.8f);
            var named = i == 0 && ReachedFlag ? Seas.Flag(flagged) : null;
            var lu = named?.Id == "wukong";
            var e = Enemy.Create(Bestiary.Get(named?.Kind ?? (leader ? rover?.CaptainKind ?? "pirate_captain" : kind)), spot, danger * (lu ? Legend.WukongStrength(main.Economy.WukongDeaths) : 1), look: named?.Id == "soren" ? Legends.Look(main.Economy) : lu ? Legends.LuLook(main.Economy) : null);
            if (leader && named is null) e.Stats.Name = rover?.Captain ?? crew?.Captain ?? "Black Ysolde's bosun";
            if (named?.Id == "soren") Legends.Dress(e, main.Economy);
            if (lu) e.Scale = Vector3.One * Legend.WukongOf(main.Economy.WukongChanges).Size;
            e.Roam = 6;
            main.AddEnemy(e);
            e.Provoke(main.PlayerNode);
            _boarders.Add(e);
        }
        // Whoever's paid a drifter to guard this ship, or to board it.
        if (!main.DrifterGuards(HireKind.GuardShip, OnDeck(-side * 2f, 0, 0.8f), exact: true)) main.DrifterBoards(OnDeck(side * 2.6f, 0, 0.8f));
    }

    /// <summary>Beaten off: she's let go to sail away over the real sea, on her own.</summary>
    void SailAway(Node3D ship)
    {
        var off = GlobalTransform.Basis * new Vector3(Math.Sign(ship.Position.X) * 200, 0, 160);
        ship.Reparent(GetParent());
        var t = ship.CreateTween();
        t.TweenProperty(ship, "global_position", ship.GlobalPosition + off, 16);
        t.TweenCallback(Callable.From(ship.QueueFree));
    }

    /// <summary>
    /// The port. Where it has a pier of its own on the real shore that the water runs up to (Druitt, Greywater, a
    /// colony's landing) she ties up there, with a gangway down. Where it's a real place the water doesn't reach she
    /// lies at anchor as near as she can come. Anywhere else it's the port's own quay she lies against, its houses and
    /// stalls on it, level with her deck. Every way, its harbour master comes aboard.
    /// </summary>
    void MakePort()
    {
        if (_made || Seas.Get(voyage.Port) is null) return;
        (_made, _speed, _settling) = (true, 0, 0);
        var pier = main.PortPier(voyage.Port);
        if (pier is { } real && SeaPosition.DistanceTo(new Vector2(real.Berth.X, real.Berth.Z)) < 90)
        {
            _pier = real;
            var glow = new StandardMaterial3D { AlbedoColor = new Color("#8ad8c0"), EmissionEnabled = true, Emission = new Color("#7affd2"), EmissionEnergyMultiplier = 0.7f };
            _gangway = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.55f, OuterRadius = 0.8f }, Position = new Vector3(2.4f, Deck + 0.15f, -5.5f), MaterialOverride = glow };
            _gangway.AddChild(new Label3D { Text = "Gangway", Position = Vector3.Up * 2.2f, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 48, OutlineSize = 10, PixelSize = 0.012f, Modulate = new Color("#aaffe0") });
            AddChild(_gangway);
        }
        else if (pier is null)
        {
            var port = Seas.Get(voyage.Port)!;
            _port = new Node3D { Position = new Vector3(14, 0, 0) };
            AddChild(_port);
            var stone = new StandardMaterial3D { AlbedoColor = new Color("#8a8478"), Roughness = 0.95f };
            // The quay's stone, level with her deck: a jump across from her rail and you're ashore, and back again.
            var top = Deck;
            var quay = new StaticBody3D { Position = new Vector3(4, top - 4.5f, 0) };
            quay.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(16, 9, 70) }, MaterialOverride = stone });
            quay.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(16, 9, 70) } });
            _port.AddChild(quay);
            for (var i = 0; i < 6; i++)
                Buildings.Place(_port, i % 3 == 2 ? "smithy" : "house", new Vector3(8 + i % 2 * 9, top, -24 + i * 9), -Mathf.Pi / 2, port.Id.GetHashCode() + i, door: false);
            _port.AddChild(new Label3D { Text = port.Name, Position = new Vector3(0, top + 7.5f, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 72, OutlineSize = 12, PixelSize = 0.02f, Modulate = new Color("#ffd27a") });
        }
        if (Settled) Welcome();
    }

    bool _made;
    double _settling;
    /// <summary>Lying still where she'll stay: at once against a quay or at anchor, and at a real pier once she's been warped in alongside.</summary>
    bool Settled => _pier is not { } pier
        || new Vector2(GlobalPosition.X - pier.Berth.X, GlobalPosition.Z - pier.Berth.Z).Length() < 0.4f && Mathf.Abs(Mathf.Wrap(Rotation.Y - pier.Yaw, -Mathf.Pi, Mathf.Pi)) < 0.03f;

    /// <summary>She's lying where she'll stay: the port's harbour master comes aboard, and at a quay of the port's own its shipwright is at work on it.</summary>
    void Welcome()
    {
        if (Agent is not null || Seas.Get(voyage.Port) is not { } port) return;
        if (_port is not null)
        {
            var yard = OnDeck(13, -6);
            _wright = main.DockWright(port.Id, port.Name, port.Id, yard, null, yard.Y); // on the quay: builds for the fleet, and mends
        }
        var post = OnDeck(2, 4);
        Agent = main.MeetAt(new Npc($"{port.Id}/harbour", $"the harbour master of {port.Name}", Sex.Other, 50, $"harbour master of {port.Name}", port.Id, port.Name,
            $"Keeps the quays of {port.Name} and takes the dues of every ship that ties up.", ["the sea"], "brisk", "Dues paid? Then welcome.",
            post.X, post.Z), "guard", post.Y);
    }

    public void LeavePort()
    {
        if (Agent is not null) main.Dismiss(Agent);
        if (_wright is not null) main.DismissWright(_wright);
        _wright = null;
        Agent = null;
        _gangway?.QueueFree();
        (_gangway, _pier, _made) = (null, null, false);
        var port = _port;
        _port = null;
        if (port is not null)
        {
            port.Reparent(GetParent()); // it stays where it is as she draws away
            GetTree().CreateTimer(40).Timeout += () => { if (IsInstanceValid(port)) port.QueueFree(); };
        }
        if (!HeroAboard) ComeAboard(); // she doesn't sail without them
        ResetLeg();
    }

    /// <summary>The ship's lost: the boarders go back with their prize.</summary>
    public void ClearDeck()
    {
        foreach (var e in _boarders.Where(IsInstanceValid)) e.QueueFree();
        _boarders.Clear();
    }

    public string? Line()
    {
        var s = main.Sea;
        var where = voyage.Raid ? $"hunting {voyage.PortName}" : voyage.Homeward ? "homeward bound" : voyage.InPort ? $"in port at {voyage.PortName}" : $"bound for {voyage.PortName}";
        var hull = s.Hull < 100 ? $", hull {s.Hull:0}%" : "";
        if (_helm) return $"At the helm of {(s.Outlaw ? s.Sworn.Ship : s.Ship)}: {Helm.Steer(Heading, Bearing)}. {(voyage.Homeward ? "Home" : voyage.PortName)} {Along:P0} of the way, sail {_sail:P0}, hull {s.Hull:0}%";
        if (_raider is not null) return $"At sea aboard {(s.Outlaw ? s.Sworn.Ship : s.Ship)}: boarders on deck! {_boarders.Count} left{hull}";
        var left = (int)Math.Ceiling(Left() / (Cruise * Math.Max(0.4, _pace)) / 60);
        var next = _jobs.OrderBy(j => j.Posted).FirstOrDefault();
        var work = next is null || voyage.InPort ? "" : $". On deck: {next.Verb}{(next.Watch ? $" (stand there {Math.Ceiling(next.Stand)}s)" : "")}{(_jobs.Count > 1 ? $", and {_jobs.Count - 1} more waiting" : "")}";
        var slow = _jobs.Count(j => _clock - j.Posted > 45) >= 2 ? ", losing way" : "";
        return $"At sea aboard {(s.Outlaw ? s.Sworn.Ship : s.Ship)}, {where}{(voyage.InPort ? "" : $" ({Along:P0}, about {left} min to go{slow})")}{hull}{work}";
    }

    public override void _ExitTree()
    {
        foreach (var e in _boarders.Where(IsInstanceValid)) e.QueueFree();
        if (Rover is { } r && r.Now == RoverShip.Doing.Grappled) r.Now = RoverShip.Doing.Leaving; // whoever had hold of her lets go, and makes off
        _rover = null;
        if (Agent is not null) main.Dismiss(Agent);
        if (_wright is not null) main.DismissWright(_wright);
        _wright = null;
    }
}
