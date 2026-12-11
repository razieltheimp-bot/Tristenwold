using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>What the rest of the sea needs to know about the hero's ship: how fast she's going, what's under foot on her, and whether she's grappled.</summary>
public partial class OwnVessel
{
    /// <summary>Her way through the water, forward (or back, a little).</summary>
    public float Way => _speed;
    public MeshInstance3D? SailMesh => _sail;

    /// <summary>Another ship's grapples in her: she can't be sailed off till they're cut, or her crew beaten.</summary>
    public bool Grappled { get; set; }

    /// <summary>
    /// The height of her planks under someone standing on her (her main deck, or her quarterdeck at the stern), or null
    /// if they're not over her or are down in the water beside her.
    /// </summary>
    public float? DeckUnder(Vector3 at)
    {
        if (!IsInsideTree()) return null;
        var l = ToLocal(at);
        if (Mathf.Abs(l.X) > 2.05f || l.Z < -8.6f || l.Z > 6.1f || l.Y < DeckTop - 1.1f || l.Y > QuarterTop + 6) return null;
        return (GlobalTransform * new Vector3(l.X, l.Z > 3.25f ? QuarterTop : DeckTop, l.Z)).Y;
    }
}

/// <summary>The skyboat brought down where she is, all way off her.</summary>
public partial class Skyboat
{
    public void SetDown()
    {
        (_speed, _climb) = (0, 0);
        GlobalPosition = GlobalPosition with { Y = Floor(GlobalPosition) };
    }
}

/// <summary>
/// A great ship of pirates, sea-bandits or barbarians on the open water: the hero's own ship's lines made half as big
/// again, with a foremast and a mizzen besides her mainmast, her sails dyed for whoever sails her, and her crew about
/// her deck. She roams the deep water, comes about for the hero's ship when her lookout sees it, and lays herself
/// alongside to send her crew over the rail. Beaten, she's left drifting, and goes down.
/// </summary>
public partial class RoverShip(Main host, SeaRover rover) : OwnVessel(host)
{
    readonly Main _main = host;
    public SeaRover Rover { get; } = rover;

    public enum Doing { Roaming, Chasing, Grappled, Held, Drifting, Leaving, Hunting, Fighting }
    public Doing Now { get; set; } = Doing.Roaming;
    /// <summary>Half as big again as the hero's ship.</summary>
    public const float Size = 1.45f;
    /// <summary>Which side of the hero's ship she lays herself (+1 starboard, -1 port).</summary>
    public int Side { get; set; } = 1;
    /// <summary>Her crew are out as fighters (not just figures about her deck), and they've been beaten.</summary>
    public bool CrewOut { get; set; }
    public bool Beaten => Now == Doing.Drifting;
    public Vector3 Goal { get; set; }
    /// <summary>A patrol's quarry: the lawless crew's ship she's going for (<see cref="Doing.Hunting"/>), or has laid aboard (<see cref="Doing.Fighting"/>).</summary>
    public RoverShip? Mark { get; set; }
    /// <summary>About her own business, to be come upon: not in a fight, beaten, held or making off.</summary>
    public bool Free => Now is Doing.Roaming or Doing.Chasing;
    float _pace;
    double _drift, _stuck;
    readonly List<Node3D> _figures = [];

    /// <summary>A sky pirates' airship: she flies, over land and sea alike (see <see cref="SeaRover.Aloft"/>).</summary>
    public bool Aloft => Rover.Aloft;
    /// <summary>Where her gas-bag is, over her keel (before the scale): what a gun aimed at her hits (see <see cref="HullMark"/>).</summary>
    public const float BagHeight = 17.5f;
    /// <summary>An airship's gas-bag as a fighter that rides with her, so a shot has something to hit. Dead, she's coming down.</summary>
    public Enemy? HullMark { get; set; }
    /// <summary>Her guns' next shot, in seconds (at a skyboat: see Main).</summary>
    public double Reload { get; set; } = 2;

    /// <summary>Where she flies: her height eased toward the one wanted, never lower than clear of the country under her.</summary>
    float Height(float want, float d) => Mathf.MoveToward(GlobalPosition.Y, Mathf.Max(want, Floor(GlobalPosition) + 14), SeaRover.AloftClimb * d);

    /// <summary>Where her crew stand about her deck (before the scale), clear of her mast, cargo and stairs; the captain on the quarterdeck.</summary>
    public static readonly Vector3[] Stations =
    [
        new(0.9f, QuarterTop + 0.15f, 5.0f), new(0.0f, DeckTop + 0.15f, -6.8f), new(-1.1f, DeckTop + 0.15f, -5.6f), new(0.4f, DeckTop + 0.15f, -5.4f),
        new(-1.0f, DeckTop + 0.15f, -3.9f), new(0.2f, DeckTop + 0.15f, -4.1f), new(-0.6f, DeckTop + 0.15f, -2.6f), new(0.9f, DeckTop + 0.15f, -2.6f),
        new(1.2f, DeckTop + 0.15f, -1.2f), new(-0.9f, DeckTop + 0.15f, -0.6f), new(0.9f, DeckTop + 0.15f, 0.4f), new(0.0f, DeckTop + 0.15f, 1.6f),
        new(1.2f, DeckTop + 0.15f, 1.9f),
    ];

    public Vector3 Station(int i) => GlobalTransform * Stations[i % Stations.Length];

    public override void _Ready()
    {
        base._Ready();
        Scale = Vector3.One * Size;
        var (sail, trim) = Rover.Kind switch
        {
            RoverKind.Pirates => ("#1e1b1b", "#d8d0c0"),
            RoverKind.Bandits => ("#6a2a22", "#c8a060"),
            RoverKind.Marines => ("#e6e0d0", "#24467e"), // the company's white canvas, and its blue
            _ => ("#b8b0a0", "#a8302a"),
        };
        static StandardMaterial3D Mat(string hex) => new() { AlbedoColor = new Color(hex), Roughness = 0.95f };
        if (SailMesh is { } mainsail) mainsail.MaterialOverride = Mat(sail);
        var spar = Mat("#4a3420");
        // A foremast and a mizzen, each with its yard and its sail; and a stripe across the mainsail for her colours.
        foreach (var (z, h, w) in new[] { (-5.4f, 9f, 5f), (5.3f, 7f, 3.6f) })
        {
            var foot = z > 3 ? QuarterTop : DeckTop;
            AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.16f, Height = h }, MaterialOverride = spar, Position = new Vector3(0, foot + h / 2, z) });
            AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = w + 0.6f }, MaterialOverride = spar, Position = new Vector3(0, foot + h - 0.6f, z + 0.1f), Rotation = new Vector3(0, 0, Mathf.Pi / 2) });
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w, h * 0.5f, 0.06f) }, MaterialOverride = Mat(sail), Position = new Vector3(0, foot + h * 0.68f, z + 0.2f) });
        }
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(6.02f, 0.7f, 0.1f) }, MaterialOverride = Mat(trim), Position = new Vector3(0, 7.6f, -0.3f) });
        if (Aloft)
        {
            // What keeps her up: a long gas-bag over her mastheads, patched and tarred, with fins at its tail, and lines down to her rails.
            var bag = Mat("#3a3230");
            AddChild(new MeshInstance3D { Name = "GasBag", Mesh = new SphereMesh { Radius = 3, Height = 6 }, MaterialOverride = bag, Position = new Vector3(0, BagHeight, -0.6f), Scale = new Vector3(1.25f, 1.05f, 3.3f) });
            foreach (var z in new[] { -6.5f, -2.2f, 2.2f, 6.2f })
                AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 3.0f, OuterRadius = 3.12f }, MaterialOverride = Mat(trim), Position = new Vector3(0, BagHeight, z - 0.6f),
                    Rotation = new Vector3(Mathf.Pi / 2, 0, 0), Scale = new Vector3(1.25f * Mathf.Sqrt(1 - z * z / 100f), 1, 1.05f * Mathf.Sqrt(1 - z * z / 100f)) });
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.12f, 4.6f, 3.2f) }, MaterialOverride = Mat(trim), Position = new Vector3(0, BagHeight, 8.6f) });
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(5.4f, 0.12f, 3.0f) }, MaterialOverride = Mat(trim), Position = new Vector3(0, BagHeight, 8.6f) });
            foreach (var (x, z) in new[] { (2f, -6f), (-2f, -6f), (2f, 0f), (-2f, 0f), (2f, 5f), (-2f, 5f) })
            {
                var (foot, head) = (new Vector3(x, DeckTop + 1, z), new Vector3(x * 1.3f, BagHeight - 2.6f, z * 0.9f - 0.6f));
                var line = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.035f, Height = foot.DistanceTo(head) }, MaterialOverride = spar, Position = (foot + head) / 2 };
                AddChild(line);
                line.LookAtFromPosition(line.Position, head + Vector3.Forward * 0.001f, Vector3.Right);
                line.RotateObjectLocal(Vector3.Right, Mathf.Pi / 2);
            }
        }
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.9f, 0.03f) }, MaterialOverride = Mat(Rover.Kind == RoverKind.Pirates ? "#111111" : trim), Position = new Vector3(0.85f, 13.2f, -0.5f) }); // her flag
        // Her crew about her deck, and her captain on the quarterdeck, till they come over the rail.
        for (var i = 0; i < Math.Min(Rover.Hands, 7); i++)
            if (Body.For(i == 0 ? Rover.CaptainKind : Rover.HandKind) is { } body)
            {
                AddChild(body);
                body.Position = Stations[i];
                body.Rotation = new Vector3(0, i * 1.9f, 0);
                _figures.Add(body);
            }
    }

    /// <summary>Her crew have come out to fight: the figures that stood for them go.</summary>
    public void HideFigures()
    {
        foreach (var f in _figures.Where(IsInstanceValid)) f.QueueFree();
        _figures.Clear();
    }

    /// <summary>Taken as a prize (kept or sold): her prize crew sail her off, and she's nobody's to take again.</summary>
    public bool Claimed { get; set; }
    /// <summary>What's in her hold and how her hull is, once the hero's been over her (null till then), and whether her armoury's been stripped.</summary>
    public Dictionary<Good, int>? PrizeHold { get; set; }
    public double PrizeHull { get; set; }
    public int PrizeCoin { get; set; }

    /// <summary>Beaten: she's left to drift, and in a while she goes down.</summary>
    public void Drift()
    {
        Now = Doing.Drifting;
        _drift = 0;
        HideFigures();
    }

    public override void _PhysicsProcess(double delta)
    {
        base._PhysicsProcess(delta);
        var d = (float)delta;
        var bob = (float)WorldGen.WaterLevel + Mathf.Sin((float)Time.GetTicksMsec() / 1100f + Rover.Hands) * 0.15f;
        switch (Now)
        {
            case Doing.Roaming:
                Sail(Goal, 7, d);
                if (Flat(Goal) < 30 || _stuck > 4) { Goal = _main.RoverGoal(this); _stuck = 0; }
                GlobalPosition = GlobalPosition with { Y = Aloft ? Height(Floor(GlobalPosition) + SeaRover.AloftCruise, d) : bob };
                break;
            case Doing.Chasing:
                Sail(_main.Quarry(this), Aloft ? SeaRover.AloftChase : 11.5f, d);
                GlobalPosition = GlobalPosition with { Y = Aloft ? Height(_main.QuarryHeight(this), d) : bob };
                break;
            case Doing.Hunting:
                // A patrol after a lawless crew's ship: she runs her down and lays her aboard (and Main settles it: see SeaFights).
                if (Mark is not { } mark || !IsInstanceValid(mark) || !mark.Free) { (Mark, Now) = (null, Doing.Roaming); break; }
                Sail(mark.GlobalPosition, 12.5f, d);
                GlobalPosition = GlobalPosition with { Y = bob };
                if (Flat(mark.GlobalPosition) < SeaRover.PatrolBoards) _main.ShipsEngage(this, mark);
                break;
            case Doing.Fighting:
                _pace = 0; // locked together, yardarm to yardarm
                break;
            case Doing.Leaving:
                Sail(GlobalPosition + (GlobalPosition - _main.PlayerNode.GlobalPosition) with { Y = 0 }, 12, d);
                GlobalPosition = GlobalPosition with { Y = Aloft ? Height(Floor(GlobalPosition) + SeaRover.AloftCruise + 30, d) : bob };
                break;
            case Doing.Held:
                _pace = 0;
                break;
            case Doing.Grappled:
                _pace = 0; // Main keeps her alongside
                break;
            case Doing.Drifting:
                _drift += delta;
                // An airship beaten comes down first, gas spilling out of her, and lies where she lands.
                if (Aloft && GlobalPosition.Y > Floor(GlobalPosition) + 0.1f && _drift <= Sinks) GlobalPosition = GlobalPosition with { Y = Mathf.MoveToward(GlobalPosition.Y, Floor(GlobalPosition), 4 * d) };
                GlobalPosition += -GlobalTransform.Basis.Z.Normalized() * 0.5f * d;
                Rotation = Rotation with { Z = Mathf.MoveToward(Rotation.Z, 0.14f, d * 0.01f) }; // she takes on a list
                if (_drift > Sinks) GlobalPosition += Vector3.Down * 0.45f * d; // and goes down
                if (_drift > Sinks + 40) QueueFree();
                break;
        }
    }

    /// <summary>How long a beaten ship drifts before she starts to go down.</summary>
    public const double Sinks = 150;
    public double Drifted => _drift;

    float Flat(Vector3 to) => new Vector2(to.X - GlobalPosition.X, to.Z - GlobalPosition.Z).Length();

    /// <summary>Under sail for a point: she comes round to it, slowly, and keeps off the shoals, coming about from any shallows ahead of her.</summary>
    void Sail(Vector3 to, float most, float d)
    {
        var forward = -GlobalTransform.Basis.Z with { Y = 0 };
        forward = forward.Normalized();
        var want = Mathf.Atan2(-(to.X - GlobalPosition.X), -(to.Z - GlobalPosition.Z));
        bool Deep(float yaw, float reach)
        {
            if (Aloft) return true; // nothing's in her way up there
            var p = GlobalPosition + new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw)) * reach;
            return _main.World.Height(p.X, p.Z) < WorldGen.WaterLevel - 2.5 && !City.OnPier(p) && !Brasswake.Blocks(p.X, p.Z);
        }
        var yaw = Rotation.Y;
        if (!Deep(yaw, 18))
        {
            // Shoal water ahead: come about to whichever side is deeper, and lose way doing it.
            want = Deep(yaw + 0.9f, 18) ? yaw + 0.9f : Deep(yaw - 0.9f, 18) ? yaw - 0.9f : yaw + Mathf.Pi;
            most = 2;
            _stuck += d;
        }
        var turn = Mathf.Wrap(want - yaw, -Mathf.Pi, Mathf.Pi);
        Rotation = Rotation with { Y = yaw + Mathf.Clamp(turn, -0.6f * d, 0.6f * d) };
        _pace = Mathf.MoveToward(_pace, Mathf.Abs(turn) > 1.2f ? most * 0.5f : most, 3 * d);
        if (Deep(Rotation.Y, 10)) GlobalPosition += forward * _pace * d;
    }
}
