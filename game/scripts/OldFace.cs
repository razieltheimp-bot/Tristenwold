using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The Old Face: the last gallery of Greyhollow's old workings, open for anyone to walk down, propped with timber sets,
/// with a tub on its rails and the spoil still heaped by the walls. Across its far end Dagna's grandmother's crew put up
/// a wall of dressed stone with a heavy oak door in it, and barred the door with iron on this side. Behind it the drift
/// goes on down into the deep. The bars stay till Dagna sends the hero to break them; once the deep's been held the door
/// is just a door, opened and shut with E.
/// </summary>
public partial class Main
{
    /// <summary>What there is to do with E at the old door: try it, break it open, or (once the deep's held) open and shut it.</summary>
    (string Verb, Action Act)? FaceAction(Vector3 pos)
    {
        if (_cave is not { } cave || _working || pos.DistanceTo(Cave.FaceAt) > 4.5f) return null;
        return _mine.Stage switch
        {
            MineStage.AtTheFace => ("break through the old face", BreakFace),
            MineStage.Breached => null, // it's off its hinges, and there's a fight on
            >= MineStage.Held => cave.DoorOpen ? ("shut the old door", cave.ToggleDoor) : ("open the old door, down to the deep", cave.ToggleDoor),
            _ => ("try the old door", () => _hud.Toast("Barred on this side with iron, and the frame mortared up all round it: somebody wanted this shut. Something behind it is very quiet. This is Dagna's to say.", 7)),
        };
    }
}

public partial class Cave
{
    Node3D? _bars;
    StaticBody3D? _door;
    bool _doorOpen;

    /// <summary>The old door stands open.</summary>
    public bool DoorOpen => _doorOpen;
    /// <summary>The old door, for those who'd look at it (tests).</summary>
    public Node3D? Door => _door;

    /// <summary>The way the old face looks: back up its gallery, towards the Silver Cut.</summary>
    static float FaceYaw
    {
        get
        {
            var (from, to) = (Greyhollow.Room("old_face"), Greyhollow.Room("breach"));
            return Mathf.Atan2((float)(from.X - to.X), (float)(from.Z - to.Z));
        }
    }

    /// <summary>The dwarves' door down to the Deep Trenches: at the very bottom of the deep, in the Gold Seam's far wall.</summary>
    public static Vector3 DeepDoorAt
    {
        get
        {
            var gold = Greyhollow.Room("gold_seam");
            return At(gold.X, gold.Z - gold.Radius + 1.8);
        }
    }

    static Material? _dressed, _framing;

    /// <summary>Dressed stone, its photograph laid on by the world's metres (a box has no measured UVs of its own); darker for the doorway's frame.</summary>
    static Material Dressed(bool frame = false)
    {
        if ((frame ? _framing : _dressed) is { } made) return made;
        if (BuildingMaterials.For(Surface.Stone).Duplicate() is not StandardMaterial3D m) return BuildingMaterials.For(Surface.Stone);
        m.Uv1Triplanar = true;
        m.Uv1WorldTriplanar = true;
        m.Uv1Scale = Vector3.One * (frame ? 0.7f : 0.45f);
        if (frame) m.AlbedoColor = m.AlbedoColor.Darkened(0.3f);
        return frame ? _framing = m : _dressed = m;
    }

    /// <summary>A lantern hung from the mine's roof over a point (metres from the adit).</summary>
    void Hung(double x, double z, string colour, float energy = 0, float reach = 12, float attenuation = 1.2f)
    {
        var floor = At(x, z);
        Lantern.Hang(this, floor + Vector3.Up * (float)Greyhollow.Headroom(x, z), floor.Y, colour, energy, reach, attenuation);
    }

    /// <summary>The gallery: timber sets down its length, rails down its middle with a tub on them, spoil by the walls, and two lanterns.</summary>
    void DressGallery(MineRoom hall)
    {
        var timber = BuildingMaterials.For(Surface.Timber);
        var iron = new StandardMaterial3D { AlbedoColor = new Color("#3a3634"), Metallic = 0.75f, Roughness = 0.5f };
        var (x0, near) = (hall.X, hall.Z + hall.Length / 2);
        var face = Greyhollow.Face.Z;
        void Box(double x, double z, float up, Vector3 size, Material m, float yaw = 0) =>
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = At(x, z) + Vector3.Up * up, Rotation = new Vector3(0, yaw, 0) });
        // Timber sets: a post either side and a cap across, every four metres.
        var side = (float)hall.Radius - 0.45f;
        for (var z = near - 2; z > face + 2.5; z -= 4)
        {
            foreach (var s in new[] { -1, 1 }) Box(x0 + s * side, z, 1.65f, new Vector3(0.3f, 3.3f, 0.3f), timber);
            Box(x0, z, 3.4f, new Vector3(side * 2 + 0.4f, 0.32f, 0.32f), timber);
        }
        // The rails, on their sleepers, from the Silver Cut's end right up to the door.
        var run = (float)(near - face - 0.5);
        foreach (var s in new[] { -0.32, 0.32 }) Box(x0 + s, (near + face + 0.5) / 2, 0.13f, new Vector3(0.07f, 0.08f, run), iron);
        for (var z = near - 0.4; z > face + 0.5; z -= 0.9) Box(x0, z, 0.04f, new Vector3(1.05f, 0.07f, 0.2f), timber);
        // A tub on the rails, half full of ore, left where the last shift left it.
        var tub = near - 5;
        Box(x0, tub, 0.62f, new Vector3(0.92f, 0.6f, 1.3f), timber);
        var cart = new StaticBody3D { Position = At(x0, tub) + Vector3.Up * 0.5f };
        cart.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(0.96f, 0.95f, 1.34f) } });
        AddChild(cart);
        foreach (var dz in new[] { -0.5f, 0.5f }) Box(x0, tub + dz, 0.62f, new Vector3(0.96f, 0.08f, 0.06f), iron);
        foreach (var (dx, dz) in new[] { (-0.32, -0.42), (0.32, -0.42), (-0.32, 0.42), (0.32, 0.42) })
            AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.16f, Height = 0.08f }, MaterialOverride = iron, Position = At(x0 + dx * 1.25, tub + dz) + Vector3.Up * 0.2f, Rotation = new Vector3(0, 0, Mathf.Pi / 2) });
        var ore = new StandardMaterial3D { AlbedoColor = new Color("#5a524c"), Roughness = 1 };
        for (var i = 0; i < 4; i++) Box(x0 - 0.2 + i % 2 * 0.35, tub - 0.35 + i * 0.22, 0.98f, new Vector3(0.34f, 0.24f, 0.3f), ore, i);
        // The spoil and the leavings of the work, by the walls.
        Models.Place(this, "dungeon/rubble_large.glb", At(x0 + hall.Radius - 1.1, hall.Z + 3), 0.8f, 0.7f, solid: false);
        Models.Place(this, "dungeon/rubble_large.glb", At(x0 + hall.Radius - 1.2, face + 5), 0.6f, 2.1f, solid: false);
        Models.Place(this, "medieval/props/resource_stone.gltf", At(x0 - hall.Radius + 1.2, near - 3), 2.6f, 1.1f, solid: false);
        Models.Place(this, "dungeon/barrel_small.glb", At(x0 + hall.Radius - 0.9, near - 2.6), 0.7f, 0.4f);
        Models.Place(this, "dungeon/box_small.glb", At(x0 + hall.Radius - 1.0, near - 3.8), 0.7f, 1.2f);
        // Two lanterns down its middle, from the roof: one by the way in, one by the door.
        Hung(x0, hall.Z + 5, "#ffb060", 2.4f, 15, 1.4f);
        Hung(x0, face + 4, "#ffb060", 2.4f, 15, 1.4f);
    }

    /// <summary>
    /// The old face: dressed stone across the end of the gallery, wide enough to run well into the rock on both sides,
    /// its foot sunk in the floor and its top in the roof, so nothing squeezes by; a frame of bigger stones round the
    /// doorway; and the door, hung on its left, opening away into the drift. Barred, unless the deep's been opened.
    /// </summary>
    void BuildFace()
    {
        var root = new Node3D { Name = "OldFace", Position = FaceAt, Rotation = new Vector3(0, FaceYaw, 0) };
        AddChild(root);
        const float wide = 2.64f, high = 3.05f, deep = (float)Greyhollow.FaceThick;
        var reach = (float)(Greyhollow.HalfWidth * 2 + Cell * 4 + 2) / 2; // the drift, its rough walls, and more besides
        void Stone(Vector3 at, Vector3 size, Material m, bool solid = true)
        {
            if (!solid) { root.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = at }); return; }
            var body = new StaticBody3D { Position = at };
            body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m });
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
            root.AddChild(body);
        }
        // The wall: either side of the doorway, and over it up into the roof.
        foreach (var s in new[] { -1f, 1f })
            Stone(new Vector3(s * (wide / 2 + (reach - wide / 2) / 2), 3, -deep / 2), new Vector3(reach - wide / 2, 9, deep), Dressed());
        Stone(new Vector3(0, 3.0f + 2.25f, -deep / 2), new Vector3(wide + 0.02f, 4.5f, deep), Dressed());
        // The frame: two posts, a lintel, a worn step, in dressed stone standing proud of the wall.
        foreach (var s in new[] { -1f, 1f }) Stone(new Vector3(s * (wide / 2 + 0.28f), 1.7f, 0.12f), new Vector3(0.56f, 3.4f, 0.5f), Dressed(frame: true));
        Stone(new Vector3(0, 3.3f, 0.14f), new Vector3(wide + 1.4f, 0.6f, 0.56f), Dressed(frame: true));
        Stone(new Vector3(0, 0.04f, 0.3f), new Vector3(wide + 0.6f, 0.1f, 0.5f), Dressed(frame: true), solid: false);
        // The door, on its hinges.
        var oak = new StandardMaterial3D { AlbedoColor = new Color("#4a3424"), Roughness = 0.85f };
        var iron = new StandardMaterial3D { AlbedoColor = new Color("#2e2e32"), Roughness = 0.45f, Metallic = 0.8f };
        var door = new StaticBody3D { Name = "Door", Position = new Vector3(-wide / 2, 0, -0.25f) };
        root.AddChild(door);
        void Leaf(Vector3 at, Vector3 size, Material m) => door.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m, Position = at });
        Leaf(new Vector3(wide / 2, high / 2 + 0.02f, 0), new Vector3(wide, high, 0.22f), oak);
        var gap = new StandardMaterial3D { AlbedoColor = new Color("#2a1c12") };
        for (var i = 1; i < 6; i++) Leaf(new Vector3(i * wide / 6, high / 2, 0.112f), new Vector3(0.03f, high - 0.1f, 0.01f), gap); // the gaps between its planks
        foreach (var y in new[] { 0.45f, 1.55f, 2.65f }) Leaf(new Vector3(wide * 0.45f, y, 0.125f), new Vector3(wide * 0.86f, 0.12f, 0.03f), iron); // its straps
        door.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.12f, OuterRadius = 0.17f }, MaterialOverride = iron, Position = new Vector3(wide - 0.45f, 1.4f, 0.16f), Rotation = new Vector3(Mathf.Pi / 2, 0, 0) });
        door.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(wide, high, 0.22f) }, Position = new Vector3(wide / 2, high / 2 + 0.02f, 0) });
        _door = door;
        if (!book.Broken) Bar();
    }

    /// <summary>Iron bars across the door on the gallery's side, their ends sunk in the frame, and a chain and lock between them.</summary>
    void Bar()
    {
        if (_bars is not null || _door?.GetParent() is not Node3D root) return;
        if (_doorOpen) SwingDoor(false);
        var iron = new StandardMaterial3D { AlbedoColor = new Color("#26262a"), Roughness = 0.5f, Metallic = 0.85f };
        var bars = new Node3D { Name = "Bars" };
        foreach (var y in new[] { 0.9f, 2.2f })
            bars.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3.5f, 0.16f, 0.12f) }, MaterialOverride = iron, Position = new Vector3(0, y, 0) });
        bars.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.05f, 1.3f, 0.05f) }, MaterialOverride = iron, Position = new Vector3(0.5f, 1.55f, 0.08f) });
        bars.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.22f, 0.26f, 0.1f) }, MaterialOverride = iron, Position = new Vector3(0.5f, 1.5f, 0.12f) });
        root.AddChild(bars);
        _bars = bars;
    }

    /// <summary>The bars sprung and the door broken in, as the face is broken through.</summary>
    void BreakDoor()
    {
        if (_bars is { } bars)
        {
            Effects.Burst(main, bars.GlobalPosition + Vector3.Up * 1.5f, DamageKind.Physical, 3);
            bars.QueueFree();
            _bars = null;
        }
        Effects.Smoke(main, FaceAt + Vector3.Up, 3);
        SwingDoor(true, hard: true);
    }

    /// <summary>The door turned on its hinges: open, away into the drift, or shut again. Hard, if it's being broken in.</summary>
    void SwingDoor(bool open, bool hard = false)
    {
        if (_door is not { } door || !IsInstanceValid(door)) return;
        _doorOpen = open;
        var to = new Vector3(0, open ? Mathf.Pi / 2 : 0, 0);
        if (!IsInsideTree()) { door.Rotation = to; return; }
        CreateTween().TweenProperty(door, "rotation", to, hard ? 0.25 : 1.1).SetTrans(Tween.TransitionType.Sine);
        Sound.At(open ? "ui/open" : "ui/close", FaceAt + Vector3.Up, hard ? 2 : -2, hard ? 0.6f : 0.8f);
    }

    /// <summary>E at the old door, once the deep's been held: open it, or shut it again.</summary>
    public void ToggleDoor()
    {
        if (_bars is not null) return;
        SwingDoor(!_doorOpen);
    }
}
