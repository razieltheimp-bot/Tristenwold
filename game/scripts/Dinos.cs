using Godot;

namespace Tristinwold.Game;

/// <summary>
/// The thunder-lizards of the Elderwild, built from shapes like the wolves and the bears before the models came: the
/// two-legged hunters (a raptor the size of a man, a tyrant the size of a house, the sailback with its fin), and the
/// longneck, whose head is up among the treetops. They stride, their tails sway behind them, and they lunge to bite.
/// </summary>
public partial class Saurian : Body
{
    readonly List<(Node3D Leg, float Phase)> _legs = [];
    readonly List<StandardMaterial3D> _materials = [];
    Node3D _trunk = new(), _head = new(), _tail = new(), _neck = new();
    float _phase, _speed, _lunge, _stride = 0.6f, _bob = 0.08f, _rest, _reach = 0.3f;
    Vector3 _neckAt;
    bool _dead;
    double _flash;

    public override Node3D? HeadPart => _head;
    public override Node3D? TorsoPart => _trunk;

    MeshInstance3D Part(Node3D parent, Mesh mesh, Color colour, Vector3 at, Vector3? rotation = null)
    {
        var mat = new StandardMaterial3D { AlbedoColor = colour, Roughness = 0.9f };
        _materials.Add(mat);
        var m = new MeshInstance3D { Mesh = mesh, Position = at, RotationDegrees = rotation ?? Vector3.Zero, MaterialOverride = mat };
        parent.AddChild(m);
        return m;
    }

    void Eyes(float k, float wide, float up, float forward, Color colour)
    {
        foreach (var side in new[] { -1f, 1f })
            Part(_head, new SphereMesh { Radius = 0.05f * k, Height = 0.1f * k }, colour, new Vector3(side * wide * k, up * k, forward * k));
    }

    /// <summary>A hunter on two legs: a deep body carried level, a heavy head on a short neck, little arms, and a tail held out behind to balance it. With a sail down its back, a sailback.</summary>
    public static Saurian Hunter(float k, Color skin, Color belly, bool sail = false)
    {
        var s = new Saurian { _stride = 0.75f, _bob = 0.06f * k, _reach = 0.35f * k };
        var hip = 1.05f * k;
        s._rest = hip;
        s._trunk = new Node3D { Position = new Vector3(0, hip, 0) };
        s.AddChild(s._trunk);
        s.Part(s._trunk, new CapsuleMesh { Radius = 0.38f * k, Height = 1.7f * k }, skin, new Vector3(0, 0.1f * k, -0.15f * k), new Vector3(100, 0, 0));
        s.Part(s._trunk, new CapsuleMesh { Radius = 0.3f * k, Height = 1.3f * k }, belly, new Vector3(0, -0.05f * k, -0.15f * k), new Vector3(100, 0, 0));
        // The neck, and the head on the end of it: a long skull, a lower jaw, a row of teeth between.
        s._neckAt = new Vector3(0, 0.36f * k, -0.82f * k);
        s._neck = new Node3D { Position = s._neckAt };
        s._trunk.AddChild(s._neck);
        s.Part(s._neck, new CapsuleMesh { Radius = 0.21f * k, Height = 0.8f * k }, skin, new Vector3(0, 0.2f * k, -0.14f * k), new Vector3(-35, 0, 0));
        s._head = new Node3D { Position = new Vector3(0, 0.5f * k, -0.4f * k) };
        s._neck.AddChild(s._head);
        s.Part(s._head, new BoxMesh { Size = new Vector3(0.36f, 0.32f, 0.72f) * k }, skin, new Vector3(0, 0.05f * k, -0.2f * k));
        s.Part(s._head, new BoxMesh { Size = new Vector3(0.3f, 0.11f, 0.62f) * k }, belly, new Vector3(0, -0.2f * k, -0.2f * k), new Vector3(8, 0, 0));
        s.Part(s._head, new BoxMesh { Size = new Vector3(0.31f, 0.06f, 0.5f) * k }, new Color("#efe8d2"), new Vector3(0, -0.12f * k, -0.26f * k));
        s.Eyes(k, 0.185f, 0.13f, -0.06f, new Color("#f0c020"));
        foreach (var side in new[] { -1f, 1f }) // the brow ridges
            s.Part(s._head, new BoxMesh { Size = new Vector3(0.08f, 0.08f, 0.24f) * k }, skin.Darkened(0.25f), new Vector3(side * 0.15f * k, 0.23f * k, -0.04f * k));
        // The tail, thick at the root and tapering.
        s._tail = new Node3D { Position = new Vector3(0, 0.08f * k, 0.55f * k) };
        s._trunk.AddChild(s._tail);
        s.Part(s._tail, new CylinderMesh { TopRadius = 0.3f * k, BottomRadius = 0.03f * k, Height = 2.1f * k, RadialSegments = 10 }, skin, new Vector3(0, 0, 1.0f * k), new Vector3(-92, 0, 0));
        // Little arms.
        foreach (var side in new[] { -1f, 1f })
            s.Part(s._trunk, new CapsuleMesh { Radius = 0.05f * k, Height = 0.36f * k }, skin.Darkened(0.15f), new Vector3(side * 0.3f * k, -0.05f * k, -0.72f * k), new Vector3(40, 0, 0));
        // And the legs it's all carried on.
        foreach (var side in new[] { -1f, 1f })
        {
            var leg = new Node3D { Position = new Vector3(side * 0.3f * k, hip, 0.05f * k) };
            s.AddChild(leg);
            s.Part(leg, new CapsuleMesh { Radius = 0.18f * k, Height = 0.72f * k }, skin, new Vector3(0, -0.3f * k, -0.05f * k), new Vector3(20, 0, 0));
            s.Part(leg, new CapsuleMesh { Radius = 0.1f * k, Height = 0.62f * k }, skin.Darkened(0.2f), new Vector3(0, -0.74f * k, 0.04f * k), new Vector3(-15, 0, 0));
            s.Part(leg, new BoxMesh { Size = new Vector3(0.22f, 0.08f, 0.42f) * k }, skin.Darkened(0.3f), new Vector3(0, -1.01f * k, -0.1f * k));
            s._legs.Add((leg, side < 0 ? 0 : Mathf.Pi));
        }
        if (sail)
            for (var i = 0; i < 8; i++)
            {
                var tall = k * (0.25f + 0.75f * Mathf.Sin(Mathf.Pi * (i + 0.5f) / 8));
                s.Part(s._trunk, new BoxMesh { Size = new Vector3(0.05f * k, tall, 0.24f * k) }, new Color("#b0482a").Lerp(skin, i % 2 * 0.3f), new Vector3(0, 0.42f * k + tall / 2, -0.95f * k + i * 0.24f * k));
            }
        return s;
    }

    /// <summary>A longneck: a body like a barn on four pillars, a tail as long again, and a neck that goes up, and up.</summary>
    public static Saurian Longneck(float k, Color skin, Color belly)
    {
        var s = new Saurian { _stride = 0.3f, _bob = 0.04f * k, _reach = 0.5f * k };
        var hip = 1.6f * k;
        s._rest = hip + 0.5f * k;
        s._trunk = new Node3D { Position = new Vector3(0, s._rest, 0) };
        s.AddChild(s._trunk);
        s.Part(s._trunk, new CapsuleMesh { Radius = 0.75f * k, Height = 3.0f * k }, skin, Vector3.Zero, new Vector3(90, 0, 0));
        s.Part(s._trunk, new CapsuleMesh { Radius = 0.62f * k, Height = 2.6f * k }, belly, new Vector3(0, -0.18f * k, 0), new Vector3(90, 0, 0));
        s._neckAt = new Vector3(0, 0.35f * k, -1.3f * k);
        s._neck = new Node3D { Position = s._neckAt };
        s._trunk.AddChild(s._neck);
        for (var i = 0; i < 5; i++)
            s.Part(s._neck, new CapsuleMesh { Radius = (0.34f - i * 0.04f) * k, Height = 1.1f * k }, skin, new Vector3(0, (0.3f + i * 0.72f) * k, (-0.2f - i * 0.42f) * k), new Vector3(-32, 0, 0));
        s._head = new Node3D { Position = new Vector3(0, 3.6f * k, -2.3f * k) };
        s._neck.AddChild(s._head);
        s.Part(s._head, new BoxMesh { Size = new Vector3(0.34f, 0.26f, 0.6f) * k }, skin, new Vector3(0, 0, -0.18f * k));
        s.Part(s._head, new BoxMesh { Size = new Vector3(0.28f, 0.08f, 0.5f) * k }, belly, new Vector3(0, -0.15f * k, -0.18f * k));
        s.Eyes(k, 0.175f, 0.06f, -0.08f, new Color("#201810"));
        s._tail = new Node3D { Position = new Vector3(0, 0.1f * k, 1.35f * k) };
        s._trunk.AddChild(s._tail);
        s.Part(s._tail, new CylinderMesh { TopRadius = 0.5f * k, BottomRadius = 0.03f * k, Height = 3.8f * k, RadialSegments = 10 }, skin, new Vector3(0, -0.3f * k, 1.8f * k), new Vector3(-99, 0, 0));
        var n = 0;
        foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
        {
            var leg = new Node3D { Position = new Vector3(x * 0.5f * k, hip + 0.2f * k, z * 1.0f * k) };
            s.AddChild(leg);
            s.Part(leg, new CapsuleMesh { Radius = 0.27f * k, Height = hip + 0.4f * k }, skin.Darkened(0.12f), new Vector3(0, -hip / 2 - 0.05f * k, 0));
            s.Part(leg, new CylinderMesh { TopRadius = 0.3f * k, BottomRadius = 0.34f * k, Height = 0.22f * k }, skin.Darkened(0.3f), new Vector3(0, -hip - 0.09f * k, 0));
            s._legs.Add((leg, n++ is 0 or 3 ? 0 : Mathf.Pi));
        }
        return s;
    }

    public override void _Process(double delta)
    {
        var d = (float)delta;
        if (_flash > 0 && (_flash -= delta) <= 0) foreach (var m in _materials) m.EmissionEnabled = false;
        if (_dead) return;
        _phase += d * (1.6f + _speed * 1.3f);
        var swing = Mathf.Clamp(_speed / 6f, 0, 1) * _stride;
        foreach (var (leg, phase) in _legs) leg.Rotation = new Vector3(Mathf.Sin(_phase + phase) * swing, 0, 0);
        _trunk.Position = _trunk.Position with { Y = _rest + _bob * Mathf.Abs(Mathf.Sin(_phase)) * Mathf.Clamp(_speed / 3f, 0, 1) };
        _tail.Rotation = new Vector3(0, Mathf.Sin(_phase * 0.5f) * (0.12f + swing * 0.2f), 0);
        _lunge = Mathf.MoveToward(_lunge, 0, d * 2.4f);
        _neck.Position = _neckAt + new Vector3(0, 0, -_lunge * _reach);
        _neck.Rotation = new Vector3(-_lunge * 0.45f, Mathf.Sin(_phase * 0.31f) * 0.06f, 0);
    }

    public override void Move(float speed, bool grounded, bool swimming) => _speed = speed;
    public override void Attack(bool heavy = false) => _lunge = 1;
    public override void Cast() => _lunge = 1;

    public override void Hurt()
    {
        foreach (var m in _materials) { m.EmissionEnabled = true; m.Emission = new Color("#ff4020"); m.EmissionEnergyMultiplier = 0.6f; }
        _flash = 0.15;
    }

    public override void Die()
    {
        _dead = true;
        CreateTween().TweenProperty(this, "rotation:z", Mathf.Pi / 2, 0.7);
    }

    public override void Rise()
    {
        _dead = false;
        Rotation = Vector3.Zero;
    }

    public override void Mark(Color colour)
    {
        foreach (var m in _materials) m.AlbedoColor = m.AlbedoColor.Lerp(colour, 0.35f);
    }

    /// <summary>An empire's soldier: a knight's body in gilt plate.</summary>
    static Body Gilded(float scale, Color gilt)
    {
        var f = Figure.Create("Knight");
        Models.Tint(f, gilt, 0);
        f.Scale = Vector3.One * scale;
        return f;
    }

    /// <summary>The body for one of the Elderwild's great beasts or the sea trenches' dwellers, if this is one.</summary>
    public static Body? For(string look) => look switch
    {
        "raptor" => Hunter(1f, new Color("#6a7a3a"), new Color("#c8b878")),
        "tyrant" => Hunter(3.1f, new Color("#5a4a32"), new Color("#b09a6a")),
        "sailback" => Hunter(2.5f, new Color("#3a5a5a"), new Color("#a8b890"), sail: true),
        "longneck" => Longneck(1.8f, new Color("#6a7a6a"), new Color("#b8b89a")),
        "threehorn" => Beast.Threehorn(1.9f),
        "plateback" => Beast.Plateback(1.8f),
        "elder_bear" => (Body?)Creature.Create("bear.glb", 4.2f) ?? Beast.Bear(),
        "elder_boar" => (Body?)Creature.Create("boar.glb", 2.6f) ?? Beast.Bear(),
        "elder_wolf" => (Body?)Creature.Create("wolf.glb", 2.3f) ?? Beast.Wolf(new Color("#5a5650")),
        "elder_tiger" => (Body?)Creature.Create("tiger.glb", 3.0f) ?? Beast.Wolf(new Color("#d8a050")),
        "elder_croc" => (Body?)Creature.Create("crocodile.glb", 1.6f) ?? Beast.Crab(2.4f, new Color("#4a5a34"), new Color("#2e3a20")),
        "elder_aurochs" => (Body?)Creature.Create("bull.glb", 4.4f) ?? Beast.Bear(),
        "elder_stag" => (Body?)Deer.Create(4.0f) ?? Beast.Wolf(new Color("#8a6a48")),
        "elder_crab" => Beast.Crab(2.8f, new Color("#b0683a"), new Color("#7a4020")),
        "trench_crab" => Beast.Crab(2.4f, new Color("#3a5a6a"), new Color("#1e3440")),
        "gate_warden" => Beast.Crab(8.5f, new Color("#24424e"), new Color("#0e2028")),
        "abyss_eel" => Serpent.Create(Serpent.Look.Land),
        "drowned_diver" => Figure.Create("draugr"),
        // Out in the dark (see VoidLife): what crawls a dead world, what hunts a living one, its own people, and an empire's soldiers.
        "dust_crawler" => Beast.Crab(2.2f, new Color("#8a8078"), new Color("#4a443e")),
        "void_stalker" => (Body?)Creature.Create("tiger.glb", 2.0f, new Color("#8a5ad0")) ?? Beast.Wolf(new Color("#6a3a9a")),
        "starborn" or "starborn_elder" => (Body?)Creature.Create("forest_monster.glb", look == "starborn_elder" ? 2.6f : 2.1f, new Color("#7ad0c0")) ?? Figure.Create("townsfolk"),
        "star_legionary" => Gilded(1f, new Color("#c8a040")),
        "star_legate" => Gilded(1.6f, new Color("#f0d870")),
        _ => null,
    };
}

public partial class Beast
{
    /// <summary>A crab of any size and shell.</summary>
    public static Beast Crab(float k, Color shell, Color dark)
    {
        var b = Build(shell, dark, 0.5f * k, 0.7f * k, 0.22f * k, 0.25f * k, 0, ears: false);
        b._torso.Scale = new Vector3(1.6f, 0.6f, 1.2f);
        // Its claws, held out in front.
        foreach (var side in new[] { -1f, 1f })
        {
            b.Part(b._torso, new CapsuleMesh { Radius = 0.07f * k, Height = 0.5f * k }, dark, new Vector3(side * 0.34f * k, 0, -0.42f * k), new Vector3(70, side * 25, 0));
            b.Part(b._torso, new SphereMesh { Radius = 0.14f * k, Height = 0.22f * k }, shell, new Vector3(side * 0.42f * k, 0.02f * k, -0.66f * k));
        }
        return b;
    }

    /// <summary>A threehorn: a barrel on four short legs, a bony frill behind its head, two long horns over its eyes and one on its nose.</summary>
    public static Beast Threehorn(float k)
    {
        var (skin, dark) = (new Color("#7a6a4a"), new Color("#54452c"));
        var b = Build(skin, dark, 2.2f * k, 1.15f * k, 0.55f * k, 0.75f * k, 0.9f * k, ears: false);
        b.Part(b._head, new CylinderMesh { TopRadius = 0.62f * k, BottomRadius = 0.62f * k, Height = 0.08f * k, RadialSegments = 14 }, dark, new Vector3(0, 0.3f * k, 0.22f * k), new Vector3(68, 0, 0));
        var horn = new Color("#e8dcc0");
        foreach (var side in new[] { -1f, 1f })
            b.Part(b._head, new CylinderMesh { TopRadius = 0.005f, BottomRadius = 0.07f * k, Height = 0.75f * k }, horn, new Vector3(side * 0.2f * k, 0.42f * k, -0.45f * k), new Vector3(-62, 0, 0));
        b.Part(b._head, new CylinderMesh { TopRadius = 0.005f, BottomRadius = 0.06f * k, Height = 0.3f * k }, horn, new Vector3(0, 0.08f * k, -0.72f * k), new Vector3(-40, 0, 0));
        b._stride = 0.4f;
        return b;
    }

    /// <summary>A plateback: low at the head, high at the hip, two rows of plates down its spine and spikes on the end of its tail.</summary>
    public static Beast Plateback(float k)
    {
        var (skin, dark) = (new Color("#5a6a3a"), new Color("#3a4624"));
        var b = Build(skin, dark, 2.4f * k, 1.1f * k, 0.5f * k, 0.4f * k, 1.2f * k, ears: false);
        var plate = new Color("#b8642a");
        for (var i = 0; i < 8; i++)
        {
            var tall = k * (0.3f + 0.4f * Mathf.Sin(Mathf.Pi * (i + 0.5f) / 8));
            b.Part(b._torso, new BoxMesh { Size = new Vector3(0.05f * k, tall, tall) }, plate, new Vector3((i % 2 == 0 ? -0.08f : 0.08f) * k, 0.55f * k + tall * 0.35f, (-1.0f + i * 0.28f) * k), new Vector3(45, 0, 0));
        }
        foreach (var side in new[] { -1f, 1f })
            foreach (var along in new[] { 0f, 0.25f })
                b.Part(b._torso, new CylinderMesh { TopRadius = 0.005f, BottomRadius = 0.05f * k, Height = 0.5f * k }, new Color("#e8dcc0"), new Vector3(side * 0.2f * k, 0.02f * k, (1.9f + along) * k), new Vector3(0, 0, side * -70));
        b._stride = 0.35f;
        return b;
    }
}
