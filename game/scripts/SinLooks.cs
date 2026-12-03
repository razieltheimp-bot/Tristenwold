using Godot;

namespace Tristinwold.Game;

/// <summary>
/// What makes the Sins' second forms (and Ulfgar's rage) more than the first made bigger: horns grown on the head,
/// a serpent's tail, wings of light, and looks laid over the whole figure (lava running in cracks, molten gold in the
/// seams, a glow at the edges like fog with the moon behind it). For the cartoon figures, on their own bones (see
/// <see cref="Graft"/>), so they move as the figure moves.
/// </summary>
public static class SinLooks
{
    /// <summary>The figure's skeleton to grow things on, and the bone its head hangs from.</summary>
    public static (Graft G, string Head)? Bones(Node3D figure) =>
        Graft.On(figure) is { } g ? (g, new[] { "head", "Head", "neck", "Neck" }.FirstOrDefault(g.Has) ?? "head") : null;

    /// <summary>A pair of horns off the head, curling as asked, the last few steps of each in another material (alight, or gilded).</summary>
    public static void Horns(Node3D figure, Vector3 out_, Vector3 bend, float length, float radius, Material horn, Material tip, int steps = 8, float apart = 0.13f, float up = 0.27f)
    {
        if (Bones(figure) is not { } b) return;
        var h = b.G.Bone(b.Head);
        var t = b.G.Tall;
        foreach (var side in new[] { -1f, 1f })
            Wildfolk.Curve(b.G, b.Head, h + new Vector3(side * t * apart, t * up, 0), new Vector3(out_.X * side, out_.Y, out_.Z), new Vector3(bend.X * side, bend.Y, bend.Z),
                t * length, t * radius, steps, i => i >= steps - 2 ? tip : horn);
    }

    /// <summary>Spikes off both shoulders (rock, gold, thorn), fanning out.</summary>
    public static void ShoulderSpikes(Node3D figure, int each, float length, float radius, Material a, Material b)
    {
        if (Graft.On(figure) is not { } g) return;
        var t = g.Tall;
        foreach (var bone in new[] { "upperarm.l", "upperarm.r", "UpperArm.L", "UpperArm.R" }.Where(g.Has))
        {
            var at = g.Bone(bone);
            var side = Mathf.Sign(at.X);
            for (var k = 0; k < each; k++)
                g.Spike(bone, at + new Vector3(0, t * 0.03f, (k - (each - 1) / 2f) * t * 0.04f), new Vector3(side * 0.5f, 1, (k - (each - 1) / 2f) * 0.35f + 0.25f), t * length * (k == each / 2 ? 1.25f : 1), t * radius, k % 2 == 0 ? a : b, 5);
        }
    }

    /// <summary>A crest of spikes down the back, from the neck to the hips.</summary>
    public static void BackSpikes(Node3D figure, int n, float length, float radius, Material a, Material b)
    {
        if (Graft.On(figure) is not { } g) return;
        var t = g.Tall;
        var bones = new[] { "chest", "spine", "Chest", "Spine" }.Where(g.Has).ToList();
        if (bones.Count == 0) return;
        var (top, bottom) = (g.Bone(bones[0]), g.Bone(bones[^1]));
        for (var k = 0; k < n; k++)
        {
            var f = n == 1 ? 0 : k / (n - 1f);
            var at = top.Lerp(bottom, f) + new Vector3(0, t * 0.04f, t * 0.1f);
            g.Spike(f < 0.5f ? bones[0] : bones[^1], at, new Vector3(0, 0.5f, 1), t * length * (1 - 0.4f * f), t * radius, k % 2 == 0 ? a : b, 5);
        }
    }

    /// <summary>
    /// Envy's serpent tail: from the hips, curling down to the ground and away behind her in a long S, tapering, mirror
    /// scales banded green; it sways.
    /// </summary>
    public static Node3D SerpentTail(Node3D on, Vector3 hips, float length, float radius, Material scale, Material band)
    {
        var tail = new TailSway { Name = "SerpentTail", Position = hips };
        on.AddChild(tail);
        const int n = 22;
        var at = Vector3.Zero;
        for (var i = 0; i < n; i++)
        {
            var f = i / (n - 1f);
            var r = radius * (1 - 0.85f * f);
            var seg = new MeshInstance3D { Mesh = new SphereMesh { Radius = r, Height = r * 2, RadialSegments = 16, Rings = 8 }, MaterialOverride = i % 3 == 1 ? band : scale, Position = at };
            tail.AddChild(seg);
            tail.Segments.Add(seg);
            // down to the ground over the first third, then back along it in a long S
            var drop = f < 0.3f ? -hips.Y / (n * 0.3f) : 0;
            var sideways = Mathf.Sin(f * Mathf.Pi * 2) * length / n * 0.6f;
            at += new Vector3(sideways, drop, length / n);
            if (f >= 0.3f) at.Y = r - hips.Y;
        }
        return tail;
    }

    /// <summary>
    /// Pride's wings: great blades of white light, a dozen a side, fanned out from the shoulders like a sun's rays and
    /// beating slowly (they're for being seen, not for flying).
    /// </summary>
    public static WingBeat LightWings(Node3D on, Vector3 at, float span)
    {
        var beat = new WingBeat { Name = "SinWings", Sweep = 18, Swing = 10, Pace = 0.5f, Position = at };
        on.AddChild(beat);
        var blade = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.95f, 0.82f, 0.85f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true, Emission = new Color("#ffd890"), EmissionEnergyMultiplier = 2.2f, Roughness = 0.3f,
        };
        foreach (var side in new[] { -1f, 1f })
        {
            var pivot = new Node3D { Name = side < 0 ? "WingL" : "WingR" };
            beat.AddChild(pivot);
            beat.Wings.Add((pivot, side));
            for (var k = 0; k < 12; k++)
            {
                var f = k / 11f;
                var angle = Mathf.Lerp(82, 8, f); // from raised high to swept out
                var length = span * (0.55f + 0.45f * Mathf.Sin(Mathf.Pi * (0.25f + 0.6f * f)));
                var feather = new Node3D { RotationDegrees = new Vector3(0, 0, side * (90 - angle)) };
                pivot.AddChild(feather);
                feather.AddChild(new MeshInstance3D
                {
                    Name = "SinWing", Mesh = Blade(length, span * 0.09f), MaterialOverride = blade, Position = new Vector3(0, 0, 0.01f * k),
                });
            }
        }
        return beat;
    }

    /// <summary>One long feather of light: a flat blade, broad near the root and drawn to a point.</summary>
    static ArrayMesh Blade(float length, float width)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] edge = [new(0, 0, 0), new(width * 0.5f, length * 0.25f, 0), new(width * 0.35f, length * 0.8f, 0), new(0, length, 0), new(-width * 0.35f, length * 0.8f, 0), new(-width * 0.5f, length * 0.25f, 0)];
        var mid = new Vector3(0, length * 0.45f, 0);
        for (var i = 0; i < edge.Length; i++)
        {
            st.SetNormal(Vector3.Back); st.AddVertex(mid);
            st.SetNormal(Vector3.Back); st.AddVertex(edge[i]);
            st.SetNormal(Vector3.Back); st.AddVertex(edge[(i + 1) % edge.Length]);
        }
        return st.Commit();
    }

    // ---- the looks laid over them ---------------------------------------------------------------

    /// <summary>Lays a look over every part of a figure as it stands now (not what's grown on it afterwards).</summary>
    public static void Overlay(Node3D body, Material look)
    {
        foreach (var m in body.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) m.MaterialOverlay = look;
    }

    /// <summary>Cracks running all over a body, glowing: lava in rock, molten gold in gold.</summary>
    public static ShaderMaterial Cracks(Color glow, float cells, float width, float energy)
    {
        var m = new ShaderMaterial { Shader = CrackShader };
        m.SetShaderParameter("glow", glow);
        m.SetShaderParameter("cells", cells);
        m.SetShaderParameter("width", width);
        m.SetShaderParameter("energy", energy);
        return m;
    }

    /// <summary>A glow at the edges of a body, as if lit from behind (fog with the moon in it; a sickly sheen; a holy one).</summary>
    public static ShaderMaterial Haze(Color glow, float power, float energy)
    {
        var m = new ShaderMaterial { Shader = HazeShader };
        m.SetShaderParameter("glow", glow);
        m.SetShaderParameter("power", power);
        m.SetShaderParameter("energy", energy);
        return m;
    }

    static readonly Shader CrackShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode blend_add, unshaded, depth_draw_never, cull_back;
            uniform vec4 glow : source_color = vec4(1.0, 0.35, 0.05, 1.0);
            uniform float cells = 2.0;
            uniform float width = 0.07;
            uniform float energy = 3.0;
            varying vec3 p;

            vec3 hash3(vec3 x) {
                x = vec3(dot(x, vec3(127.1, 311.7, 74.7)), dot(x, vec3(269.5, 183.3, 246.1)), dot(x, vec3(113.5, 271.9, 124.6)));
                return fract(sin(x) * 43758.5453);
            }

            // How near a point is to the edge between two cells: zero on the crack.
            float crack(vec3 x) {
                vec3 i = floor(x), f = fract(x);
                float d1 = 8.0, d2 = 8.0;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++) {
                    vec3 g = vec3(float(a), float(b), float(c));
                    vec3 r = g + hash3(i + g) - f;
                    float d = dot(r, r);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) { d2 = d; }
                }
                return sqrt(d2) - sqrt(d1);
            }

            void vertex() { p = VERTEX * length(MODEL_MATRIX[0].xyz); }

            void fragment() {
                float e = crack(p * cells);
                float line = 1.0 - smoothstep(0.0, width, e);
                float pulse = 0.7 + 0.3 * sin(TIME * 1.7 + p.y * 2.3 + p.x);
                ALBEDO = glow.rgb * line * energy * pulse;
            }
            """,
    };

    static readonly Shader HazeShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode blend_add, unshaded, depth_draw_never, cull_back;
            uniform vec4 glow : source_color = vec4(1.0);
            uniform float power = 2.5;
            uniform float energy = 1.0;

            void fragment() {
                float f = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), power);
                ALBEDO = glow.rgb * f * energy * (0.85 + 0.15 * sin(TIME * 1.3));
            }
            """,
    };
}

/// <summary>A tail of separate segments that sways, the further down it the more.</summary>
public partial class TailSway : Node3D
{
    public readonly List<MeshInstance3D> Segments = [];
    readonly List<Vector3> _rest = [];
    double _t;

    public override void _Ready()
    {
        _t = GD.Randf() * 10;
        foreach (var s in Segments) _rest.Add(s.Position);
    }

    public override void _Process(double delta)
    {
        _t += delta;
        for (var i = 0; i < Segments.Count && i < _rest.Count; i++)
        {
            var f = i / (float)Segments.Count;
            Segments[i].Position = _rest[i] + new Vector3(Mathf.Sin((float)_t * 1.6f - f * 5) * f * 0.35f, 0, 0);
        }
    }
}
