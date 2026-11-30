using Godot;

namespace Tristinwold.Game;

/// <summary>
/// A miner's lantern hung from the roof on a short chain: an iron frame round warm glass, with a light in it. Every
/// mine lights its ways with these now, not torches on the walls. The lantern is Kaykit's hanging lantern where the
/// model's there, its glass made to glow; if not, one is put together here (a cap, four bars, a base, the glass).
/// </summary>
public static class Lantern
{
    /// <summary>Every hung lantern is in this group, for those who'd count them.</summary>
    public const string Group = "mine_lantern";

    const string Model = "halloween/lantern_hanging.gltf";
    /// <summary>How far the middle of the model's glass hangs below its hook, at full size.</summary>
    const float ToGlass = 0.98f;

    static readonly Dictionary<string, Material> Glowing = [];
    static Material? _iron;

    static Material Iron() => _iron ??= new StandardMaterial3D { AlbedoColor = new Color("#2a2826"), Metallic = 0.8f, Roughness = 0.5f };

    /// <summary>
    /// Hangs a lantern from the roof at <paramref name="roof"/> (the point on the roof straight above it). Its glass
    /// hangs well below the roof but over head height, lower in a high place; the chain runs up into the rock. If
    /// <paramref name="energy"/> is over nothing it carries a light, coloured like its glass. In a great hall it can be
    /// hung on a long chain, its glass <paramref name="low"/> metres off the floor.
    /// </summary>
    public static Node3D Hang(Node3D parent, Vector3 roof, float floorY, string colour, float energy = 0, float reach = 12, float attenuation = 1.2f, float scale = 0.8f, float? low = null)
    {
        var glassY = low is { } l ? floorY + l : Mathf.Max(floorY + 2.7f, roof.Y - 2.6f);
        var hook = Mathf.Min(glassY + ToGlass * scale, roof.Y - 0.2f);
        glassY = hook - ToGlass * scale;
        var root = new Node3D { Name = "Lantern", Position = roof };
        root.SetMeta("lit", energy > 0);
        root.SetMeta("glass", new Vector3(0, glassY - roof.Y, 0));
        root.AddToGroup(Group);
        parent.AddChild(root);
        var chain = roof.Y - hook + 0.6f; // and a little way up into the rock, so no roof's roughness shows its end
        root.AddChild(new MeshInstance3D { Name = "Chain", Mesh = new CylinderMesh { TopRadius = 0.025f, BottomRadius = 0.025f, Height = chain, RadialSegments = 5, Rings = 1 }, MaterialOverride = Iron(), Position = Vector3.Up * (0.6f - chain / 2) });
        var at = new Vector3(0, hook - roof.Y, 0);
        if (Models.Scene(Model)?.Instantiate() is Node3D model)
        {
            model.Name = "Body";
            model.Scale = Vector3.One * scale;
            model.Position = at;
            root.AddChild(model);
            foreach (var m in model.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>())
                for (var s = 0; s < m.Mesh.GetSurfaceCount(); s++)
                    if (m.GetActiveMaterial(s) is BaseMaterial3D own) m.SetSurfaceOverrideMaterial(s, Lit(own, colour));
        }
        else Built(root, at, scale, colour);
        if (energy > 0)
            root.AddChild(new OmniLight3D { Name = "Light", Position = at + Vector3.Down * (ToGlass * scale), LightColor = new Color(colour), LightEnergy = energy, OmniRange = reach, OmniAttenuation = attenuation });
        return root;
    }

    /// <summary>Where a lantern's glass hangs, in the world: where its light is.</summary>
    public static Vector3 GlassOf(Node3D lantern) => lantern.ToGlobal(lantern.GetMeta("glass").AsVector3());

    /// <summary>
    /// The model's own material, made to glow where it's painted bright: its glass and flame burn, its iron barely. A
    /// lantern of a cold colour (the blue of the deep) casts that colour over the whole of it, faintly.
    /// </summary>
    static Material Lit(BaseMaterial3D own, string colour)
    {
        if (Glowing.TryGetValue(colour, out var made)) return made;
        var m = (BaseMaterial3D)own.Duplicate();
        var c = new Color(colour);
        m.EmissionEnabled = true;
        m.EmissionTexture = own.AlbedoTexture;
        m.EmissionOperator = BaseMaterial3D.EmissionOperatorEnum.Add;
        m.Emission = c.R >= c.B ? Colors.Black : c * 0.35f;
        m.EmissionEnergyMultiplier = 1.8f;
        return Glowing[colour] = m;
    }

    /// <summary>A lantern made by hand, if the model's missing: an iron cap and base, four bars, and the glass glowing between them.</summary>
    static void Built(Node3D root, Vector3 hook, float scale, string colour)
    {
        var body = new Node3D { Name = "Body", Position = hook, Scale = Vector3.One * scale };
        root.AddChild(body);
        var glass = new StandardMaterial3D { AlbedoColor = new Color(colour), EmissionEnabled = true, Emission = new Color(colour), EmissionEnergyMultiplier = 2.4f };
        void Box(Vector3 p, Vector3 s, Material m) => body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = s }, MaterialOverride = m, Position = p });
        body.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.38f, Height = 0.28f, RadialSegments = 4 }, MaterialOverride = Iron(), Position = new Vector3(0, -0.66f, 0), Rotation = new Vector3(0, Mathf.Pi / 4, 0) });
        body.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.05f, OuterRadius = 0.09f }, MaterialOverride = Iron(), Position = new Vector3(0, -0.46f, 0), Rotation = new Vector3(Mathf.Pi / 2, 0, 0) });
        Box(new Vector3(0, -ToGlass, 0), new Vector3(0.34f, 0.42f, 0.34f), glass);
        foreach (var (x, z) in new[] { (-1, -1), (-1, 1), (1, -1), (1, 1) })
            Box(new Vector3(x * 0.19f, -ToGlass, z * 0.19f), new Vector3(0.05f, 0.5f, 0.05f), Iron());
        Box(new Vector3(0, -1.25f, 0), new Vector3(0.46f, 0.08f, 0.46f), Iron());
    }
}
