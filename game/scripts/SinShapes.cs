using Godot;

namespace Tristinwold.Game;

public partial class Main
{
    /// <summary>
    /// Where things hang on a Sin, in its own space (it faces -Z, its back is +Z): the crown of its head, the middle and
    /// front of its face, its chest, its belly, its back and how far out its hands are. Measured from the top of the
    /// figure and where its head joins on, which works for the big-headed cartoon figures and the real bodies alike.
    /// </summary>
    readonly record struct SinFrame(float Top, float Head, float Face, float Chest, float Belly, float Back, float Front, float Reach);

    static SinFrame FrameOf(Enemy e)
    {
        var box = Models.Bounds(e.Figure);
        var top = box.Size.Y > 0.5f ? box.End.Y : 1.9f;
        var neck = top * 0.55f;
        if (e.Figure.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault() is { } k
            && Math.Max(k.FindBone("head"), k.FindBone("Head")) is var hd and >= 0)
            neck = Mathf.Clamp((e.GlobalTransform.AffineInverse() * (k.GlobalTransform * k.GetBoneGlobalRest(hd).Origin)).Y, top * 0.35f, top * 0.95f);
        var head = (neck + top) / 2;
        return new SinFrame(top, head, -(top - neck) * 0.45f - 0.02f, neck * 0.85f, neck * 0.72f, top * 0.1f, -top * 0.14f, top * 0.2f);
    }

    /// <summary>The light a Sin gives off: from above and behind it, so it rims the figure instead of washing it out; and a few motes about it.</summary>
    static void SinAura(Enemy e, SinFrame f, Color colour, float strength, int motes = 24)
    {
        e.AddChild(Placed(Lairfolk.Light("#" + colour.ToHtml(false), 0.6f + strength * 0.2f, 4 + strength, flicker: 0.15f), new Vector3(0, f.Top + 0.5f, f.Back + 0.9f)));
        if (motes > 0)
            e.AddChild(Placed(Lairfolk.Motes(new Color(colour, 0.85f), 0.06f, motes, new Vector3(f.Reach * 1.6f, f.Top * 0.45f, 0.5f), 0.9f), new Vector3(0, f.Top * 0.5f, 0)));
    }

    /// <summary>A flat shape with its colour shading from the middle out: a moth's wing, a bat's membrane.</summary>
    static ArrayMesh Fan(Vector2[] outline, Vector2 middle, Color inner, Color outer, float side)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 At(Vector2 p) => new(p.X * side, p.Y, 0);
        for (var i = 0; i < outline.Length; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Length]);
            st.SetNormal(Vector3.Back); st.SetColor(inner); st.AddVertex(At(middle));
            st.SetNormal(Vector3.Back); st.SetColor(outer); st.AddVertex(At(a));
            st.SetNormal(Vector3.Back); st.SetColor(outer); st.AddVertex(At(b));
        }
        return st.Commit();
    }

    static StandardMaterial3D WingSkin(float alpha, Color? glow = null, float glowing = 0) => new()
    {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.9f,
        Transparency = alpha < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        AlbedoColor = new Color(1, 1, 1, alpha), RimEnabled = true, Rim = 0.4f, RimTint = 0.5f,
        EmissionEnabled = glow is not null, Emission = glow ?? Colors.Black, EmissionEnergyMultiplier = glowing,
    };

    /// <summary>
    /// Sloth's wings: a great grey moth's, two lobes a side, soft-edged, with a dark eye on each forewing; folded half
    /// shut and opening slowly, as if even that were an effort.
    /// </summary>
    static void MothWings(Enemy e, SinFrame f, float size, Color dust, Color eye, bool unbound, Vector3? root = null)
    {
        var fore = new[] { new Vector2(0, 0.05f), new(0.2f, 0.32f), new(0.5f, 0.58f), new(0.85f, 0.7f), new(1.08f, 0.6f), new(1.12f, 0.38f), new(0.95f, 0.14f), new(0.65f, -0.02f), new(0.3f, -0.08f), new(0.02f, -0.06f) };
        var hind = new[] { new Vector2(0.02f, -0.06f), new(0.32f, -0.1f), new(0.6f, -0.22f), new(0.74f, -0.46f), new(0.62f, -0.72f), new(0.38f, -0.74f), new(0.16f, -0.5f), new(0.02f, -0.24f) };
        var wing = WingSkin(unbound ? 0.88f : 0.95f, unbound ? dust : null, 0.25f);
        var spot = new StandardMaterial3D { AlbedoColor = eye, CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 1 };
        var ring = new StandardMaterial3D { AlbedoColor = dust.Lightened(0.45f), CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 1 };
        var edge = dust.Lightened(0.25f) with { A = 1 };
        var dark = dust.Darkened(0.35f) with { A = 1 };
        var beat = new WingBeat { Name = "SinWings", Sweep = 30, Swing = 12, Pace = 0.55f };
        e.AddChild(beat);
        foreach (var side in new[] { -1f, 1f })
        {
            var pivot = new Node3D { Name = side < 0 ? "WingL" : "WingR", Position = (root ?? new Vector3(0, f.Chest + 0.05f, f.Back - 0.04f)) + Vector3.Right * side * 0.1f * (root is null ? 1 : size), Scale = Vector3.One * size };
            beat.AddChild(pivot);
            beat.Wings.Add((pivot, side));
            pivot.AddChild(new MeshInstance3D { Name = "SinWing", Mesh = Fan(fore, new Vector2(0.45f, 0.25f), dark, edge, side), MaterialOverride = wing });
            pivot.AddChild(new MeshInstance3D { Name = "SinWing", Mesh = Fan(hind, new Vector2(0.32f, -0.36f), dark, edge, side), MaterialOverride = wing });
            // the eye on the forewing: a pale ring round a dark pupil, sat just proud of the wing on both faces
            foreach (var z in new[] { 0.006f, -0.006f })
            {
                pivot.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.13f, BottomRadius = 0.13f, Height = 0.002f, RadialSegments = 16 }, MaterialOverride = ring, Position = new Vector3(side * 0.66f, 0.36f, z), RotationDegrees = new Vector3(90, 0, 0) });
                pivot.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.075f, BottomRadius = 0.075f, Height = 0.002f, RadialSegments = 16 }, MaterialOverride = spot, Position = new Vector3(side * 0.66f, 0.36f, z * 1.6f), RotationDegrees = new Vector3(90, 0, 0) });
            }
        }
        // a furred body between them, where the wings meet the back
        if (root is null) e.AddChild(new MeshInstance3D { Name = "SinWingRoot", Mesh = new CapsuleMesh { Radius = 0.09f * size, Height = 0.5f * size }, MaterialOverride = new StandardMaterial3D { AlbedoColor = dark, Roughness = 1 }, Position = new Vector3(0, f.Chest - 0.05f, f.Back) });
    }

    /// <summary>
    /// Lust's wings: black leather on long fingers, scalloped between them, thorns down the leading edge and a violet
    /// light in the membrane; they beat as she comes on.
    /// </summary>
    static void BatWings(Enemy e, SinFrame f, float size, Color skin, Color vein, bool unbound, Vector3? root = null)
    {
        var wrist = new Vector2(0.55f, 0.5f);
        Vector2[] tips = [new(1.45f, 0.62f), new(1.4f, 0.08f), new(1.08f, -0.42f), new(0.58f, -0.66f)];
        var outline = new List<Vector2> { new(0, 0), wrist, tips[0] };
        for (var i = 1; i < tips.Length; i++)
        {
            var mid = (tips[i - 1] + tips[i]) / 2;
            outline.Add(mid.Lerp(wrist, 0.28f)); // the scallop, pulled in towards the wrist
            outline.Add(tips[i]);
        }
        outline.Add(new Vector2(0.06f, -0.55f));
        var membrane = WingSkin(unbound ? 0.92f : 0.97f, unbound ? vein : null, 0.15f);
        var bone = new StandardMaterial3D { AlbedoColor = skin.Darkened(0.4f), Roughness = 0.6f, RimEnabled = true, Rim = 0.5f, RimTint = 0.6f };
        var thorn = new StandardMaterial3D { AlbedoColor = new Color("#2a1a2a"), Roughness = 0.4f, EmissionEnabled = true, Emission = vein, EmissionEnergyMultiplier = unbound ? 0.8f : 0.3f };
        var beat = new WingBeat { Name = "SinWings", Sweep = 22, Swing = unbound ? 20 : 14, Pace = unbound ? 1.6f : 1.1f };
        e.AddChild(beat);
        foreach (var side in new[] { -1f, 1f })
        {
            var pivot = new Node3D { Name = side < 0 ? "WingL" : "WingR", Position = (root ?? new Vector3(0, f.Chest + 0.08f, f.Back - 0.04f)) + Vector3.Right * side * 0.14f * (root is null ? 1 : size), Scale = Vector3.One * size };
            beat.AddChild(pivot);
            beat.Wings.Add((pivot, side));
            pivot.AddChild(new MeshInstance3D { Name = "SinWing", Mesh = Fan([.. outline], new Vector2(0.55f, 0.05f), skin, skin.Lerp(vein, 0.45f), side), MaterialOverride = membrane });
            Vector3 P(Vector2 v, float z = 0.012f) => new(v.X * side, v.Y, z);
            pivot.AddChild(Rod(P(Vector2.Zero), P(wrist), 0.035f, bone));
            foreach (var t in tips) pivot.AddChild(Rod(P(wrist), P(t), 0.018f, bone));
            // the thumb-claw at the wrist and thorns along the arm
            pivot.AddChild(Spike(P(wrist), new Vector3(side * 0.3f, 1, 0.1f), 0.16f, 0.025f, thorn));
            for (var k = 1; k <= 3; k++)
                pivot.AddChild(Spike(P(wrist * (k / 4f)), new Vector3(side * 0.2f, 1, 0.2f), 0.09f, 0.018f, thorn));
        }
    }

    /// <summary>A rod from one point to another: a wing's bone.</summary>
    static MeshInstance3D Rod(Vector3 from, Vector3 to, float radius, Material m)
    {
        var d = to - from;
        var up = d.Normalized();
        var side = up.Cross(Mathf.Abs(up.Y) < 0.95f ? Vector3.Up : Vector3.Right).Normalized();
        return new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = radius * 0.6f, BottomRadius = radius, Height = d.Length(), RadialSegments = 6, Rings = 1 }, MaterialOverride = m,
            Transform = new Transform3D(new Basis(side, up, side.Cross(up)), from + d / 2),
        };
    }
}

/// <summary>A pair of wings, swept back and beating slowly about the shoulders.</summary>
public partial class WingBeat : Node3D
{
    public float Sweep = 25, Swing = 12, Pace = 1;
    public readonly List<(Node3D Wing, float Side)> Wings = [];
    double _t;

    public override void _Ready() => _t = GD.Randf() * 10;

    public override void _Process(double delta)
    {
        _t += delta;
        var open = (float)Math.Sin(_t * Pace * Math.Tau);
        foreach (var (wing, side) in Wings)
            if (IsInstanceValid(wing))
                wing.Rotation = new Vector3(Mathf.DegToRad(8), Mathf.DegToRad(-side * (Sweep + Swing * open)), Mathf.DegToRad(side * 6 * open));
    }

    /// <summary>The angle the wings stand at now (for the self-test).</summary>
    public float OpenForTest => Wings.Count > 0 ? Mathf.RadToDeg(Mathf.Abs(Wings[0].Wing.Rotation.Y)) : 0;
}

/// <summary>Turns slowly about its own upright: shards of mirror circling Envy.</summary>
public partial class Spinner : Node3D
{
    public float Turn = 0.5f;
    public override void _Process(double delta) => RotateY(Turn * (float)delta);
}
