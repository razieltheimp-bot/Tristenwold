using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// The looks (--cartoon-only): Ultra and Cinematic keep the cartoon figures and only light, shade and ink them more
/// finely; realistic people are a setting of their own, off unless asked for.
/// </summary>
public partial class SelfTest
{
    async Task CartoonTest()
    {
        var viewport = GetViewport();
        var (wasRealistic, wasEnabled) = (Humans.Realistic, Humans.Enabled);
        Humans.Realistic = false;
        Graphics.Apply(Graphics.Quality.Cinematic, viewport, City.Sky, City.Sun, main.TerrainNode);
        await Frames(2);
        Check(!Humans.Enabled, "at Cinematic, with realistic people off, the people are the cartoon figures");
        var townsfolk = Figure.Create("townsfolk");
        var hero = Figure.Create("Ranger", Avatar.For("Ranger"));
        var wrath = Figure.Create("sin_wrath");
        Check(!townsfolk.IsHuman && !hero.IsHuman, "a townsperson and a hero made in the creator stand as cartoon figures at Cinematic");
        Check(!wrath.IsHuman, "and the Sin of Wrath wears its own cartoon figure");
        Check(viewport.Msaa3D != Viewport.Msaa.Disabled && Styled.Outline, $"Cinematic smooths the edges with multisampling ({viewport.Msaa3D}) and inks the figures");
        AddChild(hero);
        await Frames(2);
        var inked = hero.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
            .Any(m => Enumerable.Range(0, m.GetSurfaceOverrideMaterialCount()).Any(i => m.GetSurfaceOverrideMaterial(i) is ShaderMaterial { NextPass: ShaderMaterial }));
        Check(inked, "the hero's figure has the ink line drawn round it");
        foreach (var f in new Node[] { townsfolk, hero, wrath }) f.QueueFree();

        if (Humans.Available)
        {
            Humans.Realistic = true;
            Graphics.Apply(Graphics.Quality.Cinematic, viewport, City.Sky, City.Sun, main.TerrainNode);
            Check(Humans.Enabled, "with realistic people ticked, the bodies are in use");
            var real = Figure.Create("townsfolk");
            var realHero = Figure.Create("Ranger", Avatar.For("Ranger"));
            var realWrath = Figure.Create("sin_wrath");
            Check(real.IsHuman && realHero.IsHuman && realWrath.IsHuman, "and the townsperson, the hero and the Sin are real bodies");
            foreach (var f in new Node[] { real, realHero, realWrath }) f.QueueFree();
            // A change of look throws away the gear photographs, which show weapons as that look carries them.
            Humans.Realistic = false;
            Humans.Enabled = Humans.Wanted;
            Check(GearIcons.Photographed == 0, "turning realistic people off throws away the gear pictures, to be taken again");
        }
        else Check(true, "no baked bodies on this build: the cartoon figures at every setting");

        // High is the look as it was: no ink, two-sample edges.
        Graphics.Apply(Graphics.Quality.High, viewport, City.Sky, City.Sun, main.TerrainNode);
        Check(!Styled.Outline && !Humans.Enabled, "High: the cartoon figures, uninked");
        Humans.Realistic = wasRealistic;
        Humans.Enabled = wasEnabled;
    }

    /// <summary>
    /// The Seven as cartoon figures (--sinlooks-only): each built on its own look, not one glowing colour; Sloth's moth
    /// wings and Lust's bat wings shaped and beating; and every Sin's light behind and above it, never inside it.
    /// </summary>
    async Task SinLooksTest()
    {
        var wasEnabled = Humans.Enabled;
        Humans.Enabled = false;
        var stand = main.PlayerNode.GlobalPosition + new Vector3(12, 0, 12);
        foreach (var sin in Tristinwold.Gameplay.Sins.All)
            foreach (var unbound in new[] { false, true })
            {
                var e = main.PoseSin(sin.Id, stand, unbound);
                await Frames(3);
                var name = $"{sin.Id}{(unbound ? " unbound" : "")}";
                Check(e.Figure is Figure { IsHuman: false }, $"{name} stands as a cartoon figure");
                var flat = e.Figure.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
                    .Any(m => Enumerable.Range(0, m.GetSurfaceOverrideMaterialCount()).Any(i => m.GetSurfaceOverrideMaterial(i) is BaseMaterial3D { EmissionEnabled: true }));
                Check(!flat, $"{name} isn't dipped in one glowing colour: its body shows its own skin and clothes");
                var box = Models.Bounds(e.Figure);
                foreach (var light in e.FindChildren("*", "OmniLight3D", true, false).OfType<OmniLight3D>())
                    Check(light.Position.Y > box.End.Y && light.Position.Z > 0.5f, $"{name}'s light is above and behind it ({light.Position}), not inside its body ({box})");
                if (sin.Id is "sloth" or "lust")
                {
                    var wings = e.GetNodeOrNull<WingBeat>("SinWings");
                    Check(wings is { Wings.Count: 2 }, $"{name} has a pair of wings");
                    Check(wings!.Wings.All(w => w.Wing.Position.Z > 0), $"{name}'s wings grow from its back (it faces -Z), not its chest");
                    var shapes = e.FindChildren("SinWing", "MeshInstance3D", true, false).OfType<MeshInstance3D>().ToList();
                    Check(shapes.Count >= 2 && shapes.All(m => m.Mesh is ArrayMesh { } a && a.GetFaces().Length >= 3 * 8), $"{name}'s wings are shaped ({shapes.Count} pieces), not flat panels");
                    var was = wings!.OpenForTest;
                    await Frames(20);
                    Check(Mathf.Abs(wings.OpenForTest - was) > 0.01f, $"{name}'s wings beat ({was:0.0} to {wings.OpenForTest:0.0} degrees)");
                    var wingBox = shapes.Select(m => m.GlobalTransform * m.GetAabb()).Aggregate((a, b) => a.Merge(b));
                    Check(wingBox.Size.Y < 3.5f * e.Scale.Y, $"{name}'s wings are a size for its body ({wingBox.Size.Y:0.0} m tall)");
                }
                if (sin.Id == "greed") Check(e.GetNodeOrNull("CoinCrown") is not null, $"{name} wears a crown of coins");
                if (sin.Id == "envy" && !unbound) Check(e.GetNodeOrNull<Node3D>("MirrorFace") is { Position.Z: < 0 }, $"{name}'s mirror is over her face, at the front");
                if (sin.Id == "gluttony") Check(e.GetNodeOrNull<Node3D>("BellyMaw") is { Position.Z: < 0 }, $"{name} has a mouth in his belly");
                e.QueueFree();
            }
        Humans.Enabled = wasEnabled;
    }

    /// <summary>
    /// Long weapons out of the ground on cartoon heroes (--heldground-only): standing in the world, and on the pack's
    /// plinth (a scene of its own), a crossbow, a greataxe, a staff or a spear never reaches below the feet, and the
    /// plinth's hero holds it still rather than turning it over and over.
    /// </summary>
    async Task HeldGroundTest()
    {
        var wasEnabled = Humans.Enabled;
        Humans.Enabled = false;
        static IEnumerable<Vector3> Corners(Node3D n) => n.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Append(n as MeshInstance3D).OfType<MeshInstance3D>().Where(m => m.IsVisibleInTree())
            .SelectMany(m => Enumerable.Range(0, 8).Select(c => m.GlobalTransform * m.GetAabb().GetEndpoint(c)));
        var cases = new[] { ("Ranger", "heavy_crossbow"), ("Ranger", "dragonbone_crossbow"), ("Barbarian", "steel_greataxe"), ("Wizard", "storm_staff"), ("Rogue", ""), ("Ranger", "") };
        var stage = new SubViewport { OwnWorld3D = true, Size = new Vector2I(170, 220), RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
        AddChild(stage);
        var table = new Node3D();
        AvatarPreview.Stage(stage, table);
        var spot = main.PlayerNode.GlobalPosition + new Vector3(6, 0, 6);
        foreach (var (look, item) in cases)
            foreach (var plinth in new[] { false, true })
            {
                var f = Figure.Create(look, Avatar.For(look));
                if (plinth) table.AddChild(f);
                else { AddChild(f); f.GlobalPosition = spot with { Y = City.FloorAt(spot) }; }
                if (item != "") { var pack = new Pack(); pack.Add(item); pack.Equip(item); Wardrobe.Wear(f, pack); }
                await Frames(10);
                var held = f.FindChildren("*", "BoneAttachment3D", true, false).OfType<BoneAttachment3D>()
                    .Where(b => b.BoneName.ToString() is var bn && (bn.Contains("Hand", StringComparison.OrdinalIgnoreCase) || bn.StartsWith("handslot")))
                    .SelectMany(b => b.GetChildren().OfType<Node3D>()).Where(n => n.Visible && Corners(n).Any()).ToList();
                var guard = f.GetChildren().OfType<HeldGuard>().First();
                var (lowest, most, least) = (float.MaxValue, 0f, float.MaxValue);
                for (var i = 0; i < 60; i++)
                {
                    if (plinth) table.RotateY(0.05f);
                    else if (i >= 30) f.Move(3.2f, true, false); // and walking on
                    await Frames(1);
                    var feet = f.GlobalPosition.Y;
                    var floor = plinth ? feet : Math.Max(feet, City.FloorAt(f.GlobalPosition));
                    foreach (var h in held) lowest = Math.Min(lowest, Corners(h).DefaultIfEmpty(Vector3.One * 99).Min(c => c.Y) - floor);
                    if (i >= 20 && i < 30) { most = Math.Max(most, guard.Lifted); least = Math.Min(least, guard.Lifted); }
                }
                var where = plinth ? "on the pack's plinth" : "in the world";
                var what = item == "" ? $"its own {look.ToLowerInvariant()}'s weapon" : item.Replace('_', ' ');
                if (held.Count == 0) { Check(item == "", $"a {look} {where} holds the {what}"); f.QueueFree(); continue; }
                Check(lowest > -0.02f, $"a {look} {where}{(plinth ? "" : ", standing and walking,")} keeps the {what} out of the ground (lowest {lowest:0.00} m from the floor)");
                Check(most - least < 25, $"a {look} {where} holds the {what} steady, not turning it over and over (tipped {least:0}-{most:0} degrees)");
                f.QueueFree();
            }
        stage.QueueFree();
        Humans.Enabled = wasEnabled;
    }
}
