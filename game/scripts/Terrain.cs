using Godot;
using Tristinwold.World;
using Noise = Tristinwold.World.Noise;

namespace Tristinwold.Game;

/// <summary>Colours for the land, shared by the ground and the map so the map looks like the world.</summary>
public static class Palette
{
    public static readonly Color Water = new("#2b4a5a");

    public static Color Ground(Biome biome, double height, double slope = 0)
    {
        if (height < WorldGen.WaterLevel + 0.3) return new Color("#5a5040"); // shore mud
        var c = biome switch
        {
            Biome.AutumnForest => new Color("#7d6e38"),
            Biome.PineForest => new Color("#4f6b3a"),
            Biome.Marsh => new Color("#56603a"),
            Biome.Tundra => new Color("#7d7a5f"),
            Biome.Snowfield => new Color("#c4ccd4"),
            Biome.Jungle => height < 4.4 ? new Color("#d8c88e") : new Color("#3f7a34"), // the Elderwild: pale sand along the shore, deep green behind it
            _ => new Color("#6e6a64"),
        };
        var rock = new Color("#6e6a64");
        if (slope > 0.6 && biome != Biome.Snowfield) c = c.Lerp(rock, Mathf.Clamp((float)(slope - 0.6) * 2, 0, 1));
        if (height > 70 && biome != Biome.Snowfield) c = c.Lerp(rock, Mathf.Clamp((float)(height - 70) / 30, 0, 0.8f));
        return c;
    }

    public static Color Map(WorldGen world, double x, double z)
    {
        var h = world.Height(x, z);
        if (h < WorldGen.WaterLevel) return Water;
        var c = Ground(world.BiomeAt(x, z, h), h);
        return c.Lightened(Mathf.Clamp((float)h / 250, 0, 0.35f)); // higher ground reads lighter
    }
}

/// <summary>
/// The land around the player, streamed in 64 m chunks: levelled ground with collision, trees by
/// biome, and the water level. Chunks appear ahead and are dropped behind, so the world has no edge.
/// </summary>
public partial class Terrain(WorldGen world) : Node3D
{
    public const int ChunkSize = 64;
    const int Steps = 32;
    const float Step = ChunkSize / (float)Steps;

    public int ViewChunks { get; set; } = 7;

    /// <summary>How many chunks around the player get grass (0 for none).</summary>
    public int GrassChunks { get; set; }

    /// <summary>How thick the grass grows (1 is sparse; the better the graphics, the fuller the meadows).</summary>
    public float GrassDensity { get; set; } = 1;

    /// <summary>Wind in the trees and the wave shader on the water (set before the first chunk is built).</summary>
    public bool Fancy { get; set; }

    /// <summary>The sky's photo, for the water to mirror (under global illumination: see <see cref="Graphics.Water"/>).</summary>
    public Texture2D? MirrorSky { get; set; }

    public int Count => _chunks.Count;
    public int GrassCount => _grass.Count;
    readonly Dictionary<(int, int), Node3D> _grass = [];
    Mesh? _tuft;
    Material? _grassSway;
    Mesh? _flower;

    readonly Dictionary<(int, int), Node3D> _chunks = [];
    readonly MeshInstance3D _water = new(), _ocean = new();
    Material _ground = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
    readonly StandardMaterial3D _leaves = new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.9f };

    public override void _Ready()
    {
        var reach = ChunkSize * (2 * ViewChunks + 1); // no further than the land, or it reads as an endless sea
        _water.Mesh = new PlaneMesh { Size = new Vector2(reach, reach), SubdivideWidth = Fancy ? reach / 8 : 0, SubdivideDepth = Fancy ? reach / 8 : 0 };
        _water.MaterialOverride = Fancy ? Graphics.Water(MirrorSky) : Graphics.WaterLow();
        _swells = Fancy;
        _water.GIMode = GeometryInstance3D.GIModeEnum.Disabled; // see-through: global illumination would take it for a bright solid floor
        AddChild(_water);
        // The open sea to the horizon: only when there's sea to be seen, or it'd show through the land that hasn't streamed in.
        _ocean.Mesh = new PlaneMesh { Size = new Vector2(16000, 16000) };
        _ocean.MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.1f, 0.24f, 0.32f), Roughness = 0.18f, Metallic = 0.25f };
        _ocean.Visible = false;
        AddChild(_ocean);
        if (Photographic) _ground = Graphics.Ground();
        // The simple renderer (old devices) draws the wind shader's grass black, so it gets plain grass.
        var sways = Fancy && RenderingServer.GetCurrentRenderingMethod() != "gl_compatibility";
        // Grass grown blade by blade (see Meadow), with wildflowers in the meadows.
        _tuft = Meadow.Tuft();
        _flower = Meadow.Flower();
        _grassSway = Meadow.Material(sways, ChunkSize);
        if (Fancy && !City.PhotoSky) Clouds(); // a photographed sky has its own clouds
    }

    readonly List<Node3D> _clouds = [];
    Vector3 _wind = new(2.5f, 0, 1.2f);

    /// <summary>Clouds drifting overhead, kept in a wide ring around the player.</summary>
    void Clouds()
    {
        var rng = new Tristinwold.Deviant.Rng(world.Seed);
        var white = new StandardMaterial3D { AlbedoColor = new Color(1, 1, 1), DisableFog = true, Roughness = 1, EmissionEnabled = true, Emission = new Color("#c8d8e8"), EmissionEnergyMultiplier = 0.35f };
        for (var i = 0; i < 16; i++)
        {
            if (Models.Scene(i % 3 == 0 ? "medieval/nature/cloud_small.gltf" : "medieval/nature/cloud_big.gltf")?.Instantiate() is not Node3D cloud) continue;
            foreach (var m in cloud.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) { m.MaterialOverride = white; m.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off; }
            cloud.Scale = Vector3.One * (18 + (float)rng.NextDouble() * 22);
            cloud.Position = new Vector3((float)(rng.NextDouble() - 0.5) * 1400, 140 + (float)rng.NextDouble() * 80, (float)(rng.NextDouble() - 0.5) * 1400);
            cloud.RotationDegrees = new Vector3(0, (float)rng.NextDouble() * 360, 0);
            AddChild(cloud);
            _clouds.Add(cloud);
        }
    }

    void DriftClouds(Vector3 player, double delta)
    {
        foreach (var c in _clouds)
        {
            var p = c.Position + _wind * (float)delta;
            // Wrap around the player so the sky is never empty.
            if (p.X - player.X > 700) p.X -= 1400; else if (player.X - p.X > 700) p.X += 1400;
            if (p.Z - player.Z > 700) p.Z -= 1400; else if (player.Z - p.Z > 700) p.Z += 1400;
            c.Position = p;
        }
    }

    public static (int, int) ChunkOf(Vector3 p) => ((int)Mathf.Floor(p.X / ChunkSize), (int)Mathf.Floor(p.Z / ChunkSize));

    public bool HasGround(Vector3 p) => _chunks.ContainsKey(ChunkOf(p));

    /// <summary>The water's surface is a mesh that rolls (above Low), not a flat sheet; and the clock its waves run by.</summary>
    static bool _swells;
    static float _clock;

    /// <summary>
    /// How far the water's surface stands above or below its level at a point just now: the swell the water's own
    /// drawing gives it (see <see cref="Graphics.Water"/>, the same three waves), so what lies on the water can ride it.
    /// Nothing on Low, where the water's flat.
    /// </summary>
    public static float SwellAt(float x, float z)
    {
        if (!_swells) return 0;
        var t = _clock;
        return Mathf.Sin(x * 0.11f + t * 1.1f) * 0.16f + Mathf.Sin(z * 0.083f - t * 0.8f) * 0.12f + Mathf.Sin((x + z) * 0.23f + t * 1.9f) * 0.05f;
    }

    /// <summary>Builds the chunks right around a point at once (after a teleport, or at the start).</summary>
    public void EnsureAround(Vector3 p, int radius = 1)
    {
        var (cx, cz) = ChunkOf(p);
        for (var i = -radius; i <= radius; i++)
            for (var j = -radius; j <= radius; j++)
                if (!_chunks.ContainsKey((cx + i, cz + j))) _chunks[(cx + i, cz + j)] = Build(cx + i, cz + j);
    }

    /// <summary>Each frame: build up to <paramref name="budget"/> missing chunks, nearest first, and drop far ones.</summary>
    public void Update(Vector3 player, int budget)
    {
        DriftClouds(player, GetProcessDeltaTime());
        _clock = (_clock + (float)GetProcessDeltaTime()) % 3600;
        if (_swells) (_water.MaterialOverride as ShaderMaterial)?.SetShaderParameter("clock", _clock);
        var (pcx, pcz) = ChunkOf(player);
        _water.Position = new Vector3(Mathf.Round(player.X / ChunkSize) * ChunkSize, (float)WorldGen.WaterLevel, Mathf.Round(player.Z / ChunkSize) * ChunkSize);
        _ocean.Position = _water.Position + Vector3.Down * 0.12f;
        _ocean.Visible = Northwood.Sea(player.X, player.Z) > 0.5f;

        for (var ring = 0; ring <= ViewChunks && budget > 0; ring++)
            for (var i = -ring; i <= ring && budget > 0; i++)
                for (var j = -ring; j <= ring && budget > 0; j++)
                {
                    if (Math.Max(Math.Abs(i), Math.Abs(j)) != ring || i * i + j * j > ViewChunks * ViewChunks + 1) continue;
                    var key = (pcx + i, pcz + j);
                    if (_chunks.ContainsKey(key)) continue;
                    _chunks[key] = Build(key.Item1, key.Item2);
                    budget--;
                }

        foreach (var key in _chunks.Keys.Where(k => Math.Max(Math.Abs(k.Item1 - pcx), Math.Abs(k.Item2 - pcz)) > ViewChunks + 2).ToList())
        {
            _chunks[key].QueueFree();
            _chunks.Remove(key);
        }

        // Grass only close by, where it can be seen.
        var grassBudget = 1;
        for (var i = -GrassChunks; i <= GrassChunks && grassBudget > 0; i++)
            for (var j = -GrassChunks; j <= GrassChunks && grassBudget > 0; j++)
            {
                var key = (pcx + i, pcz + j);
                if (_grass.ContainsKey(key) || !_chunks.ContainsKey(key)) continue;
                _grass[key] = Grass(key.Item1, key.Item2);
                grassBudget--;
            }
        foreach (var key in _grass.Keys.Where(k => Math.Max(Math.Abs(k.Item1 - pcx), Math.Abs(k.Item2 - pcz)) > GrassChunks + 1).ToList())
        {
            _grass[key].QueueFree();
            _grass.Remove(key);
        }
    }

    /// <summary>The grass and flowers wild colours by the ground they grow on (the blades darken towards the root themselves).</summary>
    static Color GrassTint(Biome b) => b switch
    {
        Biome.AutumnForest => new Color("#9fae52"), Biome.Marsh => new Color("#6c9a44"), Biome.Tundra => new Color("#a8ac7c"),
        Biome.Crags => new Color("#8a9a5e"), Biome.Jungle => new Color("#5fb040"), _ => new Color("#7cae4e"),
    };

    /// <summary>The wildflowers' colours: each patch of them is mostly one.</summary>
    static readonly Color[] Blooms = [new("#f4f1e6"), new("#f2d23c"), new("#9c6cd2"), new("#6a8ce2"), new("#ea92b4"), new("#f08a3a")];

    Node3D Grass(int cx, int cz)
    {
        var node = new Node3D { Position = new Vector3(cx * ChunkSize, 0, cz * ChunkSize) };
        AddChild(node);
        if (_grassSway is ShaderMaterial m) m.SetShaderParameter("fade_at", (GrassChunks + 0.6f) * ChunkSize); // it thins away before the last of it
        var rng = Noise.Dice(world.Seed, 9, cx, cz);
        var (x0, z0) = (cx * ChunkSize, cz * ChunkSize);
        var biome = world.BiomeAt(x0 + ChunkSize / 2, z0 + ChunkSize / 2);
        var count = biome switch { Biome.Marsh => 900, Biome.AutumnForest => 800, Biome.PineForest => 900, Biome.Tundra => 420, Biome.Crags => 200, Biome.Jungle => 1000, _ => 0 };
        count = (int)(count * 1.0f * GrassDensity); // each tuft is a clump of blades: enough of them to make a meadow, not a few tussocks
        var clear = world.SettlementsNear(x0 + ChunkSize / 2, z0 + ChunkSize / 2, ChunkSize).ToList();
        var lairs = LairsNear(x0, z0);
        var tufts = new List<(Transform3D, Color)>();
        var flowers = new List<(Transform3D T, Color Stem, Color Bloom)>();
        for (var i = 0; i < count; i++)
        {
            var (lx, lz) = (rng.NextDouble() * ChunkSize, rng.NextDouble() * ChunkSize);
            var (wx, wz) = (x0 + lx, z0 + lz);
            // Grass grows in drifts and patches, not evenly: thin where the patch noise is low, tall and thick where it's high.
            var patch = Noise.Value(world.Seed + 77, wx / 9, wz / 9);
            if (patch < -0.35 && rng.NextDouble() < 0.6) continue;
            if (wx * wx + wz * wz < 112 * 112 || clear.Any(s => s.DistanceTo(wx, wz) < s.Radius * 0.8) || lairs.Any(r => r.DistanceTo(wx, wz) < 22)) continue;
            if (world.Highways.OnRoad(wx, wz) || wx < 400 && wz < 60 && Northwood.OnPath(wx, wz)) continue; // trodden bare
            var y = world.Height(wx, wz);
            if (y < WorldGen.WaterLevel + 0.4) continue;
            var steep = Math.Max(Math.Abs(world.Height(wx + 0.8, wz) - y), Math.Abs(world.Height(wx, wz + 0.8) - y)) / 0.8;
            if (steep > 0.9) continue; // bare rock on the steeps
            var here = world.BiomeAt(wx, wz, y);
            var tint = GrassTint(here);
            // Whole stretches greener or more golden, and each tuft a little its own.
            var gold = Math.Clamp(Noise.Value(world.Seed + 91, wx / 40, wz / 40) * 0.5 + rng.NextDouble() * 0.25, 0, 0.6);
            tint = tint.Lerp(new Color(tint.R * 1.18f, tint.G * 1.06f, tint.B * 0.7f), (float)gold);
            var shade = (float)rng.NextDouble() * 0.1f - 0.05f;
            var tall = (float)Math.Clamp((patch - 0.05) * 2.2, 0, 1);
            var scale = 0.55f + (float)rng.NextDouble() * 0.35f + tall * 0.6f; // a short sward, tall in the drifts
            var basis = Basis.Identity.Scaled(new Vector3(scale, scale * (0.9f + (float)rng.NextDouble() * 0.25f), scale)).Rotated(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau);
            tufts.Add((new Transform3D(basis, new Vector3((float)lx, (float)y - 0.04f, (float)lz)), new Color(tint.R + shade, tint.G + shade, tint.B + shade)));
            // Wildflowers in the meadow patches, a colour to a patch.
            if (_flower is null || here is Biome.Crags || patch < 0.1 || rng.NextDouble() > (here == Biome.Tundra ? 0.03 : 0.09)) continue;
            var pick = (int)Math.Floor((Noise.Value(world.Seed + 55, wx / 15, wz / 15) + 1) * 3) % Blooms.Length;
            var bloom = here == Biome.Tundra ? Blooms[0] : Blooms[Math.Clamp(pick, 0, Blooms.Length - 1)];
            var off = new Vector3((float)(rng.NextDouble() - 0.5) * 0.6f, 0, (float)(rng.NextDouble() - 0.5) * 0.6f);
            var size = 0.8f + (float)rng.NextDouble() * 0.5f;
            var fb = Basis.Identity.Scaled(Vector3.One * size).Rotated(Vector3.Up, (float)rng.NextDouble() * Mathf.Tau);
            flowers.Add((new Transform3D(fb, new Vector3((float)lx + off.X, (float)world.Height(wx + off.X, wz + off.Z) - 0.03f, (float)lz + off.Z)), tint, bloom));
        }
        Multi(node, _tuft!, tufts, _grassSway ?? _leaves);
        if (flowers.Count > 0 && _flower is not null)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = _flower, InstanceCount = flowers.Count };
            for (var i = 0; i < flowers.Count; i++)
            {
                mm.SetInstanceTransform(i, flowers[i].T);
                mm.SetInstanceColor(i, flowers[i].Stem);
                mm.SetInstanceCustomData(i, new Color(0, flowers[i].Bloom.R, flowers[i].Bloom.G, flowers[i].Bloom.B)); // no snow; the petals' colour
            }
            node.AddChild(new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = _grassSway ?? _leaves, Name = "Flowers" });
        }
        return node;
    }

    /// <summary>How many wildflowers stand in the grass about (for the self-test).</summary>
    public int FlowerCount => _grass.Values.Sum(g => g.GetNodeOrNull<MultiMeshInstance3D>("Flowers")?.Multimesh.InstanceCount ?? 0);

    Node3D Build(int cx, int cz)
    {
        const int n = Steps + 1;
        var (x0, z0) = (cx * ChunkSize, cz * ChunkSize);
        var h = world.HeightField(x0, z0, n, Step);

        var places = world.SettlementsNear(x0 + ChunkSize / 2, z0 + ChunkSize / 2, ChunkSize).ToList();
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        if (Photographic) st.SetCustomFormat(0, SurfaceTool.CustomFormat.RgbaFloat);
        for (var r = 0; r < n; r++)
            for (var c = 0; c < n; c++)
            {
                var y = h[r * n + c];
                var dx = h[r * n + Math.Min(c + 1, n - 1)] - h[r * n + Math.Max(c - 1, 0)];
                var dz = h[Math.Min(r + 1, n - 1) * n + c] - h[Math.Max(r - 1, 0) * n + c];
                var slope = Math.Sqrt(dx * dx + dz * dz) / (2 * Step);
                var (wx, wz) = (x0 + c * Step, z0 + r * Step);
                var biome = world.BiomeAt(wx, wz, y);
                if (Photographic)
                {
                    var (lo, hi) = Layers(biome, wx, wz, y, slope, places);
                    st.SetColor(lo);
                    st.SetCustom(0, hi);
                }
                else
                {
                    var colour = Palette.Ground(biome, y, slope);
                    var jitter = (float)(Noise.Unit(Noise.Hash(world.Seed, (long)wx, (long)wz)) - 0.5) * 0.06f;
                    st.SetColor(new Color(colour.R + jitter, colour.G + jitter, colour.B + jitter));
                }
                st.AddVertex(new Vector3(c * Step, y, r * Step));
            }
        for (var r = 0; r < Steps; r++)
            for (var c = 0; c < Steps; c++)
            {
                var (a, b, d, e) = (r * n + c, r * n + c + 1, (r + 1) * n + c, (r + 1) * n + c + 1);
                st.AddIndex(a); st.AddIndex(b); st.AddIndex(d);
                st.AddIndex(b); st.AddIndex(e); st.AddIndex(d);
            }
        st.GenerateNormals();
        var mesh = st.Commit();

        var body = new StaticBody3D { Position = new Vector3(x0, 0, z0), Name = $"Chunk{cx}_{cz}" };
        body.SetMeta("ground", true); // props settle onto it, never away from it
        body.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = _ground });
        body.AddChild(new CollisionShape3D { Shape = mesh.CreateTrimeshShape() });
        Trees(body, cx, cz, h);
        AddChild(body);
        return body;
    }

    /// <summary>The photo-textured ground (Medium quality and up), when its textures are there.</summary>
    bool Photographic => Fancy && Graphics.GroundAlbedo is not null;

    // The ground shader's layers.
    const int AutumnFloor = 0, GrassLayer = 1, Mud = 2, TundraGrass = 3, Snow = 4, Rock = 5, Shore = 6, Dirt = 7;

    /// <summary>
    /// How much of each ground layer a point has, packed into two colours for the shader: the
    /// biome's own ground with a second one in patches, rock on steep or high ground, trodden dirt
    /// in settlements, and shingle along the water.
    /// </summary>
    (Color Lo, Color Hi) Layers(Biome biome, double x, double z, double y, double slope, List<Settlement> places)
    {
        Span<float> w = stackalloc float[8];
        var (main, second, share) = biome switch
        {
            Biome.AutumnForest => (AutumnFloor, GrassLayer, 0.4),
            Biome.PineForest => (GrassLayer, AutumnFloor, 0.3),
            Biome.Marsh => (Mud, GrassLayer, 0.35),
            Biome.Tundra => (TundraGrass, GrassLayer, 0.25),
            Biome.Snowfield => (Snow, TundraGrass, 0.15),
            Biome.Jungle => (GrassLayer, Mud, 0.2),
            _ => (TundraGrass, Rock, 0.5),
        };
        var patch = Noise.SmoothStep(0.45, 0.7, Noise.Value(world.Seed + 31, x / 28, z / 28)) * share * 1.6;
        w[main] = (float)(1 - patch);
        w[second] += (float)patch;

        var rock = Math.Clamp((slope - 0.5) * 2.2, 0, 1);
        if (y > 70 && biome != Biome.Snowfield) rock = Math.Max(rock, Math.Clamp((y - 70) / 30, 0, 0.8));
        if (biome == Biome.Snowfield) rock *= 0.7;
        Blend(w, Rock, rock);

        var dirt = 0.0;
        foreach (var s in places)
            dirt = Math.Max(dirt, 1 - Noise.SmoothStep(s.Radius * 0.55, s.Radius * 0.95, s.DistanceTo(x, z)));
        if ((x < 400 && z < 60 && Northwood.OnPath(x, z)) || world.Highways.OnRoad(x, z)) dirt = 1.15;
        Blend(w, Dirt, dirt * 0.85);
        Blend(w, Shore, 1 - Noise.SmoothStep(WorldGen.WaterLevel + 0.1, WorldGen.WaterLevel + 1.1, y));
        return (new Color(w[0], w[1], w[2], w[3]), new Color(w[4], w[5], w[6], w[7]));
    }

    static void Blend(Span<float> w, int layer, double amount)
    {
        if (amount <= 0) return;
        for (var i = 0; i < w.Length; i++) w[i] *= (float)(1 - amount);
        w[layer] += (float)amount;
    }

    /// <summary>
    /// A kind of tree or rock: its model (or a tree built in code), how big to draw it, and how its
    /// height is measured for the wind. Poly Haven models ("ph:") keep their own photo materials.
    /// </summary>
    /// <param name="Part">Which of a scan set's meshes (a set lays its plants or rocks out side by side).</param>
    /// <param name="Outcrop">A face of rock, scanned from the front only: set into a slope, facing downhill.</param>
    /// <param name="StandIn">Too heavy to draw far off: drawn within <see cref="ScanReach"/>, this one beyond it.</param>
    /// <param name="Lite">One of Foliage's trees with half its leaves, drawn far off in the full one's place.</param>
    sealed record Plant(string Path, float MinScale, float MaxScale, float HeightScale, bool Sways = true, Foliage.Kind? Tree = null, int Variant = 0,
        int Part = 0, bool Outcrop = false, Plant? StandIn = null, bool Lite = false);

    static readonly Plant PineA = new("medieval/nature/tree_single_A.gltf", 5.5f, 8.5f, 6.5f);
    static readonly Plant PineB = new("medieval/nature/tree_single_B.gltf", 5.5f, 8.5f, 6.5f);
    static readonly Plant OrangeL = new("halloween/tree_pine_orange_large.gltf", 0.8f, 1.25f, 1);
    static readonly Plant YellowL = new("halloween/tree_pine_yellow_large.gltf", 0.8f, 1.25f, 1);
    static readonly Plant DeadL = new("halloween/tree_dead_large.gltf", 0.9f, 1.4f, 1);
    static readonly Plant DeadM = new("halloween/tree_dead_medium.gltf", 1f, 1.5f, 1);
    static readonly Plant[] KayKitRocks = [.. "ABCDE".Select(c => new Plant($"medieval/nature/rock_single_{c}.gltf", 6, 16, 1, Sways: false))];

    /// <summary>Each shape of one of Foliage's trees, drawn in full near at hand and with half its leaves beyond <see cref="ScanReach"/>.</summary>
    static Plant[] Grown(Foliage.Kind kind, float min, float max) =>
        [.. Enumerable.Range(0, Foliage.Variants).Select(v => new Plant($"tree:{kind}:{v}", min, max, Foliage.HeightScale, Tree: kind, Variant: v,
            StandIn: new Plant($"tree:{kind}:{v}:lite", min, max, Foliage.HeightScale, Tree: kind, Variant: v, Lite: true)))];

    static readonly Plant[] Firs = Grown(Foliage.Kind.Fir, 0.75f, 1.25f);
    static readonly Plant[] Autumns = Grown(Foliage.Kind.Autumn, 0.8f, 1.2f);
    static readonly Plant[] Greens = Grown(Foliage.Kind.Green, 0.8f, 1.2f);
    static readonly Plant[] Bares = Grown(Foliage.Kind.Bare, 0.8f, 1.3f);
    // The Elderwild: palms, and broad-leaved trees grown to twice and three times what they are anywhere else.
    static readonly Plant[] Palms = Grown(Foliage.Kind.Palm, 0.8f, 1.35f);
    static readonly Plant[] ElderTrees = [.. Grown(Foliage.Kind.Green, 1.9f, 2.8f).Select(p => p with { Path = p.Path + ":giant", StandIn = p.StandIn! with { Path = p.StandIn.Path + ":giant" } })];
    static (Plant Plant, double Weight)[] Tropics => [.. Each(Palms, 4), .. Each(ElderTrees, 3), .. Each(Greens, 1.5)];

    static readonly Plant Boulder = new("ph:boulder.glb", 1, 3.5f, 1, Sways: false);
    static readonly Plant FlatBoulder = new("ph:boulder_flat.glb", 1, 2.6f, 1, Sways: false);
    static readonly Plant SmallBoulder = new("ph:boulder_small.glb", 1.2f, 3.5f, 1, Sways: false);
    static readonly Plant Stone = new("ph:rock.glb", 4, 9, 1, Sways: false);
    static readonly Plant Log = new("ph:dead_trunk.glb", 0.9f, 1.5f, 1, Sways: false);
    static readonly Plant Stump = new("ph:stump.glb", 0.9f, 1.4f, 1, Sways: false);

    // Photo-scanned trees, rock faces, cliffs and undergrowth from Poly Haven, for the higher settings on a PC: real
    // bark, real needles, real lichen on real stone. Godot draws simpler stand-ins of each further off (Cinematic
    // keeps them at full detail); without the files, the woods are as they were.
    static Plant[] Set(string path, int parts, float min, float max, bool outcrop = false) =>
        [.. Enumerable.Range(0, parts).Select(i => new Plant(path, min, max, 1, Sways: false, Part: i, Outcrop: outcrop))];

    static readonly Plant[] ScanFirs = Set("ph:fir_sapling.glb", 3, 1.4f, 2.2f); // young firs (5 to 8 m), grown
    static readonly Plant[] Saplings = Set("ph:fir_sapling.glb", 3, 0.5f, 1.0f);
    static readonly Plant ScanPine = new("ph:small_tree.glb", 1.1f, 1.7f, 1, Sways: false, StandIn: Grown(Foliage.Kind.Green, 0.6f, 0.9f)[0]); // a broadleaf
    static readonly Plant RockFace = new("ph:rock_face.glb", 0.9f, 1.6f, 1, Sways: false, Outcrop: true);
    static readonly Plant RockFaceB = new("ph:rock_face_b.glb", 1f, 1.8f, 1, Sways: false, Outcrop: true);
    static readonly Plant Cliff = new("ph:cliff.glb", 0.8f, 1.4f, 1, Sways: false, Outcrop: true);
    static readonly Plant[] MossRocks = Set("ph:moss_rocks.glb", 6, 0.8f, 1.6f);
    static readonly Plant[] Shrubs = [.. Set("ph:shrub.glb", 1, 0.8f, 1.4f), .. Set("ph:shrub_b.glb", 4, 0.8f, 1.4f), .. Set("ph:shrub_c.glb", 4, 2f, 3.5f)];
    static readonly Plant[] Nettles = Set("ph:nettle.glb", 2, 4f, 7f); // the scans are of young ones, a hand high

    /// <summary>How far off the heaviest scans are drawn before their stand-ins take over (see <see cref="Graphics"/>).</summary>
    public float ScanReach { get; set; } = 160;

    /// <summary>Whether the photo-scanned trees and rocks are drawn (High and up, on a PC: see <see cref="Graphics"/>).</summary>
    public bool Scans { get; set; }

    /// <summary>Photo-real trees and rocks, when their textures are there; otherwise the KayKit ones.</summary>
    static bool Real => Foliage.Available;

    readonly Dictionary<Plant, (Mesh Mesh, Material? Material)> _plants = [];

    (Mesh Mesh, Material? Material)? Look(Plant p)
    {
        if (_plants.TryGetValue(p, out var known)) return known;
        if (p.Tree is { } kind) return _plants[p] = (Foliage.Tree(kind, p.Variant, Fancy, p.Lite), null);
        if (Models.MeshOf(p.Path, p.Part) is not { } mesh) return null;
        if (p.Path.StartsWith("ph:")) return _plants[p] = (mesh, null);
        var texture = (mesh.SurfaceGetMaterial(0) as BaseMaterial3D)?.AlbedoTexture;
        Material? material = Fancy && p.Sways ? Graphics.Swaying(1, texture, p.HeightScale) : Fancy ? Graphics.Swaying(0, texture, p.HeightScale) : null;
        return _plants[p] = (mesh, material);
    }

    static (Plant Plant, double Weight)[] Each(Plant[] plants, double weight) => [.. plants.Select(p => (p, weight / plants.Length))];

    (Plant Plant, double Weight)[] Woods(Biome b) => Scans && Real
        ? b switch
        {
            Biome.AutumnForest => [.. Each(Autumns, 5), .. Each(Greens, 1), (ScanPine, 1.5), .. Each(ScanFirs, 0.5), .. Each(Saplings, 0.4), .. Each(Bares, 0.3)],
            Biome.PineForest => [.. Each(ScanFirs, 5), .. Each(Firs, 3), .. Each(Saplings, 1), (ScanPine, 0.3), .. Each(Bares, 0.3)],
            Biome.Marsh => [.. Each(Bares, 3), .. Each(Greens, 1.5), (ScanPine, 1), .. Each(Saplings, 0.4)],
            Biome.Tundra => [.. Each(ScanFirs, 3), .. Each(Firs, 2), .. Each(Saplings, 1), .. Each(Bares, 1.5)],
            Biome.Snowfield => [.. Each(ScanFirs, 2), .. Each(Firs, 2), .. Each(Bares, 1)],
            Biome.Jungle => Tropics,
            _ => [.. Each(ScanFirs, 1.5), (ScanPine, 0.5), .. Each(Firs, 1), .. Each(Bares, 1)],
        }
        : Plain(b);

    static (Plant Plant, double Weight)[] Plain(Biome b) => !Real
        ? b switch
        {
            Biome.AutumnForest => [(OrangeL, 3), (YellowL, 2), (PineB, 2)],
            Biome.PineForest => [(PineA, 5), (PineB, 4), (DeadM, 0.4)],
            Biome.Marsh => [(DeadM, 3), (DeadL, 1), (PineB, 2)],
            Biome.Jungle => [(PineA, 3), (PineB, 3)],
            _ => [(PineA, 4), (DeadM, 1)],
        }
        : b switch
        {
            Biome.AutumnForest => [.. Each(Autumns, 6), .. Each(Greens, 1.5), .. Each(Firs, 1.5), .. Each(Bares, 0.3)],
            Biome.PineForest => [.. Each(Firs, 9), .. Each(Greens, 0.6), .. Each(Bares, 0.4)],
            Biome.Marsh => [.. Each(Bares, 3), .. Each(Greens, 2), .. Each(Firs, 1)],
            Biome.Tundra => [.. Each(Firs, 5), .. Each(Bares, 2)],
            Biome.Snowfield => [.. Each(Firs, 4), .. Each(Bares, 1)],
            Biome.Jungle => Tropics,
            _ => [.. Each(Firs, 3), .. Each(Bares, 1)],
        };

    /// <summary>What lies on the ground between the trees: boulders, and fallen logs and stumps in woods.</summary>
    (Plant Plant, double Weight)[] Stones(Biome b) => Scans && Real
        ? b switch
        {
            Biome.AutumnForest or Biome.PineForest => [(Boulder, 1.5), .. Each(MossRocks, 1.5), (Log, 2), (Stump, 1.5), .. Each(Shrubs, 3), .. Each(Nettles, 1)],
            Biome.Jungle => [.. Each(MossRocks, 1.5), (Log, 2), .. Each(Shrubs, 6), .. Each(Nettles, 1)],
            Biome.Marsh => [.. Each(MossRocks, 2), (Log, 2), (Stump, 1), .. Each(Shrubs, 2), .. Each(Nettles, 2)],
            Biome.Crags => [(RockFace, 3), (RockFaceB, 3), (Cliff, 2), (Boulder, 2), (FlatBoulder, 1), (SmallBoulder, 1), .. Each(MossRocks, 1.5)],
            _ => [(Boulder, 2), (FlatBoulder, 1), (SmallBoulder, 2), (RockFace, 1.5), .. Each(MossRocks, 1), .. Each(Shrubs, 1)],
        }
        : PlainStones(b);

    static (Plant Plant, double Weight)[] PlainStones(Biome b) => !Real
        ? [.. KayKitRocks.Select(r => (r, 1.0))]
        : b is Biome.AutumnForest or Biome.PineForest or Biome.Marsh
            ? [(Boulder, 2), (SmallBoulder, 2), (Stone, 1), (Log, 2), (Stump, 2)]
            : [(Boulder, 3), (FlatBoulder, 2), (SmallBoulder, 3), (Stone, 2)];

    void Trees(Node3D chunk, int cx, int cz, float[] h)
    {
        var rng = Noise.Dice(world.Seed, 7, cx, cz);
        var (x0, z0) = (cx * ChunkSize, cz * ChunkSize);
        var mid = world.BiomeAt(x0 + ChunkSize / 2, z0 + ChunkSize / 2);
        var count = mid switch
        {
            Biome.AutumnForest => 18, Biome.PineForest => 24, Biome.Marsh => 7, Biome.Tundra => 5, Biome.Snowfield => 5, Biome.Jungle => 22, _ => 3,
        };
        var wood = Northwood.Inside(x0 + ChunkSize / 2, z0 + ChunkSize / 2);
        if (wood) count *= 11; // the Northwood: thick, under and between the giants
        var rocks = Scans && Real ? (mid == Biome.Crags ? 9 : mid is Biome.AutumnForest or Biome.PineForest or Biome.Marsh or Biome.Jungle ? 7 : 3) : mid == Biome.Crags ? 6 : 2;
        var clear = world.SettlementsNear(x0 + ChunkSize / 2, z0 + ChunkSize / 2, ChunkSize).ToList();
        var lairs = LairsNear(x0, z0);
        var groups = new Dictionary<(Plant, Band), List<(Transform3D, Color, float)>>();
        void Add(Plant plant, Band band, Transform3D t, Color c, float snow) =>
            (groups.TryGetValue((plant, band), out var list) ? list : groups[(plant, band)] = []).Add((t, c, snow));
        var trunks = new List<(Vector3 At, float Radius)>();
        // Woods grow in groves with clearings between: half as many places again are tried for trees, and each is kept
        // or not by how thick the wood is there (see Grove).
        var tries = count + count / 2;
        for (var i = 0; i < tries + rocks; i++)
        {
            var (lx, lz) = (rng.NextDouble() * (ChunkSize - 1), rng.NextDouble() * (ChunkSize - 1));
            var (wx, wz) = (x0 + lx, z0 + lz);
            var isTree = i < tries;
            var grow = 1f;
            if (isTree)
            {
                // Big old trees in the middle of a grove, young ones and saplings at its edges, nothing in a clearing
                // but the odd sapling. The Northwood is thick throughout, under the giants.
                var thick = wood ? Math.Max(0.6, Grove(wx, wz)) : Grove(wx, wz);
                var keep = thick < 0.12 ? 0.12 : thick < 0.45 ? 0.5 : 1;
                if (rng.NextDouble() > keep) continue;
                grow = thick < 0.12 ? Roll(rng, 0.3f, 0.5f)
                    : thick < 0.45 ? Roll(rng, 0.42f, 0.8f)
                    : Mathf.Lerp(0.85f, 1.45f, (float)((thick - 0.45) / 0.55)) * Roll(rng, 0.88f, 1.12f);
            }
            if (wx * wx + wz * wz < 140 * 140) continue; // not inside Tristinwold
            if (clear.Any(s => s.DistanceTo(wx, wz) < s.Radius + (s.IsCity ? 30 : 8))) continue;
            if (lairs.Any(r => r.DistanceTo(wx, wz) < 26)) continue; // a lair stands in a clearing
            if (Clearings.Any(c => new Vector2((float)wx - c.At.X, (float)wz - c.At.Z).Length() < c.Radius)) continue;
            if (wx < 400 && wz < 60 && (Northwood.OnPath(wx, wz) || Northwood.Clearing(wx, wz))) continue;
            if (world.Highways.Near(wx, wz) < Highways.Half + 2.5) continue; // the roads are kept clear to their edges
            var (ix, iz) = ((int)Math.Round(lx / Step), (int)Math.Round(lz / Step));
            float At(int x, int z) => h[Math.Clamp(z, 0, Steps) * (Steps + 1) + Math.Clamp(x, 0, Steps)];
            var y = At(ix, iz);
            if (y < WorldGen.WaterLevel + 0.5) continue;
            var biome = world.BiomeAt(wx, wz, y);
            // The Elderwild's beach is bare sand, but for a palm here and there leaning out over it.
            var sand = biome == Biome.Jungle && y < 4.4;
            if (sand && (!isTree || rng.NextDouble() > 0.12)) continue;
            var plant = sand && Real ? rng.Pick(Palms) : rng.PickWeighted(isTree ? Woods(biome) : Stones(biome));
            // At a grove's edge, a bush now and then where there are any, rather than a young tree.
            if (isTree && grow < 0.8f && Scans && Real && biome is not (Biome.Tundra or Biome.Snowfield) && rng.NextDouble() < 0.3) (plant, grow) = (rng.Pick(Shrubs), 1);
            var scale = (plant.MinScale + (float)rng.NextDouble() * (plant.MaxScale - plant.MinScale)) * (plant.Tree is not null || plant == ScanPine || ScanFirs.Contains(plant) ? grow : 1);
            var yaw = (float)rng.NextDouble() * Mathf.Tau;
            var sink = 0.1f;
            if (plant.Outcrop)
            {
                // Its open back goes into the hillside and its face looks downhill, set well into the ground.
                var downhill = new Vector2(At(ix - 1, iz) - At(ix + 1, iz), At(ix, iz - 1) - At(ix, iz + 1)) / (2 * Step);
                if (downhill.Length() < 0.6f) plant = rng.Pick([Boulder, FlatBoulder, SmallBoulder, .. MossRocks]); // too gentle a slope to hold one
                else
                {
                    yaw = Mathf.Atan2(downhill.X, downhill.Y);
                    sink = scale * 0.5f;
                }
            }
            var basis = Basis.Identity.Scaled(Vector3.One * scale).Rotated(Vector3.Up, yaw);
            var snow = biome switch { Biome.Snowfield => 0.95f, Biome.Tundra => 0.5f, Biome.Crags when y > 70 => 0.8f, _ => 0f };
            var shade = 0.9f + (float)rng.NextDouble() * 0.2f;
            var at = new Vector3((float)lx, y - sink, (float)lz);
            Add(plant, plant.StandIn is null ? Band.All : Band.Near, new Transform3D(basis, at), new Color(shade, shade, shade), snow);
            if (LogTrees && (plant.Tree is not null || plant == ScanPine || ScanFirs.Contains(plant))) TreesPlaced.Add((new Vector3(x0, 0, z0) + at, scale / ((plant.MinScale + plant.MaxScale) / 2)));
            // A grown tree's trunk is solid: heroes and beasts go round it, not through it (saplings bend out of the way).
            if (plant.Tree is { } kind && scale >= 0.6f)
                trunks.Add((at, Foliage.TrunkRadius(kind, plant.Variant) * scale * 1.1f));
            if (plant.StandIn is { } far)
            {
                var t = (scale - plant.MinScale) / Math.Max(0.01f, plant.MaxScale - plant.MinScale);
                Add(far, Band.Far, new Transform3D(Basis.Identity.Scaled(Vector3.One * Mathf.Lerp(far.MinScale, far.MaxScale, t)).Rotated(Vector3.Up, yaw), at), new Color(shade, shade, shade), snow);
            }
        }
        Trunks(chunk, trunks);
        Giants(chunk, x0, z0, Add, (x, z) => h[Math.Clamp((int)Math.Round((z - z0) / Step), 0, Steps) * (Steps + 1) + Math.Clamp((int)Math.Round((x - x0) / Step), 0, Steps)]);
        foreach (var ((plant, band), items) in groups)
            if (Look(plant) is { } look)
            {
                var drawn = Multi(chunk, look.Mesh, items, look.Material);
                if (band == Band.Near) (drawn.VisibilityRangeEnd, drawn.VisibilityRangeEndMargin) = (ScanReach, 16);
                if (band == Band.Far) (drawn.VisibilityRangeBegin, drawn.VisibilityRangeBeginMargin) = (ScanReach, 16);
                if (band != Band.All) drawn.VisibilityRangeFadeMode = GeometryInstance3D.VisibilityRangeFadeModeEnum.Self;
            }
    }

    /// <summary>For tests: every tree placed from now on, where (in the world) and how big for its kind (1 the middle of its range).</summary>
    public bool LogTrees { get; set; }
    public List<(Vector3 At, float Size)> TreesPlaced { get; } = [];

    static float Roll(Tristinwold.Deviant.Rng rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

    /// <summary>
    /// How thick the wood is here, 0 (a clearing) to 1 (the heart of a grove): slow noise, so groves are a hundred metres
    /// or so across, with glades and clearings between them.
    /// </summary>
    public double Grove(double x, double z) => Noise.SmoothStep(-0.3, 0.45, Noise.Fbm(world.Seed + 0x6A0E, x / 85, z / 85, 3));

    /// <summary>A short solid post in each grown tree's trunk, one body for the chunk, the posts sharing shapes by size.</summary>
    static void Trunks(Node3D chunk, List<(Vector3 At, float Radius)> trunks)
    {
        if (trunks.Count == 0) return;
        var body = new StaticBody3D { Name = "Trunks" };
        foreach (var (at, radius) in trunks)
        {
            var r = Mathf.Snapped(Mathf.Clamp(radius, 0.15f, 1.2f), 0.05f);
            if (!TrunkShapes.TryGetValue(r, out var shape)) TrunkShapes[r] = shape = new CylinderShape3D { Radius = r, Height = 3.2f };
            body.AddChild(new CollisionShape3D { Shape = shape, Position = at + Vector3.Up * 1.5f });
        }
        chunk.AddChild(body);
    }

    static readonly Dictionary<float, CylinderShape3D> TrunkShapes = [];

    /// <summary>The Northwood's giants: trees many times the height of any other, trunk beside trunk, walling the maze. You can't walk through them.</summary>
    void Giants(Node3D chunk, float x0, float z0, Action<Plant, Band, Transform3D, Color, float> add, Func<double, double, float> ground)
    {
        var (shape, body) = (new CylinderShape3D { Radius = 1.7f, Height = 14 }, (StaticBody3D?)null);
        var trunks = new List<Transform3D>();
        foreach (var (x, z) in Northwood.GiantsIn(x0, z0, ChunkSize))
        {
            if (Northwood.Clearing(x, z)) continue;
            var dice = Math.Abs(WorldGen.StableHash($"{x:0}/{z:0}"));
            var (high, girth) = (34 + dice % 100 / 100f * 22, 1.05f + dice % 37 / 37f * 0.6f);
            var at = new Vector3((float)x - x0, ground(x, z) - 0.4f, (float)z - z0);
            // A redwood: a great bare trunk, with its crown far overhead where it can't get in anyone's way.
            trunks.Add(new Transform3D(Basis.Identity.Scaled(new Vector3(girth, high, girth)).Rotated(Vector3.Up, dice % 628 / 100f), at + Vector3.Up * high / 2));
            add(Firs[dice % Firs.Length], Band.All, new Transform3D(Basis.Identity.Scaled(Vector3.One * 3.2f).Rotated(Vector3.Up, dice % 628 / 100f), at + Vector3.Up * (high * 0.72f)), new Color(0.74f, 0.7f, 0.66f), 0);
            if (body is null) chunk.AddChild(body = new StaticBody3D());
            body.AddChild(new CollisionShape3D { Shape = shape, Position = at + Vector3.Up * 6 });
        }
        if (trunks.Count == 0) return;
        var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Redwood, InstanceCount = trunks.Count };
        for (var i = 0; i < trunks.Count; i++) many.SetInstanceTransform(i, trunks[i]);
        chunk.AddChild(new MultiMeshInstance3D { Multimesh = many });
    }

    /// <summary>One redwood trunk, a unit tall: broad at the foot, narrowing away up into the canopy.</summary>
    static Mesh Redwood => _redwood ??= new CylinderMesh
    {
        TopRadius = 0.42f, BottomRadius = 1.5f, Height = 1, RadialSegments = 12, Rings = 3,
        Material = RedwoodBark(),
    };
    static Mesh? _redwood;

    static Material RedwoodBark()
    {
        var m = (BuildingMaterials.For(Surface.Timber).Duplicate() as StandardMaterial3D) ?? new StandardMaterial3D();
        m.Uv1Triplanar = true;
        m.Uv1WorldTriplanar = true;
        m.Uv1Scale = Vector3.One * 0.3f;
        m.AlbedoColor = new Color("#a2694a");
        return m;
    }

    /// <summary>Drawn at any distance, only near, or only far (where a stand-in takes over from a heavy scan).</summary>
    enum Band { All, Near, Far }

    /// <summary>Places kept clear of wild trees and rocks: the quarry floor, and the woodlot (its own trees are planted).</summary>
    /// <summary>The lairs near a chunk, the nine near home and the far country's, for the trees and grass to keep clear of.</summary>
    List<Raid> LairsNear(double x0, double z0) =>
        [.. Raids.All.Where(r => r.DistanceTo(x0 + ChunkSize / 2, z0 + ChunkSize / 2) < ChunkSize + 30),
            .. FarLairs.Near(world, x0 + ChunkSize / 2, z0 + ChunkSize / 2, ChunkSize + 30)];

    public static readonly (Vector3 At, float Radius)[] Clearings =
        [(Main.QuarryAt, 24), (Main.MineDoor + new Vector3(0, 0, 5), 9), (Main.WoodlotAt, 18), (Main.AllotmentsAt, 18), (Main.HousePlotAt, 16), (Main.CourseAt + new Vector3(-2, 0, -14), 24), (Main.YardAt, 26)];

    static void Multi(Node3D parent, Mesh mesh, List<(Transform3D T, Color C)> items, Material material)
    {
        if (items.Count > 0) Multi(parent, mesh, items.Select(i => (i.T, i.C, 0f)).ToList(), material);
    }

    static MultiMeshInstance3D Multi(Node3D parent, Mesh mesh, List<(Transform3D T, Color C, float Snow)> items, Material? material)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, UseCustomData = true, Mesh = mesh, InstanceCount = items.Count };
        for (var i = 0; i < items.Count; i++)
        {
            mm.SetInstanceTransform(i, items[i].T);
            mm.SetInstanceColor(i, items[i].C);
            mm.SetInstanceCustomData(i, new Color(items[i].Snow, 0, 0, 0));
        }
        var drawn = new MultiMeshInstance3D { Multimesh = mm, MaterialOverride = material };
        parent.AddChild(drawn);
        return drawn;
    }
}
