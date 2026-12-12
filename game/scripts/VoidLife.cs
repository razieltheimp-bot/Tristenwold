using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The dark between the worlds (see <see cref="TheVoid"/>). A flying ship an Ether-Aeronaut has sealed, held at the top
/// of the sky with Space still down, goes up and out of it. Out there she's flown free in every direction: W and S for
/// her rockets, A and D to bring her round, Space and C to rise and sink. She's flown from the wheel on her bridge,
/// below decks: nobody's out on her planks out there, and letting go of the wheel leaves the hero standing in her
/// (see ShipInside). The home world hangs behind her; other
/// worlds hang where they are, each with its name beside it, and there's no end to them. C (or E) close by a world
/// sets her down on it. A barren world is anyone's; a living one has people of its own who'll take a gift for land;
/// another power's port sells a charter; an empire's seat takes a tariff, or a fight. A colony planted on any of
/// them fills a strongbox by the day. An Ether-Aeronaut can also raise an orbital colony over the home world, where
/// every colony's takings can be counted without going out to them.
/// </summary>
public partial class Main
{
    public const string VoidKind = "void", FarWorldKind = "starworld", OrbitalKind = "orbital";
    public const float StarWorldWide = 260, VoidSpeed = 190;
    const string Outlander = "outlander";
    const float VoidDrawn = 1050; // a world further off than this is drawn at this distance, as small as it would look
    const double VoidSeen = 16_000;
    const int NamedWorlds = 5;

    readonly Dictionary<string, (StarWorld World, Node3D Ball, Label3D Label)> _voidWorlds = [];
    readonly Dictionary<string, (Vector3 At, Node3D Node, Label3D Label)> _voidStations = [];
    Node3D? _voidHome;
    Label3D? _voidHomeLabel;
    MultiMesh? _voidDust;
    Vector3[] _dustAt = [];
    double _voidTick, _voidSaidAt = -99;
    string? _voidNear;

    StarWorld? _starWorld;
    readonly List<Enemy> _starFoes = [];
    readonly List<Node3D> _starGuards = [];
    static readonly Color LegionGilt = new("#c8a040"), LegateGilt = new("#f0d870");
    readonly List<(Vector3 At, int N)> _starCaches = [];
    Enemy? _legate;
    Vector3 _starShipAt, _starHeartAt, _orbitalDeskAt;
    bool _seatFight;
    double _starTick;

    public bool InVoid => _indoors is { Kind: VoidKind };

    /// <summary>Where a hero's orbital colony hangs, in the dark: close by the home world, each in its own place.</summary>
    static Vector3 OrbitalAt(string owner)
    {
        var a = (float)(Tristinwold.World.Noise.Hash(0x0B17, WorldGen.StableHash(owner)) % 6283) / 1000f;
        var reach = (float)TheVoid.HomeRadius + 420;
        return new Vector3(Mathf.Cos(a) * reach, 260, Mathf.Sin(a) * reach);
    }

    Vector3 VoidAt => new((float)_standing.Void.X, (float)_standing.Void.Y, (float)_standing.Void.Z);

    // ---- up and out ----------------------------------------------------------------------------------------------------

    /// <summary>Held at the top of the sky in a ship sealed for it: out past it.</summary>
    public void TryAscend(OwnVessel ship)
    {
        if (!_sea.Voids || _indoors is not null || !ship.Aboard) return;
        if (ship.Grappled) { _hud.Toast("Not with grapples in her.", 4); return; }
        var at = ship.GlobalPosition;
        var book = _standing.Void;
        (book.UpX, book.UpZ) = (at.X, at.Z);
        (book.X, book.Y, book.Z) = (0, TheVoid.HomeRadius + 160, 0);
        book.Flights++;
        (_sea.ShipX, _sea.ShipZ) = (at.X, at.Z);
        _outside = new Vector3(at.X, OwnVessel.Floor(at) + 0.5f, at.Z); // where a game closed out there finds them: under where she went up
        var first = _city.VoidDay < 0;
        EnterVoid(ship);
        if (first) DoCity(CityAction.VoidReached(_player.Company));
        Sound.Ui("quest");
        _hud.Banner("THE DARK BETWEEN THE WORLDS", first
            ? $"The sky goes from blue to black, the wind stops, and {_sea.ShipName} is hanging over the whole world with nothing under her keel. Nobody has ever been here. There are other worlds out there, and some of them have lights on."
            : $"The sky goes from blue to black, the wind stops, and {_sea.ShipName} hangs over the whole world with nothing under her keel.", first ? 12 : 8);
        if (book.Flights == 1)
            _hud.Toast("W and S for her rockets, A and D to bring her round, Space and C to rise and sink. Every world has its name beside it. Close by one, C sets her down on it; close by home, it takes her back down into the sky. E lets go of the wheel: you're on her bridge, with her hall and her rooms aft of you.", 14);
        Save();
    }

    /// <summary>Into the dark: the ship at its middle, at her wheel, wherever in it the book says she is.</summary>
    void EnterVoid(OwnVessel? ship)
    {
        _hud.EndTalk();
        if (_indoors is { } old) { RemoveChild(old); old.QueueFree(); }
        _indoors = new Indoors(this, VoidKind, 0);
        AddChild(_indoors);
        if (ship is null || !IsInstanceValid(ship))
        {
            if (_vessel is { } stale && IsInstanceValid(stale)) stale.QueueFree();
            _vessel = ship = new OwnVessel(this);
            AddChild(ship);
            ship.Hands(_sea.Hands);
        }
        ship.GlobalPosition = Indoors.StageAt;
        ship.Halt();
        if (!ship.Aboard)
        {
            _player.GlobalPosition = ship.DeckSpot;
            _player.Velocity = Vector3.Zero;
            CrewTo(ship.DeckSpot, ship);
            BoardVessel();
        }
        if (_player.Seat is { } seat) _player.GlobalPosition = seat(); // up with her at once: a hero left a frame behind is a hero the room thinks has walked out
        _player.ResetPhysicsInterpolation();
        _voidTick = 0;
        TendVoid(0);
    }

    /// <summary>The ship moves through the dark; or rather she stays and it goes by. False if there's a world in the way.</summary>
    public bool VoidMove(Vector3 step)
    {
        var book = _standing.Void;
        var (x, y, z) = (book.X + step.X, book.Y + step.Y, book.Z + step.Z);
        var now = Math.Sqrt(book.X * book.X + book.Y * book.Y + book.Z * book.Z);
        var then = Math.Sqrt(x * x + y * y + z * z);
        if (then < TheVoid.HomeRadius + 30 && then < now) return false;
        foreach (var (w, _, _) in _voidWorlds.Values)
            if (w.DistanceTo(x, y, z) < w.Radius + 30 && w.DistanceTo(x, y, z) < w.DistanceTo(book.X, book.Y, book.Z)) return false;
        foreach (var (h, _, _) in _voidHulks.Values) // nor through a hulk's ribs
            if (h.DistanceTo(x, y, z) < 130 && h.DistanceTo(x, y, z) < h.DistanceTo(book.X, book.Y, book.Z)) return false;
        (book.X, book.Y, book.Z) = (x, y, z);
        return true;
    }

    /// <summary>C (or E) at the wheel in the dark: set her down on whatever she's close by. False if there's nothing near.</summary>
    public bool VoidSetDown()
    {
        if (!InVoid || _voidNear is not { } near) return false;
        if (near == "home") HomeFromVoid();
        else if (near == "orbital") DockOrbital();
        else if (_voidWorlds.TryGetValue(near, out var w)) LandOn(w.World);
        else return false;
        return true;
    }

    /// <summary>
    /// E at the wheel in the dark. With nothing near it lets go of the wheel, as it does at sea. Close by a world, a
    /// hulk or home (or in a fight) it asks which: that, or letting go of the wheel.
    /// </summary>
    (string Verb, Action Act)? VoidHelmAction()
    {
        if (VoidNearAction() is not { } near) return null;
        var say = char.ToUpperInvariant(near.Verb[0]) + near.Verb[1..] + ".";
        return ($"{near.Verb}, or let go of the wheel", () => _hud.Talk($"{_sea.ShipName}'s wheel", "Your hands are on her wheel.",
        [
            (say, () => { _hud.EndTalk(); near.Act(); }),
            ("Let go of the wheel, and stay on her bridge.", () => { _hud.EndTalk(); LeaveWheel(); }),
            ("Keep the wheel.", _hud.EndTalk),
        ]));
    }

    /// <summary>What there is to do from the wheel about whatever she's close by, if she's close by anything.</summary>
    (string Verb, Action Act)? VoidNearAction()
    {
        if (!InVoid) return null;
        if (InReaveFight) return ("break off from the fight", () => BreakOff($"You put {_sea.ShipName}'s helm over and leave the reavers astern. They don't follow."));
        return _voidNear switch
        {
            { } hulk when _voidHulks.TryGetValue(hulk, out var h) => ($"close with {h.Hulk.Name} and fight her reavers", () => StartReaving(h.Hulk)),
            "home" => ("take her back down into the sky", () => VoidSetDown()),
            "orbital" => ("put in at your orbital colony", () => VoidSetDown()),
            { } id when _voidWorlds.TryGetValue(id, out var w) => ($"set her down on {w.World.Name}", () => VoidSetDown()),
            _ => null,
        };
    }

    /// <summary>Down out of the dark: back into the home world's sky where she left it, the hero at her wheel.</summary>
    void HomeFromVoid()
    {
        _hud.EndTalk();
        var book = _standing.Void;
        (_sea.ShipX, _sea.ShipZ) = (book.UpX, book.UpZ);
        var under = new Vector3((float)book.UpX, 0, (float)book.UpZ);
        _terrain.EnsureAround(under, 1);
        var high = OwnVessel.Floor(under) + Skyboat.MostHeight - 12;
        _player.StandUp(Indoors.StageAt + Vector3.Up * 3);
        if (_vessel is { } old && IsInstanceValid(old)) old.QueueFree();
        _vessel = null;
        _outside = under with { Y = high };
        GoOutside();
        TendVessel();
        if (_vessel is { } ship)
        {
            ship.GlobalPosition = ship.GlobalPosition with { Y = high };
            GoAboard();
            BoardVessel();
        }
        _hud.Toast($"The black goes blue again, and there's wind over {_sea.ShipName}'s hull. Home, and a long way up.{(_sea.Fuel <= 0 ? " There's no fire in her: she's coming down gently." : "")}", 7);
        Save();
    }

    /// <summary>Set down on a world: the ship stands on its ground, and the hero beside her.</summary>
    void LandOn(StarWorld w)
    {
        _hud.EndTalk();
        var book = _standing.Void;
        var first = !book.Landed.Contains(w.Id);
        if (first) book.Landed.Add(w.Id);
        if (book.Landed.Count > 600) book.Landed.RemoveRange(0, book.Landed.Count - 600);
        LeaveTheHelm();
        _starWorld = w;
        if (_indoors is { } old) { RemoveChild(old); old.QueueFree(); }
        _indoors = new Indoors(this, FarWorldKind, w.Seed);
        AddChild(_indoors);
        var beside = _starShipAt + new Vector3(11, 0.6f, 0);
        _player.GlobalPosition = beside;
        _player.Rotation = Vector3.Zero;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewTo(beside, null);
        Sound.Ui("quest");
        var claimed = ClaimOn(w);
        _hud.Banner(w.Name.ToUpperInvariant(), claimed is not null && claimed != _player.Company ? $"{claimed}'s banner flies here already: their colony, their world."
            : book.Colonies.ContainsKey(w.Id) ? "Your own banner over your own colony, a long way from home."
            : w.Kind switch
            {
                StarWorldKind.Barren => "Dust, rock and a black sky. Nothing has ever lived here, and nobody owns it.",
                StarWorldKind.Inhabited => "Air you can breathe, a sky the wrong colour, and smoke from somebody's fires. People live here: not your kind of people.",
                StarWorldKind.Colonised => "A port, with ships that didn't come from your world standing in it. Somebody got here first.",
                _ => "Gilt and white stone, and soldiers drawn up in ranks before you've a foot on the ground. This world is an empire's.",
            }, 9);
        if (first) GainXp(200 + 30 * _player.Hero.Level);
        Save();
    }

    /// <summary>Off the wheel without the ship outlasting it: she's drawn again wherever the hero goes next.</summary>
    void LeaveTheHelm()
    {
        _player.StandUp(Indoors.StageAt + Vector3.Up * 3);
        if (_vessel is { } ship && IsInstanceValid(ship)) { ship.Aboard = false; ship.QueueFree(); }
        _vessel = null;
        CrewAtEase();
        ShipShopUnderWay(false);
    }

    /// <summary>Back aboard and up: into the dark again, where she came down out of it.</summary>
    void TakeOff()
    {
        if (_seatFight && _legate is { } l && IsInstanceValid(l) && l.State != EnemyState.Dead)
        {
            _hud.Toast("The legions are between you and your ship.", 4);
            return;
        }
        EnterVoid(null);
        _hud.Toast($"{_sea.ShipName} lifts, and the ground falls away until it's a ball again.", 5);
        Save();
    }

    void DockOrbital()
    {
        LeaveTheHelm();
        if (_indoors is { } old) { RemoveChild(old); old.QueueFree(); }
        _indoors = new Indoors(this, OrbitalKind, 0);
        AddChild(_indoors);
        _player.GlobalPosition = _indoors.WayIn + new Vector3(0, 0, -2);
        _player.Rotation = Vector3.Zero;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        CrewTo(_player.GlobalPosition, null);
        _hud.Toast("Through the lock, and into lamplight and the smell of bread. Your orbital colony: your steward's at the desk.", 7);
        Save();
    }

    // ---- the dark, drawn -----------------------------------------------------------------------------------------------

    public void FurnishVoid(Indoors room)
    {
        var stage = Indoors.StageAt;
        City.ShutOutSky(new Color("#39415a"), 0.6f, 0, new Color("#020206"));
        City.BelowName = p => p.Y > Indoors.Threshold ? BelowDecks ? $"Below decks, {_sea.ShipName}" : "The dark between the worlds" : null;
        // Below decks: her hall, her rooms and her bridge, hung well under her where nothing outside looks. The floor underfoot is theirs down there.
        City.Below = p => p.Y > Indoors.Threshold ? p.Y < stage.Y + InsideUnder.Y / 2 ? stage.Y + InsideUnder.Y : stage.Y : null;
        _inside = NewInside(room, stage + InsideUnder, live: true);
        _voidWorlds.Clear();
        _voidStations.Clear();
        room.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-32, 40, 0), LightEnergy = 1.3f, LightColor = new Color("#fff2dc") });
        // The stars: a great many, a very long way off, and they don't move however far she flies.
        var rng = new Rng(0x57A25);
        var stars = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = Vector2.One }, InstanceCount = 1200 };
        for (var i = 0; i < stars.InstanceCount; i++)
        {
            var (u, a) = (rng.NextDouble() * 2 - 1, rng.NextDouble() * Math.Tau);
            var r = Math.Sqrt(1 - u * u);
            var at = new Vector3((float)(r * Math.Cos(a)), (float)u, (float)(r * Math.Sin(a))) * 1300;
            stars.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(Vector3.One * (2.2f + (float)rng.NextDouble() * (rng.Chance(0.06) ? 9 : 3))), at));
        }
        var pin = new StandardMaterial3D
        {
            AlbedoColor = new Color("#f4f2ff"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true,
        };
        room.AddChild(new MultiMeshInstance3D { Multimesh = stars, MaterialOverride = pin, Position = stage, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        // Motes close by, that do: so there's something to see her move against.
        _dustAt = [.. Enumerable.Range(0, 160).Select(_ => new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble()) * 260)];
        _voidDust = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = Vector2.One * 0.35f }, InstanceCount = _dustAt.Length };
        room.AddChild(new MultiMeshInstance3D { Multimesh = _voidDust, MaterialOverride = pin, Position = stage, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        _voidHome = WorldBall(room, "#4a7a4a", "#2a4a8a", "#8ac0f0", 0x7215, air: true);
        _voidHomeLabel = WorldLabel(room, "#b8e0ff");
    }

    /// <summary>A world, seen from the dark: land and sea in its own colours, and a skin of air round the ones that have any.</summary>
    static Node3D WorldBall(Node3D room, string ground, string sea, string sky, int seed, bool air)
    {
        var root = new Node3D();
        room.AddChild(root);
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(sea));
        ramp.SetColor(1, new Color(ground));
        ramp.SetOffset(0, 0.44f);
        ramp.SetOffset(1, 0.56f);
        var face = new NoiseTexture2D { Noise = new FastNoiseLite { Seed = seed, Frequency = 0.014f, FractalOctaves = 4 }, ColorRamp = ramp, Width = 256, Height = 128 };
        root.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 2, RadialSegments = 48, Rings = 24 }, MaterialOverride = new StandardMaterial3D { AlbedoTexture = face, Roughness = 0.95f } });
        if (air)
            root.AddChild(new MeshInstance3D
            {
                Mesh = new SphereMesh { Radius = 1.035f, Height = 2.07f, RadialSegments = 32, Rings = 16 },
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(sky) with { A = 0.2f }, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
            });
        return root;
    }

    /// <summary>The names hung beside the worlds are drawn on a layer of their own: her bridge's eye always sees them, the hero's own eyes only from the wheel
    /// (below decks they'd show through her plating).</summary>
    public const uint FarNames = 1u << 9;

    static Label3D WorldLabel(Node3D room, string colour)
    {
        var label = new Label3D
        {
            Layers = FarNames,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FixedSize = true, NoDepthTest = true, PixelSize = 0.0011f, FontSize = 30, OutlineSize = 8, Modulate = new Color(colour),
        };
        room.AddChild(label);
        return label;
    }

    /// <summary>An orbital colony, from outside: a lit ring on four spokes round a hub.</summary>
    static Node3D Station(Node3D room)
    {
        var root = new Node3D();
        room.AddChild(root);
        var plate = new StandardMaterial3D { AlbedoColor = new Color("#8a8f98"), Roughness = 0.5f, Metallic = 0.7f };
        var lit = new StandardMaterial3D { AlbedoColor = new Color("#ffe6a0"), EmissionEnabled = true, Emission = new Color("#ffd070"), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        root.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 24, OuterRadius = 31, Rings = 32, RingSegments = 12 }, MaterialOverride = plate });
        root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 5, BottomRadius = 5, Height = 16, RadialSegments = 16 }, MaterialOverride = plate });
        for (var i = 0; i < 4; i++)
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(50, 1.6f, 1.6f) }, MaterialOverride = plate, RotationDegrees = new Vector3(0, i * 45, 0) });
        for (var i = 0; i < 16; i++)
            root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 1.2f, 0.3f) }, MaterialOverride = lit, Position = new Vector3(Mathf.Cos(i * Mathf.Tau / 16) * 31.2f, 0, Mathf.Sin(i * Mathf.Tau / 16) * 31.2f), RotationDegrees = new Vector3(0, -i * 360f / 16 + 90, 0) });
        root.AddChild(new OmniLight3D { LightColor = new Color("#ffd890"), LightEnergy = 2, OmniRange = 80 });
        return root;
    }

    /// <summary>Puts something that's really at <paramref name="at"/> in the dark where it should be seen from the ship: where it is if it's near; if it's far, as near as the eye reaches and as small as it would look.</summary>
    void PlaceInVoid(Node3D node, Label3D? label, Vector3 at, float radius)
    {
        var rel = at - VoidAt;
        var far = rel.Length();
        var k = far > VoidDrawn ? VoidDrawn / far : 1;
        node.Position = Indoors.StageAt + rel * k;
        node.Scale = Vector3.One * Mathf.Max(radius * k, 0.5f);
        if (label is not null) label.Position = node.Position + Vector3.Up * (radius * k * 1.15f + 6 * k);
    }

    /// <summary>Which way something lies from the ship's wheel, in a sailor's words.</summary>
    string Bearing(Vector3 at)
    {
        var rel = at - VoidAt;
        if (_vessel is not { } ship || rel.Length() < 1) return "";
        var local = ship.GlobalTransform.Basis.Inverse() * rel.Normalized();
        var words = new List<string>();
        if (Mathf.Abs(local.Z) > 0.3f) words.Add(local.Z < 0 ? "ahead" : "astern");
        if (Mathf.Abs(local.X) > 0.3f) words.Add(local.X > 0 ? "to starboard" : "to port");
        if (Mathf.Abs(local.Y) > 0.3f) words.Add(local.Y > 0 ? "above" : "below");
        return string.Join(", ", words);
    }

    string? ClaimOn(StarWorld w) => _standing.Void.Colonies.ContainsKey(w.Id) ? _player.Company : _city.VoidClaims.GetValueOrDefault(w.Id);

    void TendVoid(double delta)
    {
        if (_indoors is not { Kind: VoidKind } room) { TendStarWorld(delta); return; }
        var book = _standing.Void;
        var here = VoidAt;
        // The hero stays inside her: at her wheel, or about her hall and rooms. There's nothing to breathe on her deck.
        if (_vessel is { } ship && IsInstanceValid(ship) && _inside is { } inside && IsInstanceValid(inside))
        {
            inside.Shown = !ship.Aboard;
            _player.Camera.CullMask = ship.Aboard ? _player.Camera.CullMask | FarNames : _player.Camera.CullMask & ~FarNames;
            if (!ship.Aboard && !inside.Holds(_player.GlobalPosition))
            {
                _player.GlobalPosition = inside.BesideWheel;
                _player.Velocity = Vector3.Zero;
            }
        }
        if ((_voidTick -= delta) <= 0)
        {
            _voidTick = 0.5;
            // The worlds within sight, as she comes on them and leaves them behind.
            foreach (var w in TheVoid.Near(book.X, book.Y, book.Z, VoidSeen))
                if (!_voidWorlds.ContainsKey(w.Id))
                    _voidWorlds[w.Id] = (w, WorldBall(room, w.Ground, w.Sea, w.Sky, w.Seed, w.Kind != StarWorldKind.Barren), WorldLabel(room, w.Kind switch { StarWorldKind.Barren => "#c8c8c8", StarWorldKind.Inhabited => "#a8f0b0", StarWorldKind.Colonised => "#ffd890", _ => "#ffb0a0" }));
            foreach (var (id, w) in _voidWorlds.ToList())
                if (w.World.DistanceTo(book.X, book.Y, book.Z) > VoidSeen * 1.3)
                {
                    w.Ball.QueueFree();
                    w.Label.QueueFree();
                    _voidWorlds.Remove(id);
                }
            // The orbital colonies hung over home: everyone's, and this hero's own whether the world's heard of it yet or not.
            foreach (var owner in _city.Orbitals.Keys.Concat(book.Orbital ? [_player.Company] : Array.Empty<string>()).Distinct().Take(40))
                if (!_voidStations.ContainsKey(owner))
                {
                    var label = WorldLabel(room, "#ffe0a0");
                    label.Text = owner == _player.Company ? "Your orbital colony" : $"{owner}'s orbital colony";
                    _voidStations[owner] = (OrbitalAt(owner), Station(room), label);
                }
            // What she's close enough to set down on, and what there is to steer for.
            var home = here.Length();
            StarWorld? nearest = null;
            // Only the handful nearest have their names hung by them: the rest are lights, till she's closer.
            var named = _voidWorlds.Values.OrderBy(v => v.World.DistanceTo(book.X, book.Y, book.Z) - v.World.Radius).Take(NamedWorlds).Select(v => v.World.Id).ToHashSet();
            foreach (var (w, _, label) in _voidWorlds.Values)
            {
                label.Visible = named.Contains(w.Id);
                var off = w.DistanceTo(book.X, book.Y, book.Z) - w.Radius;
                var claimed = ClaimOn(w);
                label.Text = $"{w.Name}\n{(claimed is null ? w.What : claimed == _player.Company ? "your colony" : $"{claimed}'s colony")}, level {w.Level}\n{Math.Max(0, off):N0} off";
                if (nearest is null || off < nearest.DistanceTo(book.X, book.Y, book.Z) - nearest.Radius) nearest = w;
            }
            if (_voidHomeLabel is not null) _voidHomeLabel.Text = $"Home\n{Math.Max(0, home - TheVoid.HomeRadius):N0} off";
            var was = _voidNear;
            _voidNear = home < TheVoid.HomeRadius + TheVoid.LandWithin ? "home"
                : book.Orbital && here.DistanceTo(OrbitalAt(_player.Company)) < 150 ? "orbital"
                : nearest is not null && nearest.DistanceTo(book.X, book.Y, book.Z) < nearest.Radius + TheVoid.LandWithin ? nearest.Id : null;
            // A reavers' hulk close by, if there's nothing to set down on: hers to close with or leave alone.
            var hulk = _voidNear is null ? HulkInReach() : null;
            if (hulk is not null) _voidNear = hulk.Id;
            var prompt = _voidNear switch
            {
                not null when hulk is not null => $"E: close with {hulk.Name} ({hulk.Reavers} reavers, level {hulk.Level}). They stay in her unless you do.",
                "home" => "C: take her back down into the sky",
                "orbital" => "C: put in at your orbital colony",
                { } id when _voidWorlds.TryGetValue(id, out var w) => $"C: set her down on {w.World.Name}",
                _ => nearest is null ? "Nothing in sight but home. Out past it there are more." : $"Nearest: {nearest.Name}, {nearest.What}, {Math.Max(0, nearest.DistanceTo(book.X, book.Y, book.Z) - nearest.Radius):N0} off ({Bearing(new Vector3((float)nearest.X, (float)nearest.Y, (float)nearest.Z))})",
            };
            if (!InReaveFight) _hud.HellsLine($"The dark between the worlds, {home:N0} from home\n{prompt}");
            if (_voidNear is not null && _voidNear != was) Sound.Ui("equip", -10);
        }
        // Everything where it should be seen from her deck, every frame: she stays and the dark goes by.
        if (_voidHome is not null) PlaceInVoid(_voidHome, _voidHomeLabel, Vector3.Zero, (float)TheVoid.HomeRadius);
        foreach (var (w, ball, label) in _voidWorlds.Values) PlaceInVoid(ball, label, new Vector3((float)w.X, (float)w.Y, (float)w.Z), (float)w.Radius);
        foreach (var (at, node, label) in _voidStations.Values)
        {
            PlaceInVoid(node, label, at, 1);
            node.RotateY((float)delta * 0.15f);
            label.Position = node.Position + Vector3.Up * 44 * node.Scale.X;
        }
        TendReaving(delta, room);
        if (_voidDust is { } dust)
            for (var i = 0; i < _dustAt.Length; i++)
            {
                var p = _dustAt[i] - here;
                p = new Vector3(Mathf.PosMod(p.X, 260) - 130, Mathf.PosMod(p.Y, 260) - 130, Mathf.PosMod(p.Z, 260) - 130);
                dust.SetInstanceTransform(i, new Transform3D(Basis.Identity, p));
            }
    }

    // ---- a world's ground ----------------------------------------------------------------------------------------------

    public void FurnishStarWorld(Indoors room, int seed)
    {
        var stage = Indoors.StageAt;
        var w = _starWorld ??= TheVoid.Neighbours[0];
        var people = StarPeoples.Of(w); // nobody out here is of Tristinwold's peoples: every world has its own
        var book = _standing.Void;
        var rng = new Rng((ulong)Math.Abs(seed) + 0x57A);
        _starFoes.Clear();
        _starGuards.Clear();
        _starCaches.Clear();
        (_legate, _seatFight) = (null, false);
        var barren = w.Kind == StarWorldKind.Barren;
        var (sky, soil) = (new Color(w.Sky), new Color(w.Ground));
        City.ShutOutSky(barren ? new Color("#8a8a98") : sky.Lerp(Colors.White, 0.35f), barren ? 0.5f : 0.9f, barren ? 0 : 0.0025f, barren ? new Color("#030306") : sky);
        City.BelowName = p => p.Y > Indoors.Threshold ? w.Name : null;
        room.AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-48, 35, 0), LightEnergy = barren ? 1.6f : 1.15f, LightColor = barren ? Colors.White : sky.Lerp(Colors.White, 0.6f), ShadowEnabled = true });
        var reach = StarWorldWide / 2;
        var ground = new StandardMaterial3D { AlbedoColor = soil, Roughness = 1 };
        var rock = new StandardMaterial3D { AlbedoColor = soil.Darkened(0.35f), Roughness = 1 };
        Solid(room, new CylinderMesh { TopRadius = reach, BottomRadius = reach, Height = 2, RadialSegments = 48 }, ground, stage + Vector3.Down, new CylinderShape3D { Radius = reach, Height = 2 });
        // Crags all round: the edge of what there is to walk on.
        for (var i = 0; i < 36; i++)
        {
            var a = i * Mathf.Tau / 36;
            var tall = 7 + (float)rng.NextDouble() * 12;
            var body = new StaticBody3D { Position = stage + new Vector3(Mathf.Cos(a) * (reach - 3), 0, Mathf.Sin(a) * (reach - 3)), Rotation = new Vector3(0, -a + Mathf.Pi / 2, 0) };
            body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(25, tall, 9 + (float)rng.NextDouble() * 5) }, MaterialOverride = rock, Position = Vector3.Up * (tall / 2 - 1), RotationDegrees = new Vector3(0, (float)rng.NextDouble() * 16 - 8, (float)rng.NextDouble() * 10 - 5) });
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(25, 60, 9) }, Position = Vector3.Up * 28 });
            room.AddChild(body);
        }
        // Something hanging in its sky: its sun, and a moon or the world next door.
        room.AddChild(new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 34, Height = 68 }, Position = stage + new Vector3(-360, 420, -520),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#fff0c0"), EmissionEnabled = true, Emission = new Color("#ffe090"), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        });
        var moon = WorldBall(room, "#9a9088", "#6a6058", "#ffffff", seed + 3, air: false);
        (moon.Position, moon.Scale) = (stage + new Vector3(420, 300, -380), Vector3.One * 70);
        // Boulders about, and its own growth if it has any.
        for (var i = 0; i < 34; i++)
        {
            var (a, far) = ((float)(rng.NextDouble() * Math.Tau), 22 + (float)rng.NextDouble() * (reach - 34));
            var at = stage + new Vector3(Mathf.Cos(a) * far, 0, Mathf.Sin(a) * far);
            if (at.DistanceTo(stage + new Vector3(0, 0, reach - 40)) < 24 || at.DistanceTo(stage) < 30) continue;
            var big = 0.7f + (float)rng.NextDouble() * 2.6f;
            if (!barren && i % 2 == 0)
            {
                // A tree, of a sort: a pale trunk and a ball of the wrong-coloured leaf.
                room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.18f * big, BottomRadius = 0.32f * big, Height = 4 * big, RadialSegments = 8 }, MaterialOverride = rock, Position = at + Vector3.Up * 2 * big });
                room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.7f * big, Height = 2.6f * big, RadialSegments = 12, Rings = 6 }, MaterialOverride = new StandardMaterial3D { AlbedoColor = soil.Lerp(sky, 0.5f).Lightened(0.1f), Roughness = 1 }, Position = at + Vector3.Up * 4.4f * big });
                continue;
            }
            var stone = new StaticBody3D { Position = at + Vector3.Up * 0.4f * big };
            stone.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = big, Height = big * 1.3f, RadialSegments = 10, Rings = 5 }, MaterialOverride = rock });
            stone.AddChild(new CollisionShape3D { Shape = new SphereShape3D { Radius = big * 0.85f } });
            room.AddChild(stone);
        }
        // The ship, set down at the south edge with her keel in the dust.
        _starShipAt = stage + new Vector3(0, 0, reach - 40);
        var hull = new OwnVessel(this) { Called = _sea.ShipName, Moored = true, Dark = true };
        room.AddChild(hull);
        hull.GlobalPosition = _starShipAt + Vector3.Up * 0.6f;
        Sign3D(room, _starShipAt + Vector3.Up * 17, $"{_sea.ShipName}\n(E: go aboard, and up)", "#ffe0a0", 40);
        // Caches: what somebody left here, a very long time ago.
        for (var n = 0; n < 3; n++)
        {
            var a = Mathf.Tau * (n / 3f) + (float)rng.NextDouble();
            var at = stage + new Vector3(Mathf.Cos(a) * (reach - 26), 0, Mathf.Sin(a) * (reach - 26) * 0.9f);
            if (at.DistanceTo(_starShipAt) < 30) at += new Vector3(40, 0, -30);
            SeaChest(room, at, book.Opened.Contains($"{w.Id}:{n}"));
            _starCaches.Add((at, n));
        }
        _starHeartAt = stage;
        var danger = Northwood.DangerFor(w.Level);
        Enemy Foe(string kind, Vector3 at, float roam)
        {
            var e = Enemy.Create(Bestiary.Get(kind), at, danger);
            (e.Faction, e.Roam) = (Outlander, roam);
            AddEnemy(e);
            _starFoes.Add(e);
            return e;
        }
        Vector3 Out(float min) // somewhere out on the far half, away from the ship
        {
            var a = Mathf.Pi + (float)rng.NextDouble() * Mathf.Pi;
            var far = min + (float)rng.NextDouble() * (reach - 20 - min);
            return stage + new Vector3(Mathf.Cos(a) * far, 0.6f, Mathf.Sin(a) * far);
        }
        var owner = ClaimOn(w);
        var plain = new StandardMaterial3D { AlbedoColor = new Color("#d8cdb8"), Roughness = 0.9f };
        var roof = new StandardMaterial3D { AlbedoColor = new Color("#7a4a3a"), Roughness = 0.9f };
        switch (w.Kind)
        {
            case StarWorldKind.Barren:
                foreach (var _ in Enumerable.Range(0, 3 + rng.Next(2))) Foe("dust_crawler", Out(60), 8);
                Solid(room, new CylinderMesh { TopRadius = 0.6f, BottomRadius = 1.4f, Height = 2.6f, RadialSegments = 7 }, rock, stage + Vector3.Up * 1.3f, new CylinderShape3D { Radius = 1.2f, Height = 2.6f });
                Sign3D(room, stage + Vector3.Up * 5, owner is null ? "A cairn of loose rock\n(E: this world is nobody's)" : "", "#e0e0e0", 34);
                break;
            case StarWorldKind.Inhabited:
                foreach (var kind in Enumerable.Range(0, 6).Select(_ => rng.Pick(TheVoid.Dwellers(w.Kind)))) Foe(kind, Out(70), 9);
                for (var i = 0; i < 6; i++)
                {
                    var a = i * Mathf.Tau / 6 + 0.4f;
                    var at = stage + new Vector3(Mathf.Cos(a) * 15, 0, Mathf.Sin(a) * 15);
                    Solid(room, new CylinderMesh { TopRadius = 2.6f, BottomRadius = 2.9f, Height = 2.4f, RadialSegments = 10 }, new StandardMaterial3D { AlbedoColor = soil.Lerp(Colors.White, 0.45f), Roughness = 1 }, at + Vector3.Up * 1.2f, new CylinderShape3D { Radius = 2.8f, Height = 2.4f });
                    room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 3.4f, Height = 2.8f, RadialSegments = 10 }, MaterialOverride = new StandardMaterial3D { AlbedoColor = sky.Darkened(0.4f), Roughness = 1 }, Position = at + Vector3.Up * 3.8f });
                    StarFolk(room, people, i, at + new Vector3(-Mathf.Cos(a) * 5, 0, -Mathf.Sin(a) * 5), a + Mathf.Pi / 2); // one outside every hut: this world's own people
                }
                room.AddChild(Lairfolk.Placed(Lairfolk.Light("#ffb060", 2.4f, 22, flicker: 0.1f), stage + new Vector3(0, 1.5f, 3)));
                StarFolk(room, people, 100, stage + new Vector3(0, 0, -2.5f), 0, 1.2f);
                Sign3D(room, stage + Vector3.Up * 6, $"The elder of {people.Name}\n(E: speak)", "#a8f0d0", 34);
                break;
            case StarWorldKind.Colonised:
                for (var i = 0; i < 7; i++)
                {
                    var at = stage + new Vector3(-30 + i % 4 * 20, 0, -22 + i / 4 * 26 - (i % 2) * 6);
                    if (at.DistanceTo(stage) < 9) at += new Vector3(0, 0, -14);
                    Solid(room, new BoxMesh { Size = new Vector3(9, 5, 8) }, plain, at + Vector3.Up * 2.5f, new BoxShape3D { Size = new Vector3(9, 5, 8) });
                    room.AddChild(new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(10, 3, 9) }, MaterialOverride = roof, Position = at + Vector3.Up * 6.5f });
                }
                Solid(room, new CylinderMesh { TopRadius = 0.8f, BottomRadius = 1.3f, Height = 22, RadialSegments = 8 }, plain, stage + new Vector3(26, 11, 30), new CylinderShape3D { Radius = 1.3f, Height = 22 });
                room.AddChild(Lairfolk.Placed(Lairfolk.Light("#ff5040", 3, 50), stage + new Vector3(26, 23, 30)));
                Solid(room, new BoxMesh { Size = new Vector3(4, 1.1f, 1.4f) }, roof, stage + new Vector3(0, 0.55f, -1.5f), new BoxShape3D { Size = new Vector3(4, 1.1f, 1.4f) });
                // The port's people are this world's own, not Tristinwold's: its factor, its two guards, and a few about the houses.
                StarFolk(room, people, 0, stage + new Vector3(0, 0, -3), 0);
                foreach (var x in new[] { -7f, 7f }) StarFolk(room, people, x < 0 ? 1 : 2, stage + new Vector3(x, 0, 6), 0, 1.14f);
                for (var i = 0; i < 5; i++) StarFolk(room, people, 3 + i, stage + new Vector3(-24 + i * 11, 0, -9 + i % 2 * 19), i * 1.3f);
                Sign3D(room, stage + Vector3.Up * 6, $"The port's factor, of {people.Name}\n(E: speak)", "#ffd890", 34);
                break;
            default:
                // The seat: a dais of white stone under gilt pillars, the Legate's chair on it, and the legions drawn up before it.
                var white = new StandardMaterial3D { AlbedoColor = new Color("#ece6d8"), Roughness = 0.6f };
                var gilt = new StandardMaterial3D { AlbedoColor = new Color("#d8b040"), Roughness = 0.3f, Metallic = 0.9f };
                var dais = stage + new Vector3(0, 0, -62);
                Solid(room, new BoxMesh { Size = new Vector3(40, 1.2f, 26) }, white, dais + Vector3.Up * 0.6f, new BoxShape3D { Size = new Vector3(40, 1.2f, 26) });
                foreach (var x in new[] { -17f, -6f, 6f, 17f })
                    Solid(room, new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1.3f, Height = 16, RadialSegments = 12 }, gilt, dais + new Vector3(x, 9, -9), new CylinderShape3D { Radius = 1.3f, Height = 16 });
                room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(40, 2, 5) }, MaterialOverride = white, Position = dais + new Vector3(0, 18, -9) });
                Solid(room, new BoxMesh { Size = new Vector3(3.4f, 5, 2.6f) }, gilt, dais + new Vector3(0, 3.7f, -5), new BoxShape3D { Size = new Vector3(3.4f, 5, 2.6f) });
                foreach (var x in new[] { -24f, 24f })
                {
                    room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.15f, Height = 14, RadialSegments = 6 }, MaterialOverride = gilt, Position = stage + new Vector3(x, 7, -30) });
                    room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.1f, 6, 3.4f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#a01818"), Roughness = 0.8f }, Position = stage + new Vector3(x, 10.5f, -28.2f) });
                }
                _starHeartAt = stage + new Vector3(0, 0, 36);
                if (owner is null)
                {
                    // The Empire's soldiers are of the people it rules here, in its gilt: nobody on another world is of Tristinwold's peoples.
                    for (var i = 0; i < 8; i++) _starGuards.Add(StarFolk(room, people, 10 + i, stage + new Vector3(-17.5f + i * 5, 0, -34), 0, 1.1f, LegionGilt));
                    _starGuards.Add(StarFolk(room, people, 20, dais + new Vector3(0, 1.2f, -1), 0, 1.6f, LegateGilt));
                    _starGuards.Add(StarFolk(room, people, 0, _starHeartAt + new Vector3(0, 0, -2.5f), 0)); // the herald's of the people the Empire rules here
                    Sign3D(room, _starHeartAt + Vector3.Up * 6, "The Legate's herald\n(E: state your business)", "#ffb0a0", 34);
                }
                break;
        }
        if (owner is not null) RaiseColony(room, w, owner);
    }

    /// <summary>Somebody standing where they stand: a body, and no more than that.</summary>
    static Node3D StandIn(Node3D room, string look, Vector3 at, float yaw)
    {
        var body = Body.For(look);
        room.AddChild(body);
        (body.GlobalPosition, body.Rotation) = (at, new Vector3(0, yaw, 0));
        return body;
    }

    /// <summary>A colony's banner over a world, its few first houses, and its strongbox.</summary>
    void RaiseColony(Indoors room, StarWorld w, string owner)
    {
        var at = _starHeartAt + new Vector3(12, 0, 8);
        var wood = new StandardMaterial3D { AlbedoColor = new Color("#6a4a30"), Roughness = 0.9f };
        var wall = new StandardMaterial3D { AlbedoColor = new Color("#d0c4a8"), Roughness = 0.9f };
        var mine = owner == _player.Company;
        room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.16f, Height = 12, RadialSegments = 6 }, MaterialOverride = wood, Position = at + Vector3.Up * 6 });
        room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3.6f, 2.2f, 0.06f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(mine ? "#2a5aa8" : "#8a2a6a"), Roughness = 0.8f }, Position = at + new Vector3(1.9f, 10.6f, 0) });
        for (var i = 0; i < 4; i++)
        {
            var spot = at + new Vector3(10 + i % 2 * 11, 0, -4 + i / 2 * 12);
            Solid(room, new BoxMesh { Size = new Vector3(7, 3.6f, 6) }, wall, spot + Vector3.Up * 1.8f, new BoxShape3D { Size = new Vector3(7, 3.6f, 6) });
            room.AddChild(new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(7.8f, 2.4f, 6.8f) }, MaterialOverride = wood, Position = spot + Vector3.Up * 4.8f });
        }
        SeaChest(room, at + new Vector3(0, 0, 2.2f), false);
        // Its colonists are of the dark, not of Tristinwold: this world's own people, come in under the banner.
        var folk = StarPeoples.Of(w);
        for (var i = 0; i < 5; i++) StarFolk(room, folk, 20 + i, at + new Vector3(5 + i % 3 * 7, 0, 3 + i / 3 * 9 - i % 2 * 2), 0.8f + i * 1.4f);
        Sign3D(room, at + Vector3.Up * 13.5f, mine ? $"Your colony on {w.Name}\nits people: {folk.Name}\n(E at the strongbox)" : $"{owner}'s colony\nits people: {folk.Name}", mine ? "#a8d0ff" : "#e0a8d0", 36);
    }

    Vector3 ColonyBoxAt => _starHeartAt + new Vector3(12, 0, 10.2f);

    // ---- what E does ---------------------------------------------------------------------------------------------------

    (string Verb, Action Act)? VoidAction(Vector3 pos)
    {
        var book = _standing.Void;
        if (_indoors is { Kind: OrbitalKind } ring)
        {
            if (Flat2(pos, _orbitalDeskAt) < 4.5f) return ("speak to your steward", OrbitalTalk);
            if (Flat2(pos, _orbitalChargeAt) < 4) return ($"fill {_sea.ShipName}'s fire at the ether-boiler", () => ChargeSteam("The ring's ether-boiler roars, and"));
            if (Flat2(pos, ring.WayOut) < 3.5f) return ($"go aboard {_sea.ShipName} and cast off", () => { EnterVoid(null); Save(); });
            return null;
        }
        if (_indoors is not { Kind: FarWorldKind } || _starWorld is not { } w) return null;
        if (Flat2(pos, _starShipAt) < 13) return ($"go aboard {_sea.ShipName} and take her up", TakeOff);
        foreach (var (at, n) in _starCaches)
            if (Flat2(pos, at) < 2.8f)
                return book.Opened.Contains($"{w.Id}:{n}") ? ("an old cache, empty", () => _hud.Toast("You've had what was in it.", 3)) : ("open the old cache", () => OpenCache(w, n));
        var owner = ClaimOn(w);
        if (owner == _player.Company && Flat2(pos, ColonyBoxAt) < 4) return ("your colony's strongbox", () => ColonyBox(w));
        if (Flat2(pos, _starHeartAt) < 6.5f) return (owner is not null ? $"{owner}'s colony" : w.Kind switch
        {
            StarWorldKind.Barren => "the cairn",
            StarWorldKind.Inhabited => "speak to the elder",
            StarWorldKind.Colonised => "speak to the factor",
            _ => "speak to the herald",
        }, () => HeartTalk(w));
        return null;
    }

    void OpenCache(StarWorld w, int n)
    {
        var book = _standing.Void;
        if (book.Opened.Contains($"{w.Id}:{n}")) return;
        book.Opened.Add($"{w.Id}:{n}");
        if (book.Opened.Count > 900) book.Opened.RemoveRange(0, book.Opened.Count - 900);
        var (crowns, items) = TheVoid.Cache(w, n);
        _player.Crowns += crowns;
        foreach (var (id, count) in items) _player.Pack.Add(id, count);
        Sound.Ui("coin");
        _hud.Toast($"Sealed with a metal you've never seen, and older than your whole world's roads: {crowns:N0} crowns' worth of coin nobody mints any more, {string.Join(", ", items.Select(i => Items.Count(i.Id, i.N).ToLowerInvariant()))}.", 8);
        Save();
    }

    /// <summary>What the hero carries that the dark's ports will buy, and what it's worth there.</summary>
    static readonly string[] DarkGoods = ["star_metal", "void_relic", "imperial_seal"];

    int DarkGoodsWorth(double rate) => (int)DarkGoods.Sum(id => _player.Pack.Count(id) * (Items.Get(id)?.Value ?? 0) * rate);

    void SellDarkGoods(double rate, string who)
    {
        var worth = DarkGoodsWorth(rate);
        if (worth <= 0) { _hud.Talk(who, "\"You've nothing I deal in. Star-metal, relics of the dark, an imperial seal if you've the nerve: bring me those.\"", ("Then I'll go and find some.", _hud.EndTalk)); return; }
        foreach (var id in DarkGoods.Where(id => _player.Pack.Count(id) > 0)) _player.Pack.Take(id, _player.Pack.Count(id));
        _player.Crowns += worth;
        Sound.Ui("coin");
        _hud.EndTalk();
        _hud.Toast($"Weighed, argued over, and paid for: {worth:N0} crowns.", 6);
        Save();
    }

    void HeartTalk(StarWorld w)
    {
        var book = _standing.Void;
        var owner = ClaimOn(w);
        if (owner == _player.Company) { ColonyBox(w); return; }
        if (owner is not null)
        {
            _hud.Toast($"{owner}'s colony. Their people nod to you, and keep an eye on you. Nothing on this world is yours.", 6);
            return;
        }
        var cost = TheVoid.ColonyCost(w.Kind);
        var welcome = book.Welcome.Contains(w.Id);
        switch (w.Kind)
        {
            case StarWorldKind.Barren:
                _hud.Talk("A bare world", $"Dust to the horizon, and not a track in it but your own. Nobody owns {w.Name}. Stores, tools and people enough to last till they can feed themselves would come to {cost:N0} crowns; after that it would send home about {TheVoid.Income(w.Kind)} a day.",
                    ($"Plant a colony here. ({cost:N0} crowns)", () => Found(w, cost)), ("Not yet.", _hud.EndTalk));
                break;
            case StarWorldKind.Inhabited:
                _hud.Talk("The elder", $"It is taller than you, and it has been waiting since your ship came down. It draws in the dust: your ship; its people's fires; a line between them. It will give you the land on your side of the line, for a gift worth giving. ({cost:N0} crowns' worth; a colony here would send home about {TheVoid.Income(w.Kind)} a day.)",
                    ($"Give the gift, and plant a colony beside them. ({cost:N0} crowns)", () => Found(w, cost)), ("Not yet.", _hud.EndTalk));
                break;
            case StarWorldKind.Colonised:
                _hud.Talk("The factor", $"\"Off the green world, are you? We'd heard somebody there had got a ship up at last. {w.Name}'s a free port: I buy what comes out of the dark, half as much again as you'd get at home. And if it's land you're after, the governor sells charters: {cost:N0} crowns, your own quarter, your own flag.\"",
                    ($"Sell what you've brought out of the dark. ({DarkGoodsWorth(1.5):N0} crowns)", () => SellDarkGoods(1.5, "The factor")),
                    ($"Buy a charter, and plant a colony. ({cost:N0} crowns)", () => Found(w, cost)), ("Not yet.", _hud.EndTalk));
                break;
            default:
                if (_seatFight) { _hud.Toast("The herald has gone. The legions haven't.", 4); return; }
                if (!welcome)
                    _hud.Talk("The Legate's herald", $"\"You stand on {w.Name}, a seat of the Throne, before the Legate and eight cohorts. Landing here is {TheVoid.Tariff} crowns. Trading here is by the Legate's leave. Staying here is not offered. State your business.\"",
                        ($"Pay the landing tariff. ({TheVoid.Tariff} crowns)", () =>
                        {
                            if (_player.Crowns < TheVoid.Tariff) { _hud.Talk("The Legate's herald", "\"You haven't it. Then you haven't landed. Go.\"", ("Go.", _hud.EndTalk)); return; }
                            _player.Crowns -= TheVoid.Tariff;
                            book.Welcome.Add(w.Id);
                            Save();
                            HeartTalk(w);
                        }),
                        ("\"I've come for the seat.\"", () => SeatFight(w)), ("Say nothing, and go back to the ship.", _hud.EndTalk));
                else
                    _hud.Talk("The Legate's herald", "\"Your tariff is paid. The Throne's factors buy what comes out of the dark at twice what your own world would give you. You may not settle.\"",
                        ($"Sell what you've brought out of the dark. ({DarkGoodsWorth(2):N0} crowns)", () => SellDarkGoods(2, "The Legate's herald")),
                        ("\"I've come for the seat.\"", () => SeatFight(w)), ("Not yet.", _hud.EndTalk));
                break;
        }
    }

    /// <summary>A colony planted: the hero's, and the world knows it.</summary>
    void Found(StarWorld w, int cost, bool seat = false)
    {
        _hud.EndTalk();
        var book = _standing.Void;
        if (ClaimOn(w) is not null) return;
        if (_player.Crowns < cost) { _hud.Toast($"That wants {cost:N0} crowns, and you've {_player.Crowns:N0}.", 5); return; }
        _player.Crowns -= cost;
        book.Colonies[w.Id] = new StarColony { World = w.Id, Name = w.Name, Kind = w.Kind, Founded = _city.Day, Collected = _city.Day };
        DoCity(CityAction.VoidClaim(w.Id, w.Name, _player.Company, seat));
        if (_indoors is { Kind: FarWorldKind } room) RaiseColony(room, w, _player.Company);
        GainXp(400 + 50 * _player.Hero.Level);
        Repute.Deed(5, null);
        Sound.Ui("quest");
        _hud.Banner($"A COLONY ON {w.Name.ToUpperInvariant()}", seat
            ? $"The Throne's banners come down and yours goes up. What the legions taxed, your people keep: about {TheVoid.Income(w.Kind)} crowns a day of it finds its way into your strongbox."
            : $"Your banner goes up over ground no banner of your world has ever flown on. Its strongbox will fill by about {TheVoid.Income(w.Kind)} crowns a day: come back for it, or count it from an orbital colony.", 10);
        Save();
    }

    void ColonyBox(StarWorld w)
    {
        var book = _standing.Void;
        if (!book.Colonies.TryGetValue(w.Id, out var c)) return;
        var (day, place) = (_city.Day, TheVoid.ColonyPost(w.Id));
        var due = TheVoid.Takings(c, day);
        var crew = CrewAt(place);
        var rate = $"{TheVoid.Income(c.Kind) * (1 + TheVoid.CrewShare * crew):0} a day";
        var hands = crew == 0 ? $"Nobody of your company crews it: each one left here adds {CrewGain(1)} to what it takes, up to {TheVoid.MostColonyCrew} of them."
            : $"{crew} of your company crew it, and it takes {CrewGain(crew)} more for it.";
        var options = new List<(string, Action)>
        {
            due > 0 ? ($"Take the takings. ({due:N0} crowns)", () => { TheVoid.Emptied(c, day); _player.Crowns += due; Sound.Ui("coin"); _hud.EndTalk(); _hud.Toast($"{due:N0} crowns out of the strongbox.", 5); Save(); }) : ("Leave it to fill.", _hud.EndTalk),
        };
        if (HeroChests.Later(HeroChests.StarPlace(w.Id))) options.Add(("Open your chest here.", () => OpenChest(HeroChests.StarPlace(w.Id), () => ColonyBox(w)))); // a chest of the hero's own beside the strongbox
        options.AddRange(CrewTalk(place));
        if (SteamToCharge) options.Add(($"Have them fill {_sea.ShipName}'s fire from the colony's stores.", () => ChargeSteam($"Your people on {w.Name} bring up coal by the barrow, and")));
        options.Add(("Not yet.", _hud.EndTalk));
        _hud.Talk($"Your colony on {w.Name}", (due > 0 ? $"Founded on day {c.Founded}. There's {due:N0} crowns in the strongbox ({rate}; it holds a month's)." : $"Founded on day {c.Founded}. The strongbox is empty: it fills by {rate}.") + " " + hands,
            [.. options]);
    }

    /// <summary>"I've come for the seat." The herald runs, the ranks close, and the Legate gets up out of his chair.</summary>
    void SeatFight(StarWorld w)
    {
        _hud.EndTalk();
        if (_seatFight || _indoors is not { Kind: FarWorldKind }) return;
        _seatFight = true;
        _standing.Void.Welcome.Remove(w.Id);
        foreach (var g in _starGuards.Where(IsInstanceValid)) g.QueueFree();
        _starGuards.Clear();
        var stage = Indoors.StageAt;
        var danger = Northwood.DangerFor(w.Level);
        var people = StarPeoples.Of(w); // the same soldiers who stood guard, now fighting
        Enemy Foe(string kind, int n, Vector3 at)
        {
            var e = Enemy.Create(Bestiary.Get(kind), at, danger, make: () => StarBody(people, n, kind == TheVoid.Legate ? 1.6f : 1.1f, kind == TheVoid.Legate ? LegateGilt : LegionGilt));
            (e.Faction, e.Roam) = (Outlander, 6);
            AddEnemy(e);
            _starFoes.Add(e);
            e.Provoke(_player);
            return e;
        }
        for (var i = 0; i < 8; i++) Foe("star_legionary", 10 + i, stage + new Vector3(-17.5f + i * 5, 0.6f, -34));
        _legate = Foe(TheVoid.Legate, 20, stage + new Vector3(0, 1.9f, -63));
        Sound.Ui("quest");
        _hud.Banner("THE SEAT", "The herald drops his staff and runs. Eight shields come down as one, and behind them the Legate stands up out of his chair, and he is not small.", 8);
    }

    /// <summary>Something put down on another world: if it's the Legate, the seat is fallen and the world is the hero's.</summary>
    void VoidSlain(Enemy e)
    {
        if (e != _legate || _starWorld is not { } w) return;
        _legate = null;
        _seatFight = false;
        var book = _standing.Void;
        if (!book.Seats.Contains(w.Id)) book.Seats.Add(w.Id);
        foreach (var f in _starFoes.Where(f => IsInstanceValid(f) && f.State != EnemyState.Dead)) f.QueueFree(); // the legions, with nobody to fight for, are gone to their ships
        _starFoes.Clear();
        GainXp(900 + 110 * _player.Hero.Level);
        Found(w, 0, seat: true);
    }

    void TendStarWorld(double delta)
    {
        if ((_starTick -= delta) > 0) return;
        _starTick = 0.5;
        if (_indoors is { Kind: OrbitalKind }) { TendStarCrew(); _hud.HellsLine("Your orbital colony, over the world"); return; }
        if (_indoors is not { Kind: FarWorldKind } || _starWorld is not { } w) return;
        TendStarCrew(); // whoever of the company crews the hero's colony here, by its strongbox
        var pos = _player.GlobalPosition;
        if (pos.Y < Indoors.StageAt.Y - 20) { _player.GlobalPosition = _starShipAt + new Vector3(11, 0.6f, 0); _player.Velocity = Vector3.Zero; }
        // The Legate down by anyone's hand (a companion's, a summons'): the seat's fallen all the same.
        if (_seatFight && _legate is { } fallen && (!IsInstanceValid(fallen) || fallen.State == EnemyState.Dead)) VoidSlain(fallen);
        _starFoes.RemoveAll(e => !IsInstanceValid(e));
        if (!_player.Downed)
            foreach (var e in _starFoes)
                if (e.State == EnemyState.Idle && Flat2(e.GlobalPosition, pos) < (_seatFight ? 200 : 20)) e.Provoke(_player);
        var owner = ClaimOn(w);
        _hud.HellsLine($"{w.Name}, out in the dark\n{(owner is null ? char.ToUpperInvariant(w.What[0]) + w.What[1..] : owner == _player.Company ? "Your colony" : $"{owner}'s colony")}, about level {w.Level}");
    }

    // ---- the orbital colony --------------------------------------------------------------------------------------------

    public const float OrbitalWide = 52, OrbitalDeep = 68, OrbitalHigh = 7;
    /// <summary>The ring's rooms, for its map and the self-test: what each is called, its middle and its size (metres from the ring's own middle).</summary>
    readonly List<(string Name, Vector2 At, Vector2 Size)> _orbitalRooms = [];
    /// <summary>Where the ring's crew stand, one to a station (see StarCrewLife).</summary>
    readonly List<Vector3> _orbitalPosts = [];
    Vector3 _orbitalChargeAt;

    /// <summary>
    /// The ring's inside: a hull of plate and ribs a good deal bigger than any ship that ties up to it. A walk runs its
    /// whole length from the lock to the gallery over the world, and three rooms open off each side of it: the charging
    /// hall (the ether-boiler that fills a ship's fire) and the crew's quarters by the lock, the mess and the counting
    /// room amidships, the chart room and the stores forward.
    /// </summary>
    public void FurnishOrbital(Indoors room)
    {
        var stage = Indoors.StageAt;
        const float W = OrbitalWide, D = OrbitalDeep, H = OrbitalHigh, Walk = 7, DoorWide = 3.2f, DoorHigh = 3.4f, Gallery = 6;
        City.ShutOutSky(new Color("#aab4c6"), 0.62f, 0);
        var ship = _sea.ShipName is { Length: > 0 } named ? named : "your ship";
        _orbitalRooms.Clear();
        _orbitalPosts.Clear();
        static StandardMaterial3D Metal(string hex, float rough, float metal) => new() { AlbedoColor = new Color(hex), Roughness = rough, Metallic = metal };
        var plate = Metal("#7f8993", 0.45f, 0.35f);
        var deck = Metal("#474e57", 0.62f, 0.3f);
        var rib = Metal("#59626d", 0.5f, 0.45f);
        var grate = Metal("#8d969e", 0.4f, 0.4f);
        var iron = Metal("#2e3238", 0.55f, 0.5f);
        var brass = Metal("#b08a3a", 0.35f, 0.6f);
        var copper = Metal("#b0683a", 0.4f, 0.55f);
        var wood = new StandardMaterial3D { AlbedoColor = new Color("#6a4a30"), Roughness = 0.8f };
        var cloth = new StandardMaterial3D { AlbedoColor = new Color("#7a3030"), Roughness = 0.9f };
        var night = new StandardMaterial3D { AlbedoColor = new Color("#04060e"), Roughness = 0.1f, Metallic = 0.4f };
        var world = new StandardMaterial3D { AlbedoColor = new Color("#3a6aa8"), EmissionEnabled = true, Emission = new Color("#2a5a9a"), EmissionEnergyMultiplier = 1.2f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        var ether = new StandardMaterial3D { AlbedoColor = new Color("#7ae0ff"), EmissionEnabled = true, Emission = new Color("#4ac8ff"), EmissionEnergyMultiplier = 2.2f };
        var ember = new StandardMaterial3D { AlbedoColor = new Color("#ffb040"), EmissionEnabled = true, Emission = new Color("#ff6a10"), EmissionEnergyMultiplier = 2.2f };
        void Box(Vector3 at, Vector3 size, Material m) => Solid(room, new BoxMesh { Size = size }, m, stage + at, new BoxShape3D { Size = size });
        void Trim(Vector3 at, Vector3 size, Material m) => room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = stage + at });
        void Drum(Vector3 at, float radius, float high, Material m) =>
            Solid(room, new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = high, RadialSegments = 20 }, m, stage + at, new CylinderShape3D { Radius = radius, Height = high });
        // A round thing lying along x or z, or standing: a pipe, a band, a port's rim. Nothing to walk into.
        void Round(Vector3 at, float radius, float length, Material m, char along = 'y') => room.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = radius, BottomRadius = radius, Height = length, RadialSegments = 20 }, MaterialOverride = m, Position = stage + at,
            RotationDegrees = along == 'x' ? new Vector3(0, 0, 90) : along == 'z' ? new Vector3(90, 0, 0) : Vector3.Zero,
        });
        void Lamp(Vector3 at, string hex = "#ffe2b0", float energy = 1.5f, float reach = 17) => room.AddChild(Lairfolk.Placed(Lairfolk.Light(hex, energy, reach), stage + at));

        // The hull: deck, overhead and four walls of plate.
        Box(new Vector3(0, -0.1f, 0), new Vector3(W, 0.2f, D), deck);
        Box(new Vector3(0, H + 0.1f, 0), new Vector3(W, 0.2f, D), plate);
        foreach (var s in new[] { -1f, 1f })
        {
            Box(new Vector3(s * (W / 2 + 0.1f), H / 2, 0), new Vector3(0.2f, H, D), plate);
            Box(new Vector3(0, H / 2, s * (D / 2 + 0.1f)), new Vector3(W + 0.4f, H, 0.2f), plate);
            Trim(new Vector3(s * (W / 2 - 0.06f), 0.25f, 0), new Vector3(0.12f, 0.12f, D), brass); // a seam of brass along the foot of the hull
        }
        // Her ribs: a frame every four metres, up both sides and across the overhead; and the seams of her plates, along the hull and across the deck.
        for (var z = -D / 2 + 2; z < D / 2; z += 4)
        {
            Trim(new Vector3(0, H - 0.18f, z), new Vector3(W, 0.36f, 0.3f), rib);
            Trim(new Vector3(0, 0.006f, z + 2), new Vector3(W, 0.012f, 0.08f), iron);
            foreach (var s in new[] { -1f, 1f })
            {
                Trim(new Vector3(s * (W / 2 - 0.15f), H / 2, z), new Vector3(0.3f, H, 0.3f), rib);
                foreach (var e in new[] { -1f, 1f }) Trim(new Vector3(s * Walk + e * 0.2f, (H + DoorHigh + 0.3f) / 2, z), new Vector3(0.12f, H - DoorHigh - 0.3f, 0.22f), rib); // and down both faces of the bulkheads along the walk, to the door heads
            }
        }
        foreach (var s in new[] { -1f, 1f })
            foreach (var y in new[] { 1.5f, 4.9f })
            {
                Trim(new Vector3(s * (W / 2 - 0.04f), y, 0), new Vector3(0.08f, 0.07f, D), rib);
                foreach (var e in new[] { -1f, 1f }) Trim(new Vector3(s * Walk + e * 0.17f, 4.9f, 0), new Vector3(0.06f, 0.07f, D), rib);
            }
        // The walk: grating from the lock to the gallery, a pipe run overhead, and lamps along it.
        Trim(new Vector3(0, 0.012f, 0), new Vector3(3.6f, 0.024f, D - 1), grate);
        foreach (var x in new[] { -5.6f, 5.6f }) Round(new Vector3(x, H - 0.75f, 0), 0.16f, D - 0.6f, copper, 'z');
        foreach (var z in new[] { -22f, 0f, 22f }) Lamp(new Vector3(0, H - 0.9f, z), "#fff0d0", 1.4f, 16);
        _orbitalRooms.Add(("The walk", new Vector2(0, Gallery / 2), new Vector2(Walk * 2, D - Gallery)));

        // Three rooms a side: a bulkhead onto the walk with a brass-framed doorway, a bulkhead between each and the next, two ports in the hull.
        (string Name, float Side, float Z0, float Z1)[] rooms =
        [
            ("The charging hall", 1, 10, D / 2), ("The crew's quarters", -1, 10, D / 2),
            ("The mess", 1, -12, 10), ("The counting room", -1, -12, 10),
            ("The chart room", 1, -D / 2, -12), ("The stores", -1, -D / 2, -12),
        ];
        foreach (var (name, s, z0, z1) in rooms)
        {
            var (mid, x, middle) = ((z0 + z1) / 2, s * Walk, s * (Walk + W / 2) / 2);
            Box(new Vector3(x, H / 2, (z0 + mid - DoorWide / 2) / 2), new Vector3(0.3f, H, mid - DoorWide / 2 - z0), plate);
            Box(new Vector3(x, H / 2, (mid + DoorWide / 2 + z1) / 2), new Vector3(0.3f, H, z1 - mid - DoorWide / 2), plate);
            Box(new Vector3(x, (DoorHigh + H) / 2, mid), new Vector3(0.3f, H - DoorHigh, DoorWide), plate);
            foreach (var e in new[] { -1f, 1f }) Trim(new Vector3(x, DoorHigh / 2, mid + e * (DoorWide / 2 + 0.06f)), new Vector3(0.42f, DoorHigh, 0.12f), brass);
            Trim(new Vector3(x, DoorHigh + 0.06f, mid), new Vector3(0.42f, 0.12f, DoorWide + 0.24f), brass);
            var sign = Sign3D(room, stage + new Vector3(x - s * 0.24f, DoorHigh + 0.75f, mid), name, "#ffe0a0", 22);
            (sign.Billboard, sign.Rotation) = (BaseMaterial3D.BillboardModeEnum.Disabled, new Vector3(0, -s * Mathf.Pi / 2, 0)); // lettered on the bulkhead, to be read from the walk
            if (z0 > -D / 2) Box(new Vector3(middle, H / 2, z0), new Vector3(W / 2 - Walk, H, 0.3f), plate);
            foreach (var pz in new[] { mid - 4.5f, mid + 4.5f })
            {
                Round(new Vector3(s * (W / 2 - 0.1f), 2.8f, pz), 1.35f, 0.12f, brass, 'x');
                Round(new Vector3(s * (W / 2 - 0.12f), 2.8f, pz), 1.12f, 0.14f, s < 0 && z0 < 0 && z1 > 0 && pz < mid ? world : night, 'x'); // from the counting room, the world
            }
            Lamp(new Vector3(middle, H - 1.2f, mid));
            _orbitalRooms.Add((name, new Vector2(middle, mid), new Vector2(W / 2 - Walk, z1 - z0)));
        }

        // The gallery, forward: a long window on the dark with the world in it, and a rail to lean on.
        Trim(new Vector3(0, 3.1f, -D / 2 + 0.04f), new Vector3(Walk * 2 - 1.2f, 4.2f, 0.08f), night);
        foreach (var e in new[] { -1f, 1f }) Trim(new Vector3(e * (Walk - 0.6f), 3.1f, -D / 2 + 0.1f), new Vector3(0.24f, 4.4f, 0.16f), brass);
        foreach (var y in new[] { 0.95f, 5.25f }) Trim(new Vector3(0, y, -D / 2 + 0.1f), new Vector3(Walk * 2 - 1.2f, 0.24f, 0.16f), brass);
        Round(new Vector3(-2.2f, 3.2f, -D / 2 + 0.1f), 1.7f, 0.06f, world, 'z');
        Box(new Vector3(0, 1.0f, -D / 2 + 1.9f), new Vector3(Walk * 2 - 2, 0.12f, 0.12f), brass);
        foreach (var x in new[] { -5.6f, -2.8f, 0f, 2.8f, 5.6f }) Trim(new Vector3(x, 0.5f, -D / 2 + 1.9f), new Vector3(0.1f, 1, 0.1f), brass);
        Sign3D(room, stage + new Vector3(0, 5.9f, -D / 2 + 0.6f), "The gallery", "#ffe0a0", 22);
        _orbitalRooms.Add(("The gallery", new Vector2(0, -D / 2 + Gallery / 2), new Vector2(Walk * 2, Gallery)));

        // The lock, aft: an iron door in a brass frame.
        Trim(new Vector3(0, 1.6f, D / 2 - 0.03f), new Vector3(2.6f, 3.2f, 0.1f), iron);
        foreach (var e in new[] { -1f, 1f }) Trim(new Vector3(e * 1.4f, 1.7f, D / 2 - 0.06f), new Vector3(0.2f, 3.4f, 0.16f), brass);
        Trim(new Vector3(0, 3.4f, D / 2 - 0.06f), new Vector3(3, 0.2f, 0.16f), brass);
        Round(new Vector3(0, 1.6f, D / 2 - 0.1f), 0.42f, 0.08f, brass, 'z'); // its wheel
        Sign3D(room, room.WayOut + new Vector3(0, 4.1f, -0.6f), $"The lock\n(E: aboard {ship}, and cast off)", "#ffe0a0", 26);

        // The charging hall: the ether-boiler, banded in brass, its core alight; pipes off it to the lock; its board of dials; a coal bunker.
        var boiler = new Vector3(18, 0, 22);
        Drum(boiler + Vector3.Up * 2.5f, 2.6f, 5, copper);
        foreach (var y in new[] { 0.9f, 2.5f, 4.1f }) Round(boiler + Vector3.Up * y, 2.68f, 0.26f, brass);
        room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.95f, Height = 1.9f }, MaterialOverride = ether, Position = stage + boiler + Vector3.Up * 5.5f });
        Lamp(boiler + new Vector3(-3.4f, 4.6f, 0), "#7ae0ff", 1.3f, 10);
        Round(boiler + new Vector3(0, 4.4f, 6.6f), 0.3f, 8, copper, 'z');
        Round(boiler + new Vector3(-6.6f, 5.4f, 0), 0.24f, 8.4f, copper, 'x');
        Box(new Vector3(12.6f, 0.6f, 22), new Vector3(0.9f, 1.2f, 3), iron);
        foreach (var z in new[] { 21f, 22f, 23f }) Round(new Vector3(12.6f, 1.24f, z), 0.3f, 0.06f, z == 22 ? ether : brass);
        Box(new Vector3(23.6f, 0.9f, 13), new Vector3(3.6f, 1.8f, 4), iron);
        _orbitalChargeAt = stage + new Vector3(11, 0, 22);
        Sign3D(room, stage + new Vector3(12.6f, 3.3f, 22), $"The ether-boiler\n(E: fill {ship}'s fire)", "#bff0ff", 24);

        // The crew's quarters: bunks two high along the hull, and lockers.
        foreach (var z in new[] { 14.5f, 22f, 29.5f })
        {
            Box(new Vector3(-24.4f, 0.35f, z), new Vector3(2.2f, 0.7f, 4.2f), iron);
            Trim(new Vector3(-24.4f, 0.78f, z), new Vector3(2, 0.16f, 4), cloth);
            Trim(new Vector3(-24.4f, 2.2f, z), new Vector3(2.2f, 0.14f, 4.2f), iron);
            Trim(new Vector3(-24.4f, 2.35f, z), new Vector3(2, 0.16f, 4), cloth);
            foreach (var e in new[] { -1f, 1f }) Trim(new Vector3(-23.35f, 1.3f, z + e * 2.05f), new Vector3(0.1f, 2.6f, 0.1f), brass);
        }
        foreach (var x in new[] { -12f, -14f, -16f, -18f }) Box(new Vector3(x, 1.1f, 10.6f), new Vector3(1.6f, 2.2f, 0.8f), rib);

        // The mess: two long tables with their benches, and the galley stove.
        foreach (var x in new[] { 13.5f, 20f })
        {
            Box(new Vector3(x, 0.85f, -1), new Vector3(1.3f, 0.14f, 7), wood);
            foreach (var z in new[] { -4f, 2f }) Trim(new Vector3(x, 0.4f, z), new Vector3(0.9f, 0.8f, 0.16f), iron);
            foreach (var e in new[] { -1f, 1f }) Box(new Vector3(x + e * 1.15f, 0.25f, -1), new Vector3(0.45f, 0.5f, 6.6f), wood);
        }
        Box(new Vector3(24.6f, 0.6f, -10.2f), new Vector3(2.2f, 1.2f, 1.4f), iron);
        Trim(new Vector3(23.48f, 0.5f, -10.2f), new Vector3(0.06f, 0.4f, 0.8f), ember);
        Round(new Vector3(24.6f, 4, -10.6f), 0.2f, 5.8f, iron);

        // The counting room: the steward's desk across from the door, the strongbox, and the ledgers.
        _orbitalDeskAt = stage + new Vector3(-16.5f, 0, -1);
        Solid(room, new BoxMesh { Size = new Vector3(1.5f, 1.1f, 4.4f) }, wood, _orbitalDeskAt + Vector3.Up * 0.55f, new BoxShape3D { Size = new Vector3(1.5f, 1.1f, 4.4f) });
        StandIn(room, "townsfolk", _orbitalDeskAt + new Vector3(-1.7f, 0, 0), Mathf.Pi / 2);
        Box(new Vector3(-24.2f, 0.6f, 6), new Vector3(1.8f, 1.2f, 1.4f), iron);
        foreach (var e in new[] { -0.5f, 0.5f }) Trim(new Vector3(-24.2f + e, 0.6f, 6), new Vector3(0.14f, 1.26f, 1.46f), brass);
        Box(new Vector3(-16.5f, 1.3f, -11.5f), new Vector3(9, 2.6f, 0.6f), wood);
        Sign3D(room, _orbitalDeskAt + Vector3.Up * 3.6f, "Your steward\n(E: the takings, the crew)", "#ffe0a0", 26);

        // The chart room: a round table with the dark laid out on it in light, and the world turning over it.
        Drum(new Vector3(16.5f, 0.45f, -23), 2.3f, 0.9f, rib);
        Round(new Vector3(16.5f, 0.93f, -23), 2.05f, 0.05f, new StandardMaterial3D { AlbedoColor = new Color("#0c1a34"), EmissionEnabled = true, Emission = new Color("#16346a"), EmissionEnergyMultiplier = 1.4f });
        room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.55f, Height = 1.1f }, MaterialOverride = world, Position = stage + new Vector3(16.5f, 1.9f, -23) });
        foreach (var (dx, dz) in new[] { (1.1f, -0.6f), (-0.8f, 1.2f), (-1.3f, -0.9f), (0.4f, 1.5f) })
            room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.09f, Height = 0.18f }, MaterialOverride = ether, Position = stage + new Vector3(16.5f + dx, 1.05f, -23 + dz) });

        // The stores: crates stacked along the hull, and casks.
        var stack = 0;
        foreach (var z in new[] { -31f, -28f, -25f, -22f, -19f, -16f })
        {
            Box(new Vector3(-24.2f, 0.8f, z), new Vector3(2.4f, 1.6f, 2.2f), wood);
            if (stack++ % 2 == 0) Box(new Vector3(-24.3f, 2.3f, z), new Vector3(1.8f, 1.4f, 1.8f), wood);
            foreach (var e in new[] { -0.7f, 0.7f }) Trim(new Vector3(-23.0f, 0.8f, z + e), new Vector3(0.05f, 1.6f, 0.14f), iron);
        }
        foreach (var x in new[] { -18.5f, -17.2f, -15.9f }) Drum(new Vector3(x, 0.6f, -32.6f), 0.55f, 1.2f, wood);

        // Where the crew stand: by the boiler's board, at the chart table, in the stores, by the lock, in the mess, at the gallery rail.
        foreach (var at in new[] { new Vector3(11, 0, 25), new Vector3(13.2f, 0, -20.6f), new Vector3(-12, 0, -18), new Vector3(3.3f, 0, 28), new Vector3(10.4f, 0, 4.5f), new Vector3(-3.2f, 0, -30.4f) })
            _orbitalPosts.Add(stage + at);
    }

    void OrbitalTalk()
    {
        var book = _standing.Void;
        var day = _city.Day;
        var ring = TheVoid.OrbitalTakings(book, day);
        var far = book.Colonies.Values.Sum(c => TheVoid.Takings(c, day));
        var lines = book.Colonies.Values.Count == 0 ? "You've no colonies out in the dark yet."
            : string.Join(" ", book.Colonies.Values.OrderBy(c => c.Founded).Take(8).Select(c => $"{c.Name}: {TheVoid.Takings(c, day):N0}."));
        var crew = CrewAt(TheVoid.OrbitalPost);
        var hands = crew == 0 ? $"Nobody of your company crews the ring. Leave me some: each adds {CrewGain(1)} to what it takes, and I've work for {TheVoid.MostOrbitalCrew}."
            : $"{crew} of your company crew the ring, and it takes {CrewGain(crew)} more for it.";
        var options = new List<(string, Action)>
        {
            ring + far > 0 ? ($"Take all of it. ({ring + far:N0} crowns)", () =>
            {
                TheVoid.OrbitalEmptied(book, day);
                foreach (var c in book.Colonies.Values) TheVoid.Emptied(c, day);
                _player.Crowns += ring + far;
                Sound.Ui("coin");
                _hud.EndTalk();
                _hud.Toast($"{ring + far:N0} crowns, counted out across the desk.", 6);
                Save();
            }) : ("Leave it to fill.", _hud.EndTalk),
        };
        options.AddRange(CrewTalk(TheVoid.OrbitalPost));
        if (SteamToCharge) options.Add(($"Fill {_sea.ShipName}'s fire from the ether-boiler.", () => ChargeSteam("The ring's ether-boiler roars, and")));
        options.Add(("Rest a while.", () => { _player.Stats.Heal(1e9); _hud.EndTalk(); _hud.Toast("A bunk, a meal, and the world going round under the port. You're whole again.", 5); }));
        options.Add(("Not yet.", _hud.EndTalk));
        _hud.Talk("Your steward", $"\"The ring's own takings stand at {ring:N0} crowns ({TheVoid.OrbitalIncome * (1 + TheVoid.CrewShare * crew):0} a day). The colonies' ships put in here on their way home, so I've their strongboxes on my books as well. {lines} {hands}\"",
            [.. options]);
    }

    public void LeftTheVoid(string kind)
    {
        foreach (var e in _starFoes.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) e.QueueFree();
        _starFoes.Clear();
        _starGuards.Clear();
        _starCaches.Clear();
        (_legate, _seatFight) = (null, false);
        DismissStarCrew();
        _voidWorlds.Clear();
        _voidStations.Clear();
        EndReaving();
        if (kind == VoidKind)
        {
            _inside = null;
            _player.Camera.CullMask |= FarNames;
            foreach (var c in _companions.Where(IsInstanceValid)) c.Visible = true; // whoever was below while she flew
        }
        (_voidHome, _voidHomeLabel, _voidDust, _voidNear) = (null, null, null, null);
        _hud.HellsLine(null);
    }

    // ---- for the self-test ----
    public void TryAscendForTest() { if (_vessel is { } ship) TryAscend(ship); }
    public VoidBook VoidBookForTest => _standing.Void;
    public string? VoidNearForTest => _voidNear;
    public IReadOnlyCollection<string> VoidWorldsForTest => _voidWorlds.Keys;
    public Vector3? VoidWorldDrawnForTest(string id) => _voidWorlds.TryGetValue(id, out var w) ? w.Ball.GlobalPosition : null;
    public bool VoidStationDrawnForTest(string owner) => _voidStations.ContainsKey(owner);
    public void TendVoidForTest() { _voidTick = 0; _starTick = 0; _hulkTick = 0; TendVoid(0.01); }
    public (string Verb, Action Act)? VoidActionForTest(Vector3 at) => VoidAction(at);
    public (string Verb, Action Act)? VoidHelmActionForTest() => VoidNearAction();
    public (string Verb, Action Act)? VoidWheelForTest() => VoidHelmAction();
    public StarWorld? StarWorldForTest => _starWorld;
    public Vector3 StarShipForTest => _starShipAt;
    public Vector3 StarHeartForTest => _starHeartAt;
    public Vector3 ColonyBoxForTest => ColonyBoxAt;
    public Vector3 OrbitalDeskForTest => _orbitalDeskAt;
    public void DockOrbitalForTest() => DockOrbital();
    public IReadOnlyList<Enemy> StarFoesForTest => _starFoes;
    public IReadOnlyList<(Vector3 At, int N)> StarCachesForTest => _starCaches;
    public Enemy? LegateForTest => _legate;
    public void VoidSlainForTest(Enemy e) => VoidSlain(e);
    public static Vector3 OrbitalAtForTest(string owner) => OrbitalAt(owner);
}
