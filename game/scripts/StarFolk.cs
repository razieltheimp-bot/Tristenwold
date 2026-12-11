using Godot;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The peoples of the worlds out in the dark, drawn (see <see cref="StarPeoples"/>). Nobody out there is of
/// Tristinwold's peoples: each world has its own, upright but with a beast's head, hide, claws and tail, in a colour
/// no beast at home wears, taller or shorter than a person, horned or not, spined or not, and some of them alight.
/// Every one of them on a world is of that world's people, and no two stand quite the same height or shade.
/// </summary>
public partial class Main
{
    /// <summary>One of a world's people, stood where they stand: the n-th of them (so each is a little their own), and bigger than the rest if asked (an elder, a guard).</summary>
    public static Node3D StarFolk(Node3D room, StarPeople people, int n, Vector3 at, float yaw, float bigger = 1, Color? plate = null)
    {
        var body = StarBody(people, n, bigger, plate);
        room.AddChild(body);
        (body.GlobalPosition, body.Rotation) = (at, new Vector3(0, yaw, 0));
        return body;
    }

    /// <summary>
    /// The body alone, not yet stood anywhere (a fighter's own). In an empire's plate if given its colour: the Empire's
    /// soldiers out there are of the world's own people too, never Tristinwold's.
    /// </summary>
    public static Body StarBody(StarPeople people, int n, float bigger = 1, Color? plate = null)
    {
        var (height, shade) = StarPeoples.One(people, n);
        var hide = new Color(people.Hide);
        hide = shade >= 0 ? hide.Lightened(shade) : hide.Darkened(-shade);
        var sex = n % 2 == 0 ? Sex.Female : Sex.Male;
        // Dressed, in their own people's colour (each a little darker or lighter), over the bare hide of arms, head and tail.
        var cloth = plate ?? new Color(people.Mark).Darkened(0.3f + n % 3 * 0.1f);
        // Where there are no realistic bodies to build on (a phone), the star-born shape in this people's own hide: still nobody of Tristinwold's.
        Body body = (Body?)Figure.Human($"hybrid:{people.Beast}:{hide.ToHtml(false)}:{cloth.ToHtml(false)}", "human", sex, n % 5 == 4 && plate is null ? LifeStage.Elder : LifeStage.Adult, (ulong)(n + 1) * 977, hide)
            ?? (Body?)Creature.Create("forest_monster.glb", 2.1f, hide) ?? Body.For("starborn");
        var mark = new Color(people.Mark);
        var horn = new StandardMaterial3D { AlbedoColor = hide.Darkened(0.55f), Roughness = 0.5f };
        var tip = new StandardMaterial3D { AlbedoColor = mark, Roughness = 0.35f, EmissionEnabled = people.Glow, Emission = mark, EmissionEnergyMultiplier = 1.6f };
        switch (people.Horns)
        {
            case 1: SinLooks.Horns(body, new Vector3(0.3f, 1, 0), new Vector3(0, 0.2f, 0), 0.13f, 0.02f, horn, tip, 5, apart: 0.05f, up: 0.06f); break; // short, straight
            case 2: SinLooks.Horns(body, new Vector3(0.5f, 0.8f, -0.3f), new Vector3(0.1f, -0.2f, -1), 0.3f, 0.024f, horn, tip, 8, apart: 0.05f, up: 0.06f); break; // long, swept back
            case 3: SinLooks.Horns(body, new Vector3(1, 0.3f, 0.1f), new Vector3(-0.2f, -1.2f, 0.6f), 0.3f, 0.03f, horn, tip, 10, apart: 0.055f, up: 0.05f); break; // curled, like a ram's
        }
        if (people.Spines > 0) SinLooks.BackSpikes(body, people.Spines, 0.1f, 0.02f, horn, tip);
        if (people.Glow) body.AddChild(new OmniLight3D { LightColor = mark, LightEnergy = 0.55f, OmniRange = 3.2f, Position = new Vector3(0, 1.2f, 0) });
        body.Scale = Vector3.One * height * bigger;
        body.SetMeta("people", people.Name);
        return body;
    }

    /// <summary>For the self-test and the picture tours: how many of a world's people stand under a node.</summary>
    public static int StarFolkUnder(Node room, string people) => room.GetChildren().Count(c => c.HasMeta("people") && c.GetMeta("people").AsString() == people);
}
