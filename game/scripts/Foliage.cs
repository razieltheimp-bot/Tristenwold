using Godot;
using Tristinwold.Deviant;

namespace Tristinwold.Game;

/// <summary>
/// Trees built in code, the way games draw forests: a trunk and limbs, and foliage made of flat cards cut from Poly
/// Haven's fir and leaf scans. Poly Haven's own tree models run to millions of triangles; these are a few hundred to a
/// thousand each, so a phone can draw a forest. A broad-leaved crown is a handful of leafy clumps at the ends of its
/// limbs, with sky between them, rather than one ball; each clump is lit as a soft mass of its own. They're painted to
/// sit with the cartoon figures: the scans give each leaf its shape and a little grain, the colour is a painted one
/// (each tree its own shade of it), lit in soft bands, and the leaves flutter in the wind as the boughs sway.
/// </summary>
public static class Foliage
{
    const string Root = "res://assets/polyhaven/foliage/";

    public enum Kind { Fir, Autumn, Green, Bare, Palm }

    /// <summary>How many shapes of each kind of tree there are (each seeded: the same tree every time).</summary>
    public const int Variants = 7;

    /// <summary>How the wind shader measures these trees' height, so the tops sway about half a metre.</summary>
    public const float HeightScale = 0.13f;

    public static bool Available => ResourceLoader.Exists(Root + "fir_branch.png");

    static readonly Dictionary<(Kind, int, bool, bool), Mesh> Cache = [];
    static readonly Dictionary<(Kind, int), (float Trunk, int Clumps)> Shapes = [];

    /// <summary>
    /// One tree. <paramref name="lite"/> is the same tree with half its leaf cards (each a little larger) and plainer
    /// limbs, for drawing far off, where nobody can count the leaves.
    /// </summary>
    public static Mesh Tree(Kind kind, int variant, bool fancy, bool lite = false)
    {
        if (Cache.TryGetValue((kind, variant, fancy, lite), out var mesh)) return mesh;
        var rng = new Rng(0x7EE5 + (ulong)kind * 977 + (ulong)variant * 131);
        var b = new Builder { Lite = lite };
        var (trunk, clumps) = kind switch
        {
            Kind.Fir => (Fir(b, rng, variant), 0),
            Kind.Palm => (Palm(b, rng, variant), 0),
            Kind.Bare => Broadleaf(b, rng, variant, leaves: false),
            _ => Broadleaf(b, rng, variant, leaves: true),
        };
        Shapes[(kind, variant)] = (trunk, clumps);
        var cards = kind switch { Kind.Fir or Kind.Palm => "fir_branch.png", Kind.Autumn => "leaves_autumn.png", _ => "leaves_green.png" };
        return Cache[(kind, variant, fancy, lite)] = b.Finish(Bark(fancy), kind == Kind.Bare ? null : Cards(cards, kind, fancy));
    }

    /// <summary>How thick a tree's trunk is at the foot, in metres, before it's scaled (what a hero bumps into).</summary>
    public static float TrunkRadius(Kind kind, int variant)
    {
        if (!Shapes.ContainsKey((kind, variant))) Tree(kind, variant, false);
        return Shapes[(kind, variant)].Trunk;
    }

    /// <summary>How many leafy clumps a broad-leaved tree's crown is made of (for tests).</summary>
    public static int Clumps(Kind kind, int variant)
    {
        if (!Shapes.ContainsKey((kind, variant))) Tree(kind, variant, false);
        return Shapes[(kind, variant)].Clumps;
    }

    /// <summary>Whether a mesh is one of these trees (and which), for tests.</summary>
    public static (Kind Kind, int Variant, bool Lite)? Which(Mesh mesh)
    {
        foreach (var ((kind, variant, _, lite), m) in Cache) if (m == mesh) return (kind, variant, lite);
        return null;
    }

    static float _seeThrough;

    /// <summary>How far the leaves in the camera's way are thinned now (0 off, 1 fully), easing in and out.</summary>
    public static float SeeThroughOn => _seeThrough;

    /// <summary>The camera and the hero's chest, as last handed to the leaves.</summary>
    public static (Vector3 Eye, Vector3 Hero) SeenFrom { get; private set; }

    /// <summary>
    /// Each frame, where the camera is and where the hero's chest is: leaves round the camera and in a tube along the
    /// line between are thinned out of the way (see Graphics.SeeThroughCode), easing in or out over a fifth of a second.
    /// </summary>
    public static void SeeThrough(Vector3 eye, Vector3 hero, bool on, double delta)
    {
        _seeThrough = Mathf.MoveToward(_seeThrough, on ? 1 : 0, (float)delta / 0.2f);
        SeenFrom = (eye, hero);
        RenderingServer.GlobalShaderParameterSet("fade_eye", eye);
        RenderingServer.GlobalShaderParameterSet("fade_hero", hero);
        RenderingServer.GlobalShaderParameterSet("fade_on", _seeThrough);
    }

    /// <summary>For the plain (non-swaying) leaf and grass materials: thinned close round the camera, so it's never inside a bough.</summary>
    static T NearFade<T>(T m) where T : BaseMaterial3D
    {
        m.DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelDither;
        (m.DistanceFadeMinDistance, m.DistanceFadeMaxDistance) = (0.6f, 2.0f);
        return m;
    }

    // ---- materials -------------------------------------------------------------------------------

    static readonly Dictionary<(string, bool), Material> Materials = [];

    /// <summary>The painted colours of each kind's leaves: every tree is somewhere between the two (see Graphics.SwayCode).</summary>
    static (Color A, Color B) Palette(Kind kind) => kind switch
    {
        Kind.Fir => (new Color("#2f5a3c"), new Color("#4b6e36")),     // deep blue-green to a warmer pine
        Kind.Autumn => (new Color("#cc6a2a"), new Color("#e2b03a")),  // rust to gold
        Kind.Palm => (new Color("#3f9a3a"), new Color("#9ac84a")),    // a hot wet green to a sunlit one
        _ => (new Color("#4c8a3a"), new Color("#88aa3e")),            // summer green to a yellower one
    };

    static Material Bark(bool fancy)
    {
        if (Materials.TryGetValue(("bark", fancy), out var m)) return m;
        var diff = GD.Load<Texture2D>(Root + "bark_diff.jpg");
        var normal = GD.Load<Texture2D>(Root + "bark_nor.jpg");
        if (fancy)
        {
            var painted = Graphics.Swaying(1, diff, HeightScale, normal: normal, tree: true);
            painted.SetShaderParameter("paint_a", new Color("#6b4f3a"));
            painted.SetShaderParameter("paint_b", new Color("#82705e"));
            m = painted;
        }
        else m = new StandardMaterial3D { AlbedoTexture = diff, NormalEnabled = true, NormalTexture = normal, VertexColorUseAsAlbedo = true, Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        return Materials[("bark", fancy)] = m;
    }

    static Material Cards(string file, Kind kind, bool fancy)
    {
        if (Materials.TryGetValue(($"{file}:{kind}", fancy), out var m)) return m;
        var tex = GD.Load<Texture2D>(Root + file);
        if (fancy)
        {
            var painted = Graphics.Swaying(1, tex, HeightScale, cutout: true, tree: true);
            var (a, b) = Palette(kind);
            painted.SetShaderParameter("paint_a", a);
            painted.SetShaderParameter("paint_b", b);
            m = painted;
        }
        else m = NearFade(new StandardMaterial3D
        {
            AlbedoTexture = tex, VertexColorUseAsAlbedo = true, Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Transparency = BaseMaterial3D.TransparencyEnum.AlphaScissor, AlphaScissorThreshold = 0.45f,
        });
        return Materials[($"{file}:{kind}", fancy)] = m;
    }

    // ---- shapes ----------------------------------------------------------------------------------

    static float Roll(Rng rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

    /// <summary>
    /// A fir: a tapering trunk with whorls of drooping branches, longest at the bottom, and a spire on top. Each one its
    /// own: some tall and narrow, some squat and broad, some bare a way up the trunk, some with a bough or two gone.
    /// Gives back the trunk's thickness at the foot.
    /// </summary>
    static float Fir(Builder b, Rng rng, int variant)
    {
        var height = Roll(rng, 11, 21);
        var spread = Roll(rng, 0.22f, 0.36f);             // how broad the skirt is for the height
        var bare = Roll(rng, 0.08f, 0.26f);               // how far up the trunk the boughs start
        var gappy = variant % 3 == 2 ? 0.18f : 0.06f;     // boughs lost to storms and shade
        var radius = 0.022f * height;
        b.Tube(new Vector3(0, -0.4f, 0), new Vector3(0, height, 0), radius, 0.04f, 7);
        var whorls = 14 + rng.Next(8);
        for (var i = 0; i < whorls; i++)
        {
            var f = bare + (0.96f - bare) * i / whorls + (float)(rng.NextDouble() - 0.5) * 0.02f;
            var length = 0.7f + MathF.Pow(1 - f, 1.1f) * height * spread;
            var count = 6 + rng.Next(4);
            var phase = (float)rng.NextDouble() * Mathf.Tau;
            for (var j = 0; j < count; j++)
            {
                var a = phase + j * Mathf.Tau / count + (float)(rng.NextDouble() - 0.5) * 0.5f;
                var droop = 0.18f + 0.35f * (1 - f) + (float)rng.NextDouble() * 0.1f;
                var reach = length * Roll(rng, 0.8f, 1.15f);
                if (rng.NextDouble() < gappy) continue;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var basePoint = new Vector3(0, f * height, 0) + dir * 0.1f;
                var tip = basePoint + dir * reach * Mathf.Cos(droop) + Vector3.Down * reach * Mathf.Sin(droop);
                b.Branch(basePoint, tip, reach * 0.6f, dir);
            }
        }
        // The leader at the top: two crossed upright cards.
        var top = new Vector3(0, height + 0.4f, 0);
        for (var k = 0; k < 2; k++)
        {
            var side = k == 0 ? Vector3.Right : Vector3.Back;
            b.Upright(new Vector3(0, height - 1.8f, 0), top, side, 0.7f);
        }
        return radius;
    }

    /// <summary>
    /// A palm: a bare trunk that leans and curves on its way up, and at the top of it a crown of long fronds, the young
    /// ones standing up, the old ones hanging. Some are tall and whippy, some short and stout. Gives back the trunk's
    /// thickness at the foot.
    /// </summary>
    static float Palm(Builder b, Rng rng, int variant)
    {
        var height = Roll(rng, 9, 17) * (variant % 3 == 1 ? 0.7f : 1);
        var radius = 0.02f * height + 0.12f;
        var lean = Roll(rng, 0.05f, 0.3f);
        var way = Roll(rng, 0, Mathf.Tau);
        var dir = new Vector3(Mathf.Cos(way), 0, Mathf.Sin(way));
        // The trunk in five lengths, each leaning a little less than the last, so it curves back up to the light.
        var at = new Vector3(0, -0.4f, 0);
        for (var i = 0; i < 5; i++)
        {
            var bend = lean * (1 - i / 5f);
            var next = at + (Vector3.Up * Mathf.Cos(bend) + dir * Mathf.Sin(bend)) * ((height + 0.4f) / 5);
            b.Tube(at, next, Mathf.Lerp(radius, radius * 0.55f, i / 5f), Mathf.Lerp(radius, radius * 0.55f, (i + 1) / 5f), 7);
            at = next;
        }
        var fronds = 11 + rng.Next(5);
        for (var j = 0; j < fronds; j++)
        {
            var a = j * Mathf.Tau / fronds + Roll(rng, -0.25f, 0.25f);
            var rise = j % 3 == 0 ? Roll(rng, 0.35f, 0.7f) : Roll(rng, -0.55f, 0.15f); // one in three still standing up
            var reach = height * Roll(rng, 0.28f, 0.4f);
            var outward = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var tip = at + outward * reach * Mathf.Cos(rise) + Vector3.Up * reach * Mathf.Sin(rise);
            b.Branch(at + outward * 0.1f, tip, reach * 0.42f, outward);
        }
        // The heart of the crown: two crossed cards standing up.
        for (var k = 0; k < 2; k++) b.Upright(at - Vector3.Up * 0.3f, at + Vector3.Up * height * 0.16f, k == 0 ? Vector3.Right : Vector3.Back, height * 0.05f);
        return radius;
    }

    /// <summary>
    /// A broad-leaved tree: a trunk forking into limbs, each limb forking again, and a leafy clump at the end of every
    /// branch, so the crown has a shape against the sky, with gaps through it (or bare, for dead trees). Some are round,
    /// some tall and narrow, some spreading wide like an old oak. Gives back the trunk's thickness at the foot, and how
    /// many clumps the crown has.
    /// </summary>
    static (float Trunk, int Clumps) Broadleaf(Builder b, Rng rng, int variant, bool leaves)
    {
        var height = leaves ? Roll(rng, 8.5f, 15) : Roll(rng, 7, 12);
        var habit = variant % 3;                                       // 0 round, 1 tall, 2 spreading
        var lean = habit switch { 1 => 0.45f, 2 => 1.05f, _ => 0.75f };  // how far out the limbs reach for how far up
        var fork = height * (habit == 1 ? Roll(rng, 0.3f, 0.4f) : Roll(rng, 0.36f, 0.5f));
        var radius = 0.03f * height;
        var tilt = new Vector3(Roll(rng, -0.08f, 0.08f), 1, Roll(rng, -0.08f, 0.08f)).Normalized(); // no tree grows dead straight
        var forkAt = new Vector3(0, -0.4f, 0) + tilt * (fork + 0.4f);
        b.Tube(new Vector3(0, -0.4f, 0), forkAt, radius, 0.022f * height, 8);
        var limbs = 4 + rng.Next(4);
        var phase = (float)rng.NextDouble() * Mathf.Tau;
        var clumps = new List<(Vector3 At, float Size)>();
        for (var i = 0; i < limbs; i++)
        {
            var a = phase + i * Mathf.Tau / limbs + (float)(rng.NextDouble() - 0.5) * 0.6f;
            var start = forkAt - tilt * (float)rng.NextDouble() * 1.2f;
            var dir = new Vector3(Mathf.Cos(a) * lean, 1, Mathf.Sin(a) * lean).Normalized();
            var end = start + dir * height * Roll(rng, 0.3f, 0.44f);
            b.Tube(start, end, 0.016f * height, 0.006f * height, 6);
            clumps.Add((end, height * Roll(rng, 0.13f, 0.17f)));
            // Two or three smaller branches off each limb, each with its own clump.
            var subs = 2 + rng.Next(2);
            for (var k = 0; k < subs; k++)
            {
                var from = start.Lerp(end, 0.35f + 0.5f * k / subs);
                var twist = a + (k % 2 == 0 ? 1 : -1) * Roll(rng, 0.6f, 1.2f);
                var sub = new Vector3(Mathf.Cos(twist) * lean, 0.8f, Mathf.Sin(twist) * lean).Normalized();
                var tip = from + sub * height * Roll(rng, 0.14f, 0.22f);
                if (!b.Lite) b.Tube(from, tip, 0.007f * height, 0.003f * height, 5);
                clumps.Add((tip, height * Roll(rng, 0.09f, 0.13f)));
            }
        }
        if (!leaves) return (radius, 0);
        // The crown's middle, for the light: each card's facing is mostly its clump's and a little the whole crown's.
        var crown = clumps.Aggregate(Vector3.Zero, (sum, c) => sum + c.At) / clumps.Count;
        var squash = new Vector3(1, 0.72f, 1); // clumps are wider than they're tall
        foreach (var (at, size) in clumps)
        {
            var cards = 6 + (int)(size * 2f);
            for (var i = 0; i < cards; i++)
            {
                var u = new Vector3((float)rng.NextDouble() * 2 - 1, (float)rng.NextDouble() * 1.7f - 0.6f, (float)rng.NextDouble() * 2 - 1);
                if (u.LengthSquared() < 0.01f) u = Vector3.Up;
                u = u.Normalized();
                var spot = at + u * squash * size * (0.35f + 0.65f * MathF.Sqrt((float)rng.NextDouble()));
                b.Card(spot, size * Roll(rng, 0.85f, 1.25f), u, at, crown, rng);
            }
        }
        return (radius, clumps.Count);
    }

    /// <summary>Gathers a tree's bark and foliage into one mesh with two surfaces.</summary>
    sealed class Builder
    {
        readonly SurfaceTool _bark = Start();
        readonly SurfaceTool _cards = Start();
        bool _hasCards;
        int _cardCount;

        /// <summary>The far-off version: every other leaf card left out and the rest grown to cover, plainer limbs.</summary>
        public bool Lite { get; init; }

        /// <summary>Whether this card is one the far-off version leaves out (the dice are rolled either way, so the tree keeps its shape).</summary>
        bool Skip() => Lite && _cardCount++ % 2 == 1;
        float Grow => Lite ? 1.4f : 1;

        static SurfaceTool Start()
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            return st;
        }

        static void Vertex(SurfaceTool st, Vector3 p, Vector3 n, Vector2 uv, float shade)
        {
            st.SetColor(new Color(shade, shade, shade));
            st.SetNormal(n);
            st.SetUV(uv);
            st.AddVertex(p);
        }

        /// <summary>A tapered tube of bark from a to b. Bark is tiled every 1.2 m.</summary>
        public void Tube(Vector3 a, Vector3 b, float ra, float rb, int sides)
        {
            if (Lite) sides = Math.Max(4, sides - 2);
            var axis = (b - a).Normalized();
            var side = Mathf.Abs(axis.Y) > 0.9f ? Vector3.Right : Vector3.Up.Cross(axis).Normalized();
            var other = axis.Cross(side).Normalized();
            var length = a.DistanceTo(b);
            for (var i = 0; i < sides; i++)
            {
                var (a0, a1) = (i * Mathf.Tau / sides, (i + 1) * Mathf.Tau / sides);
                var (d0, d1) = (side * Mathf.Cos(a0) + other * Mathf.Sin(a0), side * Mathf.Cos(a1) + other * Mathf.Sin(a1));
                var (u0, u1) = (i * Mathf.Tau * ra / sides / 1.2f, (i + 1) * Mathf.Tau * ra / sides / 1.2f);
                var v = length / 1.2f;
                Vertex(_bark, a + d0 * ra, d0, new Vector2(u0, 0), 0.8f);
                Vertex(_bark, b + d0 * rb, d0, new Vector2(u0, v), 1);
                Vertex(_bark, b + d1 * rb, d1, new Vector2(u1, v), 1);
                Vertex(_bark, a + d0 * ra, d0, new Vector2(u0, 0), 0.8f);
                Vertex(_bark, b + d1 * rb, d1, new Vector2(u1, v), 1);
                Vertex(_bark, a + d1 * ra, d1, new Vector2(u1, 0), 0.8f);
            }
        }

        /// <summary>
        /// A fir branch: the card folded along its stem into a shallow V, so it still shows from
        /// the side. The card's left edge meets the trunk; its stem runs along the middle.
        /// </summary>
        public void Branch(Vector3 from, Vector3 to, float width, Vector3 outward)
        {
            if (Skip()) return;
            width *= Grow;
            _hasCards = true;
            var along = (to - from).Normalized();
            var side = along.Cross(Vector3.Up).Normalized();
            var (n0, n1) = ((outward * 0.5f + Vector3.Up * 0.85f).Normalized(), (outward + Vector3.Up * 0.45f).Normalized());
            foreach (var sign in new[] { -1f, 1f })
            {
                var wing = (side * sign * 0.8f + Vector3.Up * 0.6f) * width / 2;
                var v = sign < 0 ? 0f : 1f;
                Vertex(_cards, from, n0, new Vector2(0, 0.5f), 0.45f);
                Vertex(_cards, to, n1, new Vector2(1, 0.5f), 1);
                Vertex(_cards, to + wing, n1, new Vector2(1, v), 1);
                Vertex(_cards, from, n0, new Vector2(0, 0.5f), 0.45f);
                Vertex(_cards, to + wing, n1, new Vector2(1, v), 1);
                Vertex(_cards, from + wing, n0, new Vector2(0, v), 0.5f);
            }
        }

        /// <summary>A branch card standing upright, from bottom to top (the tree's leader).</summary>
        public void Upright(Vector3 bottom, Vector3 top, Vector3 side, float halfWidth)
        {
            _hasCards = true;
            var s = side * halfWidth;
            var n = Vector3.Up;
            Vertex(_cards, bottom - s, n, new Vector2(0, 0), 0.7f);
            Vertex(_cards, top - s, n, new Vector2(1, 0), 1);
            Vertex(_cards, top + s, n, new Vector2(1, 1), 1);
            Vertex(_cards, bottom - s, n, new Vector2(0, 0), 0.7f);
            Vertex(_cards, top + s, n, new Vector2(1, 1), 1);
            Vertex(_cards, bottom + s, n, new Vector2(0, 1), 0.7f);
        }

        /// <summary>
        /// A cluster of leaves on a card at a random angle in a clump: lit as part of its clump (and a little of the
        /// whole crown), darker underneath and inside, where less light gets in.
        /// </summary>
        public void Card(Vector3 at, float size, Vector3 outward, Vector3 clump, Vector3 crown, Rng rng)
        {
            var t1 = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f);
            if (Skip()) return;
            size *= Grow;
            _hasCards = true;
            if (t1.LengthSquared() < 0.001f) t1 = Vector3.Right;
            t1 = t1.Normalized();
            var t2 = outward.Cross(t1);
            if (t2.LengthSquared() < 0.001f) t2 = Vector3.Up.Cross(t1);
            t2 = t2.Normalized();
            t1 = t2.Cross(outward).Normalized(); // the card faces mostly outward
            var (h1, h2) = (t1 * size / 2, t2 * size / 2);
            var fromCrown = (at - crown).Normalized();
            var shade = 0.5f + 0.3f * Mathf.Clamp(outward.Y * 0.5f + 0.5f, 0, 1) + 0.2f * Mathf.Clamp(fromCrown.Y * 0.5f + 0.5f, 0, 1);
            Vector3[] corners = [at - h1 - h2, at + h1 - h2, at + h1 + h2, at - h1 + h2];
            Vector2[] uvs = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)];
            foreach (var i in new[] { 0, 1, 2, 0, 2, 3 })
                Vertex(_cards, corners[i], ((corners[i] - clump).Normalized() * 0.7f + (corners[i] - crown).Normalized() * 0.3f + Vector3.Up * 0.1f).Normalized(), uvs[i], shade);
        }

        public Mesh Finish(Material bark, Material? cards)
        {
            var mesh = new ArrayMesh();
            _bark.GenerateTangents();
            _bark.Commit(mesh);
            mesh.SurfaceSetMaterial(0, bark);
            if (_hasCards && cards is not null)
            {
                _cards.Commit(mesh);
                mesh.SurfaceSetMaterial(1, cards);
            }
            return mesh;
        }
    }
}
