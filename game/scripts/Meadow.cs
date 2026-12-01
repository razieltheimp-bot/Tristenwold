using Godot;

namespace Tristinwold.Game;

/// <summary>
/// The grass, grown by the game rather than photographed: tufts of curved, tapering blades, dark at the root and paler
/// at the tip, each leaning its own way, that sway in the wind and part around nothing; and wildflowers among them in
/// the meadows. One shader draws both (<see cref="Material"/>): the blades take the tuft's colour from the ground they
/// grow on, a flower's petals take theirs from its own instance data, and both fade out softly at the edge of the grass
/// rather than stopping at a line.
/// </summary>
public static class Meadow
{
    /// <summary>A tuft: this many blades, each three segments up to a point, in a clump about this wide.</summary>
    public static Mesh Tuft(int seed = 11, int blades = 22, float spread = 0.48f)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var rng = new Tristinwold.Deviant.Rng((ulong)seed);
        for (var b = 0; b < blades; b++)
        {
            var a = (float)(rng.NextDouble() * Mathf.Tau);
            var r = spread * Mathf.Sqrt((float)rng.NextDouble());
            var foot = new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
            var height = 0.26f + (float)rng.NextDouble() * 0.36f;
            var lean = Mathf.Cos(a) * 0.5f + (float)rng.NextDouble() * 0.6f; // leaning outward, mostly
            var leanDir = new Vector3(Mathf.Cos(a + (float)(rng.NextDouble() - 0.5)), 0, Mathf.Sin(a + (float)(rng.NextDouble() - 0.5))).Normalized();
            var face = (float)(rng.NextDouble() * Mathf.Tau);
            var side = new Vector3(Mathf.Cos(face), 0, Mathf.Sin(face));
            var width = 0.028f + (float)rng.NextDouble() * 0.022f;
            var shade = 0.86f + (float)rng.NextDouble() * 0.14f;
            Blade(st, foot, height, leanDir * lean * height * 0.6f, side, width, shade, petal: false);
        }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>A wildflower: a thin stem with a head of five petals on top.</summary>
    public static Mesh Flower()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float Height = 0.42f;
        Blade(st, Vector3.Zero, Height, new Vector3(0.05f, 0, 0.02f), Vector3.Right, 0.012f, 0.9f, petal: false);
        Blade(st, Vector3.Zero, Height * 0.5f, new Vector3(-0.04f, 0, 0.03f), Vector3.Back, 0.03f, 0.8f, petal: false); // a leaf
        var top = new Vector3(0.05f, Height, 0.02f);
        for (var i = 0; i < 5; i++)
        {
            var a = i * Mathf.Tau / 5;
            var out1 = new Vector3(Mathf.Cos(a), 0.18f, Mathf.Sin(a)) * 0.07f;
            var side = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)) * 0.028f;
            Vertex(st, top, new Vector2(2, 1), Colors.White);
            Vertex(st, top + out1 * 0.5f + side, new Vector2(2, 1), Colors.White);
            Vertex(st, top + out1, new Vector2(2, 1), Colors.White);
            Vertex(st, top, new Vector2(2, 1), Colors.White);
            Vertex(st, top + out1, new Vector2(2, 1), Colors.White);
            Vertex(st, top + out1 * 0.5f - side, new Vector2(2, 1), Colors.White);
        }
        st.GenerateNormals();
        return st.Commit();
    }

    /// <summary>One blade: a strip that narrows to a point and curves over as it goes up. UV.y is how far up it is; UV.x 2 marks a petal.</summary>
    static void Blade(SurfaceTool st, Vector3 foot, float height, Vector3 lean, Vector3 side, float width, float shade, bool petal)
    {
        float[] ts = [0, 0.55f, 1]; // two segments: a quad and a point, cheap enough to grow thick
        Vector3 At(float t) => foot + lean * t * t + new Vector3(0, height * t * (1 - 0.18f * t * t), 0);
        float Wide(float t) => width * Mathf.Pow(1 - t, 0.7f);
        Color Tone(float t) => new(shade * Mathf.Lerp(0.6f, 1f, t), shade * Mathf.Lerp(0.6f, 1f, t), shade * Mathf.Lerp(0.6f, 1f, t)); // a little darker at the root, not black
        var u = petal ? 2f : 0f;
        for (var i = 0; i < ts.Length - 1; i++)
        {
            var (t0, t1) = (ts[i], ts[i + 1]);
            var (l0, r0) = (At(t0) - side * Wide(t0), At(t0) + side * Wide(t0));
            var (l1, r1) = (At(t1) - side * Wide(t1), At(t1) + side * Wide(t1));
            if (i == ts.Length - 2)
            {
                Vertex(st, l0, new Vector2(u, t0), Tone(t0)); Vertex(st, r0, new Vector2(u, t0), Tone(t0)); Vertex(st, At(t1), new Vector2(u, t1), Tone(t1));
                continue;
            }
            Vertex(st, l0, new Vector2(u, t0), Tone(t0)); Vertex(st, r0, new Vector2(u, t0), Tone(t0)); Vertex(st, r1, new Vector2(u, t1), Tone(t1));
            Vertex(st, l0, new Vector2(u, t0), Tone(t0)); Vertex(st, r1, new Vector2(u, t1), Tone(t1)); Vertex(st, l1, new Vector2(u, t1), Tone(t1));
        }
    }

    static void Vertex(SurfaceTool st, Vector3 at, Vector2 uv, Color c)
    {
        st.SetColor(c);
        st.SetUV(uv);
        st.AddVertex(at);
    }

    /// <summary>
    /// The grass's material. <paramref name="sways"/>: the wind shader (the simple renderer draws it black, so it gets a
    /// plain one); <paramref name="fadeAt"/>: how far out the grass thins away to nothing.
    /// </summary>
    public static Material Material(bool sways, float fadeAt)
    {
        if (!sways)
            return new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = 0.85f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        var m = new ShaderMaterial { Shader = Shader };
        m.SetShaderParameter("fade_at", fadeAt);
        return m;
    }

    static readonly Shader Shader = new()
    {
        Code = "shader_type spatial;\n" + """
            render_mode cull_disabled;
            global uniform float season_snow;
            global uniform vec3 season_tint;
            global uniform vec3 fade_eye;
            global uniform vec3 fade_hero;
            global uniform float fade_on;
            uniform float fade_at = 60.0;
            varying float up;
            varying float petal;
            varying float snow;
            varying vec3 bloom;
            varying vec3 world_pos;
            varying float sway_light;
            vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
            float bayer2(vec2 a) { a = floor(a); return fract(dot(a, vec2(0.5, a.y * 0.75))); }
            float bayer4(vec2 a) { return bayer2(0.5 * a) * 0.25 + bayer2(a); }
            void vertex() {
                vec3 root = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
                up = UV.y;
                petal = step(1.5, UV.x);
                // Wind in waves across the meadow: a slow gust rolling over it, and each tuft's own flutter.
                float wave = sin(dot(root.xz, vec2(0.11, 0.07)) - TIME * 1.3) * 0.5 + 0.5;
                float flutter = sin(TIME * 3.1 + root.x * 1.7 + root.z * 1.3);
                float bend = up * up;
                VERTEX.x += (0.04 + wave * 0.1 + flutter * 0.02) * bend;
                VERTEX.z += (0.02 + wave * 0.05 + flutter * 0.015) * bend;
                sway_light = wave;
                // Lit like a soft mound, not blade by blade: no dark backs.
                NORMAL = normalize(mix(NORMAL, vec3(0.0, 1.0, 0.0), 0.75));
                snow = INSTANCE_CUSTOM.r;
                bloom = INSTANCE_CUSTOM.gba;
                world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
            }
            void fragment() {
                float dist = length(VERTEX);
                // Thin away at the edge of the grass, so there's no line where it stops.
                float keep = 1.0 - smoothstep(fade_at * 0.7, fade_at, dist);
                // And out of the camera's way, close round it and along the line to the hero.
                if (fade_on > 0.0) {
                    vec3 seg = fade_hero - fade_eye;
                    float s = dot(world_pos - fade_eye, seg) / max(dot(seg, seg), 0.0001);
                    float off = length(world_pos - (fade_eye + seg * clamp(s, 0.0, 1.0)));
                    float tube = (1.0 - smoothstep(0.5, 1.1, off)) * step(0.0, s) * (1.0 - smoothstep(0.8, 0.94, s));
                    keep *= 1.0 - 0.8 * tube * fade_on;
                }
                if (keep < 0.999 && keep < bayer4(FRAGCOORD.xy)) discard;
                vec3 tint = to_linear(COLOR.rgb);
                vec3 c = tint;
                // Sun-bleached towards the tips, and a touch lighter where the wind's laying it over.
                c = mix(c, c * vec3(1.16, 1.1, 0.66), smoothstep(0.55, 1.0, up) * 0.4);
                c *= 0.94 + sway_light * 0.1;
                if (petal > 0.5) c = to_linear(bloom);
                float cover = max(snow, season_snow) * (0.3 + up * 0.7);
                ALBEDO = mix(c * season_tint, vec3(0.9, 0.93, 0.98), cover);
                ROUGHNESS = 0.78;
                SPECULAR = 0.25;
                BACKLIGHT = c * 0.55;
                AO = mix(0.7, 1.0, up);
                AO_LIGHT_AFFECT = 0.5;
            }
            """,
    };
}
