using Godot;
using Tristinwold.Deviant;

namespace Tristinwold.Game;

/// <summary>Going in and out of buildings: E at any door, and the room behind it (see <see cref="Indoors"/>).</summary>
public partial class Main
{
    Indoors? _indoors;
    Vector3 _outside;

    public Indoors? IndoorsNode => _indoors;

    (string Verb, Action Act)? IndoorAction(Vector3 pos)
    {
        if (_indoors is { Kind: SeaTrenchKind or VoidKind or FarWorldKind or OrbitalKind or ShipInsideKind }) return null; // no door to the street: the ship's the way out (see DeepSeaLife, VoidLife, ShipInsideLife)
        if (_indoors is not null) return pos.DistanceTo(_indoors.WayOut) < 2.4f ? ("step outside", GoOutside) : null;
        if (_cave is not null || _atSea is { UnderWay: true } || _player.Mount is not null || Buildings.DoorNear(pos) is not { } door) return null;
        return ($"go inside the {Indoors.Called(door.Kind)}", () => GoInside(door.Kind, door.Seed, door.Step));
    }

    void GoInside(string kind, int seed, Vector3 step)
    {
        _outside = step;
        _indoors = new Indoors(this, kind, seed);
        AddChild(_indoors);
        _player.GlobalPosition = _indoors.WayIn;
        _player.Rotation = Vector3.Zero;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        Sound.Sfx("door_open", null, -6);
    }

    void GoOutside()
    {
        _indoors?.QueueFree();
        _indoors = null;
        City.Below = null;
        City.BelowName = null;
        _terrain.EnsureAround(_outside, 1);
        _player.GlobalPosition = _outside with { Y = Mathf.Max(_outside.Y, City.FloorAt(_outside)) + 0.4f }; // a door may be up a tree
        if (Buildings.OutwardAt(_outside) is { } outward) _player.Face(_player.GlobalPosition + outward * 4); // out, facing away from the door
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        Sound.Sfx("door_close", null, -8); // the door shut behind you
    }

    /// <summary>Walked to the back of an open way (Hollowheart's council arch): in, just as if E had been pressed at its door.</summary>
    void TendOpenWays()
    {
        if (_indoors is not null || _cave is not null || _atSea is { UnderWay: true } || _player.Mount is not null || _player.Downed) return;
        if (Buildings.WalkedIn(_player.GlobalPosition) is { } way) GoInside(way.Kind, way.Seed, way.Step);
    }

    /// <summary>A room doesn't outlast the hero leaving it some other way (the ring), nor a game that was closed in it.</summary>
    void TendIndoors()
    {
        _player.ElementalPick ??= () => _pursuits.Counters.GetValueOrDefault("elemental_form") is > 0 and var f && f <= Player.Elementals.Count ? Player.Elementals[f - 1].Id : null;
        TendSkyboat(GetProcessDeltaTime());
        TendShaft();
        TendCrypt();
        TendDungeon();
        TendOpenWays();
        var above = _player.GlobalPosition.Y > Indoors.Threshold;
        if (!above && _indoors is not null)
        {
            _indoors.QueueFree();
            _indoors = null;
        }
        else if (above && _indoors is null && !_player.Downed)
        {
            _outside = City.PlayerStart;
            GoOutside();
        }
    }

    public void GoInsideForTest(string kind, int seed, Vector3 step) => GoInside(kind, seed, step);
    public void GoOutsideForTest() => GoOutside();
}

/// <summary>
/// The room behind a door. It's built when the hero steps in, played out high above the land like a voyage, with the
/// sky shut out: walls and a roof, a floor underfoot, a fire, and what that kind of building would have in it.
/// </summary>
public partial class Indoors(Main main, string kind, int seed) : Node3D
{
    public bool IsTavern => kind == "tavern";
    public string Kind => kind;
    public int Seed => seed;
    /// <summary>Where the room is built: its floor's middle.</summary>
    public static Vector3 StageAt => Stage;
    /// <summary>Where a tavern's business is: the bar, the card table, the dice table and the hearth.</summary>
    public Vector3 Bar { get; private set; }
    public Vector3 CardTable => Stage + new Vector3(2, 0, -2);
    public Vector3 DiceTable => Stage + new Vector3(4.2f, 0, 3);
    public Vector3 Fireside { get; private set; }
    /// <summary>Where something worth taking is kept in here (see Main.Burgle), if anything is: not down a mine or a crypt.</summary>
    public Vector3? Stash { get; private set; }

    public const float Threshold = 3000;
    static readonly Vector3 Stage = new(0, 3400, 0);

    /// <summary>The floor plan of each kind that has an inside: wide, deep and high.</summary>
    static (float Wide, float Deep, float High) Plan(string kind) => kind switch
    {
        "tavern" or "longhall" => (14, 16, 3.8f),
        "smithy" => (10, 11, 3.8f),
        "barn" => (12, 15, 5),
        "church" => (11, 22, 7),
        "keep" => (18, 18, 6),
        "tower" => (8, 8, 4),
        "hollow" => (9, 9, 3.2f),
        "mineshaft" => (24, 36, 4.5f),
        "crypt" => (14, 66, 5),
        "store" => (9, 10, 3.4f),
        "warehouse" => (10, 12, 4.4f),
        "storehouse" => (9, 11, 4),
        "council" => (12, 15, 5),
        "trench" => (36, 110, 14),
        "depths" => (64, 150, 26),
        Main.HellsKind => (Main.HellWide, Main.HellDeep, Main.HellHigh),
        Main.SeaTrenchKind => (Main.SeaTrenchWide, Main.SeaTrenchDeep, Main.SeaTrenchHigh),
        Main.VoidKind => (40, 40, 40),
        Main.FarWorldKind => (Main.StarWorldWide, Main.StarWorldWide, 80),
        Main.OrbitalKind => (Main.OrbitalWide, Main.OrbitalDeep, Main.OrbitalHigh),
        Main.ShipInsideKind => (16, 30, 3),
        Main.GangCellarKind => (Main.GangCellarWide, Main.GangCellarDeep, Main.GangCellarHigh),
        _ when Tristinwold.World.Dungeons.FromIndoor(kind) is { } d && Tristinwold.World.Dungeons.Plan(d) is var p => (p.Wide, p.Deep, p.High),
        _ => (8, 9, 3),
    };

    public static string Called(string kind) => kind switch
    {
        "longhall" => "long hall", "smithy" => "smithy", "barn" => "barn", "warehouse" => "warehouse", "storehouse" => "old storehouse", "church" => "church", "keep" => "keep", "tower" => "tower",
        "tavern" => "tavern", "cottage" => "cottage", "store" => "shop", "hollow" => "living hollow", "mineshaft" => "mine", "crypt" => "Drowned Chapel's crypt", "trench" => "Deep Trenches", "depths" => "Dark Depths", Main.HellsKind => "Nine Hells", Main.VoidKind => "dark between the worlds", Main.FarWorldKind => "far world", Main.OrbitalKind => "orbital colony", Main.ShipInsideKind => "ship", Main.SeaTrenchKind => "sea trench", "council" => "council chamber", Main.GangCellarKind => "cellars",
        _ when Tristinwold.World.Dungeons.FromIndoor(kind) is { } d => Tristinwold.World.Dungeons.Called(d), _ => "house",
    };

    /// <summary>How wide, deep and high this place is (for its map).</summary>
    public (float Wide, float Deep, float High) Size => Plan(kind);

    public Vector3 WayIn => Stage + new Vector3(0, 0.6f, Plan(kind).Deep / 2 - 1.6f);
    public Vector3 WayOut => Stage + new Vector3(0, 0, Plan(kind).Deep / 2 - 0.6f);

    public override void _Ready()
    {
        var (wide, deep, high) = Plan(kind);
        City.Below = p => p.Y > Threshold ? Stage.Y : null;
        City.BelowName = p => p.Y > Threshold ? $"Inside the {Called(kind)}" : null;
        City.ShutOutSky(new Color("#b0a090"), 0.3f, 0.002f);
        // The dark between the worlds has no floor or walls at all, and a world's ground and sky are its own (see VoidLife).
        if (kind == Main.VoidKind) { main.FurnishVoid(this); return; }
        if (kind == Main.FarWorldKind) { main.FurnishStarWorld(this, seed); return; }
        if (kind == Main.ShipInsideKind) { main.FurnishShipInside(this); return; } // below decks is all built by the ship (see ShipInside)
        if (kind == Main.OrbitalKind) { main.FurnishOrbital(this); return; } // plate and ribs, not a cellar's stone: the ring builds its own hull and rooms (see VoidLife)
        var shaft = kind is "mineshaft" or "crypt" or "trench" or "depths" or Main.HellsKind or Main.SeaTrenchKind or Main.OrbitalKind or Main.GangCellarKind || Tristinwold.World.Dungeons.FromIndoor(kind) is not null;
        var stone = kind is "church" or "keep" or "tower" or "smithy" or "warehouse" or "storehouse" or "council";
        Slab(Vector3.Down * 0.1f, new Vector3(wide, 0.2f, deep), shaft ? Surface.DarkStone : stone ? Surface.Stone : Surface.Planks);
        Slab(Vector3.Up * (high + 0.1f), new Vector3(wide, 0.2f, deep), shaft ? Surface.DarkStone : Surface.Timber);
        var walls = shaft ? Surface.DarkStone : stone ? Surface.Stone : kind == "hollow" ? Surface.Timber : Surface.Plaster;
        foreach (var side in new[] { -1, 1 })
        {
            Slab(new Vector3(side * (wide / 2 + 0.1f), high / 2, 0), new Vector3(0.2f, high, deep), walls);
            Slab(new Vector3(0, high / 2, side * (deep / 2 + 0.1f)), new Vector3(wide + 0.4f, high, 0.2f), walls);
        }
        Part(new Vector3(0, 1.25f, deep / 2 - 0.02f), new Vector3(1.5f, 2.5f, 0.08f), Surface.Planks); // the door, shut behind you
        if (WarrenPlan(kind) is null && kind != Main.HellsKind)
            foreach (var x in new[] { -wide / 4, wide / 4 })
                for (var z = -deep / 2 + 3; z < deep / 2; z += 5)
                    Part(new Vector3(x, high - 0.1f, z), new Vector3(0.28f, 0.28f, 0.28f), Surface.Timber);
        Light(new Vector3(0, high - 0.6f, 0), WarrenPlan(kind) is null ? 1.6f : 0.7f, Math.Max(wide, deep) * 1.1f);
        CutWarren(wide, deep, high);
        Furnish(wide, deep, high);
    }

    public override void _ExitTree()
    {
        City.Below = null;
        City.BelowName = null;
        City.LetInSky();
        if (kind == "mineshaft") { main.LeftTheShaft(); main.IndoorVeins.Clear(); }
        if (kind == "crypt") main.LeftTheCrypt();
        if (kind is "trench" or "depths") main.LeftTheDeep();
        if (kind == Main.HellsKind) main.LeftTheHells();
        if (kind == Main.SeaTrenchKind) main.LeftTheSeaTrench();
        if (kind is Main.VoidKind or Main.FarWorldKind or Main.OrbitalKind) main.LeftTheVoid(kind);
        if (kind == "council") main.LeftTheCouncil();
        if (kind == Main.ShipInsideKind) main.LeftShipInside();
        if (kind == Main.GangCellarKind) main.LeftTheGangCellar();
        if (kind == "longhall") main.LeftTheGangHall();
        if (Tristinwold.World.Dungeons.FromIndoor(kind) is not null) main.LeftTheDungeon();
        main.LeftTheShop();
    }

    static readonly Dictionary<Surface, Material> Photos = [];

    static Material Photo(Surface s)
    {
        if (Photos.TryGetValue(s, out var made)) return made; // one per surface, however many walls a warren has
        if (BuildingMaterials.For(s).Duplicate() is not StandardMaterial3D m) return BuildingMaterials.For(s);
        Photos[s] = m;
        m.Uv1Triplanar = true; // boxes here have no measured UVs: lay the photograph on by the world's metres
        m.Uv1WorldTriplanar = true;
        m.Uv1Scale = Vector3.One * 0.45f;
        return m;
    }

    void Part(Vector3 at, Vector3 size, Surface s) =>
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = Photo(s), Position = Stage + at });

    void Slab(Vector3 at, Vector3 size, Surface s)
    {
        var body = new StaticBody3D { Position = Stage + at };
        body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = Photo(s) });
        body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
        AddChild(body);
    }

    void Sign(Vector3 at, string text) => AddChild(new Label3D { Text = text, Position = Stage + at, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 36, OutlineSize = 8, PixelSize = 0.008f, Modulate = new Color("#ffd27a") });

    void Light(Vector3 at, float energy, float reach, string colour = "#ffc890") =>
        AddChild(new OmniLight3D { Position = Stage + at, LightColor = new Color(colour), LightEnergy = energy, OmniRange = reach, OmniAttenuation = 1.1f });

    void Put(string path, float x, float z, float scale, float yaw = 0, bool solid = true, float y = 0) =>
        Models.Place(this, path, Stage + new Vector3(x, y, z), scale, yaw, solid);

    /// <summary>A stone hearth against the back wall, with its fire going.</summary>
    void Hearth(float deep)
    {
        var z = -deep / 2 + 0.7f;
        Slab(new Vector3(0, 0.5f, z), new Vector3(2.6f, 1, 1.1f), Surface.Stone);
        Part(new Vector3(0, 2.2f, z - 0.1f), new Vector3(1.6f, 2.4f, 0.8f), Surface.Stone);
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.14f, 0.7f) }, Position = Stage + new Vector3(0, 1.06f, z + 0.1f),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#ffb040"), EmissionEnabled = true, Emission = new Color("#ff6a10"), EmissionEnergyMultiplier = 2.5f },
        });
        Light(new Vector3(0, 1.8f, z + 1), 2.2f, 10, "#ff9a4a");
    }

    void Furnish(float wide, float deep, float high)
    {
        if (kind == "trench") { main.FurnishTrench(this, seed); return; }
        if (kind == "depths") { main.FurnishDepths(this); return; }
        if (kind == Main.HellsKind) { main.FurnishHells(this, seed); return; }
        if (kind == Main.SeaTrenchKind) { main.FurnishSeaTrench(this, seed); return; }
        if (kind == Main.OrbitalKind) { main.FurnishOrbital(this); return; }
        if (kind == Main.GangCellarKind) { FurnishGangCellar(deep, high); return; }
        if (Tristinwold.World.Dungeons.FromIndoor(kind) is { } dungeon) { FurnishDungeon(dungeon, wide, deep, high); return; }
        var rng = new Rng((ulong)Math.Abs(seed) + 11);
        StashIn(wide, deep);
        switch (kind)
        {
            case "council":
                // The long table, its benches, the town's banner behind the head of it, and the council at it.
                Slab(new Vector3(0, 0.45f, -0.6f), new Vector3(1.6f, 0.9f, 8.2f), Surface.Timber);
                foreach (var side in new[] { -1f, 1f }) Part(new Vector3(side * 1.35f, 0.25f, -0.6f), new Vector3(0.4f, 0.5f, 8), Surface.Timber);
                Slab(new Vector3(0, 0.55f, -5.6f), new Vector3(1.4f, 1.1f, 0.6f), Surface.Stone); // the chair at the head of it
                AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.6f, 3.2f, 0.05f) }, Position = Stage + new Vector3(0, 2.6f, -deep / 2 + 0.15f),
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#8a2a2a"), Roughness = 0.9f } });
                Hearth(deep);
                Sign(new Vector3(0, 3.6f, -deep / 2 + 0.4f), "The Council");
                Put("dungeon/shelf_small.glb", wide / 2 - 0.5f, 2, 0.8f, -1.57f);
                Put("dungeon/chest.glb", -wide / 2 + 0.8f, 3, 0.7f, 1.57f);
                Light(new Vector3(0, high - 0.8f, -1), 1.4f, 14);
                main.PeopleTheCouncil(this, seed);
                break;
            case "mineshaft":
                // The way in, with the lift's frame and a cart; the drifts beyond (see CutWarren); the face at the far end, where the trouble is; and a side room or two.
                Put("ph:crate.glb", -2.2f, deep / 2 - 3, 1, 0.4f);
                HangLantern(Stage + new Vector3(1.2f, 0, deep / 2 - 3), "#ffc890", 1.2f, 10);
                Sign(new Vector3(0, 3, deep / 2 - 3.5f), "Mind your head");
                if (Maze?.Rooms.FirstOrDefault(m => m.Id == "face") is { } face)
                {
                    var (at, size) = RoomSpan(face);
                    // The way down: the dwarves' door in the middle of the face's back wall.
                    DwarfDoor.Build(this, DeepDoorAt, 0);
                    Seams(wide, deep); // ore to work with a pick, at the face, in the side rooms and along the drifts
                    Put("ph:crate.glb", at.X - Stage.X + size.X / 2 - 1.5f, at.Z - Stage.Z, 1, 1.2f);
                    HangLantern(at, "#ffc890", 1.1f, 12);
                    main.PeopleTheShaft(this, seed, at + new Vector3(0, 0.4f, 1));
                }
                foreach (var (m, i) in SideRooms.Select((m, i) => (m, i)))
                {
                    var (at, size) = RoomSpan(m);
                    switch ((Math.Abs(seed) + i) % 4)
                    {
                        case 0: // a sump, flooded
                            Block(at + new Vector3(0, 0.08f, 0), new Vector3(size.X - 1, 0.05f, size.Y - 1), Surface.DarkStone, solid: false);
                            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(size.X - 1.2f, 0.04f, size.Y - 1.2f) }, Position = at + new Vector3(0, 0.15f, 0),
                                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.22f, 0.26f, 0.7f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, Metallic = 0.4f } });
                            Glow(at + Vector3.Up * 2.5f, "#8ac0d0", 0.8f, 10);
                            break;
                        case 1: // a drift that came down
                            for (var k = 0; k < 5; k++) Block(at + new Vector3(((float)rng.NextDouble() - 0.5f) * size.X * 0.6f, 0.4f, ((float)rng.NextDouble() - 0.5f) * size.Y * 0.6f), new Vector3(1 + (float)rng.NextDouble(), 0.8f + (float)rng.NextDouble(), 1 + (float)rng.NextDouble()), Surface.Stone);
                            HangLantern(at + new Vector3(size.X * 0.25f, 0, 0), "#ffb070", 0.7f, 9);
                            break;
                        case 2: // the tool store
                            Put("ph:crate.glb", at.X - Stage.X - 1.5f, at.Z - Stage.Z - 1.5f, 1, 0.2f);
                            Put("ph:crate.glb", at.X - Stage.X + 1.2f, at.Z - Stage.Z - 1.8f, 1, 1.1f);
                            Put("dungeon/keg.glb", at.X - Stage.X - 1.8f, at.Z - Stage.Z + 1.4f, 0.7f);
                            HangLantern(at, "#ffc890", 1, 10);
                            break;
                        default: // a rich seam, half worked
                            var gold = new StandardMaterial3D { AlbedoColor = new Color("#d8b050"), EmissionEnabled = true, Emission = new Color("#b08020"), EmissionEnergyMultiplier = 1.2f, Metallic = 0.7f };
                            for (var k = 0; k < 4; k++) AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.6f, 0.6f, 0.6f) }, MaterialOverride = gold, Position = at + new Vector3(-1.5f + k, 0.3f, size.Y / 2 - 0.8f), Rotation = new Vector3(0, k, 0.3f) });
                            HangLantern(at, "#ffd27a", 1, 10);
                            break;
                    }
                }
                break;
            case "crypt":
                foreach (var z in new[] { deep / 6, -deep / 6 }) // the vaults' walls, each with an arch through the middle
                    foreach (var side in new[] { -1f, 1f })
                        Slab(new Vector3(side * (wide / 4 + 0.9f), high / 2, z), new Vector3(wide / 2 - 1.8f, high, 0.6f), Surface.DarkStone);
                for (var z = -deep / 2 + 4; z < deep / 2 - 3; z += 6)
                    foreach (var x in new[] { -wide / 2 + 1.6f, wide / 2 - 1.6f })
                    {
                        Slab(new Vector3(x, 0.45f, z), new Vector3(1.1f, 0.9f, 2.3f), Surface.Stone); // a tomb, its lid long off
                        Light(new Vector3(x * 0.6f, 2.6f, z), 0.7f, 8, "#5ac8c0");
                    }
                AddChild(new MeshInstance3D // the tide's left a hand of black water over everything
                {
                    Mesh = new BoxMesh { Size = new Vector3(wide - 0.4f, 0.04f, deep - 0.4f) }, Position = Stage + new Vector3(0, 0.12f, 0),
                    MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.12f, 0.3f, 0.32f, 0.55f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = 0.05f, Metallic = 0.3f },
                });
                Sign(new Vector3(0, 3, deep / 2 - 3), "Here the drowned keep");
                main.PeopleTheCrypt(Stage, deep);
                break;
            case "tavern" or "longhall":
                Hearth(deep);
                Slab(new Vector3(-wide / 2 + 1, 0.55f, -1), new Vector3(1, 1.1f, 7), Surface.Timber); // the bar
                Bar = Stage + new Vector3(-wide / 2 + 2, 0, -1);
                Fireside = Stage + new Vector3(0, 0, -deep / 2 + 2);
                if (IsTavern)
                {
                    Sign(new Vector3(-wide / 2 + 1, 2.2f, -1), "The Bar");
                    Sign(new Vector3(2, 1.9f, -2), "Twenty-One");
                    Sign(new Vector3(4.2f, 1.9f, 3), "Doubles");
                }
                Put("dungeon/keg.glb", -wide / 2 + 0.6f, 3, 0.7f);
                Put("dungeon/keg.glb", -wide / 2 + 0.6f, 4.2f, 0.7f);
                foreach (var (x, z) in new[] { (2f, -2f), (4.2f, 3f), (0.2f, 2f) })
                {
                    Put("dungeon/table_medium.glb", x, z, 0.8f);
                    Put("dungeon/stool.glb", x - 1.3f, z, 0.7f, solid: false);
                    Put("dungeon/stool.glb", x + 1.3f, z, 0.7f, solid: false);
                }
                Guest("drinker", new Vector3(-wide / 2 + 2.2f, 0, -1), 1.6f);
                Guest("townsfolk", new Vector3(3.2f, 0, 3.8f), -2.4f);
                if (!IsTavern) main.GangHall(this); // a gang's long hall has a trap door in its floor (see GangBaseLife)
                break;
            case "store":
                Slab(new Vector3(0, 0.5f, -1.2f), new Vector3(wide - 3, 1, 0.8f), Surface.Timber); // the counter
                foreach (var side in new[] { -1f, 1f })
                    for (var z = -deep / 2 + 1; z < deep / 2 - 2; z += 2.2f)
                        Put(rng.Chance(0.5) ? "dungeon/shelf_small.glb" : "dungeon/crates_stacked.glb", side * (wide / 2 - 0.6f), z, 0.7f, side * 1.57f);
                Put("dungeon/barrel_large.glb", -wide / 2 + 1.2f, deep / 2 - 2, 0.6f);
                Light(new Vector3(0, high - 0.5f, -1), 1.2f, 9);
                main.KeeperInside(seed, Stage + new Vector3(0, 0, -2.6f));
                break;
            case "smithy":
                main.KeeperInside(seed, Stage + new Vector3(1, 0, -2.4f));
                Hearth(deep);
                Put("dungeon/box_stacked.glb", wide / 2 - 1.2f, -2, 0.7f);
                Put("medieval/props/weaponrack.gltf", -wide / 2 + 0.9f, -1.5f, 1.6f, 1.57f);
                // The anvil, across from the counter so the smith's never in the way of it (see Main.Anvil), and the quench by it.
                var anvil = Main.Anvil - Stage;
                Slab(anvil + new Vector3(0, 0.4f, 0), new Vector3(0.45f, 0.8f, 0.95f), Surface.DarkStone);
                Part(anvil + new Vector3(0, 0.85f, 0), new Vector3(0.55f, 0.12f, 1.2f), Surface.DarkStone);
                Slab(anvil + new Vector3(1.3f, 0.35f, 0), new Vector3(0.7f, 0.7f, 1.3f), Surface.Planks); // the quench trough
                Sign(anvil + new Vector3(0, 1.9f, 0), "The anvil");
                break;
            case "warehouse":
                foreach (var side in new[] { -1f, 1f }) // the cargo in rows down both walls, and an aisle up the middle
                    for (var z = -deep / 2 + 1.4f; z < deep / 2 - 3; z += 2.2f)
                        Put(rng.Chance(0.5) ? "dungeon/crates_stacked.glb" : rng.Chance(0.5) ? "dungeon/barrel_large.glb" : "medieval/props/crate_long_A.gltf",
                            side * (wide / 2 - 1.1f), z, rng.Chance(0.5) ? 0.8f : 1.4f, (float)rng.NextDouble() * 0.4f);
                Put("medieval/props/sack.gltf", 1.2f, -deep / 2 + 1.2f, 1.6f, solid: false);
                Put("medieval/props/sack.gltf", -0.6f, -deep / 2 + 1, 1.6f, 0.8f, solid: false);
                Sign(new Vector3(0, 3, -deep / 2 + 0.6f), "Bonded goods. Hands off.");
                break;
            case "storehouse":
                Put("dungeon/crates_stacked.glb", -wide / 2 + 1, deep / 2 - 2.6f, 0.7f, 0.3f);
                Put("medieval/props/sack.gltf", -wide / 2 + 1.3f, 0.6f, 1.5f, solid: false);
                Put("dungeon/barrel_large.glb", wide / 2 - 1, -deep / 2 + 1.2f, 0.6f);
                // The Magi's strongroom: a wall of dark stone across the back of the room, an iron door in it, and the
                // tank and the diamond's pedestal behind (see Main.FurnishVault).
                foreach (var side in new[] { -1f, 1f })
                    Slab(new Vector3(side * (0.9f + (wide / 2 - 0.9f) / 2), high / 2, VaultWall), new Vector3(wide / 2 - 0.9f, high, 0.3f), Surface.DarkStone);
                Slab(new Vector3(0, (high + 2.5f) / 2, VaultWall), new Vector3(1.8f, high - 2.5f, 0.3f), Surface.DarkStone);
                _vaultDoor = new StaticBody3D { Position = Stage + new Vector3(0, 1.25f, VaultWall) };
                var iron = new StandardMaterial3D { AlbedoColor = new Color("#3a3a42"), Metallic = 0.85f, Roughness = 0.4f };
                _vaultDoor.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.8f, 2.5f, 0.2f) }, MaterialOverride = iron });
                _vaultDoor.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.22f, Height = 0.08f }, MaterialOverride = Lairfolk.Plain("#a88a3a", 0.3f, 0.9f), Position = new Vector3(0.35f, 0.1f, 0.13f), RotationDegrees = new Vector3(90, 0, 0) }); // the dial
                _vaultDoor.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(1.8f, 2.5f, 0.2f) } });
                AddChild(_vaultDoor);
                Slab(new Vector3(-2.6f, 0.5f, -3.6f), new Vector3(0.7f, 1, 0.7f), Surface.Stone); // the diamond's pedestal (Main.Pedestal)
                main.FurnishStorehouse(this);
                break;
            case "barn":
                Put("medieval/props/crate_long_A.gltf", -wide / 2 + 1.4f, -3, 1.6f);
                Put("medieval/props/sack.gltf", wide / 2 - 1.4f, -4, 1.6f, solid: false);
                Put("medieval/props/wheelbarrow.gltf", wide / 2 - 2, 3, 2.2f);
                break;
            case "church":
                Slab(new Vector3(0, 0.6f, -deep / 2 + 2), new Vector3(3, 1.2f, 1.2f), Surface.Stone); // the altar
                Put("dungeon/candle_lit.glb", -1, -deep / 2 + 2, 1, solid: false, y: 1.2f);
                Put("dungeon/candle_lit.glb", 1, -deep / 2 + 2, 1, solid: false, y: 1.2f);
                Light(new Vector3(0, 2.4f, -deep / 2 + 3), 2, 12, "#ffe0a0");
                for (var z = -deep / 2 + 6; z < deep / 2 - 4; z += 3)
                    foreach (var x in new[] { -2.8f, 2.8f })
                        Slab(new Vector3(x, 0.3f, z), new Vector3(3.4f, 0.6f, 0.6f), Surface.Timber); // the pews
                break;
            case "keep" or "tower":
                Put("dungeon/banner_red.glb", -wide / 2 + 0.5f, 0, 1.4f, 1.57f, solid: false, y: 1.2f);
                Put("dungeon/table_long_decorated_A.glb", 0, -2, 0.9f);
                Put("dungeon/chest.glb", wide / 2 - 1.3f, -deep / 2 + 1.4f, 0.8f);
                Light(new Vector3(0, 2.4f, -2), 1.6f, 11);
                break;
            default:
                Hearth(deep);
                Slab(new Vector3(wide / 2 - 1.1f, 0.3f, deep / 2 - 3), new Vector3(1.6f, 0.6f, 2.4f), Surface.Planks); // the bed
                Part(new Vector3(wide / 2 - 1.1f, 0.68f, deep / 2 - 3.2f), new Vector3(1.4f, 0.14f, 1.9f), Surface.Plaster);
                Put("dungeon/table_medium.glb", -wide / 2 + 1.7f, 0, 0.75f);
                Put("dungeon/chair.glb", -wide / 2 + 3.1f, 0, 0.7f, -1.57f, solid: false);
                Put(rng.Chance(0.5) ? "dungeon/chest.glb" : "dungeon/trunk_medium_A.glb", wide / 2 - 1, -deep / 2 + 1.4f, 0.7f);
                Put("dungeon/shelf_small.glb", -wide / 2 + 0.5f, -deep / 2 + 1.6f, 0.7f, 1.57f);
                break;
        }
    }

    /// <summary>
    /// Where this room keeps its valuables, and the chest or box to show it: a house's chest and a keep's are already in
    /// their corner; everywhere else gets one, kept clear of whoever stands behind the counter (they'd answer E first).
    /// </summary>
    void StashIn(float wide, float deep)
    {
        if (kind is "mineshaft" or "crypt") return;
        var (x, z, box) = kind switch
        {
            "keep" or "tower" => (wide / 2 - 1.3f, -deep / 2 + 1.4f, (string?)null),
            "smithy" => (wide / 2 - 1, deep / 2 - 2.5f, "dungeon/chest.glb"),
            "store" => (wide / 2 - 1, -deep / 2 + 1.2f, "dungeon/chest.glb"),
            "storehouse" => (wide / 2 - 1.2f, deep / 2 - 2.6f, "dungeon/crates_stacked.glb"), // out in front of the strongroom
            "warehouse" or "barn" => (wide / 2 - 1.2f, -deep / 2 + 1.4f, "dungeon/crates_stacked.glb"),
            "tavern" or "longhall" or "church" => (wide / 2 - 1, -deep / 2 + 1.3f, "dungeon/chest.glb"),
            _ => (wide / 2 - 1, -deep / 2 + 1.4f, null), // the house's own chest or trunk
        };
        if (box is not null) Put(box, x, z, 0.75f, 3.14f);
        Stash = Stage + new Vector3(x, 0, z + 0.9f); // stood in front of it
    }

    /// <summary>Where the old storehouse's strongroom wall stands across its room.</summary>
    public const float VaultWall = -1.2f;
    StaticBody3D? _vaultDoor;

    /// <summary>The strongroom's iron door shut, or open (gone, so the way's clear).</summary>
    public void OpenVault(bool open)
    {
        if (_vaultDoor is null || !IsInstanceValid(_vaultDoor)) return;
        _vaultDoor.Visible = !open;
        foreach (var s in _vaultDoor.GetChildren().OfType<CollisionShape3D>()) s.Disabled = open;
    }

    void Guest(string look, Vector3 at, float yaw)
    {
        var guest = Body.For(look);
        AddChild(guest);
        guest.GlobalPosition = Stage + at;
        guest.Rotation = new Vector3(0, yaw, 0);
    }
}
