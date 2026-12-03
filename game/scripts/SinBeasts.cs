using Godot;

namespace Tristinwold.Game;

/// <summary>
/// The Sins unbound: the second body each one stands up in when the first breaks, a beast many times the size of
/// the first, built on the creature models and grown with what makes each Sin itself (see <see cref="Graft"/>):
/// Wrath a giant of black rock with lava in every crack; Envy a great serpent of broken mirror; Greed a dragon of
/// molten gold, crowned in coins and studded with stolen gems; Sloth a colossus of fog; Gluttony a crocodile-thing
/// that is mostly maw, hung with meat hooks; Lust a violet cat with thorned horns and a thorned spine; and Pride, out
/// of his gold plate, a white lion with a mane of sun-rays. Their wings, light and storms are hung on them as they
/// come out (see Main.DressSin), from the "WingRoot" each one marks at its shoulders.
/// </summary>
public static class SinBeasts
{
    public static Body? For(string look) => look switch
    {
        "sin_wrath_unbound" => Wrath(),
        "sin_envy_unbound" => Envy(),
        "sin_greed_unbound" => Greed(),
        "sin_sloth_unbound" => Sloth(),
        "sin_gluttony_unbound" => Gluttony(),
        "sin_lust_unbound" => Lust(),
        "ronacse_pride" => Pride(),
        _ => null,
    };

    /// <summary>Where a Sin's wings (if it has them) grow from, in its own space: a marker the dressing finds.</summary>
    public const string WingRoot = "WingRoot";

    static void MarkWings(Node3D body, Vector3 at) => body.AddChild(new Node3D { Name = WingRoot, Position = at });

    // ---- Wrath: the giant of cooling rock -------------------------------------------------------

    static Body? Wrath()
    {
        const float t = 5.2f;
        if (Wildfolk.Troll(t, new Color("#3a2c26")) is not { } c || Graft.On(c) is not { } g) return null;
        Overlay(c, Cracks(new Color("#ff5a10"), 2.2f, 0.07f, 3.2f));
        var rock = Lairfolk.Plain("#241a16", 0.95f);
        var lava = Lairfolk.Glowing("#ff6a18", 4f);
        var head = Wildfolk.Highest(g, "Bone.003", "Bone.004", "Bone.002", "Bone.001", "Bone");
        var h = g.Bone(head);
        // Great horns of black rock, curling forward like a ram's, molten at the tips.
        foreach (var side in new[] { -1f, 1f })
            Wildfolk.Curve(g, head, h + new Vector3(side * t * 0.05f, t * 0.06f, 0), new Vector3(side * 0.9f, 0.7f, 0.3f), new Vector3(side * -0.2f, -1.4f, -1.2f),
                t * 0.44f, t * 0.042f, 9, i => i >= 7 ? lava : rock);
        // Slabs of rock jutting off the shoulders and down the back, the lava showing between them.
        var chest = Wildfolk.Highest(g, "Bone.002", "Bone.001", "Bone");
        foreach (var shoulder in new[] { "shoulder.L", "shoulder.R" }.Where(g.Has))
        {
            var at = g.Bone(shoulder);
            var side = Mathf.Sign(at.X);
            for (var k = 0; k < 3; k++)
                g.Spike(shoulder, at + new Vector3(side * t * 0.02f, t * 0.03f, (k - 1) * t * 0.035f), new Vector3(side * 0.5f, 1, (k - 1) * 0.3f + 0.2f), t * (0.16f - k * 0.03f), t * 0.035f, k == 1 ? lava : rock, 5);
        }
        var c0 = g.Bone(chest);
        for (var k = 0; k < 5; k++)
            g.Spike(chest, c0 + new Vector3(0, t * (0.06f - k * 0.05f), t * 0.09f), new Vector3(0, 0.6f, 1), t * (0.14f - k * 0.015f), t * 0.03f, k % 2 == 0 ? rock : lava, 5);
        // Fists of fire: the hands drip with it.
        foreach (var hand in new[] { "hand.L", "hand.R" }.Where(g.Has))
        {
            var fire = g.Hold(hand, g.Bone(hand));
            fire.AddChild(Lairfolk.Motes(new Color(1f, 0.45f, 0.1f, 0.95f), 0.35f, 40, Vector3.One * 0.25f, 2.4f, 0.8f));
            fire.AddChild(Lairfolk.Light("#ff6a18", 1.4f, 5, flicker: 0.3f));
        }
        // Burning eyes.
        foreach (var side in new[] { -1f, 1f })
            g.Add(head, h + new Vector3(side * t * 0.035f, t * 0.02f, -t * 0.08f), new SphereMesh { Radius = t * 0.016f, Height = t * 0.03f }, Lairfolk.Glowing("#ffd040", 6f));
        return c;
    }

    // ---- Envy: the mirror serpent ---------------------------------------------------------------

    static Body Envy() => Serpent.Create(Serpent.Look.Mirror);

    // ---- Greed: the dragon of the hoard ---------------------------------------------------------

    static Body? Greed()
    {
        const float t = 4.6f;
        if (Creature.Create("dragon.glb", t, coat: "dragons/gold.png", metallic: true) is not { } c || Graft.On(c) is not { } g) return null;
        Overlay(c, Cracks(new Color("#ffc030"), 1.6f, 0.05f, 1.4f)); // molten gold running in the seams of it
        var coin = new StandardMaterial3D { AlbedoColor = new Color("#f0c850"), Metallic = 0.95f, Roughness = 0.25f };
        Material[] gems = [Gem("#e0203a"), Gem("#2a60f0"), Gem("#20c060"), Gem("#b040f0")];
        // Up its back and down its tail, a ridge of gold spines, every other one a stolen gem.
        var ridge = new[] { "neck1", "back1", "back2", "tail1", "tail2", "tail3" }.Where(g.Has).ToList();
        for (var i = 0; i < ridge.Count; i++)
        {
            var at = g.Bone(ridge[i]);
            var tall = t * (0.16f - 0.018f * i);
            g.Spike(ridge[i], at + Vector3.Up * t * (0.1f - 0.012f * i), new Vector3(0, 1, 0.45f), tall, t * 0.035f, coin, 6);
            g.Add(ridge[i], at + new Vector3(0, t * (0.1f - 0.012f * i) + tall * 0.25f, -t * 0.03f), new SphereMesh { Radius = t * 0.022f, Height = t * 0.044f, RadialSegments = 10, Rings = 6 }, gems[i % gems.Length]);
        }
        // The crown of coins, on the head between the horns.
        var head = g.Has("jaw_upper") ? "jaw_upper" : "neck3";
        var hd = g.Bone(head);
        var crown = g.Hold(head, hd + Vector3.Up * t * 0.07f);
        crown.Name = "CoinCrown";
        crown.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = t * 0.05f, OuterRadius = t * 0.062f }, MaterialOverride = coin });
        for (var k = 0; k < 10; k++)
        {
            var a = k * Mathf.Tau / 10;
            crown.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = t * 0.02f, BottomRadius = t * 0.02f, Height = t * 0.005f, RadialSegments = 12 }, MaterialOverride = coin,
                Position = new Vector3(Mathf.Cos(a) * t * 0.056f, t * 0.022f, Mathf.Sin(a) * t * 0.056f), RotationDegrees = new Vector3(90, -Mathf.RadToDeg(a) + 90, 0) });
        }
        crown.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = t * 0.018f, Height = t * 0.036f }, MaterialOverride = gems[0], Position = new Vector3(0, t * 0.03f, -t * 0.06f) });
        return c;
    }

    static StandardMaterial3D Gem(string hex) => new()
    {
        AlbedoColor = new Color(hex), Roughness = 0.05f, MetallicSpecular = 1, EmissionEnabled = true, Emission = new Color(hex), EmissionEnergyMultiplier = 1.2f, RimEnabled = true, Rim = 0.6f,
    };

    // ---- Sloth: the fog colossus ----------------------------------------------------------------

    static Body? Sloth()
    {
        const float t = 7.5f;
        if (Creature.Create("forest_monster.glb", t, new Color("#aab4c8")) is not { } c || Graft.On(c) is not { } g) return null;
        // Half fog: you can nearly see through him, and he glows pale at the edges like mist with the moon behind it.
        Lairfolk.Recoat(c, m => { m.Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass; m.AlbedoColor = m.AlbedoColor with { A = 0.72f }; m.Roughness = 1; });
        Overlay(c, Haze(new Color("#c8d4ff"), 2.2f, 1.1f));
        var head = g.Has("Head") ? "Head" : "Neck";
        var h = g.Bone(head);
        // Heavy-lidded eyes, a sleepy blue.
        foreach (var side in new[] { -1f, 1f })
            g.Add(head, h + new Vector3(side * t * 0.045f, t * 0.03f, -t * 0.07f), new SphereMesh { Radius = t * 0.02f, Height = t * 0.016f }, Lairfolk.Glowing("#8ab0ff", 3f));
        var back = g.Has("Spine3") ? "Spine3" : "Spine2";
        MarkWings(c, g.Bone(back) + new Vector3(0, t * 0.02f, t * 0.06f));
        return c;
    }

    // ---- Gluttony: the maw ----------------------------------------------------------------------

    static Body? Gluttony()
    {
        const float t = 2.4f;
        if (Creature.Create("crocodile.glb", t, new Color("#c8c890")) is not { } c || Graft.On(c) is not { } g) return null;
        Overlay(c, Haze(new Color("#9ac040"), 3f, 0.5f));
        var bone = Lairfolk.Plain("#d8ccb0", 0.6f);
        var iron = Lairfolk.Plain("#3a3434", 0.4f, 0.85f);
        // Rows of bone spurs down the back and tail, two abreast.
        var spine = new[] { "Neck", "Spine2", "Spine1", "Tail1", "Tail2", "Tail3" }.Where(g.Has).ToList();
        for (var i = 0; i < spine.Count; i++)
        {
            var at = g.Bone(spine[i]);
            foreach (var side in new[] { -1f, 1f })
                g.Spike(spine[i], at + new Vector3(side * t * 0.12f, t * 0.28f, 0), new Vector3(side * 0.35f, 1, 0.4f), t * (0.42f - i * 0.05f), t * 0.07f, bone, 5);
        }
        // Meat hooks on chains, hung all down its flanks.
        foreach (var b in new[] { "Spine2", "Spine1" }.Where(g.Has))
            foreach (var side in new[] { -1f, 1f })
            {
                var at = g.Bone(b) + new Vector3(side * t * 0.42f, t * 0.12f, 0);
                var hang = g.Hold(b, at);
                for (var k = 0; k < 4; k++)
                    hang.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = t * 0.022f, OuterRadius = t * 0.036f, Rings = 10, RingSegments = 6 }, MaterialOverride = iron,
                        Position = Vector3.Down * t * 0.06f * k, RotationDegrees = new Vector3(90, k * 90, 0) });
                var hook = new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = t * 0.06f, OuterRadius = t * 0.08f, Rings = 14, RingSegments = 6 }, MaterialOverride = iron,
                    Position = Vector3.Down * t * 0.3f, RotationDegrees = new Vector3(0, 0, 90) };
                hang.AddChild(hook);
                hang.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = t * 0.018f, Height = t * 0.09f }, MaterialOverride = iron, Position = new Vector3(0, -t * 0.27f, -t * 0.07f) });
            }
        // Its drool, and a sick green light in its throat.
        if (g.Has("BottomJaw"))
        {
            var jaw = g.Hold("BottomJaw", g.Bone("BottomJaw") + new Vector3(0, 0, -t * 0.5f));
            jaw.AddChild(Lairfolk.Motes(new Color(0.65f, 0.8f, 0.3f, 0.8f), 0.12f, 30, new Vector3(t * 0.15f, 0.05f, t * 0.4f), -3f, 1.2f, add: false));
        }
        return c;
    }

    // ---- Lust: the thorned cat ------------------------------------------------------------------

    static Body? Lust()
    {
        const float t = 4.2f;
        if (Creature.Create("tiger.glb", t, new Color("#9a5ab8")) is not { } c || Graft.On(c) is not { } g) return null;
        Overlay(c, Haze(new Color("#e060ff"), 2.6f, 0.7f));
        var thorn = Lairfolk.Plain("#1a0c1a", 0.35f);
        var bloom = Lairfolk.Glowing("#f070ff", 3f);
        var head = g.Has("head") ? "head" : "neck.2";
        var h = g.Bone(head);
        // Black horns, swept back like her crown was.
        foreach (var side in new[] { -1f, 1f })
            Wildfolk.Curve(g, head, h + new Vector3(side * t * 0.06f, t * 0.07f, 0), new Vector3(side * 0.4f, 1, 0.5f), new Vector3(side * 0.2f, -0.7f, 1.2f),
                t * 0.32f, t * 0.025f, 7, i => i >= 5 ? bloom : thorn);
        // Thorns down the spine and the length of the tail, the tips alight.
        var spine = new[] { "neck.1", "chest", "spine.2", "spine.1", "pelvis", "tail.1", "tail.2", "tail.3", "tail.4", "tail.5", "tail.6", "tail.7" }.Where(g.Has).ToList();
        for (var i = 0; i < spine.Count; i++)
        {
            var at = g.Bone(spine[i]);
            var tail = spine[i].StartsWith("tail");
            g.Spike(spine[i], at + Vector3.Up * t * (tail ? 0.02f : 0.07f), new Vector3(0, 1, 0.5f), t * (tail ? 0.08f : 0.13f), t * 0.02f, i % 3 == 2 ? bloom : thorn, 4);
        }
        // A rose at the end of the tail.
        if (g.Has("tail.7"))
            g.Add("tail.7", g.Bone("tail.7"), new SphereMesh { Radius = t * 0.05f, Height = t * 0.08f }, Lairfolk.Glowing("#d02a6a", 1.5f));
        var shoulders = g.Has("chest") ? "chest" : "spine.2";
        MarkWings(c, g.Bone(shoulders) + Vector3.Up * t * 0.1f);
        return c;
    }

    // ---- Pride: the white lion ------------------------------------------------------------------

    static Body? Pride()
    {
        const float t = 3.3f;
        if (Creature.Create("lioness.glb", t, new Color("#fff4d8")) is not { } c || Graft.On(c) is not { } g) return null;
        Overlay(c, Haze(new Color("#ffe6a8"), 1.8f, 1.5f)); // white-gold, burning at the edges
        var gold = new StandardMaterial3D { AlbedoColor = new Color("#f0c860"), Metallic = 0.9f, Roughness = 0.25f, EmissionEnabled = true, Emission = new Color("#ffb040"), EmissionEnergyMultiplier = 0.5f };
        var ray = Lairfolk.Glowing("#fff0c0", 3.5f);
        var head = g.Has("Horse_Head") ? "Horse_Head" : "Horse_Neck1";
        var h = g.Bone(head);
        // A mane of sun-rays: blades of white fire and gold, all round the head, pointing out and back.
        var n = h + new Vector3(0, t * 0.02f, t * 0.07f);
        var axis = Vector3.Forward;
        var across = Vector3.Up;
        for (var k = 0; k < 16; k++)
        {
            var a = k * Mathf.Tau / 16;
            var outward = (Vector3.Right * Mathf.Cos(a) + across * Mathf.Sin(a)).Normalized();
            g.Spike(head, n + outward * t * 0.06f, outward + axis * -0.35f, t * (k % 2 == 0 ? 0.34f : 0.22f), t * 0.03f, k % 2 == 0 ? ray : gold, 4);
        }
        // A crown of gold horns.
        foreach (var side in new[] { -1f, 0f, 1f })
            g.Spike(head, h + new Vector3(side * t * 0.05f, t * 0.08f, t * 0.02f), new Vector3(side * 0.4f, 1, 0.3f), t * (side == 0 ? 0.16f : 0.12f), t * 0.02f, gold, 5);
        // Eyes like the sun through a keyhole.
        foreach (var side in new[] { -1f, 1f })
            g.Add(head, h + new Vector3(side * t * 0.04f, t * 0.03f, -t * 0.09f), new SphereMesh { Radius = t * 0.014f, Height = t * 0.024f }, Lairfolk.Glowing("#ffffff", 6f));
        var back = g.Has("Horse_Spine1") ? "Horse_Spine1" : "Horse_Spine";
        MarkWings(c, g.Bone(back) + Vector3.Up * t * 0.12f);
        return c;
    }

    /// <summary>
    /// Pride's wings: great blades of white light, a dozen a side, fanned out from the shoulders like a sun's rays and
    /// beating slowly (they're for being seen, not for flying).
    /// </summary>
    public static WingBeat LightWings(Node3D on, Vector3 at, float span)
    {
        var beat = new WingBeat { Name = "SinWings", Sweep = 18, Swing = 10, Pace = 0.5f, Position = at };
        on.AddChild(beat);
        var blade = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.95f, 0.82f, 0.85f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            EmissionEnabled = true, Emission = new Color("#ffd890"), EmissionEnergyMultiplier = 2.2f, Roughness = 0.3f,
        };
        foreach (var side in new[] { -1f, 1f })
        {
            var pivot = new Node3D { Name = side < 0 ? "WingL" : "WingR" };
            beat.AddChild(pivot);
            beat.Wings.Add((pivot, side));
            for (var k = 0; k < 12; k++)
            {
                var f = k / 11f;
                var angle = Mathf.Lerp(82, 8, f); // from raised high to swept out
                var length = span * (0.55f + 0.45f * Mathf.Sin(Mathf.Pi * (0.25f + 0.6f * f)));
                var feather = new Node3D { RotationDegrees = new Vector3(0, 0, side * (90 - angle)) };
                pivot.AddChild(feather);
                feather.AddChild(new MeshInstance3D
                {
                    Name = "SinWing", Mesh = Blade(length, span * 0.09f), MaterialOverride = blade, Position = new Vector3(0, 0, 0.01f * k),
                });
            }
        }
        return beat;
    }

    /// <summary>One long feather of light: a flat blade, broad near the root and drawn to a point.</summary>
    static ArrayMesh Blade(float length, float width)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3[] edge = [new(0, 0, 0), new(width * 0.5f, length * 0.25f, 0), new(width * 0.35f, length * 0.8f, 0), new(0, length, 0), new(-width * 0.35f, length * 0.8f, 0), new(-width * 0.5f, length * 0.25f, 0)];
        var mid = new Vector3(0, length * 0.45f, 0);
        for (var i = 0; i < edge.Length; i++)
        {
            st.SetNormal(Vector3.Back); st.AddVertex(mid);
            st.SetNormal(Vector3.Back); st.AddVertex(edge[i]);
            st.SetNormal(Vector3.Back); st.AddVertex(edge[(i + 1) % edge.Length]);
        }
        return st.Commit();
    }

    // ---- the looks laid over them ---------------------------------------------------------------

    /// <summary>Lays a look over every part of a creature's own body (not what's grown on it afterwards).</summary>
    static void Overlay(Node3D body, Material look)
    {
        foreach (var m in body.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) m.MaterialOverlay = look;
    }

    /// <summary>Cracks running all over a body, glowing: lava in rock, molten gold in gold.</summary>
    static ShaderMaterial Cracks(Color glow, float cells, float width, float energy)
    {
        var m = new ShaderMaterial { Shader = CrackShader };
        m.SetShaderParameter("glow", glow);
        m.SetShaderParameter("cells", cells);
        m.SetShaderParameter("width", width);
        m.SetShaderParameter("energy", energy);
        return m;
    }

    /// <summary>A glow at the edges of a body, as if lit from behind (fog with the moon in it; a sickly sheen; a holy one).</summary>
    static ShaderMaterial Haze(Color glow, float power, float energy)
    {
        var m = new ShaderMaterial { Shader = HazeShader };
        m.SetShaderParameter("glow", glow);
        m.SetShaderParameter("power", power);
        m.SetShaderParameter("energy", energy);
        return m;
    }

    static readonly Shader CrackShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode blend_add, unshaded, depth_draw_never, cull_back;
            uniform vec4 glow : source_color = vec4(1.0, 0.35, 0.05, 1.0);
            uniform float cells = 2.0;
            uniform float width = 0.07;
            uniform float energy = 3.0;
            varying vec3 p;

            vec3 hash3(vec3 x) {
                x = vec3(dot(x, vec3(127.1, 311.7, 74.7)), dot(x, vec3(269.5, 183.3, 246.1)), dot(x, vec3(113.5, 271.9, 124.6)));
                return fract(sin(x) * 43758.5453);
            }

            // How near a point is to the edge between two cells: zero on the crack.
            float crack(vec3 x) {
                vec3 i = floor(x), f = fract(x);
                float d1 = 8.0, d2 = 8.0;
                for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) for (int c = -1; c <= 1; c++) {
                    vec3 g = vec3(float(a), float(b), float(c));
                    vec3 r = g + hash3(i + g) - f;
                    float d = dot(r, r);
                    if (d < d1) { d2 = d1; d1 = d; } else if (d < d2) { d2 = d; }
                }
                return sqrt(d2) - sqrt(d1);
            }

            void vertex() { p = VERTEX * length(MODEL_MATRIX[0].xyz); }

            void fragment() {
                float e = crack(p * cells);
                float line = 1.0 - smoothstep(0.0, width, e);
                float pulse = 0.7 + 0.3 * sin(TIME * 1.7 + p.y * 2.3 + p.x);
                ALBEDO = glow.rgb * line * energy * pulse;
            }
            """,
    };

    static readonly Shader HazeShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode blend_add, unshaded, depth_draw_never, cull_back;
            uniform vec4 glow : source_color = vec4(1.0);
            uniform float power = 2.5;
            uniform float energy = 1.0;

            void fragment() {
                float f = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), power);
                ALBEDO = glow.rgb * f * energy * (0.85 + 0.15 * sin(TIME * 1.3));
            }
            """,
    };
}
