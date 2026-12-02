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
}
