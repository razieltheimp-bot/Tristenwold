using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// The trees (--trees-only): many shapes of each kind, crowns of clumps, painted and fluttering, in groves with
/// clearings, big in the middle and small at the edges, with trunks you can't walk through. The beasts
/// (--beasts-only): they turn before they set off, their feet keep pace with the ground, and at their ease they stop
/// between walks and keep with their herd.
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

    async Task BeastsTest()
    {
        var p = main.PlayerNode;
        // The models that had no footing before: each has its legs and its head known now.
        foreach (var file in new[] { "bear.glb", "bear_black.glb", "bear_white.glb", "dog.glb", "cat.glb", "tiger.glb", "lioness.glb", "goat.glb", "bull.glb", "fox_arctic.glb", "mastiff.glb" })
        {
            var beast = Creature.Create(file, 1);
            Check(beast?.Footing is { } f && f.Witness.Feet.Count == 4 && f.Witness.Head >= 0, $"{file}: four feet that find the ground and a head that turns");
            beast?.Free();
        }

        // Its feet keep pace with the ground: twice as fast over the ground, the walk plays twice as fast.
        var wolfBody = (Creature)Body.For("wolf");
        AddChild(wolfBody);
        await Frames(2);
        var walk = wolfBody.NaturalSpeed("Walk");
        var run = wolfBody.NaturalSpeed("Run");
        Check(walk > 0.3f && run > walk, $"a wolf's walk carries it {walk:0.00} m/s and its run {run:0.00} m/s at their own pace");
        wolfBody.Move(walk * 0.6f, true, false);
        var slow = wolfBody.Playing;
        wolfBody.Move(walk * 1.2f, true, false);
        var quick = wolfBody.Playing;
        Check(slow.Clip == "Walk" && quick.Clip == "Walk" && Math.Abs(quick.Rate / slow.Rate - 2) < 0.1f, $"walking twice as fast, its legs go twice as fast ({slow.Rate:0.00} then {quick.Rate:0.00})");
        wolfBody.Move(run, true, false);
        Check(wolfBody.Playing.Clip == "Run" && Math.Abs(wolfBody.Playing.Rate - 1) < 0.05f, $"at its running pace it runs, at the clip's own speed ({wolfBody.Playing.Rate:0.00})");
        wolfBody.Move((walk + run) / 2 * 0.95f, true, false);
        Check(wolfBody.Playing.Clip == "Run", "and easing off a little it keeps running, rather than flickering back to a walk");
        wolfBody.QueueFree();

        // Told to walk somewhere behind it, it turns first, then sets off (out in the open country west of Tristinwold).
        await Teleport(new Vector3(-150, 0, -120));
        await Frames(30);
        var at = p.GlobalPosition + new Vector3(0, 0, -60); // well out of a wolf's notice
        var wolf = Enemy.Create(Bestiary.Get("wolf"), at with { Y = City.FloorAt(at) + 0.5f }, 1);
        main.AddEnemy(wolf);
        await Frames(10);
        wolf.StrollTo(wolf.GlobalPosition); // there already: it stops and stands a while
        await Frames(30);
        wolf.Rotation = new Vector3(0, Mathf.Pi, 0); // facing south (+Z), toward the hero far off
        var to = wolf.GlobalPosition + new Vector3(0, 0, -12); // due north, behind it and away from the hero
        wolf.StrollTo(to);
        var (fastWhileTurned, took, settled, fastest, leastOff) = (0f, 0.0, false, 0f, 180f);
        var began = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - began < 6000)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.PhysicsFrame);
            var facing = new Vector3(-Mathf.Sin(wolf.Rotation.Y), 0, -Mathf.Cos(wolf.Rotation.Y));
            var way = (to - wolf.GlobalPosition) with { Y = 0 };
            var off = Mathf.RadToDeg(facing.AngleTo(way.Normalized()));
            var speed = new Vector2(wolf.Velocity.X, wolf.Velocity.Z).Length();
            if (off > 75) fastWhileTurned = Math.Max(fastWhileTurned, speed);
            (fastest, leastOff) = (Math.Max(fastest, speed), Math.Min(leastOff, off));
            if (off < 15 && speed > 0.5f) { settled = true; took = (Time.GetTicksMsec() - began) / 1000.0; break; }
        }
        Check(fastWhileTurned < 0.4f, $"facing away, the wolf turns where it stands before walking off (at most {fastWhileTurned:0.00} m/s while turned)");
        Check(settled && took > 0.3, $"and once round, it walks off toward the spot ({took:0.0} s to come round, at {wolf.TurnRate:0.0} rad/s; fastest {fastest:0.00} m/s, nearest its heading {leastOff:0} degrees, {wolf.State})");

        // At its ease, it stops between walks.
        wolf.Roam = 8;
        var (walked, rested, walkedAgain) = (false, 0.0, false);
        var still = 0.0;
        began = Time.GetTicksMsec();
        while (Time.GetTicksMsec() - began < 40000 && !walkedAgain)
        {
            await Seconds(0.1);
            var speed = new Vector2(wolf.Velocity.X, wolf.Velocity.Z).Length();
            if (!walked) walked = speed > 0.3f;
            else if (rested < 1.5) { still = speed < 0.15f && wolf.Resting ? still + 0.1 : 0; rested = Math.Max(rested, still); }
            else if (speed > 0.3f) walkedAgain = true;
        }
        Check(walked && rested >= 1.5 && walkedAgain, $"a wandering wolf walks, stops a while ({rested:0.0} s or more) and walks on ({wolf.State})");
        wolf.QueueFree();

        // A herd drifts together: each picks its spots near where the herd is heading.
        var herd = new List<Enemy>();
        for (var i = 0; i < 3; i++)
        {
            var spot = p.GlobalPosition + new Vector3(-30 + i * 3, 0, 20);
            var deer = Enemy.Create(Bestiary.Get("deer"), spot with { Y = City.FloorAt(spot) + 0.5f }, 1);
            (deer.Roam, deer.Herd) = (30, "selftest-herd");
            main.AddEnemy(deer);
            herd.Add(deer);
        }
        await Frames(20);
        var heading = Enemy.HerdHeading("selftest-herd");
        var spread = herd.Select(d => heading is { } h ? (d.WanderingTo - h).Length() : 99).Max();
        Check(heading is not null && spread < (Math.Min(30 * 0.35f, 6) + 2) * 1.5f, $"a herd's deer each make for somewhere near where the herd is drifting (at most {spread:0.0} m off it)");
        foreach (var d in herd) d.QueueFree();
    }
}
