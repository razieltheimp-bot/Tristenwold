using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The Sunken Gate: a doorway far too big for anything that walks, of a stone older than the sea over it, with a sheet
/// of standing water in it that doesn't fall. One stands at the end of every sea trench; its twin stands on the beach
/// of the Elderwild.
/// </summary>
public static class SunkenGate
{
    /// <summary>Builds one, its opening facing along its own z. At <paramref name="scale"/> 1 the opening is twenty-two metres wide and seventeen high.</summary>
    public static Node3D Build(Node3D parent, Vector3 at, float scale, string words)
    {
        var root = new Node3D { Position = at };
        parent.AddChild(root);
        var k = scale;
        var stone = new StandardMaterial3D { AlbedoColor = new Color("#3a4a4e"), Roughness = 0.95f };
        var weed = new StandardMaterial3D { AlbedoColor = new Color("#2a5a48"), Roughness = 1 };
        var glyph = new StandardMaterial3D { AlbedoColor = new Color("#8af0ff"), EmissionEnabled = true, Emission = new Color("#40d0f0"), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        void Solid(Vector3 p, Vector3 size, Material m)
        {
            var body = new StaticBody3D { Position = p };
            body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m });
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
            root.AddChild(body);
        }
        void Box(Vector3 p, Vector3 size, Material m) => root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = p });
        foreach (var side in new[] { -1f, 1f })
        {
            Solid(new Vector3(side * 13 * k, 9 * k, 0), new Vector3(4 * k, 18 * k, 4.4f * k), stone);
            Solid(new Vector3(side * 13 * k, 0.6f * k, 0), new Vector3(5.6f * k, 1.2f * k, 6 * k), stone); // its foot
            Box(new Vector3(side * 13 * k, 5 * k, 2.25f * k), new Vector3(3 * k, 9 * k, 0.12f * k), weed); // weed grown up it
            for (var i = 0; i < 6; i++) // the old marks cut down each post
                Box(new Vector3(side * 13 * k, (3 + i * 2.3f) * k, 2.25f * k), new Vector3((0.5f + i % 3 * 0.35f) * k, 0.7f * k, 0.14f * k), glyph);
        }
        Box(new Vector3(0, 19.6f * k, 0), new Vector3(34 * k, 3.6f * k, 5 * k), stone); // the lintel
        for (var i = 0; i < 11; i++)
            Box(new Vector3((-12.5f + i * 2.5f) * k, 19.6f * k, 2.55f * k), new Vector3((0.6f + i % 2 * 0.5f) * k, (1.6f - i % 3 * 0.4f) * k, 0.14f * k), glyph);
        Box(new Vector3(0, 0.25f * k, 0), new Vector3(22 * k, 0.5f * k, 5 * k), stone); // the sill
        // The water in it: standing on end, lit from the other side.
        root.AddChild(new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = new Vector2(22 * k, 17.5f * k) }, Position = new Vector3(0, 9.2f * k, 0),
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoColor = new Color(0.25f, 0.8f, 0.9f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, EmissionEnabled = true, Emission = new Color("#30b8d8"),
                EmissionEnergyMultiplier = 1.6f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            },
        });
        root.AddChild(new OmniLight3D { Position = new Vector3(0, 8 * k, 4 * k), LightColor = new Color("#60e0f0"), LightEnergy = 3, OmniRange = 40 * k });
        root.AddChild(new OmniLight3D { Position = new Vector3(0, 8 * k, -4 * k), LightColor = new Color("#60e0f0"), LightEnergy = 3, OmniRange = 40 * k });
        root.AddChild(new Label3D { Text = words, Position = new Vector3(0, 23.5f * k, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 64, OutlineSize = 12, PixelSize = 0.03f * Mathf.Max(0.6f, k), Modulate = new Color("#a8f4ff") });
        return root;
    }
}

/// <summary>
/// The deep sea, and what's past it (see <see cref="DeepSea"/>, <see cref="Elderwild"/>). A ship a Saboteur has made
/// over goes down wherever the water's deep (C at the wheel, which is below on her bridge: see ShipInside), into a
/// sea trench: a maze of drowned caves with old air in them, where the ship lies in a pool. The hero's inside her
/// when she comes up in it, and climbs out through her hatch to go on on foot, past what lives down there and its sea-chests,
/// to the hall at the far end where the Sunken Gate stands and its Warden keeps it. Through the Gate is the beach of
/// the Elderwild. The first hero ever to step out onto it is remembered, and from that day the camps and tribes begin
/// to come; until then there's not a hearth in it. A hero who's been through knows the dry way from pool to Gate.
/// </summary>
public partial class Main
{
    public const string SeaTrenchKind = DeepSea.TrenchKind;
    public const float SeaTrenchWide = 96, SeaTrenchDeep = 176, SeaTrenchHigh = 16;
    const string Abyss = "abyss";

    readonly List<Enemy> _trenchFoes = [];
    readonly List<(Vector3 At, int Room)> _trenchChests = [];
    Enemy? _gateWarden;
    Vector3 _poolAt, _trenchGateAt;
    int _trenchSeed;
    double _trenchDanger = 3, _deepSeaTick, _deepSaidAt = -99;
    Node3D? _elderGate;
    bool _inElderwild;

    /// <summary>Where the Gate's twin stands on the Elderwild's beach.</summary>
    Vector3 ElderGateAt => new((float)Elderwild.GateX, (float)_world.Height(Elderwild.GateX, Elderwild.GateZ), (float)Elderwild.GateZ);

    /// <summary>The land past the Gate has nobody in it till someone's been through; after that the world's own count of days brings them.</summary>
    void SyncElderwild()
    {
        var days = _city.ElderwildDay < 0 ? -1 : Math.Max(0, _city.Day - _city.ElderwildDay);
        if (Elderwild.Days != days) Elderwild.Days = days;
    }

    // ---- going down ----------------------------------------------------------------------------------------------------

    /// <summary>C at the wheel of a ship made over for it: down she goes, if there's deep water under her.</summary>
    public void TryDive(OwnVessel ship)
    {
        if (!_sea.Dives || _indoors is not null) return;
        var at = ship.GlobalPosition;
        if (at.Y > OwnVessel.Floor(at) + 1) return; // she's in the air: C is bringing her down
        var now = Time.GetTicksMsec() / 1000.0;
        if (DeepSea.Deep(at.X, at.Z) < DeepSea.DiveAt)
        {
            if (now - _deepSaidAt > 5) { _deepSaidAt = now; _hud.Toast($"There's not the water under {_sea.ShipName} to go down. The deep's further out, past home waters and clear of the islands.", 5); }
            return;
        }
        if (ship.Grappled) { _hud.Toast("Not with grapples in her.", 4); return; }
        var book = _standing.Deep;
        (book.UpX, book.UpZ) = (at.X, at.Z);
        book.Dives++;
        ship.Aboard = false;
        ship.Halt();
        (_sea.ShipX, _sea.ShipZ) = (at.X, at.Z);
        _player.StandUp(ship.BesideWheel);
        CrewAtEase();
        ShipShopUnderWay(false);
        _outside = ship.BesideWheel;
        // She comes up in the trench's pool with the hero still on her bridge: the hatch is aft, and the trench is outside it.
        _trenchSeed = DeepSea.TrenchSeed(at.X, at.Z);
        _trenchDanger = Northwood.DangerFor(DeepSea.Level(book.UpX, book.UpZ));
        EnterShipInside(Lies.Trench, atWheel: true);
        _hud.Banner(DeepSea.TrenchName(_trenchSeed).ToUpperInvariant(), $"The tanks fill, the light goes green and then goes out, and {_sea.ShipName} sinks into the deep. A long way down her brass eye finds a cleft in the sea floor, and inside it, air. She comes up in a black pool.", 9);
        _hud.Toast(book.Dives == 1
            ? "A sea trench: caves that have held their air since before there were ships. Something keeps a gate at the far end of it. Her hatch is at the after end of her hall: climb out through it. The wheel takes her up again."
            : "Her hatch is at the after end of her hall. The wheel takes her up again.", book.Dives == 1 ? 14 : 6);
    }

    void GoTrench(int seed, bool atGate)
    {
        _hud.EndTalk();
        if (_indoors is { } old) { RemoveChild(old); old.QueueFree(); }
        var book = _standing.Deep;
        _trenchSeed = seed;
        _trenchDanger = Northwood.DangerFor(DeepSea.Level(book.UpX, book.UpZ));
        _indoors = new Indoors(this, SeaTrenchKind, seed);
        AddChild(_indoors);
        _player.GlobalPosition = atGate ? _trenchGateAt + new Vector3(0, 0.6f, 9) : _indoors.WayIn;
        _player.Rotation = atGate ? new Vector3(0, Mathf.Pi, 0) : Vector3.Zero;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        Sound.Ui("equip", -8);
        Save();
    }

    /// <summary>Back aboard in the pool, and up: she breaks the surface where she went down, the hero at her wheel.</summary>
    void SurfaceFromTrench()
    {
        _hud.EndTalk();
        var book = _standing.Deep;
        (_sea.ShipX, _sea.ShipZ) = (book.UpX, book.UpZ);
        _outside = new Vector3((float)book.UpX, (float)WorldGen.WaterLevel + 3, (float)book.UpZ);
        GoOutside();
        _vessel?.QueueFree();
        _vessel = null;
        TendVessel();
        if (_vessel is not null) { GoAboard(); BoardVessel(); }
        _hud.Toast($"{_sea.ShipName} blows her tanks and comes up into the light, streaming.", 6);
        Save();
    }

    /// <summary>Through the Gate at the trench's end: out onto the Elderwild's beach, by its twin.</summary>
    void ThroughTheGate()
    {
        _hud.EndTalk();
        var book = _standing.Deep;
        var first = _city.ElderwildDay < 0;
        var mine = !book.Through;
        book.Through = true;
        _outside = ElderGateAt + new Vector3(0, 0.5f, 10);
        GoOutside();
        _player.Rotation = new Vector3(0, Mathf.Pi, 0); // facing inland
        if (first) DoCity(CityAction.ElderwildFound(_player.Company));
        SyncElderwild();
        _inElderwild = true;
        TendElderGate();
        Sound.Ui("quest");
        if (first)
            _hud.Banner("THE ELDERWILD", "You step out of the water standing on end and onto warm sand. Nobody has ever stood here. The trees are too tall, the tracks in the sand are as long as you are, and something a long way off is calling like a ship's horn.", 12);
        else if (mine)
            _hud.Banner("THE ELDERWILD", $"Warm sand, and trees too tall, and tracks as long as you are. {_city.ElderwildBy} was the first to stand here. Nothing in this country is small, and nothing in it is afraid of you.", 10);
        else _hud.Toast("Out of the Gate and onto the Elderwild's beach again.", 5);
        if (mine) GainXp(300 + 40 * _player.Hero.Level);
        Save();
    }

    /// <summary>Back through from the beach: into the hall at the end of the trench your ship lies in.</summary>
    void BackThroughTheGate()
    {
        var book = _standing.Deep;
        if (book.Dives == 0 || !_sea.OwnShip)
        {
            _hud.Toast("The Gate shows you black water and a long way down. With no ship of yours lying in a trench on the other side, there's nowhere to come out.", 7);
            return;
        }
        GoTrench(DeepSea.TrenchSeed(book.UpX, book.UpZ), atGate: true);
        _hud.Toast($"Cold, and the smell of the sea floor. The hall of the Sunken Gate, in {DeepSea.TrenchName(_trenchSeed)}: your ship's in the pool at the other end of it.", 8);
    }

    // ---- what E does ---------------------------------------------------------------------------------------------------

    (string Verb, Action Act)? DeepSeaAction(Vector3 pos)
    {
        var book = _standing.Deep;
        if (_indoors is { Kind: SeaTrenchKind })
        {
            if (Flat2(pos, _poolAt) < 7.5f)
            {
                if (!book.Through) return ($"go back aboard {_sea.ShipName}", () => EnterShipInside(Lies.Trench, atWheel: false));
                return ($"the pool, and {_sea.ShipName} in it", () => _hud.Talk("The pool", $"{_sea.ShipName} lies in the black water with her brass eye lit. You know the dry way from here to the Gate now.",
                [
                    ($"Go aboard, down her hatch.", () => EnterShipInside(Lies.Trench, atWheel: false)),
                    ("Take the way you know to the Sunken Gate.", () => WayYouKnow(toGate: true)),
                    ("Not yet.", _hud.EndTalk),
                ]));
            }
            for (var i = 0; i < _trenchChests.Count; i++)
            {
                var (at, room) = _trenchChests[i];
                if (Flat2(pos, at) < 2.6f)
                    return book.Opened.Contains(TrenchChestKey(room)) ? ("an old sea-chest, empty", () => _hud.Toast("You've had what was in it.", 3)) : ("open the old sea-chest", () => OpenTrenchChest(room));
            }
            if (Flat2(pos, _trenchGateAt) < 9)
            {
                if (WardenStands) return ("the Sunken Gate", () => _hud.Toast("The Warden of the Gate stands between you and it, and it isn't going to move.", 5));
                if (!book.Through) return ("step through the Sunken Gate", ThroughTheGate);
                return ("the Sunken Gate", () => _hud.Talk("The Sunken Gate", "The water in it stands on end, and there's sunlight on the other side of it.",
                [
                    ("Step through, to the Elderwild.", ThroughTheGate),
                    ("Take the way you know back to the pool.", () => WayYouKnow(toGate: false)),
                    ("Not yet.", _hud.EndTalk),
                ]));
            }
            return null;
        }
        if (_indoors is null && _elderGate is not null && Flat2(pos, ElderGateAt) < 10)
            return ("step back through the Sunken Gate", BackThroughTheGate);
        return null;
    }

    bool WardenStands => _gateWarden is { } w && IsInstanceValid(w) && w.State != EnemyState.Dead;

    void WayYouKnow(bool toGate)
    {
        _hud.EndTalk();
        _player.GlobalPosition = toGate ? _trenchGateAt + new Vector3(0, 0.6f, 26) : _indoors!.WayIn;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        _hud.Toast(toGate ? "By the ways you marked the first time, round what lives in the dark, to the hall of the Gate." : "Back the way you marked, to the pool and your ship.", 5);
    }

    string TrenchChestKey(int room) => $"{_trenchSeed}:{room}";

    void OpenTrenchChest(int room)
    {
        var book = _standing.Deep;
        if (book.Opened.Contains(TrenchChestKey(room))) return;
        book.Opened.Add(TrenchChestKey(room));
        if (book.Opened.Count > 400) book.Opened.RemoveRange(0, book.Opened.Count - 400);
        var (crowns, items) = DeepSea.Chest(_trenchSeed, room);
        _player.Crowns += crowns;
        foreach (var (id, n) in items) _player.Pack.Add(id, n);
        Sound.Ui("coin");
        _hud.Toast($"A sea-chest off some ship that came down here the hard way: {crowns:N0} crowns, {string.Join(", ", items.Select(i => Items.Count(i.Id, i.N).ToLowerInvariant()))}.", 7);
        Save();
    }

    // ---- the trench ----------------------------------------------------------------------------------------------------

    public void FurnishSeaTrench(Indoors room, int seed)
    {
        var stage = Indoors.StageAt;
        var book = _standing.Deep;
        _trenchSeed = seed;
        _trenchFoes.Clear();
        _trenchChests.Clear();
        _gateWarden = null;
        var rng = new Rng((ulong)Math.Abs(seed) + 0x5EA);
        City.ShutOutSky(new Color("#2a6a78"), 0.5f, 0.012f);
        var (wide, deep) = (SeaTrenchWide, SeaTrenchDeep);
        var wet = new StandardMaterial3D { AlbedoColor = new Color("#0a2a34"), Roughness = 0.08f, Metallic = 0.3f, EmissionEnabled = true, Emission = new Color("#0a3a48"), EmissionEnergyMultiplier = 0.6f };
        var brass = new StandardMaterial3D { AlbedoColor = new Color("#b08a3a"), Roughness = 0.35f, Metallic = 0.9f };
        var glass = new StandardMaterial3D { AlbedoColor = new Color("#fff2b0"), EmissionEnabled = true, Emission = new Color("#ffd870"), EmissionEnergyMultiplier = 4, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };

        // The pool she came up in, and the top of her standing out of it: her tower, her hatch, her brass eye.
        _poolAt = stage + new Vector3(0, 0, deep / 2 - 12);
        room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 6.5f, BottomRadius = 6.5f, Height = 0.08f, RadialSegments = 28 }, MaterialOverride = wet, Position = _poolAt + Vector3.Up * 0.05f });
        Solid(room, new CylinderMesh { TopRadius = 1.5f, BottomRadius = 1.9f, Height = 2.4f, RadialSegments = 16 }, brass, _poolAt + Vector3.Up * 1.2f, new CylinderShape3D { Radius = 1.9f, Height = 2.4f });
        room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1.5f, Height = 1.5f, IsHemisphere = true }, MaterialOverride = brass, Position = _poolAt + Vector3.Up * 2.4f });
        room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.45f, Height = 0.9f }, MaterialOverride = glass, Position = _poolAt + new Vector3(0, 1.6f, -1.75f) });
        room.AddChild(Lairfolk.Placed(Lairfolk.Light("#ffd870", 2.2f, 26, flicker: 0.05f), _poolAt + new Vector3(0, 3.2f, -2.5f)));
        Sign3D(room, _poolAt + Vector3.Up * 5, $"{_sea.ShipName}\n(E: go aboard)", "#ffe0a0", 40);

        // Every side cave has its glow, its weed and coral, and an old sea-chest off some ship that came down the hard way.
        for (var i = 0; i < room.SideRooms.Count; i++)
        {
            var (at, size) = room.RoomSpan(room.SideRooms[i]);
            var glow = (i % 3) switch { 0 => "#40e0c0", 1 => "#60a0ff", _ => "#c070ff" };
            room.Glow(at + Vector3.Up * 5, glow, 1.6f, Mathf.Max(size.X, size.Y) * 1.1f);
            Coral(room, at, size, rng, glow);
            var chest = at + new Vector3(-size.X / 2 + 2.2f, 0, -size.Y / 2 + 2.2f);
            SeaChest(room, chest, book.Opened.Contains(TrenchChestKey(i)));
            _trenchChests.Add((chest, i));
            for (var n = 2 + (rng.Chance(0.4) ? 1 : 0); n > 0; n--)
                TrenchFoe(rng.Pick(DeepSea.Dwellers), at + new Vector3((float)(rng.NextDouble() - 0.5) * (size.X - 6), 0.6f, (float)(rng.NextDouble() - 0.5) * (size.Y - 6)), 6);
        }
        // And a few things out in the passages, where the lamps don't reach.
        if (room.Maze is { } maze)
        {
            var cells = Enumerable.Range(0, maze.Cols).SelectMany(c => Enumerable.Range(0, maze.Rows).Select(r => (c, r))).Where(cr => maze.RoomAt(cr.c, cr.r) is null && cr.r < maze.Rows - 3).OrderBy(_ => rng.Next(10_000)).Take(7).ToList();
            foreach (var (c, r) in cells) TrenchFoe(rng.Pick(DeepSea.Dwellers), room.CellMiddle(c, r) + Vector3.Up * 0.6f, 5);
        }

        // The hall at the far end: pillars nobody cut for people, standing water on the floor, and the Gate.
        var hall = stage + new Vector3(0, 0, -deep / 2 + 22);
        _trenchGateAt = stage + new Vector3(0, 0, -deep / 2 + 4.5f);
        var old = new StandardMaterial3D { AlbedoColor = new Color("#34444a"), Roughness = 0.95f };
        foreach (var x in new[] { -24f, 24f })
            foreach (var z in new[] { -8f, 10f })
                Solid(room, new CylinderMesh { TopRadius = 1.7f, BottomRadius = 2.1f, Height = SeaTrenchHigh, RadialSegments = 12 }, old, hall + new Vector3(x, SeaTrenchHigh / 2, z), new CylinderShape3D { Radius = 2f, Height = SeaTrenchHigh });
        foreach (var (x, z, r) in new[] { (-10f, 6f, 5f), (12f, -2f, 4f), (2f, 14f, 3.5f) })
            room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.06f, RadialSegments = 20 }, MaterialOverride = wet, Position = hall + new Vector3(x, 0.04f, z) });
        SunkenGate.Build(room, _trenchGateAt, 0.7f, "The Sunken Gate");
        room.Glow(hall + Vector3.Up * 9, "#50d0e8", 2.2f, 60);
        // What keeps it: there, unless this hero put it down in the last couple of days.
        if (_city.Day >= book.WardenBack)
        {
            _gateWarden = TrenchFoe(DeepSea.Warden, _trenchGateAt + new Vector3(0, 0.6f, 15), 4);
            foreach (var x in new[] { -14f, 14f }) TrenchFoe("trench_crab", _trenchGateAt + new Vector3(x, 0.6f, 20), 5);
        }
    }

    Enemy TrenchFoe(string kind, Vector3 at, float roam)
    {
        var e = Enemy.Create(Bestiary.Get(kind), at, _trenchDanger);
        (e.Faction, e.Roam) = (Abyss, roam);
        AddEnemy(e);
        _trenchFoes.Add(e);
        return e;
    }

    /// <summary>Coral, tube-weed and glowing globes about a cave, in its own colour.</summary>
    static void Coral(Indoors room, Vector3 at, Vector2 size, Rng rng, string glow)
    {
        var lit = new StandardMaterial3D { AlbedoColor = new Color(glow), EmissionEnabled = true, Emission = new Color(glow), EmissionEnergyMultiplier = 1.8f };
        string[] shades = ["#c05a6a", "#d08a4a", "#7a4a8a", "#4a8a7a"];
        for (var i = 0; i < 9; i++)
        {
            var p = at + new Vector3((float)(rng.NextDouble() - 0.5) * (size.X - 3), 0, (float)(rng.NextDouble() - 0.5) * (size.Y - 3));
            var tall = 0.8f + (float)rng.NextDouble() * 2.2f;
            var body = new StandardMaterial3D { AlbedoColor = new Color(shades[i % shades.Length]), Roughness = 0.9f };
            if (i % 3 == 0)
                room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.28f, Height = 0.56f }, MaterialOverride = lit, Position = p + Vector3.Up * (tall + 0.2f) });
            for (var b = 0; b < 3; b++) // a clump of branches leaning apart
                room.AddChild(new MeshInstance3D
                {
                    Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.16f, Height = tall * (0.6f + b * 0.2f), RadialSegments = 6 }, MaterialOverride = body,
                    Position = p + new Vector3((b - 1) * 0.25f, tall * (0.3f + b * 0.1f), (b % 2) * 0.2f), RotationDegrees = new Vector3((b - 1) * 14, 0, (b - 1) * -18),
                });
        }
    }

    static void SeaChest(Indoors room, Vector3 at, bool open)
    {
        var wood = new StandardMaterial3D { AlbedoColor = new Color("#3a2a1e"), Roughness = 0.9f };
        var band = new StandardMaterial3D { AlbedoColor = new Color("#8a7a4a"), Roughness = 0.5f, Metallic = 0.7f };
        Solid(room, new BoxMesh { Size = new Vector3(1.4f, 0.8f, 0.9f) }, wood, at + Vector3.Up * 0.4f, new BoxShape3D { Size = new Vector3(1.4f, 0.8f, 0.9f) });
        room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.44f, 0.3f, 0.94f) }, MaterialOverride = wood, Position = at + new Vector3(0, open ? 1.05f : 0.92f, open ? -0.3f : 0), RotationDegrees = new Vector3(open ? -50 : 0, 0, 0) });
        foreach (var x in new[] { -0.45f, 0.45f })
            room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.1f, 0.84f, 0.94f) }, MaterialOverride = band, Position = at + new Vector3(x, 0.4f, 0) });
        if (!open) room.AddChild(Lairfolk.Placed(Lairfolk.Light("#ffd070", 0.6f, 5), at + Vector3.Up * 1.6f));
    }

    public void LeftTheSeaTrench()
    {
        foreach (var e in _trenchFoes.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) e.QueueFree();
        _trenchFoes.Clear();
        _trenchChests.Clear();
        _gateWarden = null;
        _hud.HellsLine(null);
    }

    // ---- living with it ------------------------------------------------------------------------------------------------

    /// <summary>Something put down: the Gate's Warden, or one of the Elderwild's great beasts.</summary>
    void DeepSlain(Enemy e)
    {
        var book = _standing.Deep;
        if (e == _gateWarden)
        {
            _gateWarden = null;
            book.Wardens++;
            book.WardenBack = _city.Day + DeepSea.WardenAway;
            GainXp(500 + 70 * _player.Hero.Level);
            Repute.Deed(4, null);
            _hud.Banner("THE GATE STANDS OPEN", "The Warden folds up on the stones like a dropped tent, and the water in the Gate behind it brightens, as if someone had opened a shutter on the other side.", 9);
            Save();
            return;
        }
        if (_indoors is not null || !Elderwild.Great(e.Kind.Id) || !Elderwild.Region(e.GlobalPosition.X, e.GlobalPosition.Z)) return;
        var n = book.Felled[e.Kind.Id] = book.Felled.GetValueOrDefault(e.Kind.Id) + 1;
        if (n != 1) return;
        GainXp(120 + 25 * _player.Hero.Level);
        _hud.Toast($"Your first {e.Kind.Name.ToLowerInvariant()}. {book.Felled.Count} of the Elderwild's {Elderwild.Grown.Count + Elderwild.Saurians.Count} great beasts brought down.", 7);
    }

    void TendDeepSea(double delta)
    {
        if ((_deepSeaTick -= delta) > 0) return;
        _deepSeaTick = 0.5;
        SyncElderwild();
        var pos = _player.GlobalPosition;
        if (_indoors is { Kind: SeaTrenchKind })
        {
            // The Warden down by anyone's hand (a companion's, a summons'): the Gate's open all the same.
            if (_gateWarden is { } fallen && (!IsInstanceValid(fallen) || fallen.State == EnemyState.Dead)) DeepSlain(fallen);
            _trenchFoes.RemoveAll(e => !IsInstanceValid(e));
            if (!_player.Downed)
                foreach (var e in _trenchFoes)
                    if (e.State == EnemyState.Idle && Flat2(e.GlobalPosition, pos) < (e == _gateWarden ? 34 : 20)) e.Provoke(_player);
            _hud.HellsLine($"{DeepSea.TrenchName(_trenchSeed)}, under the sea\n{(WardenStands ? "The Sunken Gate lies at the far end, and something keeps it" : "The Sunken Gate stands open at the far end")}");
            return;
        }
        if (_indoors is not null) return;
        TendElderGate();
        var there = Elderwild.Inside(pos.X, pos.Z) && pos.Y < Indoors.Threshold;
        if (there && !_inElderwild)
        {
            // However they came (the Gate, or the long way round by sea): the first to stand here is remembered.
            if (_city.ElderwildDay < 0)
            {
                DoCity(CityAction.ElderwildFound(_player.Company));
                SyncElderwild();
                _hud.Banner("THE ELDERWILD", "Nobody has ever stood here. The trees are too tall, the tracks in the sand are as long as you are, and something a long way off is calling like a ship's horn.", 12);
                Save();
            }
            else _hud.Toast($"The Elderwild. Nothing here is small, and nothing here is afraid of you. (About level {WorldGen.LevelAt(pos.X, pos.Z):0} hereabouts.)", 7);
        }
        _inElderwild = there;
        // At the wheel over deep water, with a hull made for it: say so, once in a while.
        if (_vessel is { Aboard: true } ship && _sea.Dives && ship.GlobalPosition.Y <= OwnVessel.Floor(ship.GlobalPosition) + 1 && DeepSea.Deep(pos.X, pos.Z) >= DeepSea.DiveAt)
        {
            var now = Time.GetTicksMsec() / 1000.0;
            if (now - _deepSaidAt > 90) { _deepSaidAt = now; _hud.Toast($"Deep water under {_sea.ShipName}'s keel. C to take her down.", 6); }
        }
    }

    /// <summary>The Gate's twin on the beach, drawn when the hero's anywhere near it.</summary>
    void TendElderGate()
    {
        var near = _indoors is null && Flat2(_player.GlobalPosition, new Vector3((float)Elderwild.GateX, 0, (float)Elderwild.GateZ)) < 700 && _player.GlobalPosition.Y < Indoors.Threshold;
        if (!near) { _elderGate?.QueueFree(); _elderGate = null; return; }
        if (_elderGate is not null) return;
        _elderGate = SunkenGate.Build(this, ElderGateAt + Vector3.Down * 0.4f, 1f, "The Sunken Gate\n(back under the sea)");
    }

    // ---- for the self-test ----
    public void TryDiveForTest() { if (_vessel is { } ship) TryDive(ship); }
    public (string Verb, Action Act)? DeepSeaActionForTest(Vector3 at) => DeepSeaAction(at);
    public IReadOnlyList<Enemy> TrenchFoesForTest => _trenchFoes;
    public Enemy? GateWardenForTest => _gateWarden;
    public Vector3 TrenchPoolForTest => _poolAt;
    public Vector3 TrenchGateForTest => _trenchGateAt;
    public IReadOnlyList<(Vector3 At, int Room)> TrenchChestsForTest => _trenchChests;
    public Vector3 ElderGateForTest => ElderGateAt;
    public bool ElderGateStandsForTest => _elderGate is not null;
    public DeepBook DeepBookForTest => _standing.Deep;
    public void DeepSlainForTest(Enemy e) => DeepSlain(e);
    public void TendDeepSeaForTest() { _deepSeaTick = 0; TendDeepSea(0.01); }
}
