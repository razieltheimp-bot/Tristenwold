using Godot;
using Tristinwold.Deviant;

namespace Tristinwold.Game;

/// <summary>
/// The finer pieces the special moves are built from (see <see cref="MoveFx"/>): things that fly with a shape of their
/// own (a burning rock, a spear of ice, a falling star, a grinning skull, a disc of runes, a crossbow bolt, a thrown
/// flask, a knife, a ghostly wisp, a coin), craters scorched into the ground, rings of fire racing out, shockwaves,
/// beams, rays of light, spikes of rock and ice and thorn bursting up, swirls drawn in or flung out, storm clouds,
/// ghosts of the hero left behind, slashes, a shield of light, the wind of haste, spectral wolves, brass cogs, a great
/// sword of light, a golden tome. Each is cheap (a few meshes, a particle system or two, short-lived) and frees itself.
/// </summary>
public static partial class Effects
{
    public enum Shape { Orb, Rock, IceSpear, Star, Skull, Rune, Arrow, Thorn, Flask, Knife, Wisp, Coin, Bomb, Note, Word, Page, Hammer }

    const GeometryInstance3D.ShadowCastingSetting NoShadow = GeometryInstance3D.ShadowCastingSetting.Off;

    /// <summary>Light itself: unshaded, glowing, added onto what's behind it.</summary>
    static StandardMaterial3D Lit(Color c, float energy = 2)
    {
        return new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, AlbedoColor = c, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = BaseMaterial3D.BlendModeEnum.Add, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true, Emission = new Color(c, 1), EmissionEnergyMultiplier = energy,
        };
    }

    /// <summary>A thing with weight: stone, iron, glass, wood.</summary>
    static StandardMaterial3D Solid(Color c, float rough = 0.7f, float metal = 0, Color? glow = null, float energy = 1) => new()
    {
        AlbedoColor = c, Roughness = rough, Metallic = metal, Transparency = c.A < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        EmissionEnabled = glow is not null, Emission = glow ?? Colors.Black, EmissionEnergyMultiplier = energy,
    };

    static MeshInstance3D Part(Node3D on, Mesh mesh, Material mat, Vector3 at = default, Vector3? degrees = null, Vector3? scale = null)
    {
        var m = new MeshInstance3D { Mesh = mesh, MaterialOverride = mat, Position = at, RotationDegrees = degrees ?? Vector3.Zero, Scale = scale ?? Vector3.One, CastShadow = NoShadow };
        on.AddChild(m);
        return m;
    }

    /// <summary>Whether the place an effect was made in is still there (the effect may outlive it by a moment).</summary>
    static bool Alive(Node n) => GodotObject.IsInstanceValid(n) && n.IsInsideTree();

    /// <summary>Runs something a little later, if the effect's place is still there.</summary>
    public static void After(Node world, double seconds, Action act)
    {
        if (!Alive(world)) return;
        world.GetTree().CreateTimer(seconds).Timeout += () => { if (Alive(world)) act(); };
    }

    /// <summary>Fades a whole mesh (whatever its material) out over a while, then frees it.</summary>
    static void FadeOut(GeometryInstance3D g, double seconds, double delay = 0)
    {
        var t = g.CreateTween();
        t.TweenProperty(g, "transparency", 1f, seconds).SetDelay(delay);
        t.TweenCallback(Callable.From(g.QueueFree));
    }

    /// <summary>A five-pointed star of light, facing whoever looks at it.</summary>
    static ArrayMesh StarMesh(float size)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (var i = 0; i < 10; i++)
        {
            float R(int k) => k % 2 == 0 ? size : size * 0.42f;
            Vector3 P(int k) => new(Mathf.Sin(k * Mathf.Tau / 10) * R(k), Mathf.Cos(k * Mathf.Tau / 10) * R(k), 0);
            st.AddVertex(Vector3.Zero); st.AddVertex(P(i)); st.AddVertex(P(i + 1));
        }
        return st.Commit();
    }

    /// <summary>The thing itself, pointing down -Z (the way it flies).</summary>
    static Node3D Build(Shape shape, Color c, float size)
    {
        var n = new Node3D();
        switch (shape)
        {
            case Shape.Rock:
                // A lump of dark stone, cracked through with fire, inside a shell of flame.
                Part(n, new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 8, Rings = 5 }, Solid(new Color("#2e2420"), 0.95f, 0, new Color("#ff5a10"), 0.6f), scale: new Vector3(1.1f, 0.85f, 1));
                Part(n, new BoxMesh { Size = Vector3.One * size * 1.2f }, Solid(new Color("#3a2c24"), 0.95f), degrees: new Vector3(30, 45, 20));
                Part(n, new SphereMesh { Radius = size * 1.35f, Height = size * 2.7f, RadialSegments = 12, Rings = 6 }, Lit(new Color(c, 0.45f), 2.5f));
                Part(n, new SphereMesh { Radius = size * 1.8f, Height = size * 3.6f, RadialSegments = 12, Rings = 6 }, Lit(new Color("#ff3a00", 0.18f), 1.5f), new Vector3(0, 0, size * 0.6f), scale: new Vector3(1, 1, 1.6f));
                break;
            case Shape.IceSpear:
            {
                // A long spear of clear ice, splinters standing off its shaft.
                var ice = Solid(new Color("#e2f6ff", 0.85f), 0.05f, 0.1f, c, 1.4f);
                Part(n, new CylinderMesh { TopRadius = 0, BottomRadius = size * 0.4f, Height = size * 5, RadialSegments = 6, Rings = 1 }, ice, degrees: new Vector3(-90, 0, 0));
                Part(n, new CylinderMesh { TopRadius = 0, BottomRadius = size * 0.4f, Height = size * 1.4f, RadialSegments = 6, Rings = 1 }, ice, new Vector3(0, 0, size * 3.1f), new Vector3(90, 0, 0));
                for (var i = 0; i < 4; i++)
                    Part(n, new CylinderMesh { TopRadius = 0, BottomRadius = size * 0.14f, Height = size * 1.3f, RadialSegments = 4, Rings = 1 }, ice,
                        new Vector3(Mathf.Cos(i * Mathf.Pi / 2) * size * 0.3f, Mathf.Sin(i * Mathf.Pi / 2) * size * 0.3f, size * 0.6f), new Vector3(-120, 0, i * 90));
                Part(n, new SphereMesh { Radius = size * 0.8f, Height = size * 1.6f }, Lit(new Color(c, 0.35f), 2), scale: new Vector3(1, 1, 3));
                break;
            }
            case Shape.Star:
            {
                var star = Lit(new Color(c.Lightened(0.4f), 0.95f), 3.5f);
                star.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
                Part(n, StarMesh(size), star);
                var halo = Glow(new Color(c, 0.8f));
                halo.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
                Part(n, new QuadMesh { Size = Vector2.One * size * 4 }, halo);
                break;
            }
            case Shape.Skull:
            {
                // A grinning skull of ghost-light, eyes like holes in the night, jaw hanging.
                var bone = Lit(new Color(c, 0.75f), 2.2f);
                var dark = new StandardMaterial3D { AlbedoColor = new Color(0.02f, 0, 0.04f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
                Part(n, new SphereMesh { Radius = size, Height = size * 1.9f, RadialSegments = 12, Rings = 6 }, bone, scale: new Vector3(0.9f, 1, 1.05f));
                Part(n, new BoxMesh { Size = new Vector3(size * 1.1f, size * 0.45f, size * 0.9f) }, bone, new Vector3(0, -size * 0.8f, -size * 0.25f));
                foreach (var x in new[] { -0.36f, 0.36f })
                    Part(n, new SphereMesh { Radius = size * 0.26f, Height = size * 0.5f, RadialSegments = 8, Rings = 4 }, dark, new Vector3(x * size, size * 0.05f, -size * 0.82f));
                Part(n, new PrismMesh { Size = new Vector3(size * 0.25f, size * 0.25f, size * 0.1f) }, dark, new Vector3(0, -size * 0.32f, -size * 0.95f), new Vector3(0, 0, 180));
                Part(n, new SphereMesh { Radius = size * 1.6f, Height = size * 3.2f }, Lit(new Color(c, 0.15f), 1.2f), new Vector3(0, 0, size), scale: new Vector3(1, 1, 1.8f));
                break;
            }
            case Shape.Rune:
            {
                // A disc of runes standing across the way it flies, turning.
                var ink = Lit(new Color(c, 0.95f), 2.6f);
                var disc = new Node3D { RotationDegrees = new Vector3(90, 0, 0) };
                n.AddChild(disc);
                Part(disc, new TorusMesh { InnerRadius = size * 0.85f, OuterRadius = size, Rings = 32, RingSegments = 4 }, ink, scale: new Vector3(1, 0.3f, 1));
                Part(disc, new TorusMesh { InnerRadius = size * 0.45f, OuterRadius = size * 0.52f, Rings = 24, RingSegments = 4 }, ink, scale: new Vector3(1, 0.3f, 1));
                for (var i = 0; i < 6; i++)
                    Part(disc, new BoxMesh { Size = new Vector3(size * 0.07f, size * 0.02f, size * 0.36f) }, ink,
                        new Vector3(Mathf.Cos(i * Mathf.Tau / 6) * size * 0.68f, 0, Mathf.Sin(i * Mathf.Tau / 6) * size * 0.68f), new Vector3(0, -i * 60 + 25, 0));
                Part(disc, new BoxMesh { Size = new Vector3(size * 0.9f, size * 0.02f, size * 0.07f) }, ink, degrees: new Vector3(0, 45, 0));
                Part(disc, new BoxMesh { Size = new Vector3(size * 0.9f, size * 0.02f, size * 0.07f) }, ink, degrees: new Vector3(0, -45, 0));
                Spin(disc, "rotation:y", 0.5);
                break;
            }
            case Shape.Arrow:
                Part(n, new BoxMesh { Size = new Vector3(0.035f, 0.035f, 0.9f) }, Solid(new Color("#6a4a2a")));
                Part(n, new PrismMesh { Size = new Vector3(0.09f, 0.18f, 0.03f) }, Solid(new Color("#b8bcc4"), 0.3f, 0.8f), new Vector3(0, 0, -0.52f), new Vector3(-90, 0, 0));
                foreach (var z in new[] { 0f, 90f })
                    Part(n, new BoxMesh { Size = new Vector3(0.14f, 0.005f, 0.2f) }, Solid(new Color(c, 1)), new Vector3(0, 0, 0.38f), new Vector3(0, 0, z));
                break;
            case Shape.Thorn:
            {
                var wood = Solid(new Color("#3c4a22"), 0.8f, 0, c, 0.4f);
                Part(n, new CylinderMesh { TopRadius = 0, BottomRadius = size * 0.35f, Height = size * 4, RadialSegments = 6, Rings = 1 }, wood, degrees: new Vector3(-90, 0, 0));
                for (var i = 0; i < 4; i++)
                    Part(n, new CylinderMesh { TopRadius = 0, BottomRadius = size * 0.12f, Height = size * 0.8f, RadialSegments = 4, Rings = 1 }, wood,
                        new Vector3(Mathf.Cos(i * 1.7f) * size * 0.3f, Mathf.Sin(i * 1.7f) * size * 0.3f, size * (0.8f - i * 0.4f)), new Vector3(-50, i * 90, 0));
                break;
            }
            case Shape.Flask:
            {
                var tumble = new Node3D();
                n.AddChild(tumble);
                Part(tumble, new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 10, Rings = 5 }, Solid(new Color(0.85f, 0.95f, 1, 0.35f), 0.05f));
                Part(tumble, new SphereMesh { Radius = size * 0.8f, Height = size * 1.6f, RadialSegments = 10, Rings = 5 }, Lit(new Color(c, 0.85f), 2.2f));
                Part(tumble, new CylinderMesh { TopRadius = size * 0.25f, BottomRadius = size * 0.3f, Height = size * 0.9f, RadialSegments = 8, Rings = 1 }, Solid(new Color(0.85f, 0.95f, 1, 0.4f), 0.05f), new Vector3(0, size * 1.1f, 0));
                Part(tumble, new CylinderMesh { TopRadius = size * 0.28f, BottomRadius = size * 0.28f, Height = size * 0.3f, RadialSegments = 8, Rings = 1 }, Solid(new Color("#7a5230")), new Vector3(0, size * 1.6f, 0));
                Spin(tumble, "rotation:x", 0.35);
                break;
            }
            case Shape.Knife:
            {
                var spin = new Node3D();
                n.AddChild(spin);
                Part(spin, new PrismMesh { Size = new Vector3(0.09f, 0.42f, 0.015f) }, Solid(new Color("#d8dde6"), 0.2f, 0.9f, c, 0.5f), new Vector3(0, 0, -0.18f), new Vector3(-90, 0, 0));
                Part(spin, new BoxMesh { Size = new Vector3(0.05f, 0.05f, 0.16f) }, Solid(new Color("#4a3020")), new Vector3(0, 0, 0.1f));
                Spin(spin, "rotation:y", 0.18);
                break;
            }
            case Shape.Wisp:
                Part(n, new SphereMesh { Radius = size, Height = size * 2 }, Glow(new Color(c, 0.9f)));
                Part(n, new SphereMesh { Radius = size * 0.45f, Height = size * 0.9f }, Lit(new Color(1, 1, 1, 0.9f), 3));
                Part(n, new SphereMesh { Radius = size * 0.8f, Height = size * 1.6f }, Lit(new Color(c, 0.3f), 1.5f), new Vector3(0, 0, size * 2.2f), scale: new Vector3(0.7f, 0.7f, 3.2f));
                break;
            case Shape.Coin:
            {
                var spin = new Node3D();
                n.AddChild(spin);
                Part(spin, new CylinderMesh { TopRadius = size, BottomRadius = size, Height = size * 0.22f, RadialSegments = 12, Rings = 1 }, Solid(new Color("#ffd040"), 0.25f, 1, new Color("#ffb020"), 0.8f), degrees: new Vector3(90, 0, 0));
                Spin(spin, "rotation:y", 0.25);
                break;
            }
            case Shape.Bomb:
                Part(n, new SphereMesh { Radius = size, Height = size * 2, RadialSegments = 12, Rings = 6 }, Solid(new Color("#1c1c20"), 0.4f, 0.6f));
                Part(n, new CylinderMesh { TopRadius = size * 0.08f, BottomRadius = size * 0.08f, Height = size * 0.6f, RadialSegments = 6, Rings = 1 }, Solid(new Color("#8a7a5a")), new Vector3(0, size * 1.1f, 0));
                var fuse = Sparks(new Color("#ffcc55"), 16, 0.08f, 0.3);
                (fuse.OneShot, fuse.Explosiveness, fuse.Direction, fuse.Spread, fuse.InitialVelocityMin, fuse.InitialVelocityMax, fuse.Position) = (false, 0, Vector3.Up, 60, 0.6f, 1.4f, new Vector3(0, size * 1.4f, 0));
                n.AddChild(fuse);
                break;
            case Shape.Note:
                n.AddChild(Note(c, size * 2.5f));
                break;
            case Shape.Hammer:
            {
                // A war-hammer of sunlight, head down, the haft standing up behind it.
                var gold = Lit(new Color(c, 0.85f), 2.6f);
                var white = Lit(new Color(1, 1, 1, 0.9f), 3.2f);
                Part(n, new BoxMesh { Size = new Vector3(size * 2.2f, size * 1.1f, size * 1.1f) }, gold);
                Part(n, new BoxMesh { Size = new Vector3(size * 2.3f, size * 0.25f, size * 1.15f) }, white);
                Part(n, new CylinderMesh { TopRadius = size * 0.16f, BottomRadius = size * 0.16f, Height = size * 4, RadialSegments = 8, Rings = 1 }, gold, new Vector3(0, 0, size * 2.4f), new Vector3(90, 0, 0)); // the haft trails behind the head as it comes down
                Part(n, new SphereMesh { Radius = size * 1.8f, Height = size * 3.6f }, Lit(new Color(c, 0.18f), 1.5f));
                break;
            }
            case Shape.Word:
            {
                // A line of verse written in light: strokes in a row, turning end over end.
                var ink = Lit(new Color(c, 0.95f), 2.8f);
                var spin = new Node3D();
                n.AddChild(spin);
                for (var i = 0; i < 4; i++)
                {
                    Part(spin, new BoxMesh { Size = new Vector3(size * 0.08f, size * 0.5f, size * 0.04f) }, ink, new Vector3((i - 1.5f) * size * 0.4f, 0, 0), new Vector3(0, 0, i * 37 % 50 - 20));
                    Part(spin, new BoxMesh { Size = new Vector3(size * 0.3f, size * 0.06f, size * 0.04f) }, ink, new Vector3((i - 1.5f) * size * 0.4f + size * 0.1f, size * (i % 2 == 0 ? 0.2f : -0.15f), 0));
                }
                Spin(spin, "rotation:z", 0.4);
                break;
            }
            case Shape.Page:
            {
                var spin = new Node3D();
                n.AddChild(spin);
                var page = Solid(new Color("#f4ead0"), 0.9f, 0, new Color("#ffd86a"), 0.9f);
                page.CullMode = BaseMaterial3D.CullModeEnum.Disabled;
                Part(spin, new QuadMesh { Size = new Vector2(size, size * 1.35f) }, page);
                for (var i = 0; i < 3; i++)
                    Part(spin, new BoxMesh { Size = new Vector3(size * 0.7f, size * 0.04f, 0.005f) }, Lit(new Color("#ffcc40", 0.9f), 2.5f), new Vector3(0, size * (0.3f - i * 0.25f), 0.01f));
                Spin(spin, "rotation:x", 0.6);
                break;
            }
            default:
                Part(n, new SphereMesh { Radius = size, Height = size * 2 }, Glow(c));
                Part(n, new SphereMesh { Radius = size * 0.5f, Height = size }, Glow(Colors.White));
                break;
        }
        return n;
    }

    /// <summary>Keeps a part turning for as long as it lasts.</summary>
    static void Spin(Node3D part, string axis, double secondsPerTurn)
    {
        var t = part.CreateTween().SetLoops();
        t.TweenProperty(part, axis, Mathf.Tau, secondsPerTurn).AsRelative();
    }

    /// <summary>What streams off a thing as it flies: flame and smoke off a rock, mist off ice, a sparkle off a star.</summary>
    static IEnumerable<Node3D> TrailFor(Shape shape, Color c, float size)
    {
        CpuParticles3D Stream(CpuParticles3D p) { (p.OneShot, p.Explosiveness) = (false, 0); return p; }
        switch (shape)
        {
            case Shape.Rock:
                yield return Stream(Embers(new Color("#ff8a20"), 70, size * 1.4f, 0.6, 2));
                var smoke = Puffs(new Color(0.22f, 0.2f, 0.19f, 0.45f), 30, size * 2.6f, 1.6);
                (smoke.OneShot, smoke.Explosiveness, smoke.Gravity) = (false, 0, new Vector3(0, 0.8f, 0));
                yield return smoke;
                break;
            case Shape.IceSpear:
                var mist = Puffs(new Color(0.88f, 0.96f, 1, 0.35f), 18, size * 2, 0.7);
                (mist.OneShot, mist.Explosiveness) = (false, 0);
                yield return mist;
                yield return Stream(Sparks(new Color("#e8f8ff"), 20, size * 0.4f, 0.4));
                break;
            case Shape.Star:
                yield return Stream(Sparks(c, 24, size * 0.9f, 0.45));
                break;
            case Shape.Skull:
            case Shape.Wisp:
                var wake = Puffs(new Color(c, 0.3f), 16, size * 1.8f, 0.6);
                (wake.OneShot, wake.Explosiveness) = (false, 0);
                yield return wake;
                yield return Stream(Sparks(c, 20, size * 0.7f, 0.5));
                break;
            case Shape.Arrow:
            case Shape.Knife:
                yield return Stream(Sparks(new Color(c, 0.6f), 14, 0.07f, 0.2));
                break;
            case Shape.Coin:
                yield return Stream(Sparks(new Color("#ffe080"), 6, 0.08f, 0.25));
                break;
            case Shape.Bomb:
                break;
            default:
                yield return Stream(Sparks(c, 24, size * 1.1f, 0.35));
                break;
        }
    }

    /// <summary>
    /// Something with a shape of its own flying from one place to another, straight or in an arc (a thrown flask, a
    /// lobbed rock), trailing what it trails; <paramref name="landed"/> runs as it gets there.
    /// </summary>
    public static Node3D Fly(Node world, Vector3 from, Vector3 to, Shape shape, Color c, float size, double seconds, float arc = 0, Action? landed = null, bool light = false)
    {
        var n = Holder(world, from, seconds + 0.05);
        var heading = to - from;
        if (heading.Length() > 0.1f) n.LookAt(to, Mathf.Abs(heading.Normalized().Y) > 0.98f ? Vector3.Forward : Vector3.Up);
        n.AddChild(Build(shape, c, size));
        foreach (var t in TrailFor(shape, c, size)) n.AddChild(t);
        if (light) n.AddChild(new OmniLight3D { LightColor = c, LightEnergy = 2.5f, OmniRange = 3 + size * 6 });
        n.CreateTween().TweenMethod(Callable.From<float>(k => { if (GodotObject.IsInstanceValid(n)) n.GlobalPosition = from.Lerp(to, k) + Vector3.Up * arc * 4 * k * (1 - k); }), 0f, 1f, seconds);
        if (landed is not null) After(world, seconds, landed);
        return n;
    }

    /// <summary>A small flash where something lands: a swell of light and a spray of sparks, no lamp (it's cheap enough to do by the dozen).</summary>
    public static void Pop(Node world, Vector3 at, Color c, float size, int sparks = 14)
    {
        var n = Holder(world, at, 1.0);
        Swell(n, c, size, 0.35);
        var p = Sparks(c, sparks, 0.1f + size * 0.08f, 0.5);
        (p.Direction, p.Spread, p.InitialVelocityMin, p.InitialVelocityMax, p.DampingMin, p.DampingMax) = (Vector3.Up, 180, size * 2, size * 4.5f, size * 3, size * 4);
        n.AddChild(p);
    }

    /// <summary>A light that blazes up and dies away.</summary>
    public static void Blaze(Node world, Vector3 at, Color c, float energy, float range, double seconds)
    {
        var n = Holder(world, at, seconds + 0.05);
        Flash(n, c, energy, range, seconds);
    }

    static readonly GradientTexture2D ScorchTex = new()
    {
        Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0),
        Gradient = new Gradient { Offsets = [0, 0.5f, 0.8f, 1], Colors = [new Color(0.05f, 0.04f, 0.03f, 0.92f), new Color(0.08f, 0.06f, 0.05f, 0.8f), new Color(0.1f, 0.08f, 0.06f, 0.35f), new Color(0, 0, 0, 0)] },
    };

    static readonly GradientTexture2D RimTex = new()
    {
        Width = 128, Height = 128, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0),
        Gradient = new Gradient { Offsets = [0, 0.35f, 0.62f, 0.78f, 1], Colors = [new Color(1, 1, 1, 0.5f), new Color(0, 0, 0, 0), new Color(1, 1, 1, 1), new Color(0, 0, 0, 0), new Color(0, 0, 0, 0)] },
    };

    /// <summary>A mark left in the ground: a scorched crater with a glowing rim that cools, and fades in a few seconds.</summary>
    public static void Crater(Node world, Vector3 feet, float radius, Color glow, double seconds = 5, bool debris = true)
    {
        var n = Holder(world, feet, seconds + 0.1);
        var decal = new Decal { Size = new Vector3(radius * 2, 3, radius * 2), TextureAlbedo = ScorchTex, TextureEmission = RimTex, EmissionEnergy = 3, Modulate = new Color(glow, 1), UpperFade = 0.3f, LowerFade = 0.3f };
        n.AddChild(decal);
        var t = decal.CreateTween();
        t.TweenProperty(decal, "emission_energy", 0f, Math.Min(2, seconds * 0.5));
        t.TweenProperty(decal, "modulate", new Color(glow, 0), seconds * 0.5);
        if (!debris) return;
        n.AddChild(Chunks(new Color("#4a4038"), 8 + (int)(radius * 3), 0.12f + radius * 0.04f, 3 + radius * 1.5f));
    }

    /// <summary>Chips of stone thrown up and falling.</summary>
    static CpuParticles3D Chunks(Color c, int amount, float size, float speed)
    {
        return new CpuParticles3D
        {
            Mesh = new BoxMesh { Size = Vector3.One * size, Material = Solid(c, 0.9f) }, Amount = amount, Lifetime = 1.2, OneShot = true, Emitting = true,
            Explosiveness = 1, Direction = Vector3.Up, Spread = 55, InitialVelocityMin = speed * 0.5f, InitialVelocityMax = speed, Gravity = new Vector3(0, -16, 0),
            AngularVelocityMin = -500, AngularVelocityMax = 500, ParticleFlagRotateY = true, LocalCoords = false, ScaleAmountMin = 0.5f, ScaleAmountMax = 1.4f,
            Position = new Vector3(0, 0.2f, 0),
        };
    }

    /// <summary>A ring of fire racing out along the ground from <paramref name="feet"/>: a band of flame with fire leaping off it all the way round, and smoke.</summary>
    public static void FireRing(Node world, Vector3 feet, float radius, Color c, double seconds = 0.9)
    {
        var n = Holder(world, feet, seconds + 1.3);
        Ring(n, c, radius, seconds, 0.35f);
        Ring(n, new Color("#ffd060"), radius * 0.92f, seconds * 1.1, 0.2f);
        CpuParticles3D Band(Color col, int amount, float size, double life, float lift)
        {
            var f = Sparks(col, amount, size, life);
            (f.OneShot, f.Explosiveness, f.EmissionShape, f.EmissionRingAxis, f.EmissionRingRadius, f.EmissionRingInnerRadius, f.EmissionRingHeight) =
                (false, 0, CpuParticles3D.EmissionShapeEnum.Ring, Vector3.Up, 0.6f, 0.3f, 0.2f);
            (f.Direction, f.Spread, f.InitialVelocityMin, f.InitialVelocityMax, f.Gravity, f.Position, f.ScaleAmountMax) = (Vector3.Up, 12, lift * 0.5f, lift, new Vector3(0, lift, 0), new Vector3(0, 0.2f, 0), 1.8f);
            n.AddChild(f);
            var t = f.CreateTween().SetParallel();
            t.TweenProperty(f, "emission_ring_radius", radius, seconds).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            t.TweenProperty(f, "emission_ring_inner_radius", radius * 0.85f, seconds).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
            After(n, seconds, () => f.Emitting = false);
            return f;
        }
        Band(c, 110, 0.7f, 0.55, 3);
        Band(new Color("#ffe080"), 50, 0.35f, 0.35, 2);
        var smoke = Puffs(new Color(0.3f, 0.27f, 0.25f, 0.3f), 14, 1.6f, 1.4);
        (smoke.EmissionShape, smoke.EmissionRingAxis, smoke.EmissionRingRadius, smoke.EmissionRingInnerRadius, smoke.Direction, smoke.Spread, smoke.InitialVelocityMin, smoke.InitialVelocityMax, smoke.Gravity, smoke.Explosiveness) =
            (CpuParticles3D.EmissionShapeEnum.Ring, Vector3.Up, radius * 0.7f, radius * 0.5f, Vector3.Up, 20, 0.5f, 1.5f, new Vector3(0, 1, 0), 0.3f);
        smoke.Position = new Vector3(0, 0.6f, 0);
        n.AddChild(smoke);
        Flash(n, c, 5, radius * 2 + 4, seconds + 0.3);
    }

    /// <summary>A shockwave along the ground: a ring of light and a wall of shimmering air racing out, and dust thrown before it.</summary>
    public static void Shockwave(Node world, Vector3 feet, float radius, Color c, double seconds = 0.6, bool dust = true, float tall = 1.2f)
    {
        var n = Holder(world, feet, seconds + 1.6);
        Ring(n, c, radius, seconds, 0.12f);
        var air = Lit(new Color(c, 0.4f), 1.2f);
        var wall = Part(n, new CylinderMesh { TopRadius = 1.1f, BottomRadius = 1, Height = 1, RadialSegments = 36, Rings = 1, CapTop = false, CapBottom = false }, air, new Vector3(0, tall * 0.5f, 0), scale: new Vector3(0.3f, tall, 0.3f));
        var t = wall.CreateTween().SetParallel();
        t.TweenProperty(wall, "scale", new Vector3(radius, tall * 0.25f, radius), seconds).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        t.TweenProperty(wall, "position", new Vector3(0, tall * 0.12f, 0), seconds);
        t.TweenProperty(air, "albedo_color", new Color(c, 0), seconds);
        if (!dust) return;
        var d = Puffs(new Color(0.55f, 0.5f, 0.42f, 0.45f), 22, 0.9f + radius * 0.08f, 1.2);
        (d.EmissionShape, d.EmissionRingAxis, d.EmissionRingRadius, d.EmissionRingInnerRadius, d.EmissionRingHeight) = (CpuParticles3D.EmissionShapeEnum.Ring, Vector3.Up, 0.6f, 0.4f, 0.1f);
        (d.Direction, d.Spread, d.Flatness, d.InitialVelocityMin, d.InitialVelocityMax, d.DampingMin, d.DampingMax, d.Explosiveness) = (Vector3.Right, 180, 1, radius * 1.4f, radius * 2.2f, radius * 1.5f, radius * 2, 0.95f);
        d.Position = new Vector3(0, 0.3f, 0);
        n.AddChild(d);
    }

    /// <summary>A beam of light from one point to another: a bright core in a coloured sheath, swelling and thinning away.</summary>
    public static void Beam(Node world, Vector3 from, Vector3 to, Color c, float width, double seconds)
    {
        var span = to - from;
        if (span.Length() < 0.05f) return;
        var n = Holder(world, (from + to) / 2, seconds + 0.1);
        var dir = span.Normalized();
        n.GlobalBasis = Mathf.Abs(dir.Dot(Vector3.Up)) > 0.999f ? (dir.Y > 0 ? Basis.Identity : new Basis(Vector3.Right, Mathf.Pi)) : new Basis(new Quaternion(Vector3.Up, dir));
        var outer = Lit(new Color(c, 0.55f), 2);
        var core = Lit(new Color(1, 1, 1, 0.95f), 3);
        var beam = new Node3D { Scale = new Vector3(0.2f, 1, 0.2f) };
        n.AddChild(beam);
        Part(beam, new CylinderMesh { TopRadius = width, BottomRadius = width, Height = span.Length(), RadialSegments = 10, Rings = 1, CapTop = false, CapBottom = false }, outer);
        Part(beam, new CylinderMesh { TopRadius = width * 0.35f, BottomRadius = width * 0.35f, Height = span.Length(), RadialSegments = 8, Rings = 1, CapTop = false, CapBottom = false }, core);
        var t = beam.CreateTween();
        t.TweenProperty(beam, "scale", Vector3.One, Math.Min(0.08, seconds * 0.3)).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
        t.TweenProperty(beam, "scale", new Vector3(0.01f, 1, 0.01f), seconds * 0.7).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        n.AddChild(new OmniLight3D { LightColor = c, LightEnergy = 2.5f, OmniRange = Math.Min(14, span.Length() * 0.5f + 3) });
    }

    /// <summary>A disc of runes written in light on the ground (or standing up, facing <paramref name="facing"/>), turning, then fading.</summary>
    public static Node3D Runes(Node world, Vector3 at, float radius, Color c, double seconds, int marks = 12, float turn = 160, Vector3? facing = null)
    {
        var n = Holder(world, at, seconds + 0.5);
        var mat = Lit(new Color(c, 0.9f), 2.2f);
        if (facing is { } f && f.LengthSquared() > 0.01f) n.LookAt(at + f, Mathf.Abs(f.Normalized().Y) > 0.98f ? Vector3.Forward : Vector3.Up);
        var circle = new Node3D { Position = new Vector3(0, facing is null ? 0.1f : 0, 0), RotationDegrees = facing is null ? Vector3.Zero : new Vector3(90, 0, 0) };
        n.AddChild(circle);
        foreach (var r in new[] { radius, radius * 0.74f })
            Part(circle, new TorusMesh { InnerRadius = r * 0.95f, OuterRadius = r, Rings = 40, RingSegments = 4 }, mat, scale: new Vector3(1, 0.2f, 1));
        var rng = new RandomNumberGenerator();
        var mid = radius * 0.87f;
        for (var i = 0; i < marks; i++)
        {
            var a = i / (float)marks * Mathf.Tau;
            var rune = new Node3D { Position = new Vector3(Mathf.Cos(a) * mid, 0, Mathf.Sin(a) * mid), RotationDegrees = new Vector3(0, -Mathf.RadToDeg(a), 0) };
            circle.AddChild(rune);
            for (var s = 0; s < 2; s++)
                Part(rune, new BoxMesh { Size = new Vector3(radius * 0.025f, 0.02f, radius * rng.RandfRange(0.07f, 0.15f)) }, mat, degrees: new Vector3(0, rng.RandfRange(-55, 55), 0));
        }
        // A star drawn through the middle.
        for (var i = 0; i < 5; i++)
        {
            var a = i * Mathf.Tau / 5;
            var b = (i + 2) * Mathf.Tau / 5;
            var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius * 0.72f;
            var q = new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b)) * radius * 0.72f;
            var d = q - p;
            Part(circle, new BoxMesh { Size = new Vector3(radius * 0.025f, 0.02f, d.Length()) }, mat, (p + q) / 2, new Vector3(0, Mathf.RadToDeg(Mathf.Atan2(d.X, d.Z)), 0));
        }
        circle.Scale = Vector3.One * 0.15f;
        var t = circle.CreateTween().SetParallel();
        t.TweenProperty(circle, "scale", Vector3.One, 0.25).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenProperty(circle, "rotation_degrees:y", turn, seconds).AsRelative();
        t.TweenProperty(mat, "albedo_color", new Color(c, 0), 0.4).SetDelay(seconds);
        return n;
    }

    /// <summary>Rays of light bursting out of a point every which way, turning slowly as they fade.</summary>
    public static void Rays(Node world, Vector3 at, Color c, float length, int count, double seconds, bool flat = false)
    {
        var n = Holder(world, at, seconds + 0.1);
        var mat = Lit(new Color(c, 0.7f), 2.4f);
        var rng = new RandomNumberGenerator();
        var hub = new Node3D();
        n.AddChild(hub);
        for (var i = 0; i < count; i++)
        {
            var pivot = new Node3D
            {
                RotationDegrees = flat ? new Vector3(90, 0, i * 360f / count) : new Vector3(rng.RandfRange(-80, 80), rng.RandfRange(0, 360), rng.RandfRange(-90, 90)),
                Scale = new Vector3(1, 0.1f, 1),
            };
            hub.AddChild(pivot);
            var len = length * rng.RandfRange(0.6f, 1.1f);
            Part(pivot, new QuadMesh { Size = new Vector2(0.16f + length * 0.02f, len) }, mat, new Vector3(0, len / 2, 0));
            Part(pivot, new QuadMesh { Size = new Vector2(0.16f + length * 0.02f, len) }, mat, new Vector3(0, len / 2, 0), new Vector3(0, 90, 0));
            pivot.CreateTween().TweenProperty(pivot, "scale", Vector3.One, seconds * 0.3).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        }
        var t = hub.CreateTween().SetParallel();
        t.TweenProperty(hub, "rotation_degrees:y", 40f, seconds).AsRelative();
        t.TweenProperty(mat, "albedo_color", new Color(c, 0), seconds * 0.6).SetDelay(seconds * 0.4);
    }

    public enum Spike { Rock, Ice, Thorn, Bone }

    /// <summary>Spikes bursting up out of the ground and sinking back: rock, ice, thorns, bone. Around a spot, or (with <paramref name="line"/>) along a line to it.</summary>
    public static void Spikes(Node world, Vector3 feet, float radius, int count, Spike kind, double seconds = 1.2, float height = 1.6f, Vector3? line = null)
    {
        var n = Holder(world, feet, seconds + 0.6);
        var mat = kind switch
        {
            Spike.Ice => Solid(new Color("#dcf2ff", 0.85f), 0.05f, 0.1f, new Color("#7ac8ff"), 0.9f),
            Spike.Thorn => Solid(new Color("#3a4a1e"), 0.8f, 0, new Color("#5aa020"), 0.25f),
            Spike.Bone => Solid(new Color("#e8dcc0"), 0.6f, 0, new Color("#a0b8ff"), 0.3f),
            _ => Solid(new Color("#6a5e52"), 0.95f),
        };
        var rng = new RandomNumberGenerator();
        for (var i = 0; i < count; i++)
        {
            Vector3 spot;
            if (line is { } to) spot = (to - feet) * ((i + 1f) / count) + new Vector3(rng.RandfRange(-0.4f, 0.4f), 0, rng.RandfRange(-0.4f, 0.4f));
            else
            {
                var a = rng.Randf() * Mathf.Tau;
                var r = radius * Mathf.Sqrt(rng.RandfRange(0.05f, 1));
                spot = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            }
            spot.Y = (line is { } l ? (l.Y - feet.Y) * ((i + 1f) / count) : 0) - 0.15f;
            var h = height * rng.RandfRange(0.6f, 1.2f);
            var lean = line is null ? new Vector3(spot.Z, 0, -spot.X).Normalized() * rng.RandfRange(10, 28) : new Vector3(rng.RandfRange(-15, 15), 0, rng.RandfRange(-15, 15));
            var pivot = new Node3D { Position = spot, RotationDegrees = lean, Scale = new Vector3(1, 0.01f, 1) };
            n.AddChild(pivot);
            Part(pivot, new CylinderMesh { TopRadius = 0, BottomRadius = h * 0.16f, Height = h, RadialSegments = kind == Spike.Ice ? 5 : 6, Rings = 1 }, mat, new Vector3(0, h / 2, 0));
            var delay = line is null ? rng.RandfRange(0, 0.15f) : i * 0.04f;
            var t = pivot.CreateTween();
            t.TweenProperty(pivot, "scale", Vector3.One, 0.12).SetDelay(delay).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
            t.TweenInterval(seconds * 0.6);
            t.TweenProperty(pivot, "scale", new Vector3(0.6f, 0.01f, 0.6f), seconds * 0.3).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        }
        var dust = Puffs(kind == Spike.Ice ? new Color(0.88f, 0.95f, 1, 0.4f) : new Color(0.5f, 0.46f, 0.38f, 0.4f), 12, 0.8f + radius * 0.1f, 1.2);
        (dust.EmissionShape, dust.EmissionSphereRadius, dust.Direction, dust.Spread, dust.InitialVelocityMin, dust.InitialVelocityMax) = (CpuParticles3D.EmissionShapeEnum.Sphere, Math.Max(0.5f, radius * 0.7f), Vector3.Up, 50, 0.4f, 1.6f);
        if (line is { } end) dust.Position = (end - feet) / 2;
        n.AddChild(dust);
    }

    /// <summary>Motes swirling round a spot: drawn in to it (a draining) or whirling up and out (a rage, a storm).</summary>
    public static void Vortex(Node world, Vector3 feet, float radius, Color c, double seconds, bool inward, float rise = 2.5f, int amount = 70, float mote = 0.2f)
    {
        var n = Holder(world, feet, seconds + 1.5);
        var p = Sparks(c, amount, mote, 1.0);
        (p.OneShot, p.Explosiveness, p.EmissionShape, p.EmissionRingAxis, p.EmissionRingRadius, p.EmissionRingInnerRadius, p.EmissionRingHeight) =
            (false, 0, CpuParticles3D.EmissionShapeEnum.Ring, Vector3.Up, radius, radius * 0.75f, 0.3f);
        (p.Direction, p.Spread, p.InitialVelocityMin, p.InitialVelocityMax, p.Gravity) = (Vector3.Up, 10, 0.2f, 0.8f, new Vector3(0, rise, 0));
        (p.TangentialAccelMin, p.TangentialAccelMax) = (radius * 4, radius * 6);
        (p.RadialAccelMin, p.RadialAccelMax) = inward ? (-radius * 5, -radius * 3.5f) : (radius * 0.3f, radius * 1.2f);
        p.Position = new Vector3(0, 0.3f, 0);
        n.AddChild(p);
        After(n, seconds, () => p.Emitting = false);
    }

    /// <summary>A storm cloud gathering overhead: dark rolling puffs that hang a while and thin away.</summary>
    public static void Cloud(Node world, Vector3 at, float radius, Color c, double seconds)
    {
        var n = Holder(world, at, seconds + 0.2);
        var cloud = Puffs(c, 24, radius * 0.9f, seconds);
        (cloud.EmissionShape, cloud.EmissionBoxExtents, cloud.Explosiveness, cloud.Direction, cloud.Spread, cloud.InitialVelocityMin, cloud.InitialVelocityMax) =
            (CpuParticles3D.EmissionShapeEnum.Box, new Vector3(radius, radius * 0.15f, radius), 1, Vector3.Right, 180, 0.1f, 0.6f);
        (cloud.ScaleAmountMin, cloud.ScaleAmountMax, cloud.Flatness) = (0.8f, 1.6f, 1);
        // These hang far off the ground: no fading near the camera's nose or into the ground for them.
        ((StandardMaterial3D)((QuadMesh)cloud.Mesh).Material).ProximityFadeEnabled = false;
        n.AddChild(cloud);
    }

    /// <summary>A ghost of someone left behind as they move: a glowing figure, fading.</summary>
    public static Node3D Ghost(Node world, Vector3 feet, Vector3 facing, Color c, float height = 1.8f, double seconds = 0.5)
    {
        var n = Holder(world, feet, seconds + 0.05);
        facing.Y = 0;
        if (facing.LengthSquared() > 0.01f) n.LookAt(feet + facing, Vector3.Up);
        var mat = Lit(new Color(c, 0.4f), 1.4f);
        var k = height / 1.8f;
        Part(n, new CapsuleMesh { Radius = 0.28f * k, Height = 1.1f * k, RadialSegments = 10, Rings = 4 }, mat, new Vector3(0, 0.85f * k, 0));
        Part(n, new SphereMesh { Radius = 0.17f * k, Height = 0.34f * k, RadialSegments = 10, Rings = 5 }, mat, new Vector3(0, 1.58f * k, 0));
        Part(n, new CapsuleMesh { Radius = 0.09f * k, Height = 0.7f * k }, mat, new Vector3(0.36f * k, 1.0f * k, -0.1f * k), new Vector3(-30, 0, 15));
        Part(n, new CapsuleMesh { Radius = 0.09f * k, Height = 0.7f * k }, mat, new Vector3(-0.36f * k, 1.0f * k, -0.1f * k), new Vector3(20, 0, -15));
        n.CreateTween().TweenProperty(mat, "albedo_color", new Color(c, 0), seconds);
        return n;
    }

    /// <summary>A great crescent of light cut through the air at a spot, rolled to an angle, sweeping as it fades.</summary>
    public static void Slash(Node world, Vector3 at, Vector3 along, Color c, float size, float roll, double seconds = 0.3, float sweep = 40, float width = 0.12f)
    {
        var n = Holder(world, at, seconds + 0.05);
        along.Y = 0;
        if (along.LengthSquared() < 0.01f) along = Vector3.Forward;
        n.LookAt(at + along.Normalized(), Vector3.Up);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int steps = 20;
        const float arc = 2.4f;
        for (var i = 0; i < steps; i++)
        {
            float A(int k) => -arc / 2 + arc * k / steps;
            Vector3 P(int k, float rr) => new(Mathf.Sin(A(k)) * rr, Mathf.Cos(A(k)) * rr * 0.35f - 0.1f * size, -Mathf.Cos(A(k)) * rr * 0.3f);
            var taper = Mathf.Sin(Mathf.Pi * (i + 0.5f) / steps) * width * size;
            st.AddVertex(P(i, size - taper)); st.AddVertex(P(i, size + taper)); st.AddVertex(P(i + 1, size + taper));
            st.AddVertex(P(i, size - taper)); st.AddVertex(P(i + 1, size + taper)); st.AddVertex(P(i + 1, size - taper));
        }
        var mat = Lit(new Color(c, 0.95f), 2.4f);
        var slash = new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = mat, CastShadow = NoShadow, RotationDegrees = new Vector3(0, 0, roll - sweep / 2) };
        n.AddChild(slash);
        var t = slash.CreateTween().SetParallel();
        t.TweenProperty(slash, "rotation_degrees:z", roll + sweep / 2, seconds * 0.6).SetTrans(Tween.TransitionType.Expo).SetEase(Tween.EaseType.Out);
        t.TweenProperty(mat, "albedo_color", new Color(c, 0), seconds);
    }

    /// <summary>A bubble of light round someone (a ward): it swells up round them, shimmers with turning runes, and fades. It goes where they go.</summary>
    public static void Dome(Node3D who, Color c, float radius = 1.3f, double seconds = 1.6)
    {
        var n = new Node3D { Position = new Vector3(0, radius * 0.75f, 0) };
        who.AddChild(n);
        who.GetTree().CreateTimer(seconds + 0.2).Timeout += n.QueueFree;
        var skin = Lit(new Color(c, 0.16f), 1.2f);
        var rim = Lit(new Color(c, 0.55f), 2);
        var bubble = Part(n, new SphereMesh { Radius = radius, Height = radius * 2.1f, RadialSegments = 24, Rings = 12 }, skin, scale: Vector3.One * 0.2f);
        var band = Part(n, new TorusMesh { InnerRadius = radius * 0.97f, OuterRadius = radius * 1.03f, Rings = 36, RingSegments = 4 }, rim, new Vector3(0, -radius * 0.55f, 0), scale: new Vector3(0.85f, 0.4f, 0.85f));
        var hex = new Node3D();
        n.AddChild(hex);
        for (var i = 0; i < 6; i++)
        {
            var a = i * Mathf.Tau / 6;
            Part(hex, new TorusMesh { InnerRadius = 0.13f, OuterRadius = 0.17f, Rings = 6, RingSegments = 3 }, rim, new Vector3(Mathf.Cos(a) * radius * 0.98f, (i % 2 - 0.5f) * radius * 0.4f, Mathf.Sin(a) * radius * 0.98f), new Vector3(90, -Mathf.RadToDeg(a), 0));
        }
        Spin(hex, "rotation:y", 1.6);
        bubble.CreateTween().TweenProperty(bubble, "scale", Vector3.One, 0.3).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        var t = n.CreateTween().SetParallel();
        t.TweenProperty(skin, "albedo_color", new Color(c, 0), seconds * 0.5).SetDelay(seconds * 0.5);
        t.TweenProperty(rim, "albedo_color", new Color(c, 0), seconds * 0.5).SetDelay(seconds * 0.5);
        Flash(n, c, 1.5f, radius * 3, seconds * 0.8);
        _ = band;
    }

    /// <summary>The wind of haste round someone: streaks of air rushing past them and a gust at their feet. It goes where they go.</summary>
    public static void Gust(Node3D who, Color c, double seconds = 1.4)
    {
        var n = new Node3D();
        who.AddChild(n);
        who.GetTree().CreateTimer(seconds + 0.5).Timeout += n.QueueFree;
        var streak = new CpuParticles3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.025f, 0.025f, 0.9f), Material = Lit(new Color(c, 0.7f), 2) }, Amount = 26, Lifetime = 0.3, LocalCoords = true,
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(0.7f, 0.9f, 0.4f), Position = new Vector3(0, 1, 0),
            Direction = Vector3.Back, Spread = 4, InitialVelocityMin = 7, InitialVelocityMax = 11, Gravity = Vector3.Zero,
        };
        n.AddChild(streak);
        After(n, seconds, () => streak.Emitting = false);
        Ring(n, c, 1.6f, 0.5, 0.05f);
        var gust = Puffs(new Color(0.9f, 0.92f, 0.95f, 0.25f), 10, 0.8f, 0.8);
        (gust.Direction, gust.Spread, gust.Flatness, gust.InitialVelocityMin, gust.InitialVelocityMax, gust.Position) = (Vector3.Right, 180, 1, 2, 3.5f, new Vector3(0, 0.2f, 0));
        n.AddChild(gust);
    }

    /// <summary>A spectral wolf: body, head and snout, ears and tail, four legs, all of cold light.</summary>
    static Node3D Wolf(Color c, float size)
    {
        var n = new Node3D();
        var mat = Lit(new Color(c, 0.6f), 1.8f);
        Part(n, new CapsuleMesh { Radius = 0.28f * size, Height = 1.3f * size }, mat, new Vector3(0, 0.75f * size, 0), new Vector3(90, 0, 0));
        Part(n, new SphereMesh { Radius = 0.24f * size, Height = 0.46f * size }, mat, new Vector3(0, 1.0f * size, -0.72f * size));
        Part(n, new BoxMesh { Size = new Vector3(0.16f, 0.14f, 0.34f) * size }, mat, new Vector3(0, 0.94f * size, -0.98f * size));
        foreach (var x in new[] { -0.12f, 0.12f })
            Part(n, new PrismMesh { Size = new Vector3(0.12f, 0.2f, 0.06f) * size }, mat, new Vector3(x * size, 1.26f * size, -0.66f * size));
        Part(n, new CylinderMesh { TopRadius = 0.03f * size, BottomRadius = 0.09f * size, Height = 0.7f * size }, mat, new Vector3(0, 0.95f * size, 0.82f * size), new Vector3(-55, 0, 0));
        foreach (var (x, z) in new[] { (-0.15f, -0.4f), (0.15f, -0.4f), (-0.15f, 0.4f), (0.15f, 0.4f) })
            Part(n, new CylinderMesh { TopRadius = 0.06f * size, BottomRadius = 0.04f * size, Height = 0.6f * size }, mat, new Vector3(x * size, 0.32f * size, z * size), new Vector3(z > 0 ? -20 : 20, 0, 0));
        return n;
    }

    /// <summary>A spectral wolf bounding from one place to another and fading as it strikes.</summary>
    public static void Bound(Node world, Vector3 from, Vector3 to, Color c, float size, double seconds)
    {
        var n = Holder(world, from, seconds + 0.5);
        var heading = to - from;
        heading.Y = 0;
        if (heading.LengthSquared() > 0.01f) n.LookAt(from + heading, Vector3.Up);
        var wolf = Wolf(c, size);
        n.AddChild(wolf);
        var trail = Sparks(c, 30, 0.18f, 0.5);
        (trail.OneShot, trail.Explosiveness, trail.Position) = (false, 0, new Vector3(0, 0.8f * size, 0));
        n.AddChild(trail);
        n.CreateTween().TweenMethod(Callable.From<float>(k => { if (GodotObject.IsInstanceValid(n)) n.GlobalPosition = from.Lerp(to, k) + Vector3.Up * Mathf.Abs(Mathf.Sin(k * Mathf.Pi * 3)) * 0.6f * size; }), 0f, 1f, seconds);
        var fade = wolf.CreateTween();
        fade.TweenInterval(seconds * 0.8);
        fade.TweenProperty(wolf, "scale", new Vector3(1.3f, 1.3f, 1.3f), seconds * 0.2 + 0.2);
        foreach (var m in wolf.GetChildren().OfType<MeshInstance3D>()) m.CreateTween().TweenProperty(m, "transparency", 1f, 0.3).SetDelay(seconds * 0.85);
    }

    /// <summary>A brass cog: a toothed wheel, turning.</summary>
    static Node3D Cog(float size)
    {
        var n = new Node3D();
        var brass = Solid(new Color("#b8893a"), 0.35f, 0.9f, new Color("#ffb040"), 0.35f);
        var wheel = new Node3D { RotationDegrees = new Vector3(90, 0, 0) };
        n.AddChild(wheel);
        Part(wheel, new TorusMesh { InnerRadius = size * 0.55f, OuterRadius = size, Rings = 20, RingSegments = 6 }, brass, scale: new Vector3(1, 0.5f, 1));
        for (var i = 0; i < 10; i++)
        {
            var a = i * Mathf.Tau / 10;
            Part(wheel, new BoxMesh { Size = new Vector3(size * 0.3f, size * 0.22f, size * 0.3f) }, brass, new Vector3(Mathf.Cos(a) * size * 1.05f, 0, Mathf.Sin(a) * size * 1.05f), new Vector3(0, -Mathf.RadToDeg(a), 0));
        }
        Part(wheel, new CylinderMesh { TopRadius = size * 0.22f, BottomRadius = size * 0.22f, Height = size * 0.3f }, brass);
        Spin(wheel, "rotation:y", 0.5);
        return n;
    }

    /// <summary>Brass cogs wheeling round someone, steam bursting off them, arcs of ether between: an engine opened wide. It goes where they go.</summary>
    public static void Cogs(Node3D who, Color c, double seconds = 1.8)
    {
        var n = new Node3D { Position = new Vector3(0, 1.2f, 0) };
        who.AddChild(n);
        who.GetTree().CreateTimer(seconds + 0.3).Timeout += n.QueueFree;
        for (var i = 0; i < 4; i++)
        {
            var a = i * Mathf.Tau / 4;
            var cog = Cog(0.35f + (i % 2) * 0.15f);
            cog.Position = new Vector3(Mathf.Cos(a) * 1.3f, (i % 2 - 0.5f) * 0.6f, Mathf.Sin(a) * 1.3f);
            cog.RotationDegrees = new Vector3(0, -Mathf.RadToDeg(a) + 90, 0);
            n.AddChild(cog);
        }
        Spin(n, "rotation:y", 1.2);
        n.Scale = Vector3.One * 0.1f;
        var t = n.CreateTween();
        t.TweenProperty(n, "scale", Vector3.One, 0.25).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenInterval(seconds - 0.5);
        t.TweenProperty(n, "scale", Vector3.One * 0.01f, 0.25);
        var steam = Puffs(new Color(0.95f, 0.95f, 0.97f, 0.45f), 24, 0.7f, 0.9);
        (steam.Direction, steam.Spread, steam.Flatness, steam.InitialVelocityMin, steam.InitialVelocityMax, steam.Explosiveness, steam.Gravity) = (Vector3.Right, 180, 0.8f, 3, 5, 0.6f, new Vector3(0, 1.5f, 0));
        n.AddChild(steam);
    }

    /// <summary>A jet of steam out of a vent.</summary>
    public static void Steam(Node world, Vector3 at, Vector3 dir, float length, double seconds = 0.6)
    {
        var n = Holder(world, at, seconds + 1.2);
        var jet = Puffs(new Color(0.95f, 0.95f, 0.97f, 0.5f), 26, 0.5f + length * 0.08f, 0.8);
        (jet.OneShot, jet.Explosiveness, jet.Direction, jet.Spread, jet.InitialVelocityMin, jet.InitialVelocityMax, jet.DampingMin, jet.DampingMax, jet.Gravity) =
            (false, 0, dir.Normalized(), 10, length * 2, length * 3, length * 1.5f, length * 2.5f, new Vector3(0, 1.2f, 0));
        n.AddChild(jet);
        After(n, seconds, () => jet.Emitting = false);
    }

    /// <summary>A great sword of light plunging point-first out of the sky into the ground.</summary>
    public static void Sword(Node world, Vector3 feet, Color c, float size, double fall, double stays)
    {
        var n = Holder(world, feet + Vector3.Up * 30, fall + stays + 0.6);
        var blade = Lit(new Color(c, 0.85f), 2.6f);
        var edge = Lit(new Color(1, 1, 1, 0.95f), 3.5f);
        var sword = new Node3D();
        n.AddChild(sword);
        Part(sword, new BoxMesh { Size = new Vector3(0.7f, 6, 0.14f) * size }, blade, new Vector3(0, 3.6f * size, 0));
        Part(sword, new BoxMesh { Size = new Vector3(0.12f, 6, 0.18f) * size }, edge, new Vector3(0, 3.6f * size, 0));
        Part(sword, new PrismMesh { Size = new Vector3(0.7f, 0.9f, 0.14f) * size }, blade, new Vector3(0, 0.15f * size, 0), new Vector3(0, 0, 180));
        Part(sword, new BoxMesh { Size = new Vector3(2.6f, 0.3f, 0.35f) * size }, edge, new Vector3(0, 6.7f * size, 0));
        Part(sword, new CylinderMesh { TopRadius = 0.14f * size, BottomRadius = 0.14f * size, Height = 1.4f * size }, blade, new Vector3(0, 7.5f * size, 0));
        Part(sword, new SphereMesh { Radius = 0.3f * size, Height = 0.6f * size }, edge, new Vector3(0, 8.35f * size, 0));
        var trail = Sparks(c, 40, 0.4f, 0.5);
        (trail.OneShot, trail.Explosiveness, trail.EmissionShape, trail.EmissionBoxExtents, trail.Position) = (false, 0, CpuParticles3D.EmissionShapeEnum.Box, new Vector3(0.3f, 3, 0.1f) * size, new Vector3(0, 3.6f * size, 0));
        n.AddChild(trail);
        var t = n.CreateTween();
        t.TweenProperty(n, "global_position", feet + Vector3.Down * 0.8f * size, fall).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(() => trail.Emitting = false));
        t.TweenInterval(stays);
        foreach (var m in sword.GetChildren().OfType<MeshInstance3D>()) m.CreateTween().TweenProperty(m, "transparency", 1f, 0.5).SetDelay(fall + stays);
    }

    /// <summary>A great golden book opening in the air over someone, its pages lifting off it.</summary>
    public static Node3D Tome(Node world, Vector3 at, Color c, float size, double seconds)
    {
        var n = Holder(world, at, seconds + 0.3);
        var cover = Solid(new Color("#5a2a18"), 0.6f, 0.2f, c, 0.4f);
        var gilt = Lit(new Color(c, 0.9f), 2.5f);
        var pages = Solid(new Color("#f4ead0"), 0.9f, 0, new Color("#ffe6a0"), 0.8f);
        foreach (var side in new[] { -1f, 1f })
        {
            var leaf = new Node3D { RotationDegrees = new Vector3(0, 0, side * 85) };
            n.AddChild(leaf);
            Part(leaf, new BoxMesh { Size = new Vector3(1.2f, 0.08f, 1.6f) * size }, cover, new Vector3(side * 0.62f * size, 0, 0));
            Part(leaf, new BoxMesh { Size = new Vector3(1.12f, 0.12f, 1.5f) * size }, pages, new Vector3(side * 0.6f * size, 0.08f * size, 0));
            Part(leaf, new BoxMesh { Size = new Vector3(0.05f, 0.1f, 1.62f) * size }, gilt, new Vector3(side * 1.22f * size, 0.02f * size, 0));
            leaf.CreateTween().TweenProperty(leaf, "rotation_degrees:z", side * 12, 0.5).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out).SetDelay(0.15);
        }
        var motes = Embers(new Color("#ffe6a0"), 40, 0.12f, 1.6, 0.6f);
        (motes.OneShot, motes.Explosiveness, motes.Direction, motes.Spread, motes.InitialVelocityMin, motes.InitialVelocityMax) = (false, 0, Vector3.Up, 40, 0.5f, 2);
        n.AddChild(motes);
        n.Scale = Vector3.One * 0.05f;
        var t = n.CreateTween();
        t.TweenProperty(n, "scale", Vector3.One, 0.35).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenInterval(Math.Max(0.1, seconds - 0.7));
        t.TweenProperty(n, "scale", Vector3.One * 0.01f, 0.35).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        Flash(n, c, 3, 12, seconds);
        return n;
    }

    /// <summary>A sign hanging over a foe's head (a death mark): a crimson disc of runes turning round a skull, that shatters.</summary>
    public static void Sigil(Node world, Vector3 at, Color c, double seconds)
    {
        var n = Holder(world, at, seconds + 0.6);
        var halo = new Node3D();
        n.AddChild(halo);
        halo.AddChild(Build(Shape.Rune, c, 0.9f));
        var skull = Build(Shape.Skull, c, 0.32f);
        n.AddChild(skull);
        if (n.GetViewport()?.GetCamera3D() is { } cam && (cam.GlobalPosition with { Y = at.Y }).DistanceTo(at) > 0.1f) n.LookAt(cam.GlobalPosition with { Y = at.Y }, Vector3.Up);
        n.Scale = Vector3.One * 0.1f;
        var t = n.CreateTween();
        t.TweenProperty(n, "scale", Vector3.One, 0.2).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
        t.TweenInterval(seconds);
        t.TweenProperty(n, "scale", Vector3.One * 1.6f, 0.1);
        t.TweenCallback(Callable.From(() => { Pop(world, at, c, 1.2f, 24); n.Visible = false; }));
    }

    /// <summary>The little stars of a ringing head, turning over a foe a moment.</summary>
    public static void Dizzy(Node world, Vector3 at, Color c, double seconds = 1.4)
    {
        var n = Holder(world, at, seconds);
        var ring = new Node3D();
        n.AddChild(ring);
        for (var i = 0; i < 4; i++)
        {
            var a = i * Mathf.Tau / 4;
            var star = Build(Shape.Star, c, 0.13f);
            star.Position = new Vector3(Mathf.Cos(a) * 0.45f, Mathf.Sin(a * 2) * 0.06f, Mathf.Sin(a) * 0.45f);
            ring.AddChild(star);
        }
        Spin(ring, "rotation:y", 0.6);
    }

    /// <summary>
    /// A limit break's opening beat, smaller than it used to be: a flash in the class's colour, a ring along the ground
    /// and sparks thrown up. The limit's own look (see <see cref="MoveFx"/>) does the rest.
    /// </summary>
    public static void LimitFlourish(Node world, Vector3 at, Color c)
    {
        var n = Holder(world, at, 2);
        Sound.At("magic/limit", at, 2, range: 80);
        Ring(n, c, 5, 0.6, 0.2f);
        var p = Sparks(c, 50, 0.25f, 0.9);
        (p.Direction, p.Spread, p.InitialVelocityMin, p.InitialVelocityMax, p.Gravity, p.Position) = (Vector3.Up, 30, 4, 9, new Vector3(0, -6, 0), new Vector3(0, 0.5f, 0));
        n.AddChild(p);
        Swell(n, c, 1.4f, 0.4);
        Flash(n, c, 6, 16, 0.8);
    }

    /// <summary>A crackling line of lightning drawn through several points one after another (a whip, a chain).</summary>
    public static void Lash(Node world, IReadOnlyList<Vector3> points, Color c, double step = 0.03, float width = 0.06f)
    {
        for (var i = 1; i < points.Count; i++)
        {
            var (a, b) = (points[i - 1], points[i]);
            if (i == 1) Lightning(world, a, b, c, 0.3, width);
            else After(world, (i - 1) * step, () => Lightning(world, a, b, c, 0.3, width));
        }
    }

    /// <summary>
    /// A line of life being pulled out of something: a wavering ribbon of light between two moving points, redrawn
    /// every few hundredths of a second so it writhes, gone after a while.
    /// </summary>
    public static void Tether(Node world, Func<Vector3> from, Func<Vector3> to, Color c, double seconds, float width = 0.07f)
    {
        var n = Holder(world, Vector3.Zero, seconds + 0.1);
        n.TopLevel = true;
        n.GlobalTransform = Transform3D.Identity;
        var mat = Lit(new Color(c, 0.85f), 2.4f);
        var ribbon = new MeshInstance3D { CastShadow = NoShadow, MaterialOverride = mat };
        n.AddChild(ribbon);
        var phase = 0f;
        void Draw()
        {
            if (!GodotObject.IsInstanceValid(ribbon)) return;
            var (a, b) = (from(), to());
            var span = b - a;
            if (span.Length() < 0.1f) return;
            var side = span.Cross(Vector3.Up).Normalized();
            if (side.LengthSquared() < 0.01f) side = Vector3.Right;
            var up = side.Cross(span).Normalized();
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            const int steps = 24;
            phase += 0.9f;
            Vector3 P(int i)
            {
                var k = i / (float)steps;
                var sway = Mathf.Sin(k * Mathf.Pi) * Mathf.Min(0.5f, span.Length() * 0.06f);
                return a + span * k + (side * Mathf.Sin(k * 9 + phase) + up * Mathf.Cos(k * 7 + phase * 1.3f)) * sway;
            }
            for (var i = 0; i < steps; i++)
                foreach (var w in new[] { side, up })
                {
                    var o = w * width * (0.6f + 0.4f * Mathf.Sin(i * 0.8f + phase));
                    st.AddVertex(P(i) - o); st.AddVertex(P(i) + o); st.AddVertex(P(i + 1) + o);
                    st.AddVertex(P(i) - o); st.AddVertex(P(i + 1) + o); st.AddVertex(P(i + 1) - o);
                }
            ribbon.Mesh = st.Commit();
        }
        Draw();
        for (var k = 1; k * 0.04 < seconds; k++) n.GetTree().CreateTimer(k * 0.04).Timeout += Draw;
        n.CreateTween().TweenProperty(mat, "albedo_color", new Color(c, 0), 0.3).SetDelay(Math.Max(0, seconds - 0.3));
    }

    /// <summary>Caltrops flung out across the ground round a spot: little iron spikes that lie there a while, then sink away.</summary>
    public static void Scatter(Node world, Vector3 feet, float radius, int count, double seconds)
    {
        var n = Holder(world, feet, seconds + 0.9);
        var iron = Solid(new Color("#3a3a40"), 0.5f, 0.8f, new Color("#ff9a40"), 0.15f);
        var rng = new RandomNumberGenerator();
        for (var i = 0; i < count; i++)
        {
            var a = i * Mathf.Tau / count + rng.RandfRange(-0.3f, 0.3f);
            var end = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * radius * rng.RandfRange(0.4f, 1);
            var spike = new Node3D { Position = new Vector3(0, 0.6f, 0), RotationDegrees = new Vector3(rng.RandfRange(0, 360), rng.RandfRange(0, 360), 0) };
            n.AddChild(spike);
            foreach (var d in new[] { new Vector3(0, 0, 0), new Vector3(109, 0, 0), new Vector3(109, 120, 0), new Vector3(109, 240, 0) })
            {
                var arm = new Node3D { RotationDegrees = d };
                spike.AddChild(arm);
                Part(arm, new CylinderMesh { TopRadius = 0, BottomRadius = 0.035f, Height = 0.16f, RadialSegments = 4, Rings = 1 }, iron, new Vector3(0, 0.08f, 0));
            }
            var t = spike.CreateTween();
            t.TweenMethod(Callable.From<float>(k => { if (GodotObject.IsInstanceValid(spike)) spike.Position = end * k + Vector3.Up * (0.6f * (1 - k) + 1.6f * k * (1 - k) + 0.06f); }), 0f, 1f, 0.35 + rng.Randf() * 0.15);
            t.TweenInterval(seconds);
            t.TweenProperty(spike, "position:y", -0.3f, 0.4);
        }
    }

    /// <summary>An arrow or bolt stuck in the ground where it fell, quivering, gone after a while.</summary>
    public static void Stuck(Node world, Vector3 at, Vector3 heading, Color c, double seconds)
    {
        var n = Holder(world, at, seconds);
        if (heading.LengthSquared() > 0.01f) n.LookAt(at + heading, Mathf.Abs(heading.Normalized().Y) > 0.98f ? Vector3.Forward : Vector3.Up);
        var arrow = Build(Shape.Arrow, c, 1);
        arrow.Position = new Vector3(0, 0, 0.25f); // the head in the ground
        n.AddChild(arrow);
        var t = arrow.CreateTween();
        t.TweenProperty(arrow, "rotation_degrees:x", 4f, 0.05);
        t.TweenProperty(arrow, "rotation_degrees:x", -3f, 0.05);
        t.TweenProperty(arrow, "rotation_degrees:x", 0f, 0.08);
    }

    /// <summary>Rings of light closing round someone and binding them fast, then fading.</summary>
    public static void Bind(Node world, Vector3 feet, Color c, double seconds = 1.2, float height = 1.8f)
    {
        var n = Holder(world, feet, seconds + 0.1);
        var mat = Lit(new Color(c, 0.9f), 2.6f);
        for (var i = 0; i < 3; i++)
        {
            var ring = Part(n, new TorusMesh { InnerRadius = 0.9f, OuterRadius = 1, Rings = 32, RingSegments = 4 }, mat, new Vector3(0, height * (0.25f + i * 0.3f), 0), new Vector3(i * 9 - 9, 0, i * 7 - 7), new Vector3(2.4f, 0.6f, 2.4f));
            ring.CreateTween().TweenProperty(ring, "scale", new Vector3(0.55f, 0.6f, 0.55f), 0.25).SetDelay(i * 0.06).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.In);
        }
        n.CreateTween().TweenProperty(mat, "albedo_color", new Color(c, 0), 0.4).SetDelay(Math.Max(0, seconds - 0.4));
    }

    /// <summary>Wings of fire unfolding from someone's back: two great fans of flame sweeping up and out.</summary>
    public static void Wings(Node world, Vector3 at, Vector3 forward, Color c, float span, double seconds = 1.0)
    {
        var n = Holder(world, at, seconds + 0.8);
        forward.Y = 0;
        if (forward.LengthSquared() > 0.01f) n.LookAt(at + forward, Vector3.Up);
        foreach (var side in new[] { -1f, 1f })
        {
            var wing = Sparks(c, 70, 0.45f, 0.6);
            (wing.OneShot, wing.Explosiveness, wing.LocalCoords) = (false, 0, false);
            (wing.Direction, wing.Spread, wing.InitialVelocityMin, wing.InitialVelocityMax, wing.Gravity) = (new Vector3(side, 0.9f, 0.5f).Normalized(), 22, span * 1.2f, span * 1.8f, new Vector3(0, 2, 0));
            (wing.DampingMin, wing.DampingMax, wing.Position) = (span * 1.0f, span * 1.4f, new Vector3(side * 0.3f, 0.4f, 0.3f));
            n.AddChild(wing);
            After(n, seconds, () => wing.Emitting = false);
        }
        Flash(n, c, 3, span * 2 + 3, seconds);
    }
}
