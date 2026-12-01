using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// A little picture for everything in the pack, not just gear: a lump of ore in its metal, a bar, a log with its
/// bark and its rings, a pelt in its fur, a sprig, a bottle in its colour, a loaf, a fish. Each is drawn at once (see
/// <see cref="ItemLooks"/> for what each thing is pictured as), then a small model of it is put together out of plain
/// shapes and photographed in the gear's studio (<see cref="GearIcons"/>), and the photograph takes the drawing's
/// place. Gear keeps its own pictures. Each is made once.
/// </summary>
public static class ItemIcons
{
    public const int Size = GearIcons.Size;
    static readonly Dictionary<ItemLook, ImageTexture> Drawn = [];

    public static Texture2D For(Item item, Action<Texture2D>? ready = null)
    {
        if (item.Wearable) return GearIcons.For(item, ready);
        var look = ItemLooks.Of(item);
        return GearIcons.Picture("item:" + item.Id, () => Draw(look), () => Model(look), ready);
    }

    // ---- drawn --------------------------------------------------------------------------------

    static float Dist(float u, float v, float x, float y) => Mathf.Sqrt((u - x) * (u - x) + (v - y) * (v - y));
    static float Ell(float u, float v, float x, float y, float rx, float ry) => ((u - x) / rx) * ((u - x) / rx) + ((v - y) / ry) * ((v - y) / ry);

    /// <summary>A small drawing of it: what shows until the photograph's taken, and all there is with no screen.</summary>
    public static ImageTexture Draw(ItemLook look)
    {
        if (Drawn.TryGetValue(look, out var made)) return made;
        var main = new Color(look.Colour);
        var accent = look.Accent is { } a ? new Color(a) : main.Lightened(0.35f);
        if (look.Shape == ItemShape.Ore) (main, accent) = (accent, main); // the rock, and the metal showing through it
        var shape = ShapeOf(look.Shape);
        var part = new int[Size, Size];
        for (var x = 0; x < Size; x++)
            for (var y = 0; y < Size; y++)
                part[x, y] = shape((x + 0.5f) / Size, (y + 0.5f) / Size);
        bool Off(int x, int y) => x < 0 || y < 0 || x >= Size || y >= Size || part[x, y] == 0;
        var edge = look.Glows ? main.Lightened(0.5f) : main.Darkened(0.6f);
        var image = Image.CreateEmpty(Size, Size, false, Image.Format.Rgba8);
        for (var x = 0; x < Size; x++)
            for (var y = 0; y < Size; y++)
            {
                if (part[x, y] == 0) continue;
                var v = (y + 0.5f) / Size;
                var c = Off(x - 1, y) || Off(x + 1, y) || Off(x, y - 1) || Off(x, y + 1) ? edge
                    : (part[x, y] switch { 2 => accent, 3 => main.Lightened(0.3f), 4 => main.Darkened(0.35f), _ => main })
                        .Lightened(Math.Max(0, 0.15f - v * 0.3f)).Darkened(Math.Max(0, v - 0.55f) * 0.4f);
                image.SetPixel(x, y, c with { A = 1 });
            }
        return Drawn[look] = ImageTexture.CreateFromImage(image);
    }

    /// <summary>Which part of a drawing a point is in: 0 none, 1 the thing, 2 its second colour, 3 a highlight, 4 a shadow.</summary>
    static Func<float, float, int> ShapeOf(ItemShape shape) => shape switch
    {
        ItemShape.Ore => (u, v) =>
        {
            var t = Mathf.Atan2(v - 0.55f, u - 0.5f);
            if (Dist(u, v, 0.5f, 0.55f) > 0.3f + 0.05f * Mathf.Sin(5 * t) + 0.03f * Mathf.Sin(3 * t + 1)) return 0;
            return Mathf.Sin(u * 23) * Mathf.Sin(v * 19 + u * 7) > 0.3f ? 2 : 1;
        },
        ItemShape.Gem => (u, v) => Math.Abs(u - 0.5f) + Math.Abs(v - 0.52f) * 0.8f < 0.3f ? (Math.Abs(u - 0.5f) + Math.Abs(v - 0.45f) < 0.12f ? 3 : 1) : 0,
        ItemShape.Crystal => (u, v) =>
        {
            foreach (var (x, w, top) in new[] { (0.38f, 0.09f, 0.2f), (0.55f, 0.11f, 0.12f), (0.68f, 0.07f, 0.35f) })
                if (v > top && v < 0.85f && Math.Abs(u - x) < w * Math.Min(1, (v - top) / 0.12f)) return u < x ? 3 : 1;
            return 0;
        },
        ItemShape.Ingot => (u, v) => v is > 0.36f and < 0.7f && Math.Abs(u - 0.5f) < 0.38f - (0.7f - v) * 0.35f ? (v < 0.46f ? 3 : 1) : 0,
        ItemShape.Scrap => (u, v) => (Math.Abs(u - 0.4f) < 0.22f && Math.Abs(v - 0.62f) < 0.08f) || (Math.Abs(u - 0.58f) < 0.08f && Math.Abs(v - 0.45f) < 0.22f) ? 1
            : Dist(u, v, 0.35f, 0.38f) < 0.08f ? 2 : 0,
        ItemShape.Log => (u, v) => Ell(u, v, 0.72f, 0.5f, 0.11f, 0.17f) < 1 ? (Ell(u, v, 0.72f, 0.5f, 0.05f, 0.08f) < 1 ? 4 : 2)
            : u is > 0.14f and < 0.72f && Math.Abs(v - 0.5f) < 0.17f ? ((int)(v * 40) % 4 == 0 ? 4 : 1) : 0,
        ItemShape.Plank => (u, v) => u is > 0.08f and < 0.92f && Math.Abs(v - 0.5f) < 0.11f ? ((int)(v * 60) % 5 == 0 ? 2 : 1) : 0,
        ItemShape.Nails => (u, v) =>
        {
            foreach (var x in new[] { 0.32f, 0.5f, 0.68f })
            {
                if (v is > 0.2f and < 0.27f && Math.Abs(u - x) < 0.06f) return 3;
                if (v is >= 0.27f and < 0.82f && Math.Abs(u - x) < 0.02f + (0.82f - v) * 0.02f) return 1;
            }
            return 0;
        },
        ItemShape.Stone => (u, v) => Math.Abs(u - 0.5f) < 0.3f && v is > 0.3f and < 0.75f ? (v < 0.4f ? 3 : u > 0.65f ? 4 : 1) : 0,
        ItemShape.Pelt => (u, v) =>
        {
            var body = Ell(u, v, 0.5f, 0.52f, 0.25f, 0.3f) < 1;
            var legs = new[] { (0.27f, 0.3f), (0.73f, 0.3f), (0.27f, 0.75f), (0.73f, 0.75f) }.Any(p => Ell(u, v, p.Item1, p.Item2, 0.09f, 0.06f) < 1);
            var head = Ell(u, v, 0.5f, 0.17f, 0.09f, 0.08f) < 1;
            if (!body && !legs && !head) return 0;
            return body && Math.Abs(Mathf.Sin(v * 30)) > 0.85f ? 2 : 1;
        },
        ItemShape.Fang => (u, v) => v is > 0.15f and < 0.85f && Math.Abs(u - 0.5f - (v - 0.5f) * (v - 0.5f) * 0.6f) < 0.12f * (0.85f - v) / 0.7f ? (u < 0.5f ? 3 : 1) : 0,
        ItemShape.Horn => (u, v) => Dist(u, v, 0.25f, 0.75f) is var d && d > 0.38f - (0.75f - v) * 0.1f && d < 0.5f && u > 0.25f && v < 0.8f && v > 0.18f ? (d < 0.43f ? 3 : 1) : 0,
        ItemShape.Feather => (u, v) =>
        {
            var (a, b) = (u - 0.5f + (v - 0.5f) * 0.5f, v - 0.5f);
            if (Math.Abs(a) < 0.012f && Math.Abs(b) < 0.38f) return 2;
            return Ell(a, b, 0, 0, 0.11f, 0.33f) < 1 ? 1 : 0;
        },
        ItemShape.Scale => (u, v) => Ell(u, v, 0.5f, 0.45f, 0.28f, 0.33f) < 1 && v < 0.72f ? (Ell(u, v, 0.45f, 0.38f, 0.1f, 0.14f) < 1 ? 3 : 1) : 0,
        ItemShape.Bone => (u, v) => Dist(u, v, 0.25f, 0.27f) < 0.07f || Dist(u, v, 0.32f, 0.2f) < 0.07f || Dist(u, v, 0.68f, 0.8f) < 0.07f || Dist(u, v, 0.75f, 0.73f) < 0.07f
            || Math.Abs((u - 0.28f) - (v - 0.24f)) < 0.06f && u is > 0.28f and < 0.72f ? 1 : 0,
        ItemShape.Strand => (u, v) => u is > 0.15f and < 0.85f && Math.Abs(v - 0.5f - 0.15f * Mathf.Sin(u * 12)) < 0.035f * (1.1f - u) ? 1 : 0,
        ItemShape.Herb => (u, v) =>
        {
            if (Math.Abs(u - 0.5f - (0.85f - v) * 0.1f) < 0.02f && v is > 0.3f and < 0.88f) return 2;
            foreach (var (x, y) in new[] { (0.36f, 0.55f), (0.64f, 0.5f), (0.38f, 0.38f), (0.62f, 0.33f) })
                if (Ell(u, v, x, y, 0.1f, 0.05f) < 1) return 2;
            return Dist(u, v, 0.5f, 0.22f) < 0.12f ? 1 : 0;
        },
        ItemShape.Mushroom => (u, v) => v < 0.5f && Ell(u, v, 0.5f, 0.5f, 0.32f, 0.3f) < 1 ? 1 : Math.Abs(u - 0.5f) < 0.08f && v is >= 0.5f and < 0.82f ? 2 : 0,
        ItemShape.Seed => (u, v) => Dist(u, v, 0.5f, 0.6f) < 0.25f ? (Dist(u, v, 0.5f, 0.6f) < 0.08f ? 2 : 1) : v is > 0.25f and < 0.38f && Math.Abs(u - 0.5f) < 0.07f + (0.38f - v) * 0.6f ? 1 : 0,
        ItemShape.Potion => (u, v) => Dist(u, v, 0.5f, 0.62f) < 0.24f ? (v > 0.52f ? 1 : 3)
            : Math.Abs(u - 0.5f) < 0.07f && v is > 0.22f and <= 0.42f ? 3 : Math.Abs(u - 0.5f) < 0.06f && v is > 0.13f and <= 0.22f ? 4 : 0,
        ItemShape.Drink => (u, v) => Math.Abs(u - 0.45f) < 0.2f && v is > 0.25f and < 0.8f ? (v < 0.33f ? 3 : 4)
            : Dist(u, v, 0.67f, 0.52f) is > 0.07f and < 0.13f && u > 0.65f ? 4 : 0,
        ItemShape.Bread => (u, v) => Ell(u, v, 0.5f, 0.55f, 0.36f, 0.22f) < 1 ? (Math.Abs((u - v * 0.5f) * 9 % 1) < 0.12f && v < 0.6f ? 4 : 1) : 0,
        ItemShape.Bowl => (u, v) => Ell(u, v, 0.5f, 0.48f, 0.34f, 0.1f) < 1 ? 2 : v > 0.48f && Ell(u, v, 0.5f, 0.48f, 0.36f, 0.3f) < 1 ? 1 : 0,
        ItemShape.Pie => (u, v) => Ell(u, v, 0.5f, 0.55f, 0.38f, 0.2f) < 1 ? (Ell(u, v, 0.5f, 0.53f, 0.3f, 0.14f) < 1 ? 2 : 1) : v > 0.55f && v < 0.68f && Math.Abs(u - 0.5f) < 0.38f ? 4 : 0,
        ItemShape.Fish => (u, v) => Ell(u, v, 0.45f, 0.5f, 0.3f, 0.15f) < 1 ? (Dist(u, v, 0.27f, 0.47f) < 0.025f ? 4 : v < 0.47f ? 3 : 1)
            : u is > 0.7f and < 0.9f && Math.Abs(v - 0.5f) < (u - 0.7f) * 1.1f ? 1 : 0,
        ItemShape.Meat => (u, v) => Dist(u, v, 0.42f, 0.42f) < 0.22f ? 1 : Math.Abs((u - 0.55f) - (v - 0.55f)) < 0.05f && u is > 0.55f and < 0.78f || Dist(u, v, 0.8f, 0.8f) < 0.06f ? 2 : 0,
        ItemShape.Fruit => (u, v) => Dist(u, v, 0.5f, 0.58f) < 0.27f ? (Dist(u, v, 0.42f, 0.5f) < 0.07f ? 3 : 1)
            : Math.Abs(u - 0.52f) < 0.02f && v is > 0.2f and < 0.33f ? 4 : Ell(u, v, 0.62f, 0.27f, 0.08f, 0.04f) < 1 ? 2 : 0,
        ItemShape.Berries => (u, v) => new[] { (0.4f, 0.45f), (0.58f, 0.43f), (0.5f, 0.6f), (0.33f, 0.62f), (0.67f, 0.61f), (0.5f, 0.3f) }.Any(p => Dist(u, v, p.Item1, p.Item2) < 0.1f) ? 1 : 0,
        ItemShape.Coin => (u, v) => Dist(u, v, 0.5f, 0.5f) < 0.3f ? (Dist(u, v, 0.5f, 0.5f) is > 0.2f and < 0.24f ? 4 : 1) : 0,
        ItemShape.Dust => (u, v) => v > 0.45f && Ell(u, v, 0.5f, 0.78f, 0.36f, 0.33f) < 1 && v < 0.8f ? 1 : 0,
        ItemShape.Cloth => (u, v) => Math.Abs(u - 0.5f) < 0.34f && v is > 0.3f and < 0.72f ? ((int)((v - 0.3f) * 24) % 3 == 0 ? 4 : 1) : 0,
        ItemShape.Tool => (u, v) => Math.Abs((u - 0.3f) - (0.8f - v)) < 0.05f && u is > 0.25f and < 0.65f ? 2 : Math.Abs((u - 0.65f) + (v - 0.35f)) < 0.25f && Math.Abs((u - 0.65f) - (0.35f - v)) < 0.08f ? 1 : 0,
        _ => (u, v) => Dist(u, v, 0.5f, 0.6f) is > 0.13f and < 0.22f ? 1 : Dist(u, v, 0.5f, 0.32f) < 0.08f ? 2 : 0,
    };

    // ---- the models photographed ---------------------------------------------------------------

    static StandardMaterial3D Mat(Color c, float metal = 0, float rough = 0.8f, bool glow = false) => new()
    {
        AlbedoColor = c, Metallic = metal, Roughness = rough,
        EmissionEnabled = glow, Emission = c, EmissionEnergyMultiplier = glow ? 0.8f : 0,
    };

    static MeshInstance3D Piece(Node3D to, Mesh mesh, Material m, Vector3 at, Vector3? turn = null, Vector3? scale = null)
    {
        var piece = new MeshInstance3D { Mesh = mesh, MaterialOverride = m, Position = at, Rotation = turn ?? Vector3.Zero, Scale = scale ?? Vector3.One };
        to.AddChild(piece);
        return piece;
    }

    static SphereMesh Ball(float r, float h = 0) => new() { Radius = r, Height = h > 0 ? h : r * 2, RadialSegments = 16, Rings = 8 };
    static CylinderMesh Rod(float top, float bottom, float h, int sides = 16) => new() { TopRadius = top, BottomRadius = bottom, Height = h, RadialSegments = sides };

    /// <summary>A model of it in plain shapes, facing the studio's camera (which looks along -Z).</summary>
    public static Node3D Model(ItemLook look)
    {
        var root = new Node3D();
        var c = new Color(look.Colour);
        var a = look.Accent is { } ac ? new Color(ac) : c.Lightened(0.35f);
        var main = Mat(c, rough: 0.75f, glow: look.Glows);
        var second = Mat(a, rough: 0.8f);
        var metal = Mat(c, 0.85f, 0.32f, look.Glows);
        var rng = new Tristinwold.Deviant.Rng((ulong)look.Colour.Sum(ch => ch) * 31 + (ulong)look.Shape);
        float R() => (float)rng.NextDouble();
        switch (look.Shape)
        {
            case ItemShape.Ore: // a lump of rock with the metal showing through
                for (var i = 0; i < 3; i++) Piece(root, new BoxMesh { Size = new Vector3(0.5f, 0.42f, 0.45f) * (0.8f + 0.3f * R()) }, second, new Vector3(R() * 0.3f - 0.15f, R() * 0.2f, R() * 0.2f), new Vector3(R() * 3, R() * 3, R() * 3));
                for (var i = 0; i < 5; i++) Piece(root, new SphereMesh { Radius = 0.09f + 0.06f * R(), Height = 0.2f, RadialSegments = 5, Rings = 3 }, Mat(c, look.Colour is "#1e1e22" ? 0.1f : 0.7f, 0.35f, look.Glows), new Vector3(R() * 0.5f - 0.25f, R() * 0.4f - 0.05f, 0.22f), new Vector3(R() * 3, R() * 3, 0));
                break;
            case ItemShape.Gem:
                Piece(root, new SphereMesh { Radius = 0.3f, Height = 0.5f, RadialSegments = 6, Rings = 3 }, Mat(c, 0.3f, 0.08f, look.Glows), Vector3.Zero, new Vector3(0.3f, 0.4f, 0));
                break;
            case ItemShape.Crystal:
                foreach (var (x, h, tilt) in new[] { (-0.15f, 0.7f, 0.25f), (0.05f, 1f, -0.05f), (0.2f, 0.55f, -0.35f) })
                    Piece(root, Rod(0, 0.12f, h, 6), Mat(c, 0.2f, 0.1f, look.Glows), new Vector3(x, h / 2, 0), new Vector3(0, 0, tilt));
                break;
            case ItemShape.Ingot: // a bevelled bar
            {
                var bar = new Node3D { Scale = new Vector3(1.9f, 1, 1) };
                root.AddChild(bar);
                Piece(bar, Rod(0.28f, 0.4f, 0.24f, 4), metal, Vector3.Zero, new Vector3(0, Mathf.Pi / 4, 0));
                break;
            }
            case ItemShape.Scrap:
                for (var i = 0; i < 4; i++) Piece(root, new BoxMesh { Size = new Vector3(0.6f * (0.5f + R()), 0.06f, 0.14f) }, Mat(i % 2 == 0 ? c : a, 0.6f, 0.6f), new Vector3(R() * 0.3f - 0.15f, R() * 0.3f - 0.15f, 0.05f * i), new Vector3(R(), R(), R() * 3));
                break;
            case ItemShape.Log: // bark round, the cut ends showing their rings
                Piece(root, Rod(0.24f, 0.26f, 1.2f, 12), Mat(c, 0, 1, false), Vector3.Zero, new Vector3(0, 0, Mathf.Pi / 2));
                foreach (var s in new[] { -1f, 1f })
                {
                    Piece(root, Rod(0.22f, 0.22f, 0.02f), Mat(a, 0, 0.9f, look.Glows), new Vector3(s * 0.6f, 0, 0), new Vector3(0, 0, Mathf.Pi / 2));
                    Piece(root, Rod(0.12f, 0.12f, 0.025f), Mat(a.Darkened(0.25f)), new Vector3(s * 0.605f, 0, 0), new Vector3(0, 0, Mathf.Pi / 2));
                    Piece(root, Rod(0.04f, 0.04f, 0.03f), Mat(a.Darkened(0.45f)), new Vector3(s * 0.61f, 0, 0), new Vector3(0, 0, Mathf.Pi / 2));
                }
                break;
            case ItemShape.Plank:
                Piece(root, new BoxMesh { Size = new Vector3(1.4f, 0.32f, 0.07f) }, main, Vector3.Zero);
                for (var i = 0; i < 3; i++) Piece(root, new BoxMesh { Size = new Vector3(1.2f, 0.012f, 0.01f) }, second, new Vector3(0, -0.1f + i * 0.1f, 0.04f));
                break;
            case ItemShape.Nails:
                for (var i = 0; i < 4; i++)
                {
                    var nail = new Node3D { Position = new Vector3(-0.27f + i * 0.18f, 0, 0), Rotation = new Vector3(0, 0, (R() - 0.5f) * 0.4f) };
                    root.AddChild(nail);
                    Piece(nail, Rod(0.025f, 0.008f, 0.7f, 8), metal, Vector3.Zero);
                    Piece(nail, Rod(0.07f, 0.07f, 0.03f, 12), metal, new Vector3(0, 0.36f, 0));
                }
                break;
            case ItemShape.Stone:
                Piece(root, new BoxMesh { Size = new Vector3(0.7f, 0.45f, 0.45f) }, Mat(c, 0, 0.95f), Vector3.Zero);
                break;
            case ItemShape.Pelt: // a hide laid out flat, legs and all, towards the camera
            {
                var hide = new Node3D { Scale = new Vector3(1, 1, 0.12f) };
                root.AddChild(hide);
                Piece(hide, Ball(0.42f), Mat(c, 0, 1), Vector3.Zero, scale: new Vector3(0.85f, 1.1f, 1));
                foreach (var (x, y) in new[] { (-0.38f, 0.32f), (0.38f, 0.32f), (-0.36f, -0.38f), (0.36f, -0.38f) })
                    Piece(hide, Ball(0.13f), Mat(c, 0, 1), new Vector3(x, y, 0), scale: new Vector3(1.6f, 0.8f, 1));
                Piece(hide, Ball(0.14f), Mat(c, 0, 1), new Vector3(0, 0.55f, 0));
                if (look.Accent is not null)
                    for (var i = 0; i < 4; i++) Piece(root, new BoxMesh { Size = new Vector3(0.5f, 0.05f, 0.02f) }, second, new Vector3(0, -0.3f + i * 0.18f, 0.05f), new Vector3(0, 0, (i % 2 - 0.5f) * 0.3f));
                break;
            }
            case ItemShape.Fang:
                Piece(root, Rod(0, 0.09f, 0.65f, 10), Mat(c, 0, 0.5f), Vector3.Zero, new Vector3(0, 0, 0.5f));
                break;
            case ItemShape.Horn:
                Piece(root, Rod(0.09f, 0.14f, 0.45f, 10), main, new Vector3(-0.15f, -0.15f, 0), new Vector3(0, 0, 0.9f));
                Piece(root, Rod(0.01f, 0.09f, 0.45f, 10), main, new Vector3(0.12f, 0.15f, 0), new Vector3(0, 0, 0.3f));
                break;
            case ItemShape.Feather:
                Piece(root, Ball(0.3f), main, Vector3.Zero, new Vector3(0, 0, -0.5f), new Vector3(0.3f, 1.2f, 0.06f));
                Piece(root, Rod(0.012f, 0.012f, 0.9f, 6), Mat(c.Lightened(0.4f)), new Vector3(0, 0, 0.02f), new Vector3(0, 0, -0.5f));
                break;
            case ItemShape.Scale:
                Piece(root, Ball(0.32f), Mat(c, 0.5f, 0.3f, look.Glows), Vector3.Zero, scale: new Vector3(0.9f, 1, 0.18f));
                break;
            case ItemShape.Bone:
                Piece(root, Rod(0.05f, 0.05f, 0.8f, 10), main, Vector3.Zero, new Vector3(0, 0, Mathf.Pi / 4));
                foreach (var s in new[] { -1f, 1f })
                    foreach (var o in new[] { -1f, 1f })
                        Piece(root, Ball(0.08f), main, new Vector3(s * 0.28f + o * 0.06f, s * 0.28f - o * 0.06f, 0));
                break;
            case ItemShape.Strand:
                for (var i = 0; i < 6; i++) Piece(root, Rod(0.025f - i * 0.003f, 0.028f - i * 0.003f, 0.22f, 8), main, new Vector3(-0.5f + i * 0.2f, Mathf.Sin(i * 1.3f) * 0.12f, 0), new Vector3(0, 0, Mathf.Pi / 2 + Mathf.Cos(i * 1.3f) * 0.6f));
                break;
            case ItemShape.Herb: // a sprig: the stem, its leaves, and the flower at the top
                Piece(root, Rod(0.02f, 0.025f, 0.9f, 6), second, Vector3.Zero, new Vector3(0, 0, 0.1f));
                for (var i = 0; i < 4; i++) Piece(root, Ball(0.12f), second, new Vector3((i % 2 - 0.5f) * 0.22f, -0.25f + i * 0.14f, 0), new Vector3(0, 0, (i % 2 - 0.5f) * 1.6f), new Vector3(1.6f, 0.55f, 0.3f));
                for (var i = 0; i < 4; i++) Piece(root, Ball(0.08f), Mat(c, 0, 0.7f, look.Glows), new Vector3(-0.04f + Mathf.Cos(i * 1.6f) * 0.07f, 0.45f + Mathf.Sin(i * 1.6f) * 0.06f, 0.03f));
                break;
            case ItemShape.Mushroom:
                Piece(root, new SphereMesh { Radius = 0.32f, Height = 0.32f, IsHemisphere = true, RadialSegments = 16, Rings = 6 }, Mat(c, 0, 0.6f, look.Glows), new Vector3(0, 0.15f, 0), new Vector3(0.35f, 0, 0));
                Piece(root, Rod(0.08f, 0.1f, 0.4f, 10), second, new Vector3(0, -0.05f, 0));
                break;
            case ItemShape.Seed:
                Piece(root, Ball(0.25f), Mat(c), Vector3.Zero, scale: new Vector3(1, 0.9f, 1));
                Piece(root, Rod(0.12f, 0.06f, 0.16f, 10), Mat(c), new Vector3(0, 0.27f, 0));
                Piece(root, new TorusMesh { InnerRadius = 0.06f, OuterRadius = 0.09f }, second, new Vector3(0, 0.22f, 0));
                Piece(root, Ball(0.06f), second, new Vector3(0, 0, 0.24f));
                break;
            case ItemShape.Potion: // a round bottle of it, a neck of glass and a cork
                Piece(root, Ball(0.27f), Mat(c, 0.1f, 0.15f, true), Vector3.Zero);
                Piece(root, Rod(0.07f, 0.08f, 0.26f, 10), Mat(new Color("#c8dce0"), 0.2f, 0.1f), new Vector3(0, 0.36f, 0));
                Piece(root, Rod(0.065f, 0.06f, 0.1f, 10), Mat(new Color("#8a6038")), new Vector3(0, 0.53f, 0));
                break;
            case ItemShape.Drink: // a tankard with it brimming
                Piece(root, Rod(0.2f, 0.22f, 0.45f, 14), Mat(new Color("#7a5232"), 0, 0.85f), Vector3.Zero, new Vector3(0.35f, 0, 0));
                Piece(root, Rod(0.18f, 0.18f, 0.02f, 14), Mat(c, 0, 0.2f), new Vector3(0, 0.22f, 0.08f), new Vector3(0.35f, 0, 0));
                Piece(root, new TorusMesh { InnerRadius = 0.08f, OuterRadius = 0.13f }, Mat(new Color("#5a3a22")), new Vector3(0.24f, 0, 0), new Vector3(Mathf.Pi / 2, 0, 0));
                break;
            case ItemShape.Bread:
                Piece(root, new CapsuleMesh { Radius = 0.2f, Height = 0.75f }, Mat(c, 0, 0.9f), Vector3.Zero, new Vector3(0, 0, Mathf.Pi / 2), new Vector3(1, 1, 0.9f));
                for (var i = 0; i < 3; i++) Piece(root, new BoxMesh { Size = new Vector3(0.03f, 0.14f, 0.02f) }, Mat(c.Lightened(0.3f)), new Vector3(-0.15f + i * 0.15f, 0.12f, 0.14f), new Vector3(0.6f, 0, 0.5f));
                break;
            case ItemShape.Bowl: // a wooden bowl, tipped towards you to show what's in it
            {
                var bowl = new Node3D { Rotation = new Vector3(0.6f, 0, 0) };
                root.AddChild(bowl);
                Piece(bowl, new SphereMesh { Radius = 0.38f, Height = 0.38f, IsHemisphere = true, RadialSegments = 18, Rings = 6 }, Mat(c), Vector3.Zero, new Vector3(Mathf.Pi, 0, 0));
                Piece(bowl, Rod(0.35f, 0.35f, 0.02f, 18), second, new Vector3(0, -0.04f, 0));
                break;
            }
            case ItemShape.Pie:
            {
                var pie = new Node3D { Rotation = new Vector3(0.7f, 0, 0) };
                root.AddChild(pie);
                Piece(pie, Rod(0.38f, 0.32f, 0.14f, 20), Mat(c, 0, 0.9f), Vector3.Zero);
                Piece(pie, Rod(0.3f, 0.3f, 0.02f, 20), second, new Vector3(0, 0.07f, 0));
                for (var i = 0; i < 3; i++) Piece(pie, new BoxMesh { Size = new Vector3(0.62f, 0.02f, 0.05f) }, Mat(c.Lightened(0.15f)), new Vector3(0, 0.085f, -0.15f + i * 0.15f));
                break;
            }
            case ItemShape.Fish:
                Piece(root, Ball(0.2f), Mat(c, 0.35f, 0.4f, look.Glows), Vector3.Zero, scale: new Vector3(2.4f, 1, 0.55f));
                Piece(root, Rod(0, 0.2f, 0.25f, 3), Mat(c.Darkened(0.15f), 0.3f, 0.5f), new Vector3(0.55f, 0, 0), new Vector3(0, 0, Mathf.Pi / 2), new Vector3(1, 1, 0.3f));
                Piece(root, Ball(0.03f), Mat(Colors.Black), new Vector3(-0.32f, 0.04f, 0.1f));
                break;
            case ItemShape.Meat: // a joint on the bone
                Piece(root, Ball(0.27f), Mat(c, 0, 0.7f), new Vector3(-0.1f, 0.1f, 0), scale: new Vector3(1.2f, 1, 0.8f));
                Piece(root, Rod(0.05f, 0.05f, 0.4f, 8), Mat(new Color("#ece4d0")), new Vector3(0.22f, -0.2f, 0), new Vector3(0, 0, 0.8f));
                Piece(root, Ball(0.07f), Mat(new Color("#ece4d0")), new Vector3(0.36f, -0.34f, 0));
                break;
            case ItemShape.Fruit:
                Piece(root, Ball(0.28f), Mat(c, 0, 0.45f, look.Glows), Vector3.Zero, scale: new Vector3(1, 0.92f, 1));
                Piece(root, Rod(0.015f, 0.02f, 0.14f, 6), Mat(new Color("#5a3a22")), new Vector3(0, 0.3f, 0));
                Piece(root, Ball(0.07f), Mat(new Color("#4a8a2a")), new Vector3(0.09f, 0.32f, 0), scale: new Vector3(1.6f, 0.5f, 0.6f));
                break;
            case ItemShape.Berries:
                foreach (var (x, y) in new[] { (-0.12f, 0f), (0.1f, 0.02f), (0f, -0.15f), (-0.2f, -0.17f), (0.2f, -0.16f), (0f, 0.17f), (-0.05f, 0f) })
                    Piece(root, Ball(0.1f), Mat(c, 0, 0.35f), new Vector3(x, y, x == -0.05f ? 0.08f : 0));
                break;
            case ItemShape.Coin: // a few old coins, the top one face on
                for (var i = 0; i < 3; i++) Piece(root, Rod(0.24f, 0.24f, 0.05f, 20), metal, new Vector3(0.05f * i, -0.25f + 0.06f * i, -0.1f), new Vector3(0.2f, 0, 0));
                Piece(root, Rod(0.24f, 0.24f, 0.05f, 20), metal, new Vector3(0.1f, 0.12f, 0.05f), new Vector3(Mathf.Pi / 2 - 0.3f, 0, 0));
                break;
            case ItemShape.Dust: // a little heap of it on a scrap of cloth
                Piece(root, Rod(0.42f, 0.42f, 0.02f, 18), Mat(new Color("#8a7a62")), new Vector3(0, -0.02f, 0), new Vector3(0.5f, 0, 0));
                Piece(root, new SphereMesh { Radius = 0.32f, Height = 0.28f, IsHemisphere = true, RadialSegments = 16, Rings = 6 }, Mat(c, 0, 1, look.Glows), Vector3.Zero, new Vector3(0.5f, 0, 0));
                break;
            case ItemShape.Cloth: // a bolt of it, rolled
                Piece(root, Rod(0.2f, 0.2f, 0.9f, 16), Mat(c, 0, 1), Vector3.Zero, new Vector3(0, 0, Mathf.Pi / 2));
                Piece(root, new BoxMesh { Size = new Vector3(0.6f, 0.02f, 0.4f) }, Mat(c.Darkened(0.08f), 0, 1), new Vector3(0.1f, -0.22f, 0.15f), new Vector3(0.5f, 0, 0));
                break;
            case ItemShape.Tool:
                Piece(root, Rod(0.03f, 0.035f, 0.9f, 8), Mat(c), Vector3.Zero, new Vector3(0, 0, -0.6f));
                Piece(root, new BoxMesh { Size = new Vector3(0.42f, 0.13f, 0.13f) }, Mat(a, 0.8f, 0.35f), new Vector3(0.25f, 0.37f, 0), new Vector3(0, 0, -0.6f));
                break;
            default:
                Piece(root, new TorusMesh { InnerRadius = 0.15f, OuterRadius = 0.25f }, Mat(c, 0.5f, 0.4f), Vector3.Zero, new Vector3(Mathf.Pi / 2, 0, 0));
                Piece(root, Ball(0.08f), Mat(a, 0.3f, 0.2f, true), new Vector3(0, 0.27f, 0.02f));
                break;
        }
        return root;
    }
}
