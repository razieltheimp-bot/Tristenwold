using Godot;

namespace Tristinwold.Game;

/// <summary>One thing on the chart of the dark: where it is, what colour it's drawn, and whether the hero's set foot on it.</summary>
public readonly record struct ChartMark(string Name, Vector3 At, Color Colour, bool Found, bool Yours);

/// <summary>
/// Below decks in a ship with a closed hull: one sealed for the dark, or made over for the deep. Down her hatch there's
/// a long hall, with rooms opening off both sides of it (four in a ship for the dark, two in one for the deep) and her
/// bridge at its forward end. On the bridge are her wheel, a screen that shows what her brass eye sees outside, and a
/// chart. The wheel is the only one she has: taking it is how she's driven, from in here.
/// </summary>
public partial class ShipInside(string ship, int rooms, bool deep, bool live) : Node3D
{
    public const float HallWide = 3, High = 3, RoomWide = 5.5f, RoomDeep = 5.5f, BridgeWide = 9, BridgeDeep = 6.5f, Ladder = 3;
    const float T = 0.3f; // a bulkhead's thickness

    int Pairs => Math.Max(1, rooms / 2);
    float HallLong => Pairs * (RoomDeep + T) + T + Ladder;
    float Fore => -HallLong / 2;
    float Aft => HallLong / 2;
    float WheelZ => Fore - BridgeDeep + 2.3f;

    /// <summary>Her wheel, and where the hero stands up from it.</summary>
    public Vector3 WheelAt => ToGlobal(new Vector3(0, 1.1f, WheelZ + 0.25f));
    public Vector3 BesideWheel => ToGlobal(new Vector3(0, 0.3f, WheelZ + 1.3f));
    /// <summary>The ladder up to her hatch at the hall's after end, and where someone come down it stands.</summary>
    public Vector3 LadderAt => ToGlobal(new Vector3(0, 1.2f, Aft - 0.35f));
    public Vector3 FootOfLadder => ToGlobal(new Vector3(0, 0.3f, Aft - 1.5f));
    /// <summary>Each room's name and the middle of its floor.</summary>
    public IReadOnlyList<(string Name, Vector3 At)> Rooms => [.. _rooms.Select(r => (r.Name, ToGlobal(r.At)))];
    readonly List<(string Name, Vector3 At)> _rooms = [];
    /// <summary>The doorway of each room, in the hall's wall.</summary>
    public IReadOnlyList<Vector3> Doors => [.. _doors.Select(ToGlobal)];
    readonly List<Vector3> _doors = [];
    public int RoomCount => _rooms.Count;
    public float Length => HallLong + BridgeDeep;

    /// <summary>Somewhere inside her: the hall, a room or the bridge.</summary>
    public bool Holds(Vector3 at)
    {
        var l = ToLocal(at);
        return Mathf.Abs(l.X) < HallWide / 2 + T + RoomWide + 0.2f && l.Z > Fore - BridgeDeep - 0.2f && l.Z < Aft + 0.2f && l.Y > -1 && l.Y < High + 0.5f;
    }

    /// <summary>Where the hero's company stand about in here: down the hall and on the bridge.</summary>
    public Vector3 CrewSpot(int i)
    {
        Vector3[] spots =
        [
            new(-0.8f, 0.3f, Fore + 1.5f), new(0.8f, 0.3f, Fore + 3.2f), new(-2.6f, 0.3f, Fore - 1.6f), new(2.6f, 0.3f, Fore - 1.6f),
            new(-0.8f, 0.3f, Aft - 3.4f), new(0.8f, 0.3f, Fore + 5), new(-3, 0.3f, Fore - 3.4f), new(3, 0.3f, Fore - 3.4f),
        ];
        return ToGlobal(spots[i % spots.Length]);
    }

    /// <summary>What her brass eye looks out from, when there's an outside to show.</summary>
    public Func<Transform3D>? Eye { get; set; }
    /// <summary>What the outside screen says, where she can't show a picture (lying in home waters, or in a pool under the sea).</summary>
    public Func<string>? Outside { get; set; }
    /// <summary>The chart of the dark: where she is, the way she's heading, and what's out there.</summary>
    public Func<(Vector3 Ship, float Yaw, List<ChartMark> Marks)>? Chart { get; set; }
    /// <summary>What the chart screen says in a ship for the deep, who has no chart of the dark.</summary>
    public Func<string>? ChartWords { get; set; }
    /// <summary>Her glass: hull, fire and hands, in a few lines.</summary>
    public Func<string>? Glass { get; set; }

    SubViewport? _eyeView, _chartView;
    Camera3D? _eye;
    StarChart? _chart;
    Label3D? _outsideWords, _chartWords, _glass;
    StaticBody3D _solid = null!;
    double _tick;

    /// <summary>Whether the outside screen is a live picture, the chart is drawn, and both are being kept up.</summary>
    public bool ScreensLive => _eyeView is { RenderTargetUpdateMode: SubViewport.UpdateMode.Always };
    public bool HasLiveEye => _eye is not null;
    public bool HasChart => _chart is not null;
    public int ChartMarks => _chart?.Data.Marks.Count ?? 0;

    /// <summary>Seen, and her screens kept up: only while somebody's in here to look at them.</summary>
    public bool Shown
    {
        get => Visible;
        set
        {
            if (Visible == value && _set) return;
            _set = true;
            Visible = value;
            var mode = value ? SubViewport.UpdateMode.Always : SubViewport.UpdateMode.Disabled;
            if (_eyeView is not null) _eyeView.RenderTargetUpdateMode = mode;
            if (_chartView is not null) _chartView.RenderTargetUpdateMode = mode;
            _tick = 0;
        }
    }
    bool _set;

    static StandardMaterial3D Mat(string hex, float rough = 0.7f, float metal = 0) => new() { AlbedoColor = new Color(hex), Roughness = rough, Metallic = metal };
    static StandardMaterial3D Lit(string hex, float energy = 1.6f) => new() { AlbedoColor = new Color(hex), EmissionEnabled = true, Emission = new Color(hex), EmissionEnergyMultiplier = energy };

    MeshInstance3D Box(Vector3 at, Vector3 size, Material m, Vector3 rot = default)
    {
        var b = new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = at, Rotation = rot };
        AddChild(b);
        return b;
    }

    void Solid(Vector3 at, Vector3 size, Material m)
    {
        Box(at, size, m);
        _solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size }, Position = at });
    }

    void Cyl(Vector3 at, float r, float h, Material m, Vector3 rot = default, float top = -1) =>
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = top < 0 ? r : top, BottomRadius = r, Height = h, RadialSegments = 14 }, MaterialOverride = m, Position = at, Rotation = rot });

    void Lamp(Vector3 at, float energy, float reach, string colour)
    {
        Box(at + Vector3.Up * 0.12f, new Vector3(0.34f, 0.1f, 0.34f), Lit(colour, 2.2f));
        AddChild(new OmniLight3D { Position = at, LightColor = new Color(colour), LightEnergy = energy, OmniRange = reach, OmniAttenuation = 1.1f });
    }

    Label3D Words(Vector3 at, string text, float yaw, int size = 40, string colour = "#ffd27a", float pixel = 0.0045f)
    {
        var l = new Label3D { Text = text, Position = at, Rotation = new Vector3(0, yaw, 0), FontSize = size, OutlineSize = 6, PixelSize = pixel, Modulate = new Color(colour), Shaded = false };
        AddChild(l);
        return l;
    }

    public override void _Ready()
    {
        AddChild(_solid = new StaticBody3D());
        // A ship for the dark is plated in grey iron and brass, lit warm; one for the deep is green-painted iron, lit like a ship's lamp, with her pipes showing.
        // Plate inside as out: bright steel on a ship for the dark, sea-green iron on one for the deep.
        var wall = deep ? Mat("#50666a", 0.42f, 0.6f) : Mat("#8a94a0", 0.36f, 0.65f);
        var floor = deep ? Mat("#2e3a3c", 0.6f, 0.5f) : Mat("#4a515a", 0.55f, 0.55f);
        var roof = deep ? Mat("#42555a", 0.48f, 0.55f) : Mat("#6e7782", 0.42f, 0.6f);
        var rib = deep ? Mat("#28363a", 0.42f, 0.7f) : Mat("#4e5660", 0.38f, 0.7f);
        var brass = Mat("#c49a3a", 0.35f, 0.8f);
        var iron = Mat("#2e2e32", 0.5f, 0.5f);
        var wood = Mat("#6a4a2c");
        var lamp = deep ? "#f0e6a8" : "#ffd9a0";
        var half = HallWide / 2;
        var outer = half + T + RoomWide; // the inside face of a room's far wall
        var (fore, aft) = (Fore, Aft);

        // ---- the deck underfoot and the deckhead over it, the whole length of her ----
        var long_ = HallLong + BridgeDeep + 2 * T;
        var mid = (fore - BridgeDeep - T + aft + T) / 2;
        Solid(new Vector3(0, -0.15f, mid), new Vector3(2 * (outer + T), 0.3f, long_), floor);
        Solid(new Vector3(0, High + 0.15f, mid), new Vector3(2 * (outer + T), 0.3f, long_), roof);
        Box(new Vector3(0, 0.005f, (fore + aft) / 2), new Vector3(0.9f, 0.01f, HallLong), rib); // a runner of plate down the middle of the hall
        foreach (var x in new[] { -0.47f, 0.47f }) Box(new Vector3(x, 0.012f, (fore + aft) / 2), new Vector3(0.04f, 0.01f, HallLong), brass);

        // ---- the hall: a bulkhead down each side, with a doorway to every room ----
        string[] names = deep ? ["Bunks", "Engine room"] : ["Bunks", "Galley", "Hold", "Engine room"];
        var n = 0;
        foreach (var side in new[] { -1f, 1f })
        {
            var z0 = fore;
            for (var i = 0; i < Pairs; i++)
            {
                var z = fore + T + RoomDeep / 2 + i * (RoomDeep + T);
                Solid(new Vector3(side * (half + T / 2), High / 2, (z0 + z - 0.75f) / 2), new Vector3(T, High, z - 0.75f - z0), wall);
                Solid(new Vector3(side * (half + T / 2), (2.25f + High) / 2, z), new Vector3(T, High - 2.25f, 1.5f), wall); // over the doorway
                foreach (var dz in new[] { -0.79f, 0.79f }) Box(new Vector3(side * half, 1.125f, z + dz), new Vector3(T + 0.08f, 2.25f, 0.08f), brass); // its frame
                Box(new Vector3(side * half, 2.29f, z), new Vector3(T + 0.08f, 0.08f, 1.66f), brass);
                z0 = z + 0.75f;
                var name = names[Math.Min(side < 0 ? i * 2 : i * 2 + 1, names.Length - 1)];
                if (deep) name = names[side < 0 ? 0 : 1];
                Words(new Vector3(side * (half - 0.02f), 2.62f, z), name, side < 0 ? Mathf.Pi / 2 : -Mathf.Pi / 2);
                _doors.Add(new Vector3(side * half, 0.3f, z));
                Room(name, side, z, wall, rib, brass, iron, wood, lamp);
                n++;
            }
            Solid(new Vector3(side * (half + T / 2), High / 2, (z0 + aft) / 2), new Vector3(T, High, aft - z0), wall);
        }
        Solid(new Vector3(0, High / 2, aft + T / 2), new Vector3(HallWide + 2 * T, High, T), wall); // the after end of the hall
        // Frames across the hall every few paces, and her pipes if she's for the deep.
        for (var z = fore + 0.2f; z < aft; z += 2.9f)
        {
            Box(new Vector3(0, High - 0.09f, z), new Vector3(HallWide, 0.18f, 0.14f), rib);
            foreach (var side in new[] { -1f, 1f }) Box(new Vector3(side * (half - 0.07f), High / 2, z), new Vector3(0.14f, High, 0.14f), rib);
        }
        if (deep)
            foreach (var (x, r) in new[] { (-1.2f, 0.07f), (-1.0f, 0.045f), (1.15f, 0.06f) })
                Cyl(new Vector3(x, High - 0.3f, (fore + aft) / 2), r, HallLong, x > 0 ? brass : iron, new Vector3(Mathf.Pi / 2, 0, 0));
        for (var z = fore + 2.5f; z < aft - 1; z += 5.5f) Lamp(new Vector3(0, High - 0.25f, z), 1.0f, 8, lamp);

        // ---- the ladder up to her hatch, at the after end ----
        foreach (var x in new[] { -0.28f, 0.28f }) Box(new Vector3(x, High / 2, aft - 0.2f), new Vector3(0.06f, High, 0.06f), iron);
        for (var y = 0.3f; y < High; y += 0.3f) Box(new Vector3(0, y, aft - 0.2f), new Vector3(0.56f, 0.04f, 0.05f), brass);
        Cyl(new Vector3(0, High - 0.03f, aft - 0.75f), 0.62f, 0.06f, iron); // the hatch over it, dogged down
        Cyl(new Vector3(0, High - 0.09f, aft - 0.75f), 0.2f, 0.06f, brass);
        AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.26f, OuterRadius = 0.31f, Rings = 20, RingSegments = 6 }, MaterialOverride = brass, Position = new Vector3(0, High - 0.14f, aft - 0.75f) });
        Words(new Vector3(0, 2.2f, aft - 0.01f), "Hatch", Mathf.Pi, 36);

        // ---- the bridge, across her forward end ----
        var bz = fore - BridgeDeep / 2;
        var bw = BridgeWide / 2;
        foreach (var side in new[] { -1f, 1f })
        {
            Solid(new Vector3(side * (bw + T / 2), High / 2, bz), new Vector3(T, High, BridgeDeep + 2 * T), wall);
            Solid(new Vector3(side * (half + bw + T) / 2, High / 2, fore - T / 2), new Vector3(bw - half + T, High, T), wall); // either side of the way in from the hall
        }
        Solid(new Vector3(0, High / 2, fore - BridgeDeep - T / 2), new Vector3(BridgeWide + 2 * T, High, T), wall);
        Lamp(new Vector3(0, High - 0.25f, bz + 1.4f), 0.8f, 9, lamp);
        Words(new Vector3(0, 2.62f, fore + 0.02f), "Bridge", 0, 44);
        // Her wheel, on its post, facing whoever stands to it.
        Solid(new Vector3(0, 0.5f, WheelZ), new Vector3(0.26f, 1.0f, 0.26f), wood);
        Box(new Vector3(0, 1.04f, WheelZ), new Vector3(0.34f, 0.1f, 0.38f), brass);
        var wheel = new Node3D { Position = new Vector3(0, 1.1f, WheelZ + 0.25f) };
        AddChild(wheel);
        wheel.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.09f, BottomRadius = 0.09f, Height = 0.24f, RadialSegments = 12 }, MaterialOverride = brass, Rotation = new Vector3(Mathf.Pi / 2, 0, 0) });
        wheel.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.46f, OuterRadius = 0.54f, Rings = 28, RingSegments = 8 }, MaterialOverride = wood, Rotation = new Vector3(Mathf.Pi / 2, 0, 0) });
        for (var i = 0; i < 8; i++)
        {
            var spoke = new Node3D { Rotation = new Vector3(0, 0, i * Mathf.Pi / 4) };
            wheel.AddChild(spoke);
            spoke.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.025f, Height = 0.6f, RadialSegments = 8 }, MaterialOverride = wood, Position = new Vector3(0, 0.3f, 0) });
            spoke.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.045f, Height = 0.2f, RadialSegments = 8 }, MaterialOverride = brass, Position = new Vector3(0, 0.68f, 0) });
        }
        // A desk of dials and levers under the screens, either side of the wheel.
        foreach (var side in new[] { -1f, 1f })
        {
            Solid(new Vector3(side * 2.6f, 0.45f, fore - BridgeDeep + 0.75f), new Vector3(2.6f, 0.9f, 0.9f), rib);
            Box(new Vector3(side * 2.6f, 0.98f, fore - BridgeDeep + 0.85f), new Vector3(2.6f, 0.06f, 1.0f), brass, new Vector3(0.35f, 0, 0));
            for (var k = 0; k < 4; k++)
            {
                Cyl(new Vector3(side * (1.7f + k * 0.6f), 1.08f, fore - BridgeDeep + 0.8f), 0.13f, 0.05f, Lit(k % 2 == 0 ? "#bfe8ff" : "#ffe2a0", 1.1f), new Vector3(Mathf.Pi / 2 - 0.35f, 0, 0));
                Box(new Vector3(side * (1.7f + k * 0.6f), 1.05f, fore - BridgeDeep + 1.2f), new Vector3(0.04f, 0.22f, 0.04f), iron, new Vector3(0.5f - k * 0.25f, 0, 0));
            }
        }
        Screens(fore, brass, iron);
    }

    /// <summary>The three things to read on the bridge: what's outside (ahead of the wheel), the chart (to port), and her glass (to starboard).</summary>
    void Screens(float fore, Material brass, Material iron)
    {
        var dark = new StandardMaterial3D { AlbedoColor = new Color("#0a1020"), EmissionEnabled = true, Emission = new Color("#0c1830"), EmissionEnergyMultiplier = 0.8f };
        void Frame(Vector3 at, Vector2 size, float yaw)
        {
            var turn = new Basis(Vector3.Up, yaw);
            foreach (var (dx, dy, w, h) in new[] { (0f, size.Y / 2 + 0.06f, size.X + 0.24f, 0.12f), (0f, -size.Y / 2 - 0.06f, size.X + 0.24f, 0.12f), (size.X / 2 + 0.06f, 0f, 0.12f, size.Y), (-size.X / 2 - 0.06f, 0f, 0.12f, size.Y) })
                Box(at + turn * new Vector3(dx, dy, 0.02f), new Vector3(w, h, 0.1f), brass, new Vector3(0, yaw, 0));
        }
        MeshInstance3D Screen(Vector3 at, Vector2 size, float yaw, Material m)
        {
            var q = new MeshInstance3D { Mesh = new QuadMesh { Size = size }, MaterialOverride = m, Position = at, Rotation = new Vector3(0, yaw, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(q);
            Frame(at, size, yaw);
            return q;
        }

        // What's outside: a picture off her brass eye where there's an outside to show, and a few words where there isn't.
        var ahead = new Vector3(0, 1.95f, fore - BridgeDeep + 0.03f);
        var aheadSize = new Vector2(5.4f, 1.9f);
        Words(ahead + new Vector3(0, aheadSize.Y / 2 + 0.25f, 0.02f), deep ? "Her eye: outside" : "Her eye: outside", 0, 32, "#bfe8ff");
        if (live)
        {
            AddChild(_eyeView = new SubViewport { Size = new Vector2I(648, 228), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, HandleInputLocally = false, Msaa3D = Viewport.Msaa.Disabled });
            _eyeView.AddChild(_eye = new Camera3D { Fov = 62, Near = 0.5f, Far = 4000 });
            Screen(ahead, aheadSize, 0, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = _eyeView.GetTexture() });
        }
        else
        {
            Screen(ahead, aheadSize, 0, dark);
            _outsideWords = Words(ahead + new Vector3(0, 0, 0.03f), "", 0, 40, "#bfe8ff", 0.0052f);
            _outsideWords.Width = 880;
            _outsideWords.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }

        // The chart, on the port side: every world she's found, drawn; or, in a ship for the deep, what's known of the deep.
        var port = new Vector3(-BridgeWide / 2 + 0.03f, 1.75f, fore - BridgeDeep / 2 - 0.2f);
        var chartSize = new Vector2(3.4f, 2.4f);
        Words(port + new Vector3(0.02f, chartSize.Y / 2 + 0.25f, 0), deep ? "The deep" : "The worlds found", Mathf.Pi / 2, 32, "#bfe8ff");
        if (!deep)
        {
            AddChild(_chartView = new SubViewport { Size = new Vector2I(510, 360), RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled, HandleInputLocally = false, Disable3D = true, TransparentBg = false });
            _chartView.AddChild(_chart = new StarChart { Size = new Vector2(510, 360) });
            Screen(port, chartSize, Mathf.Pi / 2, new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoTexture = _chartView.GetTexture() });
        }
        else
        {
            Screen(port, chartSize, Mathf.Pi / 2, dark);
            _chartWords = Words(port + new Vector3(0.03f, 0, 0), "", Mathf.Pi / 2, 36, "#bfe8ff", 0.005f);
            _chartWords.Width = 620;
            _chartWords.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        }

        // Her glass, to starboard: the ship herself, in a few lines.
        var star = new Vector3(BridgeWide / 2 - 0.03f, 1.75f, fore - BridgeDeep / 2 - 0.2f);
        Words(star + new Vector3(-0.02f, 1.45f, 0), ship, -Mathf.Pi / 2, 32, "#ffe2a0");
        Screen(star, new Vector2(3.0f, 2.4f), -Mathf.Pi / 2, dark);
        _glass = Words(star + new Vector3(-0.03f, 0, 0), "", -Mathf.Pi / 2, 36, "#ffe2a0", 0.005f);
        _glass.Width = 540;
        _glass.AutowrapMode = TextServer.AutowrapMode.WordSmart;
    }

    /// <summary>One room off the hall: its three bulkheads, a lamp, and what that kind of room has in it.</summary>
    void Room(string name, float side, float z, Material wall, Material rib, Material brass, Material iron, Material wood, string lamp)
    {
        var half = HallWide / 2;
        var x0 = side * (half + T);              // the hall's side of it
        var x1 = side * (half + T + RoomWide);   // its far side
        var cx = (x0 + x1) / 2;
        Solid(new Vector3(x1 + side * T / 2, High / 2, z), new Vector3(T, High, RoomDeep + 2 * T), wall);
        foreach (var end in new[] { -1f, 1f }) Solid(new Vector3(cx, High / 2, z + end * (RoomDeep + T) / 2), new Vector3(RoomWide, High, T), wall);
        Lamp(new Vector3(cx, High - 0.25f, z), 1.1f, 7, lamp);
        _rooms.Add((name, new Vector3(cx, 0.3f, z)));
        Vector3 P(float along, float y, float across) => new(x0 + side * along, y, z + across); // along: in from the hall; across: fore (-) and aft (+)
        switch (name)
        {
            case "Bunks":
                // Two tiers of bunks down the far wall, a sea-chest at the foot of each, and a peg rail.
                foreach (var across in new[] { -1.5f, 1.5f })
                {
                    foreach (var y in new[] { 0.45f, 1.5f })
                    {
                        Solid(P(RoomWide - 0.55f, y, across), new Vector3(1.0f, 0.14f, 2.1f), wood);
                        Box(P(RoomWide - 0.55f, y + 0.13f, across), new Vector3(0.9f, 0.12f, 2.0f), Mat("#c8bfa8", 1));
                        Box(P(RoomWide - 0.55f, y + 0.2f, across + 0.3f), new Vector3(0.92f, 0.06f, 1.3f), Mat(y < 1 ? "#7a3a34" : "#34507a", 1)); // a blanket
                        Box(P(RoomWide - 0.55f, y + 0.24f, across - 0.8f), new Vector3(0.6f, 0.1f, 0.34f), Mat("#e6e0d0", 1)); // a pillow
                    }
                    foreach (var dz in new[] { -1.02f, 1.02f }) Box(P(RoomWide - 1.02f, 1.0f, across + dz), new Vector3(0.08f, 2.0f, 0.08f), rib);
                    Solid(P(RoomWide - 1.6f, 0.25f, across), new Vector3(0.5f, 0.5f, 0.9f), wood);
                    Box(P(RoomWide - 1.6f, 0.52f, across), new Vector3(0.54f, 0.05f, 0.94f), brass);
                }
                Solid(P(0.75f, 0.4f, -2.0f), new Vector3(0.9f, 0.8f, 0.9f), wood); // a table in the corner, clear of the doorway, with a hand of cards left on it
                Box(P(0.75f, 0.82f, -2.0f), new Vector3(0.3f, 0.02f, 0.2f), Mat("#e8e0c8", 1));
                break;
            case "Galley":
                // A stove with its fire in, a long table with benches, and the pots.
                Solid(P(RoomWide - 0.6f, 0.5f, -1.6f), new Vector3(1.0f, 1.0f, 1.4f), iron);
                Box(P(RoomWide - 1.11f, 0.4f, -1.6f), new Vector3(0.04f, 0.3f, 0.6f), Lit("#ff8a30", 2.4f));
                Cyl(P(RoomWide - 0.5f, 2.0f, -1.9f), 0.12f, 2.0f, iron); // its flue
                Cyl(P(RoomWide - 0.6f, 1.12f, -1.3f), 0.22f, 0.24f, brass);
                AddChild(new OmniLight3D { Position = P(RoomWide - 1.5f, 0.6f, -1.6f), LightColor = new Color("#ff9a4a"), LightEnergy = 0.8f, OmniRange = 4 });
                Solid(P(2.4f, 0.75f, 1.0f), new Vector3(2.6f, 0.08f, 1.0f), wood);
                foreach (var (a, b) in new[] { (1.3f, 0.6f), (3.5f, 0.6f), (1.3f, 1.4f), (3.5f, 1.4f) }) Box(P(a, 0.37f, b), new Vector3(0.1f, 0.74f, 0.1f), wood);
                foreach (var across in new[] { 0.2f, 1.8f }) Solid(P(2.4f, 0.42f, across), new Vector3(2.4f, 0.08f, 0.34f), wood);
                foreach (var a in new[] { 1.7f, 2.4f, 3.1f }) Cyl(P(a, 0.83f, 1.0f), 0.13f, 0.03f, Mat("#d8d0c0", 0.4f));
                Box(P(RoomWide - 0.2f, 1.7f, 1.2f), new Vector3(0.3f, 0.06f, 2.0f), wood); // a shelf
                foreach (var across in new[] { 0.5f, 1.1f, 1.7f }) Cyl(P(RoomWide - 0.22f, 1.86f, across), 0.11f, 0.24f, brass);
                break;
            case "Hold":
                // Crates lashed in stacks, barrels, and a net over the lot.
                foreach (var (a, across, s) in new[] { (RoomWide - 0.7f, -1.8f, 1.1f), (RoomWide - 0.7f, -0.6f, 1.0f), (RoomWide - 0.75f, 0.7f, 1.2f), (RoomWide - 2.0f, -1.9f, 0.9f), (RoomWide - 2.1f, 1.9f, 1.0f) })
                {
                    Solid(P(a, s / 2, across), new Vector3(s, s, s), Mat("#8a6a44"));
                    Box(P(a, s / 2, across), new Vector3(s + 0.02f, 0.08f, s + 0.02f), iron);
                }
                Box(P(RoomWide - 0.7f, 1.45f, -1.2f), new Vector3(0.8f, 0.8f, 0.8f), Mat("#7a5c3a"));
                foreach (var (a, across) in new[] { (1.0f, 1.9f), (1.7f, 1.9f), (1.0f, -2.0f) })
                {
                    Cyl(P(a, 0.45f, across), 0.32f, 0.9f, Mat("#7a5634"));
                    foreach (var y in new[] { 0.15f, 0.75f }) Cyl(P(a, y, across), 0.335f, 0.05f, iron);
                    _solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.6f, 0.9f, 0.6f) }, Position = P(a, 0.45f, across) });
                }
                Box(P(RoomWide - 0.05f, 1.5f, 1.2f), new Vector3(0.04f, 1.6f, 1.8f), Mat("#8c7a58", 1)); // a cargo net hung on the far wall
                break;
            default:
                // The engine: a great banded drum with the fire (or the ether) showing in its door, pipes off it, and a glass.
                var fire = deep ? "#ff8a30" : "#7ad8ff";
                Cyl(P(RoomWide - 1.5f, 1.2f, 0), 1.05f, 3.4f, iron, new Vector3(Mathf.Pi / 2, 0, 0));
                foreach (var across in new[] { -1.4f, 0f, 1.4f }) Cyl(P(RoomWide - 1.5f, 1.2f, across), 1.09f, 0.14f, brass, new Vector3(Mathf.Pi / 2, 0, 0));
                _solid.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(2.1f, 2.3f, 3.4f) }, Position = P(RoomWide - 1.5f, 1.15f, 0) });
                Box(P(RoomWide - 2.57f, 1.0f, 0), new Vector3(0.06f, 0.7f, 0.9f), Lit(fire, 2.6f)); // its door, and what's burning behind it
                Box(P(RoomWide - 2.6f, 1.0f, 0), new Vector3(0.05f, 0.86f, 0.1f), iron);
                AddChild(new OmniLight3D { Position = P(RoomWide - 3.2f, 1.0f, 0), LightColor = new Color(fire), LightEnergy = 1.2f, OmniRange = 5 });
                foreach (var across in new[] { -1.9f, 1.9f }) Cyl(P(RoomWide - 1.5f, 2.6f, across * 0.6f), 0.09f, 1.0f, brass);
                Cyl(P(RoomWide - 1.5f, High - 0.25f, 0), 0.08f, 2.4f, brass, new Vector3(Mathf.Pi / 2, 0, 0));
                Cyl(P(1.0f, 1.5f, -2.5f), 0.22f, 0.06f, Lit("#ffe2a0", 1.2f), new Vector3(Mathf.Pi / 2, 0, 0)); // a glass on the forward bulkhead
                Solid(P(0.9f, 0.4f, 2.0f), new Vector3(0.9f, 0.8f, 1.2f), wood); // a bench of tools
                Box(P(0.9f, 0.84f, 2.0f), new Vector3(0.5f, 0.05f, 0.12f), iron);
                break;
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        if (_eye is not null && Eye is not null) _eye.GlobalTransform = Eye();
        if ((_tick -= delta) > 0) return;
        _tick = 0.5;
        if (_outsideWords is not null && Outside is not null) _outsideWords.Text = Outside();
        if (_chartWords is not null && ChartWords is not null) _chartWords.Text = ChartWords();
        if (_glass is not null && Glass is not null) _glass.Text = Glass();
        if (_chart is not null && Chart is not null)
        {
            _chart.Data = Chart();
            _chart.QueueRedraw();
        }
    }

    /// <summary>For the self-test: what each screen says, and the chart made up afresh.</summary>
    public string OutsideText => _outsideWords?.Text ?? "";
    public string ChartText => _chartWords?.Text ?? "";
    public string GlassText => _glass?.Text ?? "";
    public void TendNow() { _tick = 0; _Process(0.01); }
}

/// <summary>
/// The chart on a ship's bridge: the dark seen from above, the ship at its middle with her bow's bearing, home, and
/// every world in sight or ever landed on. One she's set foot on has its name; one she hasn't is a dim light.
/// </summary>
public partial class StarChart : Control
{
    public (Vector3 Ship, float Yaw, List<ChartMark> Marks) Data { get; set; } = (Vector3.Zero, 0, []);

    public override void _Draw()
    {
        var (ship, yaw, marks) = Data;
        var size = Size;
        var mid = size / 2 + new Vector2(0, 8);
        DrawRect(new Rect2(Vector2.Zero, size), new Color("#081020"));
        var font = ThemeDB.FallbackFont;
        // As much of the dark as it takes to show home and everything found, and never less than what's close by.
        var reach = 5000f;
        foreach (var m in marks.Where(m => m.Found)) reach = Mathf.Max(reach, new Vector2(m.At.X - ship.X, m.At.Z - ship.Z).Length() * 1.12f);
        var k = (Mathf.Min(size.X, size.Y) / 2 - 22) / reach;
        var line = new Color("#1e3458");
        for (var ring = 1; ring <= 3; ring++) DrawArc(mid, reach * k * ring / 3, 0, Mathf.Tau, 64, line, 1.5f);
        DrawLine(mid - new Vector2(reach * k, 0), mid + new Vector2(reach * k, 0), line, 1);
        DrawLine(mid - new Vector2(0, reach * k), mid + new Vector2(0, reach * k), line, 1);
        foreach (var m in marks.OrderBy(m => m.Found))
        {
            var at = mid + new Vector2(m.At.X - ship.X, m.At.Z - ship.Z) * k;
            if (at.X < 6 || at.Y < 22 || at.X > size.X - 6 || at.Y > size.Y - 6) continue;
            if (!m.Found) { DrawCircle(at, 2.5f, new Color(0.55f, 0.6f, 0.7f, 0.7f)); continue; }
            DrawCircle(at, m.Yours ? 6.5f : 5, m.Colour);
            if (m.Yours) DrawArc(at, 9.5f, 0, Mathf.Tau, 24, new Color("#ffe0a0"), 1.5f);
            var high = m.At.Y - ship.Y;
            var name = Mathf.Abs(high) > 400 ? $"{m.Name} {(high > 0 ? "▲" : "▼")}" : m.Name;
            DrawString(font, at + new Vector2(9, 5), name, HorizontalAlignment.Left, -1, 15, new Color("#dfe8ff"));
        }
        // The ship: an arrowhead, pointing where her bow points.
        var bow = new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw));
        var beam = new Vector2(-bow.Y, bow.X);
        DrawColoredPolygon([mid + bow * 11, mid - bow * 7 + beam * 6, mid - bow * 3, mid - bow * 7 - beam * 6], new Color("#ffd27a"));
        var found = marks.Count(m => m.Found);
        DrawString(font, new Vector2(8, 17), $"{found} found, {marks.Count - found} in sight. Rings {reach / 3:N0} apart.", HorizontalAlignment.Left, -1, 14, new Color("#9fc0f0"));
    }
}
