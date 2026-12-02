using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// The trees (--trees-only): many shapes of each kind, crowns of clumps, painted and fluttering, in groves with
/// clearings, big in the middle and small at the edges, with trunks you can't walk through.
/// </summary>
public partial class SelfTest
{
    async Task TreesTest()
    {
        Check(Foliage.Available, "the leaf and bark scans are there");
        Check(Foliage.Variants >= 6, $"{Foliage.Variants} shapes of each kind of tree");
        foreach (var kind in Enum.GetValues<Foliage.Kind>())
        {
            var sizes = Enumerable.Range(0, Foliage.Variants).Select(v => Foliage.Tree(kind, v, true).GetAabb().Size).ToList();
            var distinct = sizes.Select(z => $"{z.X:0.0}/{z.Y:0.0}").Distinct().Count();
            Check(distinct >= Foliage.Variants - 1, $"{kind}: the shapes differ ({string.Join(", ", sizes.Select(z => $"{z.Y:0.0} m tall, {z.X:0.0} wide"))})");
        }
        var clumps = Enumerable.Range(0, Foliage.Variants).Select(v => Foliage.Clumps(Foliage.Kind.Green, v)).ToList();
        Check(clumps.All(c => c >= 8), $"a broadleaf's crown is clumps on its branches, not one ball ({string.Join(", ", clumps)} clumps)");
        var full = Foliage.Tree(Foliage.Kind.Green, 0, true);
        var lite = Foliage.Tree(Foliage.Kind.Green, 0, true, lite: true);
        static int Cards(Mesh m) => m.GetSurfaceCount() > 1 ? ((Vector3[])m.SurfaceGetArrays(1)[(int)Mesh.ArrayType.Vertex]).Length : 0;
        Check(lite.GetSurfaceCount() > 1 && Cards(lite) < Cards(full) * 0.6f, $"far off, a tree is drawn with half its leaves ({Cards(lite) / 3} of {Cards(full) / 3} leaf triangles)");
        Check(full.SurfaceGetMaterial(1) is ShaderMaterial { Shader: { } leafShader } && leafShader.Code.Contains("flutter") && leafShader.Code.Contains("void light()") && leafShader.Code.Contains("paint_a"),
            "the leaves are painted, lit in soft bands, and flutter in the wind");

        // Into the woods.
        var world = main.World;
        Vector3? wood = null;
        for (var r = 300; r < 3000 && wood is null; r += 64)
            for (var a = 0; a < 24 && wood is null; a++)
            {
                var (x, z) = (r * Math.Cos(a * Math.Tau / 24), r * Math.Sin(a * Math.Tau / 24));
                if (world.BiomeAt(x, z) is Tristinwold.World.Biome.AutumnForest or Tristinwold.World.Biome.PineForest
                    && world.Height(x, z) > Tristinwold.World.WorldGen.WaterLevel + 2 && !world.SettlementsNear(x, z, 150).Any())
                    wood = new Vector3((float)x, 0, (float)z);
            }
        Check(wood is not null, $"a wood to walk in, at {wood}");
        var terrain = main.TerrainNode;
        terrain.LogTrees = true; // the drawn copies can't be read back with no screen, so the woods say where they put each tree
        await Teleport(wood!.Value);
        await Frames(120);
        terrain.LogTrees = false;
        var trees = terrain.TreesPlaced.Select(t => (t.At, Scale: t.Size)).ToList();
        Check(trees.Count > 40, $"{trees.Count} trees in the woods round about");
        var (small, big) = (trees.Min(t => t.Scale), trees.Max(t => t.Scale));
        Check(small < 0.6f && big > 1.3f, $"saplings and great old trees: from {small:0.00} to {big:0.00} of a tree's size");
        var grove = trees.Average(t => terrain.Grove(t.At.X, t.At.Z));
        var rng = new Tristinwold.Deviant.Rng(7);
        var anywhere = Enumerable.Range(0, 400).Average(_ => terrain.Grove(wood.Value.X + rng.NextDouble() * 300 - 150, wood.Value.Z + rng.NextDouble() * 300 - 150));
        Check(grove > anywhere + 0.08, $"the trees stand in groves, with clearings between (the wood's thickness where trees are {grove:0.00}, anywhere {anywhere:0.00})");
        var heart = trees.Where(t => terrain.Grove(t.At.X, t.At.Z) > 0.7).Select(t => t.Scale).DefaultIfEmpty(0).Average();
        var edge = trees.Where(t => terrain.Grove(t.At.X, t.At.Z) < 0.45).Select(t => t.Scale).DefaultIfEmpty(9).Average();
        Check(heart > edge, $"bigger trees in a grove's heart ({heart:0.00}) than at its edges ({edge:0.00})");
        // And their trunks are solid.
        var posts = terrain.FindChildren("Trunks", "StaticBody3D", true, false).OfType<StaticBody3D>().SelectMany(b => b.GetChildren().OfType<CollisionShape3D>()).ToList();
        Check(posts.Count > 20, $"{posts.Count} trunks to bump into");
        var post = posts.OrderBy(c => c.GlobalPosition.DistanceTo(wood.Value)).First();
        await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
        var hit = main.GetWorld3D().DirectSpaceState.IntersectRay(PhysicsRayQueryParameters3D.Create(post.GlobalPosition + new Vector3(4, 0, 0), post.GlobalPosition - new Vector3(4, 0, 0)));
        Check(hit.Count > 0 && hit["collider"].AsGodotObject() is StaticBody3D { Name: var name } && name == "Trunks", "walking at a trunk, you stop at its bark");
    }
}
