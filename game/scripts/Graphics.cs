using Godot;

namespace Tristinwold.Game;

/// <summary>
/// Graphics settings, from phones to big PCs, done with Godot's own renderer: ambient occlusion and indirect light, volumetric fog,
/// AMD FSR 2 upscaling, water with waves, depth-tinting and shoreline foam, and wind in the trees
/// and grass.
/// </summary>
public static class Graphics
{
    /// <summary>
    /// Cinematic is everything Godot has, for a big PC: global illumination (light bouncing round the whole scene, as
    /// UE5's Lumen does), the finest reflections, shadows and fog, and every model at full detail however far off.
    /// </summary>
    public enum Quality { Low, Medium, High, Ultra, Cinematic }

    /// <summary>Phones start at Medium, everything else at High.</summary>
    public static Quality Default => OS.HasFeature("mobile") ? Quality.Medium : Quality.High;

    /// <summary>The Forward+ renderer: the full set of effects. Phones use the Mobile renderer, which has fewer.</summary>
    public static bool Full => RenderingServer.GetCurrentRenderingMethod() == "forward_plus";

    public static void Apply(Quality q, Viewport viewport, Godot.Environment env, DirectionalLight3D sun, Terrain terrain)
    {
        var mobile = OS.HasFeature("mobile");
        terrain.ViewChunks = q switch { Quality.Low => 4, Quality.Medium => mobile ? 4 : 6, Quality.High => 7, Quality.Ultra => 9, _ => 11 };
        terrain.GrassChunks = q switch { Quality.Low => 0, Quality.Medium => mobile ? 0 : 1, Quality.High => 2, Quality.Ultra => 3, _ => 4 };
        terrain.GrassDensity = q switch { Quality.High => 2.5f, Quality.Ultra => 3.5f, Quality.Cinematic => 5, _ => 1 };
        terrain.Fancy = q >= Quality.Medium;
        terrain.Scans = q >= Quality.High && !mobile; // photo-scanned trees, rock faces and undergrowth
        // The realistic bodies if the player asked for them; and on Cinematic, inked people, drawn the cartoon way among
        // the cartoon demons and monsters (see Humans.Inked).
        Humans.Inked = q == Quality.Cinematic && Humans.Available && !mobile;
        Humans.Enabled = Humans.Wanted || Humans.Inked;
        terrain.ScanReach = q switch { Quality.High => 140, Quality.Ultra => 200, _ => 320 };

        env.TonemapMode = q >= Quality.Medium || !mobile ? Godot.Environment.ToneMapper.Agx : Godot.Environment.ToneMapper.Filmic; // AgX costs nothing: richer colour, softer highlights
        env.FogDensity = q switch { Quality.Low => 0.005f, Quality.Medium => 0.003f, Quality.High => 0.0022f, _ => 0.0017f };
        env.GlowEnabled = q >= Quality.Medium || !mobile;
        env.GlowIntensity = 0.6f;
        env.GlowBloom = 0.05f;
        env.SsaoEnabled = q >= Quality.Medium && Full;
        env.SsaoIntensity = 1.6f;
        env.SsaoRadius = 1.4f;
        env.SsaoDetail = 0.6f;
        env.SsilEnabled = q >= Quality.High && Full; // light bouncing off the ground and walls
        env.SsilIntensity = 0.8f;
        env.SsrEnabled = q >= Quality.Ultra && Full;   // the water and wet stone mirror what's above them
        // Global illumination: sunlight and skylight bouncing round the whole scene, colour bleeding off walls and grass,
        // the insides of arches and alleys lit by what's outside them. It costs the most of anything, so Cinematic only.
        env.SdfgiEnabled = q >= Quality.Cinematic && Full;
        terrain.MirrorSky = env.SdfgiEnabled ? (env.Sky?.SkyMaterial as PanoramaSkyMaterial)?.Panorama : null;
        if (env.SdfgiEnabled)
        {
            env.SdfgiCascades = 6;
            env.SdfgiMinCellSize = 0.25f;
            env.SdfgiUseOcclusion = true;
            env.SdfgiReadSkyLight = true;
            env.SdfgiBounceFeedback = 0.55f;
            env.SdfgiEnergy = 0.9f;
            env.SdfgiNormalBias = 1.1f;
            env.SdfgiProbeBias = 1.1f;
            RenderingServer.EnvironmentSetSdfgiRayCount(RenderingServer.EnvironmentSdfgiRayCount.Count64);
            RenderingServer.EnvironmentSetSdfgiFramesToConverge(RenderingServer.EnvironmentSdfgiFramesToConverge.In15Frames);
            RenderingServer.EnvironmentSetSdfgiFramesToUpdateLight(RenderingServer.EnvironmentSdfgiFramesToUpdateLight.In8Frames);
            RenderingServer.GISetUseHalfResolution(false);
        }
        env.VolumetricFogEnabled = q >= Quality.High && Full;
        env.VolumetricFogDensity = 0.004f;
        env.VolumetricFogAlbedo = new Color("#d8cbb0");
        env.VolumetricFogAnisotropy = 0.65f; // light scatters forward: shafts of sun through the trees, a glow around the sun
        env.VolumetricFogSkyAffect = 0.25f;
        env.VolumetricFogAmbientInject = 0.35f;
        env.FogSunScatter = 0.25f;
        sun.LightVolumetricFogEnergy = 1.6f;
        if (q >= Quality.Cinematic && Full)
        {
            // The finest of everything else: full-resolution ambient light and reflections, a finer fog volume.
            env.SsrMaxSteps = 128;
            env.SsilRadius = 8;
            env.SsaoDetail = 1;
            RenderingServer.EnvironmentSetSsaoQuality(RenderingServer.EnvironmentSsaoQuality.Ultra, false, 0.5f, 2, 50, 300);
            RenderingServer.EnvironmentSetSsilQuality(RenderingServer.EnvironmentSsilQuality.Ultra, false, 0.5f, 4, 50, 300);
            RenderingServer.EnvironmentSetVolumetricFogVolumeSize(256, 128);
            RenderingServer.EnvironmentSetVolumetricFogFilterActive(true);
        }
        env.AdjustmentEnabled = true;
        env.AdjustmentSaturation = q >= Quality.High ? 1.12f : 1.08f;
        env.AdjustmentContrast = 1.06f;

        sun.ShadowEnabled = q >= Quality.Medium || !mobile; // even Low on a computer: short shadows, so people and things sit on the ground
        sun.DirectionalShadowMaxDistance = q switch { Quality.Low => mobile ? 0 : 45, Quality.Medium => 80, Quality.High => 140, Quality.Ultra => 220, _ => 400 };
        sun.ShadowBlur = q >= Quality.High ? 1.5f : 1f;
        sun.LightAngularDistance = q >= Quality.High ? 0.6f : 0; // soft shadows
        sun.DirectionalShadowMode = q >= Quality.Medium ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits;
        sun.DirectionalShadowBlendSplits = q >= Quality.High;
        RenderingServer.DirectionalShadowAtlasSetSize(q switch { >= Quality.Ultra => 8192, Quality.High => 4096, _ => 2048 }, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(q switch
        {
            Quality.Cinematic => RenderingServer.ShadowQuality.SoftUltra, Quality.Ultra => RenderingServer.ShadowQuality.SoftHigh,
            Quality.High => RenderingServer.ShadowQuality.SoftMedium, _ => RenderingServer.ShadowQuality.SoftLow,
        });
        RenderingServer.PositionalSoftShadowFilterSetQuality(q >= Quality.Cinematic ? RenderingServer.ShadowQuality.SoftUltra : RenderingServer.ShadowQuality.SoftLow);
        // Every model at its full detail however far off (no simplified stand-ins at a distance).
        viewport.MeshLodThreshold = q >= Quality.Cinematic ? 0 : q == Quality.Ultra ? 0.5f : 1;

        // The eye adjusts: walking from sunlight into the shade of the pines, or looking up at the sky.
        viewport.World3D.CameraAttributes = new CameraAttributesPractical
        {
            AutoExposureEnabled = q >= Quality.High, AutoExposureScale = 0.35f, AutoExposureSpeed = 0.6f,
            AutoExposureMinSensitivity = 80, AutoExposureMaxSensitivity = 400,
            DofBlurFarEnabled = q >= Quality.Ultra, DofBlurFarDistance = 450, DofBlurFarTransition = 400, DofBlurAmount = 0.04f,
        };

        // Upscaling: phones render a little under screen size, and so does Low on a computer, sharpened back up by
        // FSR rather than blurred; Ultra uses FSR 2 as its anti-aliasing.
        viewport.Scaling3DMode = q switch
        {
            >= Quality.Ultra when Full => Viewport.Scaling3DModeEnum.Fsr2,
            Quality.Low => Viewport.Scaling3DModeEnum.Fsr,
            Quality.Medium when mobile => Viewport.Scaling3DModeEnum.Fsr,
            _ => Viewport.Scaling3DModeEnum.Bilinear,
        };
        viewport.Scaling3DScale = q switch { Quality.Low => mobile ? 0.7f : 0.85f, Quality.Medium when mobile => 0.85f, _ => 1f };
        viewport.FsrSharpness = 0.25f;
        // Smooth edges at every setting: FXAA (nearly free) on Low, real multisampling on a computer from Medium. Ultra
        // and Cinematic keep it alongside FSR 2, so the figures' outlines and the cartoon edges stay crisp, and ink the figures.
        viewport.Msaa3D = q >= Quality.High || q == Quality.Medium && !mobile ? Viewport.Msaa.Msaa2X : Viewport.Msaa.Disabled;
        Styled.Outline = q >= Quality.Ultra;
        viewport.UseTaa = q == Quality.High && Full; // smooths the shimmer of grass and needles
        viewport.ScreenSpaceAA = q == Quality.Low || q == Quality.Medium && mobile ? Viewport.ScreenSpaceAAEnum.Fxaa : Viewport.ScreenSpaceAAEnum.Disabled;
    }

    // ---- shaders --------------------------------------------------------------------------------

    /// <summary>
    /// Trees and grass that move in the wind: taller parts sway more, neighbours sway together.
    /// Given a model's texture it draws the model; each copy's custom data can dust it with snow.
    /// A cut-out texture (branch and leaf cards) is see-through where its alpha is low. A <paramref name="tree"/> of
    /// Foliage's is painted rather than photographed (its paint_a and paint_b colours, each tree its own mix of them,
    /// the texture giving only shape and grain), lit in soft bands like the cartoon figures, and its leaves flutter.
    /// </summary>
    public static ShaderMaterial Swaying(float strength, Texture2D? texture = null, float heightScale = 1, bool cutout = false, Texture2D? normal = null, float uvScale = 1, bool tree = false)
    {
        var m = new ShaderMaterial
        {
            Shader = tree ? cutout ? TreeLeafShader : TreeBarkShader : cutout ? CutoutSwayShader : normal is not null ? NormalSwayShader : SwayShader,
        };
        m.SetShaderParameter("strength", strength);
        m.SetShaderParameter("height_scale", heightScale);
        m.SetShaderParameter("textured", texture is not null);
        m.SetShaderParameter("uv_scale", uvScale);
        if (texture is not null) m.SetShaderParameter("albedo_tex", texture);
        if (normal is not null) m.SetShaderParameter("normal_tex", normal);
        return m;
    }

    static readonly Shader SwayShader = new() { Code = SwayCode("") };
    static readonly Shader NormalSwayShader = new() { Code = SwayCode("#define NORMALS\n") };
    static readonly Shader CutoutSwayShader = new() { Code = SwayCode("#define CUTOUT\n") };
    static readonly Shader TreeLeafShader = new() { Code = SwayCode("#define CUTOUT\n#define TREE\n") };
    static readonly Shader TreeBarkShader = new() { Code = SwayCode("#define NORMALS\n#define TREE\n") };

    /// <summary>The leaves' and bark's shader code (for tests: that the painted trees flutter and are lit in bands).</summary>
    public static string TreeLeafCode => TreeLeafShader.Code;

    static string SwayCode(string defines) => "shader_type spatial;\n" + defines + """
        render_mode cull_disabled;
        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        global uniform float season_snow;
        global uniform vec3 season_tint;
        uniform bool textured = false;
        uniform float strength = 1.0;
        uniform float height_scale = 1.0;
        uniform float uv_scale = 1.0;
        uniform vec3 paint_a : source_color = vec3(1.0);
        uniform vec3 paint_b : source_color = vec3(1.0);
        varying float snow;
        varying float tree_hue;
        varying vec3 world_normal;
        varying vec3 world_pos;
        vec3 to_linear(vec3 c) { return mix(c / 12.92, pow((c + 0.055) / 1.055, vec3(2.4)), step(0.04045, c)); }
        """ + SeeThroughCode + """
        void vertex() {
            vec3 world = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
            float h = max(VERTEX.y, 0.0) * height_scale;
            float t = TIME * 1.4 + world.x * 0.06 + world.z * 0.045;
            float gust = 0.6 + 0.4 * sin(TIME * 0.35 + world.x * 0.01);
            VERTEX.x += sin(t) * 0.012 * h * h * strength * gust / height_scale;
            VERTEX.z += cos(t * 0.83) * 0.009 * h * h * strength * gust / height_scale;
        #ifdef TREE
            // Each tree its own shade of its kind's colour, from where it stands.
            tree_hue = fract(sin(dot(world.xz, vec2(12.9898, 78.233))) * 43758.5453);
        #ifdef CUTOUT
            // The leaves flutter: each card shivers along its facing, quicker than the boughs sway, and not near the ground.
            float flutter = sin(TIME * 6.3 + dot(VERTEX, vec3(2.3, 1.7, 2.9)) + world.x * 0.3) + 0.5 * sin(TIME * 10.7 + dot(VERTEX, vec3(3.1, 2.2, 1.4)));
            VERTEX += (NORMAL * 0.045 + vec3(0.02, 0.0, 0.02)) * flutter * strength * gust * smoothstep(1.5, 4.0, VERTEX.y);
        #endif
        #endif
            snow = INSTANCE_CUSTOM.r;
            world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
            world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
        }
        void fragment() {
            if (see_through(world_pos, FRAGCOORD.xy)) discard;
            vec4 tex = textured ? texture(albedo_tex, UV * uv_scale) : vec4(1.0);
            vec3 base = tex.rgb * to_linear(COLOR.rgb);
        #ifdef CUTOUT
            // Thin needles fade away in the smaller mipmaps; strengthen them with distance so trees stay full.
            vec2 texels = UV * vec2(textureSize(albedo_tex, 0));
            float lod = max(0.0, 0.5 * log2(max(dot(dFdx(texels), dFdx(texels)), dot(dFdy(texels), dFdy(texels)))));
            ALPHA = tex.a * (1.0 + lod * 0.45);
            ALPHA_SCISSOR_THRESHOLD = 0.45;
        #endif
        #ifdef NORMALS
            NORMAL_MAP = texture(normal_tex, UV * uv_scale).rgb;
        #endif
        #ifdef TREE
            // Painted: the scan gives the leaf its outline and a little grain; the colour is the tree's own.
            float grain = clamp(dot(tex.rgb, vec3(0.3, 0.59, 0.11)) * 2.2, 0.62, 1.22);
            base = mix(paint_a, paint_b, tree_hue) * grain * to_linear(COLOR.rgb);
        #endif
            float cover = max(snow, season_snow) * smoothstep(0.15, 0.6, world_normal.y);
            ALBEDO = mix(base * season_tint, vec3(0.9, 0.93, 0.98), cover);
            ROUGHNESS = 0.85;
            BACKLIGHT = base * 0.35;
        }
        #ifdef TREE
        // Lit in soft bands, as the cartoon figures read: a sunlit side, a shaded side that the light still glows through
        // a little (leaves are thin), and a soft step between, rather than a photograph's every shade.
        void light() {
            float ndl = dot(NORMAL, LIGHT);
            float lit = mix(0.3, 1.0, smoothstep(-0.1, 0.15, ndl)) * mix(0.85, 1.0, smoothstep(0.4, 0.65, ndl));
            DIFFUSE_LIGHT += lit * ATTENUATION * LIGHT_COLOR / PI;
        }
        #endif
        """;

    /// <summary>
    /// Leaves out of the way of the camera, as third-person games do it: whatever of a tree or a bush is close round the
    /// camera, or in a soft tube along the line from the camera to the hero's chest, is thinned to about a quarter by a
    /// fine dither (cheap, and the same however the trees are batched). The tube stops short of the hero, so the leaves
    /// round them and behind them stay. Where the camera and the hero are comes in as global uniforms, set each frame
    /// (<see cref="Foliage.SeeThrough"/>); fade_on eases it in and out.
    /// </summary>
    const string SeeThroughCode = """
        global uniform vec3 fade_eye;
        global uniform vec3 fade_hero;
        global uniform float fade_on;
        float bayer2(vec2 a) { a = floor(a); return fract(dot(a, vec2(0.5, a.y * 0.75))); }
        float bayer4(vec2 a) { return bayer2(0.5 * a) * 0.25 + bayer2(a); }
        bool see_through(vec3 p, vec2 pixel) {
            if (fade_on <= 0.0) return false;
            vec3 seg = fade_hero - fade_eye;
            float s = dot(p - fade_eye, seg) / max(dot(seg, seg), 0.0001);
            float off = length(p - (fade_eye + seg * clamp(s, 0.0, 1.0)));
            float tube = (1.0 - smoothstep(0.8, 1.5, off)) * step(0.0, s) * (1.0 - smoothstep(0.8, 0.94, s));
            float ball = 1.0 - smoothstep(1.3, 2.0, distance(p, fade_eye));
            float keep = 1.0 - 0.75 * max(tube, ball) * fade_on;
            return keep < 0.999 && keep < bayer4(pixel);
        }
        """;

    /// <summary>A plain leafy colour that thins out of the camera's way like the forest's leaves (Hollowheart's canopy, a grove's crowns).</summary>
    public static ShaderMaterial FadingLeaves(Color colour)
    {
        var m = new ShaderMaterial { Shader = FadingLeavesShader };
        m.SetShaderParameter("colour", colour);
        return m;
    }

    static readonly Shader FadingLeavesShader = new()
    {
        Code = "shader_type spatial;\n" + """
            uniform vec4 colour : source_color = vec4(0.25, 0.42, 0.2, 1.0);
            varying vec3 world_pos;
            """ + SeeThroughCode + """
            void vertex() { world_pos = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
            void fragment() {
                if (see_through(world_pos, FRAGCOORD.xy)) discard;
                ALBEDO = colour.rgb;
                ROUGHNESS = 0.95;
            }
            """,
    };

    /// <summary>The terrain's photo textures: eight layers of ground, each in one slice of these arrays.</summary>
    public static TextureLayered? GroundAlbedo => _groundAlbedo ??= Load<TextureLayered>("res://assets/polyhaven/ground/albedo.jpg");
    static TextureLayered? _groundAlbedo;

    static T? Load<T>(string path) where T : class => ResourceLoader.Exists(path) ? GD.Load<T>(path) : null;

    /// <summary>The ground layers' real sizes in metres (Poly Haven's measurements), a little enlarged to hide repeats.</summary>
    static readonly float[] GroundTile = [3.0f, 2.0f, 1.3f, 1.0f, 2.0f, 3.0f, 2.9f, 2.0f];

    /// <summary>
    /// The ground, from photographs: each vertex carries how much of each of eight layers it has
    /// (forest floor, grass, marsh, tundra, snow, rock, shore, trodden dirt) and the shader blends
    /// them, with real surface relief from the normal maps. Rock wraps around cliffs instead of
    /// stretching down them. Far away it samples a larger copy, so the repeats don't show.
    /// </summary>
    public static ShaderMaterial Ground()
    {
        var m = new ShaderMaterial { Shader = GroundShader };
        m.SetShaderParameter("albedo", GroundAlbedo!);
        m.SetShaderParameter("normals", Load<TextureLayered>("res://assets/polyhaven/ground/normal.jpg")!);
        m.SetShaderParameter("arm", Load<TextureLayered>("res://assets/polyhaven/ground/arm.jpg")!);
        m.SetShaderParameter("tile", GroundTile);
        return m;
    }

    static readonly Shader GroundShader = new()
    {
        Code = """
            shader_type spatial;
            render_mode cull_disabled;
            global uniform float season_snow;
            global uniform vec3 season_tint;
            uniform sampler2DArray albedo : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
            uniform sampler2DArray normals : filter_linear_mipmap_anisotropic, repeat_enable;
            uniform sampler2DArray arm : filter_linear_mipmap, repeat_enable;
            uniform float tile[8];
            varying vec3 world;
            varying vec3 wnormal;
            varying vec4 w_lo;
            varying vec4 w_hi;
            float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
            float noise(vec2 p) {
                vec2 i = floor(p); vec2 f = fract(p); vec2 u = f * f * (3.0 - 2.0 * f);
                return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
            }
            void vertex() {
                world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                wnormal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
                w_lo = COLOR;
                w_hi = CUSTOM0;
            }
            void fragment() {
                float dist = length(VERTEX);
                float far = smoothstep(18.0, 70.0, dist);
                float near = 1.0 - smoothstep(60.0, 110.0, dist);
                // Blend edges follow the texture's own light and dark, not straight lines.
                float wobble = noise(world.xz * 0.6) * 0.5 + noise(world.xz * 2.3) * 0.25;
                float w[8] = float[8](w_lo.r, w_lo.g, w_lo.b, w_lo.a, w_hi.r, w_hi.g, w_hi.b, w_hi.a);
                float total = 0.0;
                for (int i = 0; i < 8; i++) { w[i] *= 0.75 + wobble; w[i] *= w[i]; total += w[i]; }
                vec3 col = vec3(0.0); vec3 bend = vec3(0.0); float rough = 0.0; float ao = 0.0;
                vec3 an = abs(wnormal); an = pow(an, vec3(4.0)); an /= an.x + an.y + an.z;
                for (int i = 0; i < 8; i++) {
                    float k = w[i] / max(total, 1e-4);
                    if (k < 0.01) continue;
                    float s = 1.0 / tile[i];
                    if (i == 5) {
                        // Rock: three projections, so cliffs are textured along their faces.
                        vec3 uvx = vec3(world.z * s, -world.y * s, 5.0), uvy = vec3(world.x * s, world.z * s, 5.0), uvz = vec3(world.x * s, -world.y * s, 5.0);
                        col += k * (texture(albedo, uvx).rgb * an.x + texture(albedo, uvy).rgb * an.y + texture(albedo, uvz).rgb * an.z);
                        if (near > 0.0) {
                            vec2 nx = texture(normals, uvx).xy * 2.0 - 1.0, ny = texture(normals, uvy).xy * 2.0 - 1.0, nz = texture(normals, uvz).xy * 2.0 - 1.0;
                            bend += k * near * (vec3(0.0, nx.y, nx.x) * an.x + vec3(ny.x, 0.0, -ny.y) * an.y + vec3(nz.x, nz.y, 0.0) * an.z);
                            vec3 a = texture(arm, uvy).rgb;
                            rough += k * a.g; ao += k * a.r;
                        } else { rough += k * 0.9; ao += k; }
                        continue;
                    }
                    vec3 uv = vec3(world.xz * s, float(i));
                    vec3 c = texture(albedo, uv).rgb;
                    if (far > 0.0) c = mix(c, texture(albedo, vec3(world.xz * s * 0.23 + 0.37, float(i))).rgb, far * 0.6);
                    if (i == 1 || i == 3) {
                        // The meadow grasses: a living green rather than straw, more in some stretches than others.
                        float l = dot(c, vec3(0.3, 0.59, 0.11));
                        vec3 green = l * vec3(0.62, 1.0, 0.4) * 1.35;
                        c = mix(c, green, (i == 1 ? 0.75 : 0.45) * (0.75 + 0.5 * noise(world.xz * 0.012 + 7.0)));
                    }
                    col += k * c;
                    if (near > 0.0) {
                        vec2 n = texture(normals, uv).xy * 2.0 - 1.0;
                        bend += k * near * vec3(n.x, 0.0, -n.y);
                        vec3 a = texture(arm, uv).rgb;
                        rough += k * a.g; ao += k * a.r;
                    } else { rough += k * 0.9; ao += k; }
                }
                // Large, soft patches of light and shade, so whole hillsides aren't one even tone.
                col *= 0.82 + 0.36 * noise(world.xz * 0.025 + 3.0);
                vec3 n = normalize(wnormal + bend * 0.9);
                NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
                ALBEDO = mix(col * season_tint, vec3(0.86, 0.89, 0.94), season_snow * smoothstep(0.55, 0.85, wnormal.y) * (0.75 + wobble * 0.5));
                ROUGHNESS = clamp(rough, 0.4, 1.0);
                AO = ao;
                AO_LIGHT_AFFECT = 0.4;
            }
            """,
    };

    /// <summary>
    /// Water on the Low setting: no waves in the mesh and no look behind it (those cost too much there), but it still
    /// reads as water: small ripples run across it and catch the light, pale lines ride the swells, it's see-through
    /// straight down and closes over towards the horizon, and it's there from underneath as well.
    /// </summary>
    public static ShaderMaterial WaterLow() => new() { Shader = new Shader { Code = WaterLowCode } };

    const string WaterLowCode = """
                shader_type spatial;
                render_mode blend_mix, depth_draw_opaque, cull_disabled, specular_schlick_ggx;
                uniform vec4 tint : source_color = vec4(0.09, 0.26, 0.33, 1.0);
                uniform vec4 crest : source_color = vec4(0.62, 0.80, 0.84, 1.0);
                varying vec3 world;
                void vertex() {
                    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                }
                void fragment() {
                    vec2 p = world.xz;
                    float t = TIME;
                    // Three trains of ripples, each its own way: their slopes tilt the surface, their sum marks the crests.
                    float a = p.x * 0.55 + p.y * 0.21 + t * 1.25;
                    float b = p.y * 0.83 - p.x * 0.34 - t * 1.6;
                    float c = (p.x + p.y) * 1.9 + t * 2.4;
                    vec2 slope = vec2(0.55, 0.21) * cos(a) * 0.10 + vec2(-0.34, 0.83) * cos(b) * 0.08 + vec2(1.9, 1.9) * cos(c) * 0.014;
                    vec3 n = normalize(vec3(-slope.x, 1.0, -slope.y));
                    if (!FRONT_FACING) n.y = -n.y;
                    NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
                    float swell = sin(a) * 0.5 + sin(b) * 0.4 + sin(c) * 0.1;
                    float streak = smoothstep(0.62, 0.95, swell);
                    float away = clamp(length(VERTEX) / 90.0, 0.0, 1.0); // the lines blur into the water a way off
                    float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
                    ALBEDO = mix(tint.rgb, crest.rgb, streak * 0.35 * (1.0 - away));
                    ROUGHNESS = 0.22;
                    METALLIC = 0.0;
                    SPECULAR = 0.55;
                    ALPHA = clamp(0.78 + fresnel * 0.2 + streak * 0.06, 0.0, 1.0);
                }
                """;

    /// <summary>Water: rolling waves, darker where it's deep, foam where it meets the shore, and a fresnel sheen.</summary>
    /// <param name="sky">
    /// The sky's photo, for the water to mirror itself. Under global illumination the water would otherwise take its
    /// reflection from the light probes, a blur of white; screen-space reflections never reach see-through water.
    /// </param>
    public static ShaderMaterial Water(Texture2D? sky = null)
    {
        var water = new ShaderMaterial { Shader = new Shader { Code = WaterCode(sky is not null) } };
        if (sky is not null) water.SetShaderParameter("sky", sky);
        return water;
    }

    static string WaterCode(bool mirror) => "shader_type spatial;\n" + (mirror ? "#define MIRROR\n" : "") + """
                #ifdef MIRROR
                render_mode blend_mix, depth_draw_always, cull_disabled, specular_schlick_ggx, ambient_light_disabled;
                uniform sampler2D sky : source_color, filter_linear;
                #else
                render_mode blend_mix, depth_draw_always, cull_disabled, specular_schlick_ggx;
                #endif
                uniform vec4 shallow : source_color = vec4(0.22, 0.40, 0.42, 1.0);
                uniform vec4 deep : source_color = vec4(0.05, 0.14, 0.20, 1.0);
                uniform sampler2D depth_tex : hint_depth_texture, filter_linear;
                // The game's own clock for the waves (see Terrain.SwellAt), so what floats can ride the same swell.
                uniform float clock = 0.0;
                varying vec3 world;
                float wave(vec2 p, float t) {
                    return sin(p.x * 0.11 + t * 1.1) * 0.16 + sin(p.y * 0.083 - t * 0.8) * 0.12 + sin((p.x + p.y) * 0.23 + t * 1.9) * 0.05;
                }
                void vertex() {
                    world = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
                    VERTEX.y += wave(world.xz, clock);
                    float e = 0.6;
                    float hx = wave(world.xz + vec2(e, 0.0), clock) - wave(world.xz - vec2(e, 0.0), clock);
                    float hz = wave(world.xz + vec2(0.0, e), clock) - wave(world.xz - vec2(0.0, e), clock);
                    NORMAL = normalize(vec3(-hx / (2.0 * e), 1.0, -hz / (2.0 * e)));
                }
                void fragment() {
                    float raw = texture(depth_tex, SCREEN_UV).r;
                #if CURRENT_RENDERER == RENDERER_COMPATIBILITY
                    vec3 ndc = vec3(SCREEN_UV, raw) * 2.0 - 1.0;
                #else
                    vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw);
                #endif
                    vec4 behind = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
                    behind.xyz /= behind.w;
                    float thickness = max(VERTEX.z - behind.z, 0.0);
                    float deepness = clamp(thickness / 5.0, 0.0, 1.0);
                    float fresnel = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
                    float foam = (1.0 - smoothstep(0.0, 0.3, thickness)) * (0.5 + 0.3 * sin(clock * 2.3 + world.x * 0.9 + world.z * 0.7));
                    vec3 colour = mix(shallow.rgb, deep.rgb, deepness);
                    ALBEDO = mix(colour, vec3(0.85, 0.9, 0.9), foam * 0.7);
                    ROUGHNESS = mix(0.04, 0.6, foam);
                    SPECULAR = 0.6;
                    ALPHA = clamp(0.5 + deepness * 0.45 + fresnel * 0.3 + foam, 0.0, 1.0);
                #ifdef MIRROR
                    // The sky, mirrored: looked up in its photo the way the sky itself is drawn, stronger at a glance.
                    vec3 n = normalize((INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).xyz);
                    vec3 v = normalize((INV_VIEW_MATRIX * vec4(VIEW, 0.0)).xyz);
                    vec3 r = reflect(-v, n);
                    r.y = abs(r.y);
                    vec2 st = vec2(atan(r.x, -r.z), acos(clamp(r.y, -1.0, 1.0)));
                    if (st.x < 0.0) st.x += TAU;
                    float f = 0.02 + 0.98 * pow(1.0 - clamp(dot(n, v), 0.0, 1.0), 5.0);
                    EMISSION = texture(sky, st / vec2(TAU, PI)).rgb * mix(0.35, 1.0, f) * (1.0 - foam);
                    ALBEDO *= 0.6;
                #endif
                }
                """;

}
