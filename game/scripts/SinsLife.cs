using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The six Sins out of the Rift (see <see cref="Sins"/>), in the world. Each keeps a home out in the wilds (Wrath's forges
/// in the Crags, Sloth's smoke-bed, Greed's hoard), and all but Sloth go hunting heroes of five and up who are anywhere
/// near their strength, the way their brother Pride does. Each fights in two forms, the second standing up out of the
/// first at half its health, and each has its own move on a timer like Pride's meteors: Wrath's burning fissures,
/// Envy's mirror, Greed's tithe, Sloth's lull, Gluttony's maw and Lust's snare. Beaten, they're back the next day, a
/// level stronger; and they come down on the towns in their turn (see <see cref="CityEconomy"/>'s assaults).
/// </summary>
public partial class Main
{
    sealed class SinFoe(SinOf sin, Enemy body, bool unbound, bool assailant)
    {
        public SinOf Sin { get; } = sin;
        public Enemy Body { get; set; } = body;
        public bool Unbound { get; set; } = unbound;
        /// <summary>Holding a town for the city (see <see cref="Assault"/>): the town's business, not the home's.</summary>
        public bool Assailant { get; set; } = assailant;
        public bool Mimics { get; set; }
        public double SignatureIn { get; set; } = 5;
        public double Might { get; set; } = body.Stats.DamageMult;
        public double TrailIn { get; set; }
        /// <summary>Greed's coin-mail: armour made of what he's taken off you, until it's knocked off.</summary>
        public double Coins { get; set; }
    }

    /// <summary>A patch of the ground that hurts to stand on: Wrath's fissures and trail, Gluttony's bile.</summary>
    sealed record SinHazard(Node3D Node, Vector3 From, Vector3 To, float Width, double Until, double PerSecond, DamageKind Kind, SinFoe By);

    readonly Dictionary<string, SinFoe> _sins = [];
    readonly Dictionary<string, Node3D> _sinLairs = [];
    readonly List<SinHazard> _sinHazards = [];
    readonly List<(MeshInstance3D Fog, Vector3 At, double Age, SinFoe By)> _lulls = [];
    double _sinTick, _sinHazardTick, _sinHuntAt = 25 * 60;
    int _sinBurns;
    string? _mirrored;
    /// <summary>A companion in Gluttony's belly, and when he'll bring it up.</summary>
    (Enemy Companion, SinFoe By, double Until)? _swallowed;
    /// <summary>A companion charmed by Lust, and when it wears off; and the hero bound by her vine.</summary>
    (Enemy Companion, double Until, double BlowIn)? _charmed;
    double _snaredUntil, _snareTick;
    MeshInstance3D? _vine;
    readonly Dictionary<Enemy, (double Until, Label3D Zs)> _asleep = [];


    // ---- how they look -------------------------------------------------------------------------------------------------

    static readonly Avatar WrathLook = Avatar.For("Barbarian") with
    {
        Race = Races.Dragonkind, Dragon = "Red", Half = "human", Sex = "Male", Horns = "Long", Skin = "Deep", Eyes = "Red", Style = "None", Build = "Broad", Height = "Tall",
        Top = "Black", Bottom = "Black", Wear = "Class", Outfit = "Natural", Headwear = "none",
    };
    static readonly Avatar EnvyLook = Avatar.For("Rogue") with
    {
        Race = Races.Dragonkind, Dragon = "Green", Half = "elf", Sex = "Female", Horns = "Nubs", Skin = "Verdant", Eyes = "Green", Style = "Long01", Hair = "Moss", Build = "Slim", Height = "Tall",
        Top = "Forest", Bottom = "Forest", Wear = "Wrapped robe", Outfit = "Natural", Headwear = "Hood", Sleeves = "Long",
    };
    static readonly Avatar GreedLook = Avatar.For("Knight") with
    {
        Race = "dwarf", Sex = "Male", Hair = "Blond", Style = "None", Beard = "Long", Build = "Broad", Height = "Short", Eyes = "Amber",
        Top = "Gold", Bottom = "Gold", Wear = "Class", Outfit = "Natural", Headwear = "none",
    };
    static readonly Avatar SlothLook = Avatar.For("Mage") with
    {
        Race = "half_giant", Sex = "Male", Skin = "Ashen", Hair = "Grey", Style = "Short04", Beard = "Long", Build = "Average", Height = "Tall", Eyes = "Grey",
        Top = "Slate", Bottom = "Slate", Wear = "Robe", Outfit = "Natural", Headwear = "none", Sleeves = "Long",
    };
    static readonly Avatar GluttonyLook = Avatar.For("Barbarian") with
    {
        Race = "half_giant", Sex = "Male", Skin = "Brown", Hair = "Black", Style = "None", Beard = "Stubble", Build = "Broad", Height = "Tall", Eyes = "Red",
        Top = "Class", Bottom = "Russet", Wear = "Vest", Outfit = "Natural", Headwear = "none", Sleeves = "Short",
    };
    static readonly Avatar LustLook = Avatar.For("Rogue") with
    {
        Race = Races.Dragonkind, Dragon = "Black", Half = "elf", Sex = "Female", Horns = "Long", Skin = "Fair", Hair = "Raven", Style = "Long01", Build = "Slim", Height = "Tall", Eyes = "Amber",
        Top = "Violet", Bottom = "Violet", Wear = "Robe", Outfit = "Natural", Headwear = "none",
    };

    /// <summary>The look each of the Sins is built on, in either form.</summary>
    static Avatar? SinAvatar(string look) => look switch
    {
        "sin_wrath" => WrathLook,
        "sin_wrath_unbound" => WrathLook with { Top = "Class", Bottom = "Black", Skin = "Deep", Dragon = "Red", Horns = "Ram" },
        "sin_envy" => EnvyLook,
        "sin_envy_unbound" => EnvyLook with { Skin = "Frost", Top = "Teal", Bottom = "Teal", Headwear = "none", Style = "None" },
        "sin_greed" => GreedLook,
        "sin_greed_unbound" => GreedLook with { Skin = "Natural", Height = "Average", Top = "Gold", Bottom = "Gold", Eyes = "Red" },
        "sin_sloth" => SlothLook,
        "sin_sloth_unbound" => SlothLook with { Skin = "Frost", Top = "White", Bottom = "White", Hair = "White" },
        "sin_gluttony" => GluttonyLook,
        "sin_gluttony_unbound" => GluttonyLook with { Skin = "Deep", Eyes = "Red", Bottom = "Crimson" },
        "sin_lust" => LustLook,
        "sin_lust_unbound" => LustLook with { Top = "Black", Bottom = "Violet", Eyes = "Red" },
        _ => null,
    };

    /// <summary>
    /// What a Sin wears beyond its body: Wrath's burning hands, Envy's mirror face, Greed's crown of coins, Sloth's moth
    /// wings, Gluttony's belly-mouth, Lust's bat wings; and in their second forms, worse. Each gives off its own light
    /// from behind, so the figure stays readable against it.
    /// </summary>
    void DressSin(SinOf s, Enemy e, bool unbound)
    {
        var colour = new Color(s.Colour);
        var f = FrameOf(e);
        Vector3 Hand(float side) => new(side * f.Reach, f.Belly, -0.05f);
        switch (s.Id)
        {
            case "wrath":
                Gild(e, new Color(unbound ? "#2a0c08" : "#1a1414"));
                foreach (var side in new[] { -1f, 1f }) // fists on fire
                    e.AddChild(Placed(Lairfolk.Motes(new Color(1f, 0.45f, 0.1f, 0.95f), 0.13f, unbound ? 34 : 22, new Vector3(0.08f, 0.08f, 0.08f), 1.6f, 0.7f), Hand(side)));
                if (unbound) // and then all of him: flames off the shoulders and head
                {
                    e.AddChild(Placed(Lairfolk.Motes(new Color(1f, 0.5f, 0.12f, 0.9f), 0.2f, 60, new Vector3(f.Reach * 0.8f, 0.1f, 0.15f), 2.2f, 0.9f), new Vector3(0, f.Chest + 0.15f, 0)));
                }
                SinAura(e, f, unbound ? new Color("#ff6a20") : colour, unbound ? 4 : 2.5f, unbound ? 0 : 16);
                break;
            case "envy":
                if (!unbound)
                {
                    var mirror = new StandardMaterial3D { AlbedoColor = new Color("#d8e8e0"), Metallic = 1, Roughness = 0.05f, EmissionEnabled = true, Emission = new Color("#4fb06a"), EmissionEnergyMultiplier = 0.3f };
                    e.AddChild(new MeshInstance3D { Name = "MirrorFace", Mesh = new CylinderMesh { TopRadius = 0.14f, BottomRadius = 0.14f, Height = 0.02f }, MaterialOverride = mirror, Position = new Vector3(0, f.Head, f.Face), RotationDegrees = new Vector3(90, 0, 0) });
                    SinAura(e, f, colour, 2.5f);
                }
                else
                {
                    Gild(e, new Color("#c8e0d8"));
                    // shards of mirror turning about her, each with a green light in it
                    var glass = new StandardMaterial3D { AlbedoColor = new Color("#e0f4ec"), Metallic = 1, Roughness = 0.05f, EmissionEnabled = true, Emission = new Color("#6ad890"), EmissionEnergyMultiplier = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
                    var ring = new Spinner { Name = "MirrorShards", Turn = 0.6f, Position = new Vector3(0, f.Chest, 0) };
                    e.AddChild(ring);
                    for (var k = 0; k < 7; k++)
                    {
                        var a = k * Mathf.Tau / 7;
                        ring.AddChild(new MeshInstance3D { Mesh = new PrismMesh { Size = new Vector3(0.18f, 0.32f, 0.02f) }, MaterialOverride = glass, Position = new Vector3(Mathf.Cos(a) * 0.75f, (k % 3 - 1) * 0.25f, Mathf.Sin(a) * 0.75f), RotationDegrees = new Vector3(0, -Mathf.RadToDeg(a), k * 25) });
                    }
                    SinAura(e, f, new Color("#a8e8c0"), 4);
                }
                break;
            case "greed":
                Gild(e, new Color(unbound ? "#ffc840" : "#d9a93a"));
                var coins = new StandardMaterial3D { AlbedoColor = new Color("#e8c050"), Metallic = 0.9f, Roughness = 0.3f, EmissionEnabled = unbound, Emission = new Color("#ffd060"), EmissionEnergyMultiplier = 0.4f };
                var crown = new Node3D { Name = "CoinCrown", Position = new Vector3(0, f.Top - 0.04f, 0) };
                e.AddChild(crown);
                crown.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.15f, OuterRadius = 0.19f }, MaterialOverride = coins });
                for (var k = 0; k < 8; k++) // coins stood on edge round the band
                {
                    var a = k * Mathf.Tau / 8;
                    crown.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.06f, Height = 0.015f, RadialSegments = 12 }, MaterialOverride = coins, Position = new Vector3(Mathf.Cos(a) * 0.17f, 0.07f, Mathf.Sin(a) * 0.17f), RotationDegrees = new Vector3(90, -Mathf.RadToDeg(a) + 90, 0) });
                }
                if (unbound) e.AddChild(Placed(Lairfolk.Motes(new Color(1f, 0.85f, 0.3f, 0.95f), 0.08f, 40, new Vector3(0.6f, 0.2f, 0.6f), -1.2f), new Vector3(0, f.Top + 0.3f, 0))); // coins raining off him
                SinAura(e, f, new Color(unbound ? "#ffd060" : "#e8c050"), unbound ? 4 : 2, unbound ? 0 : 12);
                break;
            case "sloth":
                MothWings(e, f, unbound ? 1.75f : 1f, new Color(unbound ? "#c8ccd8" : "#8a8478"), new Color(unbound ? "#3a4a70" : "#2a2420"), unbound);
                e.AddChild(Placed(Lairfolk.Motes(new Color(0.8f, 0.82f, 0.88f, 0.4f), unbound ? 0.6f : 0.35f, unbound ? 60 : 36, new Vector3(1.6f, 0.3f, 1.6f), 0.2f, 3f, add: false), new Vector3(0, 0.25f, 0))); // the drowsy mist round his feet
                if (unbound) SinAura(e, f, colour, 3, 0);
                break;
            case "gluttony":
                var maw = new StandardMaterial3D { AlbedoColor = new Color("#2a0808"), Roughness = 1 };
                var teeth = new StandardMaterial3D { AlbedoColor = new Color("#e8e0c8") };
                var belly = new Node3D { Name = "BellyMaw", Position = new Vector3(0, f.Belly, f.Front) };
                e.AddChild(belly);
                belly.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = unbound ? 0.32f : 0.22f, Height = unbound ? 0.4f : 0.2f }, MaterialOverride = maw, Scale = new Vector3(1.4f, 1, 0.3f), Position = new Vector3(0, 0, -0.02f) });
                for (var k = 0; k < 7; k++)
                {
                    belly.AddChild(Spike(new Vector3(-0.24f + k * 0.08f, unbound ? 0.16f : 0.09f, -0.05f), Vector3.Down, 0.08f, 0.022f, teeth));
                    if (k % 2 == 1) belly.AddChild(Spike(new Vector3(-0.24f + k * 0.08f, unbound ? -0.16f : -0.09f, -0.05f), Vector3.Up, 0.07f, 0.02f, teeth));
                }
                if (unbound) SinAura(e, f, new Color("#8aaa3a"), 3, 0);
                break;
            case "lust":
                BatWings(e, f, unbound ? 1.6f : 0.85f, new Color(unbound ? "#1a0c1e" : "#24141f"), new Color(unbound ? "#d060f0" : "#9a4ab8"), unbound);
                if (unbound) e.AddChild(Placed(Lairfolk.Motes(new Color(0.85f, 0.35f, 0.9f, 0.9f), 0.07f, 50, new Vector3(1.8f, 1f, 1.8f), 0.4f), new Vector3(0, f.Chest, 0))); // petals of light
                SinAura(e, f, colour, unbound ? 4 : 2.2f, unbound ? 0 : 14);
                break;
        }
        if (unbound) Unbind(s, e, f);
    }

    /// <summary>
    /// What a Sin's second form has that the first hasn't, beyond its size: Wrath's lava running in the cracks of him,
    /// ram horns of rock and slabs at his shoulders and back; Envy's serpent tail; Greed's molten seams, gold horns and
    /// ruby-tipped spikes; Sloth gone half to fog; Gluttony's bone spurs, horns and meat hooks; Lust's thorns and the
    /// storm of them about her. Grown on the figure's own bones, so it all moves with it.
    /// </summary>
    static void Unbind(SinOf s, Enemy e, SinFrame f)
    {
        var body = e.Figure;
        switch (s.Id)
        {
            case "wrath":
            {
                SinLooks.Overlay(body, SinLooks.Cracks(new Color("#ff5a10"), 5.5f, 0.07f, 3.4f));
                var rock = Lairfolk.Plain("#241a16", 0.95f);
                var lava = Lairfolk.Glowing("#ff6a18", 4f);
                SinLooks.Horns(body, new Vector3(1, 0.3f, 0.1f), new Vector3(-0.2f, 1.5f, -0.5f), 0.55f, 0.05f, rock, lava, 10);
                SinLooks.ShoulderSpikes(body, 3, 0.2f, 0.04f, rock, lava);
                SinLooks.BackSpikes(body, 5, 0.15f, 0.03f, rock, lava);
                e.AddChild(Placed(Lairfolk.Motes(new Color(0.16f, 0.13f, 0.12f, 0.55f), 0.7f, 30, new Vector3(0.9f, 0.1f, 0.9f), 0.5f, 2.5f, add: false), new Vector3(0, 0.15f, 0))); // the ground smokes
                break;
            }
            case "envy":
            {
                SinLooks.Overlay(body, SinLooks.Haze(new Color("#7affb0"), 2.2f, 1.1f));
                var mirror = new StandardMaterial3D { AlbedoColor = new Color("#c8e8dc"), Metallic = 1, Roughness = 0.08f, EmissionEnabled = true, Emission = new Color("#2a8a50"), EmissionEnergyMultiplier = 0.25f };
                var band = new StandardMaterial3D { AlbedoColor = new Color("#3fa060"), Metallic = 0.6f, Roughness = 0.2f };
                SinLooks.SerpentTail(e, new Vector3(0, f.Belly * 0.85f, 0.12f), 3.2f, 0.17f, mirror, band);
                break;
            }
            case "greed":
            {
                SinLooks.Overlay(body, SinLooks.Cracks(new Color("#ffc030"), 5f, 0.06f, 1.6f));
                var gold = new StandardMaterial3D { AlbedoColor = new Color("#f0c850"), Metallic = 0.95f, Roughness = 0.25f };
                var ruby = new StandardMaterial3D { AlbedoColor = new Color("#e0203a"), Roughness = 0.05f, EmissionEnabled = true, Emission = new Color("#e0203a"), EmissionEnergyMultiplier = 1.2f };
                SinLooks.Horns(body, new Vector3(0.5f, 1, 0.1f), new Vector3(0.3f, -0.3f, 0.6f), 0.42f, 0.04f, gold, ruby, 8);
                SinLooks.ShoulderSpikes(body, 3, 0.11f, 0.03f, gold, ruby);
                if (e.GetNodeOrNull<Node3D>("CoinCrown") is { } crown) crown.Scale = Vector3.One * 1.5f;
                e.AddChild(Placed(Lairfolk.Motes(new Color(1f, 0.8f, 0.35f, 0.7f), 0.3f, 24, new Vector3(0.8f, 0.05f, 0.8f), 0.3f, 2f), new Vector3(0, 0.1f, 0))); // gold pooling where he stands
                break;
            }
            case "sloth":
                Lairfolk.Recoat(body, m => { m.Transparency = BaseMaterial3D.TransparencyEnum.AlphaDepthPrePass; m.AlbedoColor = m.AlbedoColor with { A = 0.7f }; });
                SinLooks.Overlay(body, SinLooks.Haze(new Color("#c8d4ff"), 1.8f, 1.3f));
                break;
            case "gluttony":
            {
                SinLooks.Overlay(body, SinLooks.Haze(new Color("#9ac040"), 2.6f, 0.6f));
                var bone = Lairfolk.Plain("#d8ccb0", 0.6f);
                var iron = Lairfolk.Plain("#3a3434", 0.4f, 0.85f);
                SinLooks.BackSpikes(body, 6, 0.16f, 0.035f, bone, bone);
                SinLooks.Horns(body, new Vector3(0.8f, 0.6f, -0.2f), new Vector3(0, 0.6f, 0), 0.24f, 0.045f, bone, bone, 6);
                // Meat hooks on chains, hung all round his belt.
                for (var k = 0; k < 7; k++)
                {
                    var a = Mathf.Pi * (0.15f + 0.7f * k / 6f);
                    var at = new Vector3(Mathf.Cos(a) * f.Reach * 1.25f, f.Belly - 0.08f, Mathf.Sin(a) * f.Reach * 0.9f * (k % 2 == 0 ? -1 : 1));
                    for (var c = 0; c < 3; c++)
                        e.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.016f, OuterRadius = 0.026f, Rings = 10, RingSegments = 6 }, MaterialOverride = iron, Position = at + Vector3.Down * 0.045f * c, RotationDegrees = new Vector3(90, c * 90, 0) });
                    e.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.045f, OuterRadius = 0.06f, Rings = 14, RingSegments = 6 }, MaterialOverride = iron, Position = at + Vector3.Down * 0.2f, RotationDegrees = new Vector3(0, 0, 90) });
                }
                e.AddChild(Placed(Lairfolk.Motes(new Color(0.08f, 0.08f, 0.04f, 0.9f), 0.03f, 50, new Vector3(0.6f, 0.5f, 0.6f), 0.2f, 1f, add: false), new Vector3(0, f.Chest, 0))); // flies
                break;
            }
            case "lust":
            {
                SinLooks.Overlay(body, SinLooks.Haze(new Color("#e060ff"), 2.4f, 0.9f));
                var thorn = Lairfolk.Plain("#1a0c1a", 0.35f);
                var bloom = Lairfolk.Glowing("#f070ff", 3f);
                SinLooks.ShoulderSpikes(body, 3, 0.1f, 0.016f, thorn, bloom);
                SinLooks.BackSpikes(body, 5, 0.09f, 0.015f, thorn, bloom);
                var petal = new StandardMaterial3D { AlbedoColor = new Color("#c01c48"), Roughness = 0.6f, CullMode = BaseMaterial3D.CullModeEnum.Disabled, EmissionEnabled = true, Emission = new Color("#ff3070"), EmissionEnergyMultiplier = 0.4f };
                var storm = new Spinner { Name = "ThornStorm", Turn = 1.3f, Position = new Vector3(0, f.Chest * 0.8f, 0) };
                e.AddChild(storm);
                for (var k = 0; k < 24; k++)
                {
                    var a = k * Mathf.Tau / 24;
                    var r = f.Reach * 3.2f + (k % 4) * 0.08f;
                    var at = new Vector3(Mathf.Cos(a) * r, (k % 5 - 2) * 0.22f, Mathf.Sin(a) * r);
                    storm.AddChild(k % 2 == 0
                        ? Spike(at, new Vector3(-Mathf.Sin(a), 0.2f, Mathf.Cos(a)), 0.16f, 0.022f, bloom)
                        : new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.05f, Height = 0.02f }, MaterialOverride = petal, Position = at, RotationDegrees = new Vector3(k * 30, k * 50, 0) });
                }
                break;
            }
        }
    }

    /// <summary>The second form comes up out of the first: from small to its full size in a heartbeat, the ground shaking.</summary>
    void Unleash(Enemy body, Vector3 at, DamageKind kind, Color colour)
    {
        Effects.Burst(this, at + Vector3.Up, kind, 6);
        Effects.Burst(this, at + Vector3.Up * 3, kind, 11);
        Effects.Smoke(this, at, 7, colour.Darkened(0.5f));
        Effects.Limit(this, at + Vector3.Up * 2, colour);
        MoveFx.Shake(at, 0.7f, 1.4);
        var full = body.Scale;
        body.Scale = full * 0.3f;
        body.CreateTween().TweenProperty(body, "scale", full, 1.6).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    // ---- where they live --------------------------------------------------------------------------------------------

    Vector3 SinHome(SinOf s)
    {
        var (x, z) = SinHomes.Of(_world, Sins.All.ToList().IndexOf(s));
        return new Vector3((float)x, 0, (float)z);
    }

    /// <summary>Their homes, put up as a hero comes near and taken down when they've gone: Wrath's burning forges, Envy's mirrors, Greed's hoard, Sloth's smoke-bed, Gluttony's hooks, Lust's roses.</summary>
    void TendSinLairs(Vector3 p)
    {
        foreach (var s in Sins.All)
        {
            var home = SinHome(s);
            var near = _city.SinOut(s.Id) && Flat(p, home) < 300 && City.Below is null && _indoors is null;
            if (_sinLairs.TryGetValue(s.Id, out var lair))
            {
                if (near && IsInstanceValid(lair)) continue;
                if (IsInstanceValid(lair)) lair.QueueFree();
                _sinLairs.Remove(s.Id);
            }
            if (!near) continue;
            _terrain.EnsureAround(home, 1);
            lair = new Node3D { Name = $"Lair_{s.Id}", Position = home with { Y = City.FloorAt(home) } };
            AddChild(lair);
            _sinLairs[s.Id] = lair;
            BuildSinLair(s, lair);
        }
    }

    static void BuildSinLair(SinOf s, Node3D lair)
    {
        var colour = new Color(s.Colour);
        var rng = new Rng((ulong)s.Id.Length * 7919);
        switch (s.Id)
        {
            case "wrath":
                var iron = new StandardMaterial3D { AlbedoColor = new Color("#1e1a18"), Metallic = 0.7f, Roughness = 0.5f };
                for (var i = 0; i < 4; i++)
                {
                    var at = new Vector3(Mathf.Cos(i * 1.57f) * 9, 0, Mathf.Sin(i * 1.57f) * 9);
                    lair.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(2.2f, 1.4f, 2.2f) }, MaterialOverride = iron, Position = at + Vector3.Up * 0.7f });
                    lair.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.1f, 1.6f) }, MaterialOverride = Glowing("#ff5010", 3), Position = at + Vector3.Up * 1.45f });
                    lair.AddChild(Placed(Lairfolk.Light("#ff5010", 2, 10, flicker: 0.3f), at + Vector3.Up * 2));
                    lair.AddChild(Placed(Lairfolk.Motes(new Color(1f, 0.45f, 0.1f, 0.9f), 0.07f, 30, new Vector3(0.6f, 0.4f, 0.6f), 2.5f), at + Vector3.Up * 1.6f));
                }
                break;
            case "envy":
                var glass = new StandardMaterial3D { AlbedoColor = new Color("#d0e0d8"), Metallic = 1, Roughness = 0.04f };
                for (var i = 0; i < 6; i++)
                {
                    var a = i * Mathf.Tau / 6;
                    lair.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 3, 0.08f) }, MaterialOverride = glass, Position = new Vector3(Mathf.Cos(a) * 8, 1.5f, Mathf.Sin(a) * 8), Rotation = new Vector3(0, -a + Mathf.Pi / 2, 0) });
                }
                lair.AddChild(Placed(Lairfolk.Light(s.Colour, 1.5f, 14, flicker: 0.1f), Vector3.Up * 3));
                break;
            case "greed":
                var gold = new StandardMaterial3D { AlbedoColor = new Color("#e0b040"), Metallic = 0.9f, Roughness = 0.3f };
                for (var i = 0; i < 9; i++)
                    lair.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1 + (float)rng.NextDouble(), Height = 1 + (float)rng.NextDouble() }, MaterialOverride = gold, Position = new Vector3(rng.Next(16) - 8, 0, rng.Next(16) - 8) });
                lair.AddChild(Placed(Lairfolk.Light("#ffd060", 1.6f, 16), Vector3.Up * 3));
                break;
            case "sloth":
                lair.AddChild(Placed(Lairfolk.Motes(new Color(0.82f, 0.84f, 0.9f, 0.35f), 1.2f, 60, new Vector3(9, 1, 9), 0.1f, 6, add: false), Vector3.Up * 0.8f));
                lair.AddChild(Placed(Lairfolk.Motes(new Color(0.9f, 0.9f, 0.85f, 0.9f), 0.06f, 30, new Vector3(5, 2, 5), 0.6f), Vector3.Up * 1.5f)); // the moths
                break;
            case "gluttony":
                var wood = new StandardMaterial3D { AlbedoColor = new Color("#3a2a1a") };
                var meat = new StandardMaterial3D { AlbedoColor = new Color("#8a2a24"), Roughness = 0.6f };
                lair.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(10, 0.25f, 0.25f) }, MaterialOverride = wood, Position = new Vector3(0, 3.2f, -6) });
                for (var i = 0; i < 6; i++)
                    lair.AddChild(new MeshInstance3D { Mesh = new CapsuleMesh { Radius = 0.35f, Height = 1.4f }, MaterialOverride = meat, Position = new Vector3(-4 + i * 1.6f, 2.2f, -6) });
                lair.AddChild(Placed(Lairfolk.Light("#c88050", 1.2f, 12), Vector3.Up * 3));
                break;
            case "lust":
                var thorn = new StandardMaterial3D { AlbedoColor = new Color("#1a0e14") };
                var rose = new StandardMaterial3D { AlbedoColor = new Color("#a02060"), Roughness = 0.5f };
                for (var i = 0; i < 10; i++)
                {
                    var at = new Vector3(rng.Next(18) - 9, 0, rng.Next(18) - 9);
                    lair.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.9f, Height = 1.2f }, MaterialOverride = thorn, Position = at + Vector3.Up * 0.5f });
                    lair.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.18f, Height = 0.36f }, MaterialOverride = rose, Position = at + new Vector3(0.3f, 1.05f, 0.2f) });
                }
                lair.AddChild(Placed(Lairfolk.Light(s.Colour, 1.4f, 14, flicker: 0.1f), Vector3.Up * 3));
                break;
        }
        lair.AddChild(Placed(Lairfolk.Light("#" + colour.ToHtml(false), 0.8f, 20), Vector3.Up * 6));
    }

    // ---- raising them ---------------------------------------------------------------------------------------------------

    SinFoe RaiseSin(SinOf s, Vector3 at, bool unbound, bool provoke, bool assailant = false)
    {
        if (_sins.TryGetValue(s.Id, out var old)) DismissSin(old);
        var level = _city.SinLevel(s.Id);
        var kind = unbound ? s.UnboundKind : s.Kind;
        var e = Enemy.Create(Bestiary.Get(kind), at with { Y = City.FloorAt(at) + 0.5f }, Northwood.DangerFor(level), look: kind);
        e.Stats.Name = s.Plate(level, unbound);
        e.Roam = s.Id == "sloth" ? 6 : 18;
        AddEnemy(e);
        // The second form towers over the first: two and a half times its size and more.
        e.Scale = Vector3.One * (s.Id switch { "gluttony" => unbound ? 3.0f : 1.5f, "sloth" => unbound ? 2.9f : 1.3f, "greed" => unbound ? 2.7f : 1.2f, _ => unbound ? 2.5f : 1.15f });
        e.RefreshPlate();
        DressSin(s, e, unbound);
        var foe = new SinFoe(s, e, unbound, assailant);
        _sins[s.Id] = foe;
        e.Struck = (dealt, _, _, _) => SinStruck(foe, dealt);
        if (provoke) Provoked(foe);
        return foe;
    }

    /// <summary>It comes for the hero; and Envy puts on their face to do it.</summary>
    void Provoked(SinFoe foe)
    {
        foe.Body.Provoke(_player);
        if (foe.Sin.Id != "envy" || foe.Unbound || foe.Mimics) return;
        foe.Mimics = true;
        foe.Body.Mimic(_player.LookAlike());
    }

    /// <summary>Gone from here (not dead): far off, or the city says it's somewhere else.</summary>
    void DismissSin(SinFoe foe)
    {
        _sins.Remove(foe.Sin.Id);
        Unsin(foe);
        if (IsInstanceValid(foe.Body) && foe.Body.State != EnemyState.Dead && !(foe.Assailant && foe.Body == _assailant)) foe.Body.QueueFree();
    }

    /// <summary>Whatever it was doing to the company, undone: hazards gone, the swallowed brought up, the charmed come to.</summary>
    void Unsin(SinFoe foe)
    {
        foreach (var h in _sinHazards.Where(h => h.By == foe).ToList()) { _sinHazards.Remove(h); if (IsInstanceValid(h.Node)) h.Node.QueueFree(); }
        foreach (var l in _lulls.Where(l => l.By == foe).ToList()) { _lulls.Remove(l); if (IsInstanceValid(l.Fog)) l.Fog.QueueFree(); }
        if (_swallowed is { } sw && sw.By == foe) SpitOut();
        if (foe.Sin.Id == "lust") { Uncharm(); Unsnare(); }
    }

    /// <summary>The second form stands up out of the first: at half its health, or when the first is felled outright.</summary>
    void SinRises(SinFoe foe)
    {
        var old = foe.Body;
        var at = old.GlobalPosition;
        var besieging = foe.Assailant && old == _assailant;
        if (besieging && _assailantOf is { } a) TellAssaultWounds(old.Stats.MaxHealth * (1 - a.Stage));
        _sins.Remove(foe.Sin.Id);
        Unsin(foe);
        var next = RaiseSin(foe.Sin, at, true, provoke: true, assailant: foe.Assailant);
        next.SignatureIn = 3;
        if (IsInstanceValid(old) && old.State != EnemyState.Dead) old.QueueFree();
        if (besieging)
        {
            _assailant = next.Body;
            if (_assailantOf is { } held) Wound(next.Body, Math.Max(0, held.Hurt - held.Stage));
            _assailantTold = next.Body.Stats.Health;
        }
        Unleash(next.Body, at, foe.Sin.Id switch { "wrath" or "greed" => DamageKind.Fire, "sloth" => DamageKind.Frost, _ => DamageKind.Poison }, new Color(foe.Sin.Colour));
        _hud.Toast(foe.Sin.Rises, 10);
    }

    // ---- every moment ---------------------------------------------------------------------------------------------------

    void TendSins(double delta)
    {
        TendSinFights(delta);
        if ((_sinTick -= delta) > 0) return;
        _sinTick = 1;
        TendDuragonGone();
        TendDuragonChest();
        var p = _player.GlobalPosition;
        TendSinLairs(p);
        foreach (var s in Sins.All)
        {
            var out_ = _city.SinOut(s.Id);
            var away = _city.SinAssault(s.Id) is not null;
            if (_sins.TryGetValue(s.Id, out var foe))
            {
                if (!IsInstanceValid(foe.Body) || foe.Body.State == EnemyState.Dead && foe.Unbound) { _sins.Remove(s.Id); Unsin(foe); continue; }
                if (foe.Assailant) { if (foe.Body != _assailant) DismissSin(foe); continue; }
                // Gone home, or off to a town, or the hero's gone far off.
                if (!out_ || _city.SinDown(s.Id) || away || Flat(p, foe.Body.GlobalPosition) > 340 && !foe.Body.FightingCompany) { DismissSin(foe); continue; }
                // At home, they wait; come close and they wake (Sloth only looks at you).
                if (!foe.Body.FightingCompany && Flat(p, foe.Body.GlobalPosition) < 22 && !_player.Downed) Provoked(foe);
                continue;
            }
            if (!out_ || _city.SinDown(s.Id) || away || _indoors is not null || City.Below is not null) continue;
            var home = SinHome(s);
            if (Flat(p, home) < 260 && _terrain.HasGround(home)) RaiseSin(s, home, false, provoke: false);
        }
        TendSinHunt(p);
        TendSloth(p);
    }

    /// <summary>Now and then one of them comes looking for a hero near its own strength, as their brother does; Sloth never bothers.</summary>
    void TendSinHunt(Vector3 p)
    {
        if (_guilds.PlaySeconds < _sinHuntAt || _player.Downed || _player.InFight || _hud.Talking || City.Below is not null || City.Afloat is not null || _atSea is not null
            || _indoors is not null || InTownForTurlin(p) || _sins.Values.Any(f => !f.Assailant) || GD.Randf() >= 1f / 60) return;
        var hunters = _city.SinsOut.Where(s => s.Hunts && !_city.SinDown(s.Id) && _city.SinAssault(s.Id) is null && Assaults.PrideHunts(_player.Hero.Level, _city.SinLevel(s.Id))).ToList();
        if (hunters.Count == 0) return;
        _sinHuntAt = _guilds.PlaySeconds + 20 * 60;
        // Wrath goes for the strongest he can find; the rest take turns.
        var s = hunters.FirstOrDefault(h => h.Id == "wrath" && _player.Hero.Level >= _city.SinLevel("wrath") - 4) ?? hunters[_lootRng.Next(hunters.Count)];
        RaiseSin(s, p + (-_player.GlobalBasis.Z with { Y = 0 }).Normalized() * 18, false, provoke: true);
        _hud.Toast(SinHuntLine(s), 10);
    }

    static string SinHuntLine(SinOf s) => s.Id switch
    {
        "wrath" => "The ground shakes. A horned giant in black iron, red light leaking from every seam, comes down the road at a run with a cleaver in each fist. \"YOU. They say you're the strongest. Let's find out.\"",
        "envy" => "Someone on the road ahead is wearing your face. Then she isn't: a long green figure in a veil, a mirror where her face should be, and in the mirror, you. \"What a lovely life you have. I'll take it.\"",
        "greed" => "Coins jingle. A squat thing in gilded plate, a crown of coins on his head, swings a flail of keys and grins. \"That purse looks heavy. Let me carry it for you.\"",
        "gluttony" => "A smell like a slaughterhouse in summer, and then him: vast, hung with meat hooks, and the mouth in his belly opening. \"Hungry,\" it says. \"Hungry.\"",
        _ => "Roses, out of nowhere, and a woman in violet with black horns for a crown and a rapier at her hip, smiling at you. \"There you are. I've been looking everywhere for you, darling.\"",
    };

    /// <summary>Near Morvane, everything's slow: the hero drags, and companions nod off.</summary>
    void TendSloth(Vector3 p)
    {
        if (!_sins.TryGetValue("sloth", out var foe) || !IsInstanceValid(foe.Body) || foe.Body.State == EnemyState.Dead) return;
        if (p.DistanceTo(foe.Body.GlobalPosition) > (foe.Unbound ? 18 : 14) || _player.Downed) return;
        _player.Lull(1.5);
        foreach (var c in CompanionBodies.Where(c => c.State != EnemyState.Dead && c.GlobalPosition.DistanceTo(foe.Body.GlobalPosition) < 14).ToList())
            if (GD.Randf() < 0.2f) Sleep(c, 4);
    }

    void TendSinFights(double delta)
    {
        foreach (var foe in _sins.Values.ToList())
        {
            var e = foe.Body;
            if (!IsInstanceValid(e) || e.State == EnemyState.Dead) continue;
            var share = e.Stats.Health / Math.Max(1, e.Stats.MaxHealth);
            if (!foe.Unbound && share < 0.5) { SinRises(foe); continue; }
            // Wrath hits faster and harder the more he's hurt.
            if (foe.Sin.Id == "wrath")
            {
                e.Stats.DamageMult = foe.Might * (2 - share);
                if (share < 0.5) e.Stats.Statuses.Add(AutoStatus.Haste);
                if (foe.Unbound && e.FightingCompany && (foe.TrailIn -= delta) <= 0) { foe.TrailIn = 0.8; Burning(foe, e.GlobalPosition, e.GlobalPosition, 1.4f, 4, DamageKind.Fire, 8 + 1.5 * _city.SinLevel("wrath")); }
            }
            // Lust's thorn storm cuts anything close.
            if (foe.Sin.Id == "lust" && foe.Unbound && e.FightingCompany && (foe.TrailIn -= delta) <= 0)
            {
                foe.TrailIn = 1;
                if (_player.GlobalPosition.DistanceTo(e.GlobalPosition) < 4.5f && !_player.Downed) _player.TakeHit(8 + 1.5 * _city.SinLevel("lust"), DamageKind.Poison, AttackKind.Spell, false, e);
                foreach (var c in CompanionBodies.Where(c => c.State != EnemyState.Dead && c.GlobalPosition.DistanceTo(e.GlobalPosition) < 4.5f).ToList()) c.TakeHitFrom(e, 6 + _city.SinLevel("lust"), false, DamageKind.Poison);
            }
            if (!e.FightingCompany) continue;
            if ((foe.SignatureIn -= delta) > 0) continue;
            foe.SignatureIn = foe.Unbound ? 5 : 8;
            Signature(foe);
        }
        TendHazards(delta);
        TendLulls(delta);
        TendSwallowed();
        TendCharm(delta);
        TendSleepers();
    }

    // ---- their moves ----------------------------------------------------------------------------------------------------

    void Signature(SinFoe foe)
    {
        var e = foe.Body;
        var level = _city.SinLevel(foe.Sin.Id);
        var p = _player.GlobalPosition;
        switch (foe.Sin.Id)
        {
            case "wrath": // Splitting Fury: both cleavers into the ground, and three lines of fire race out
                {
                    var toward = (p - e.GlobalPosition) with { Y = 0 };
                    if (toward.LengthSquared() < 0.01f) toward = -e.GlobalBasis.Z;
                    toward = toward.Normalized();
                    foreach (var turn in new[] { -0.5f, 0f, 0.5f })
                    {
                        var dir = toward.Rotated(Vector3.Up, turn);
                        Burning(foe, e.GlobalPosition, e.GlobalPosition + dir * 18, 1.3f, 5, DamageKind.Fire, (14 + 2.5 * level) / 1);
                    }
                    Effects.Burst(this, e.GlobalPosition + Vector3.Up * 0.5f, DamageKind.Fire, 4);
                    Sound.At("move/land", e.GlobalPosition, 6, 0.5f);
                    _hud.Toast("Vharak brings both cleavers down: the ground splits, and fire races out along the cracks.", 4);
                    break;
                }
            case "envy": // Mirror Theft: the last thing you did, done back to you
                {
                    var move = _player.LastUsed;
                    var harm = move is null ? 20 + 3 * level : Math.Max(20 + 3 * level, _player.MoveDamage(move));
                    _mirrored = move?.Name ?? "your own blow";
                    Effects.Bolt(this, e.GlobalPosition + Vector3.Up * 2, p + Vector3.Up, move?.Kind ?? DamageKind.Poison, 0.3f);
                    if (!_player.Downed) _player.TakeHit(harm, move?.Kind ?? DamageKind.Poison, move?.Pays ?? AttackKind.Spell, false, e);
                    _hud.Toast(move is null ? "Sythra's mirror shows you yourself, swinging: and the blow lands on you." : $"In Sythra's mirror you see yourself use {move.Name}, and then it's coming back at you, every bit as hard.", 5);
                    break;
                }
            case "greed": // The Tithe: a share of every purse near, and he wears it
                {
                    if (p.DistanceTo(e.GlobalPosition) > 16 || _player.Downed) break;
                    var take = Math.Min(5000, Math.Max(_player.Crowns > 0 ? 1 : 0, _player.Crowns * 15 / 100));
                    if (take > 0) { _player.Crowns -= take; DoCity(CityAction.SinTithe(take)); }
                    var mail = Math.Min(200, 20 + take / 10.0);
                    foe.Coins += mail;
                    e.Stats.Armor += mail;
                    Sound.Ui("coin", -4);
                    Effects.Burst(this, e.GlobalPosition + Vector3.Up, DamageKind.Sun, 3);
                    _hud.Toast($"Aurgoth rings his flail of keys, and {take} crowns fly out of your purse to him and stick: he wears them, a mail of coin. Knock it off him!", 6);
                    break;
                }
            case "sloth": // The Lull: a slow wave of drowsy fog
                {
                    var fog = new MeshInstance3D
                    {
                        Mesh = new SphereMesh { Radius = 1, Height = 1.2f }, Position = e.GlobalPosition,
                        MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.8f, 0.82f, 0.9f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, CullMode = BaseMaterial3D.CullModeEnum.Disabled, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
                    };
                    AddChild(fog);
                    _lulls.Add((fog, e.GlobalPosition, 0, foe));
                    _hud.Toast("Morvane yawns, and a slow grey wave of fog rolls out from him. Everything it touches wants to lie down.", 5);
                    break;
                }
            case "gluttony": // Devour: a companion, or one of his own, down the belly; and bile where you stand
                {
                    var meal = CompanionBodies.Where(c => c.State != EnemyState.Dead && c.Visible && c.GlobalPosition.DistanceTo(e.GlobalPosition) < 14).MinBy(c => c.GlobalPosition.DistanceTo(e.GlobalPosition));
                    if (meal is not null && _swallowed is null) Swallow(foe, meal);
                    else if (Enemies().Where(x => x != e && !x.Friendly && x.Hero is null && x.State != EnemyState.Dead && Sins.OfKind(x.Kind.Id) is null && x.GlobalPosition.DistanceTo(e.GlobalPosition) < 14).MinBy(x => x.GlobalPosition.DistanceTo(e.GlobalPosition)) is { } minion)
                    {
                        e.Stats.Heal(e.Stats.MaxHealth * 0.1);
                        minion.QueueFree();
                        e.RefreshPlate();
                        _hud.Toast($"Gorrumaw snatches up {minion.Stats.Name} and swallows it whole. He looks better for it.", 5);
                    }
                    var at = p with { Y = City.FloorAt(p) };
                    Burning(foe, at, at, 2.4f, 6, DamageKind.Poison, 10 + 2 * level, "#6a8a2a");
                    break;
                }
            case "lust": // Heartsnare: a thorned vine round you, your life into hers, and one of yours turned
                {
                    if (p.DistanceTo(e.GlobalPosition) > 20 || _player.Downed) break;
                    Ensnare(foe, 3);
                    var darling = CompanionBodies.Where(c => c.State != EnemyState.Dead && c.Visible && c.GlobalPosition.DistanceTo(p) < 25).MinBy(c => c.GlobalPosition.DistanceTo(e.GlobalPosition));
                    if (darling is not null) Charm(darling, 8);
                    _hud.Toast($"A thorned vine whips round you and pulls tight, and Lysandre drinks from it, smiling.{(darling is not null ? $" {darling.Stats.Name} looks at her, and forgets you." : "")}", 6);
                    break;
                }
        }
    }

    /// <summary>A strip of ground set burning (a fissure, a trail, a pool of bile), from one point to another.</summary>
    void Burning(SinFoe foe, Vector3 start, Vector3 end, float width, double seconds, DamageKind kind, double perSecond, string hex = "#ff5010")
    {
        start = start with { Y = City.FloorAt(start) + 0.06f };
        end = end with { Y = City.FloorAt(end) + 0.06f };
        var length = Math.Max(width, start.DistanceTo(end));
        var mesh = new MeshInstance3D
        {
            Mesh = start == end ? new CylinderMesh { TopRadius = width, BottomRadius = width, Height = 0.06f } : new BoxMesh { Size = new Vector3(width * 0.8f, 0.06f, length) },
            MaterialOverride = Glowing(hex, 2.5f), Position = (start + end) / 2,
        };
        AddChild(mesh);
        if (start != end)
        {
            mesh.LookAt(end + Vector3.Up * 0.0001f, Vector3.Up);
            mesh.Scale = new Vector3(1, 1, 0.05f);
            mesh.CreateTween().TweenProperty(mesh, "scale:z", 1f, 0.4);
        }
        mesh.AddChild(Lairfolk.Motes(new Color(hex) with { A = 0.9f }, 0.08f, 24, new Vector3(width * 0.4f, 0.2f, length * 0.45f), 1.6f));
        _sinHazards.Add(new SinHazard(mesh, start, end, width, Clock + seconds, perSecond, kind, foe));
    }

    void TendHazards(double delta)
    {
        foreach (var h in _sinHazards.Where(h => Clock > h.Until || !IsInstanceValid(h.Node)).ToList()) { _sinHazards.Remove(h); if (IsInstanceValid(h.Node)) h.Node.QueueFree(); }
        if ((_sinHazardTick -= delta) > 0) return;
        _sinHazardTick = 0.25;
        var p = _player.GlobalPosition;
        foreach (var h in _sinHazards)
        {
            if (_player.Downed || !IsInstanceValid(h.By.Body) || Distance(p with { Y = 0 }, h.From with { Y = 0 }, h.To with { Y = 0 }) > h.Width || Mathf.Abs(p.Y - h.From.Y) > 3) continue;
            _player.TakeHit(h.PerSecond * 0.25, h.Kind, AttackKind.Spell, false, h.By.Body);
            _sinBurns++;
            break; // one burn at a time, however many cracks you're standing across
        }
    }

    static float Distance(Vector3 p, Vector3 a, Vector3 b)
    {
        var ab = b - a;
        var t = ab.LengthSquared() < 0.0001f ? 0 : Mathf.Clamp((p - a).Dot(ab) / ab.LengthSquared(), 0, 1);
        return p.DistanceTo(a + ab * t);
    }

    void TendLulls(double delta)
    {
        for (var i = _lulls.Count - 1; i >= 0; i--)
        {
            var (fog, at, age, by) = _lulls[i];
            age += delta;
            var reach = (float)(1 + age * 6.5);
            if (!IsInstanceValid(fog) || age > 4.5) { _lulls.RemoveAt(i); if (IsInstanceValid(fog)) fog.QueueFree(); continue; }
            fog.Scale = Vector3.One * reach;
            var was = 1 + (age - delta) * 6.5;
            var p = _player.GlobalPosition;
            var d = p.DistanceTo(at);
            if (d <= reach && d > was - 0.5 && !_player.Downed)
            {
                _player.Lull(8);
                foreach (var c in CompanionBodies.Where(c => c.State != EnemyState.Dead && c.GlobalPosition.DistanceTo(at) < reach + 8).ToList()) Sleep(c, 8);
                _hud.Toast("The fog rolls over you. Your arms are lead; everything takes twice as long. Your companions lie down where they stand and sleep.", 6);
            }
            _lulls[i] = (fog, at, age, by);
        }
    }

    /// <summary>A companion asleep where it stands, till it wakes.</summary>
    void Sleep(Enemy c, double seconds)
    {
        c.Stunned = Math.Max(c.Stunned, seconds);
        if (_asleep.TryGetValue(c, out var was)) { _asleep[c] = (Math.Max(was.Until, Clock + seconds), was.Zs); return; }
        var zs = new Label3D { Text = "Zzz", Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 48, OutlineSize = 8, PixelSize = 0.008f, Modulate = new Color("#c8d0e0"), Position = new Vector3(0, 2.2f, 0) };
        c.AddChild(zs);
        _asleep[c] = (Clock + seconds, zs);
    }

    void TendSleepers()
    {
        foreach (var (c, (until, zs)) in _asleep.ToList())
        {
            if (IsInstanceValid(c) && Clock < until && c.State != EnemyState.Dead) continue;
            _asleep.Remove(c);
            if (IsInstanceValid(zs)) zs.QueueFree();
        }
    }

    void Swallow(SinFoe foe, Enemy meal)
    {
        _swallowed = (meal, foe, Clock + 12);
        Effects.Burst(this, meal.GlobalPosition + Vector3.Up, DamageKind.Poison, 2);
        meal.Visible = false;
        meal.ProcessMode = ProcessModeEnum.Disabled;
        foe.Body.Stats.Heal(foe.Body.Stats.MaxHealth * 0.2);
        foe.Body.RefreshPlate();
        _hud.Toast($"Gorrumaw's belly opens, and {meal.Stats.Name} is gone into it. He sighs and looks healthier. Hit him in the gut and he might bring it up.", 7);
    }

    void SpitOut()
    {
        if (_swallowed is not { } sw) return;
        _swallowed = null;
        var c = sw.Companion;
        if (!IsInstanceValid(c)) return;
        var at = IsInstanceValid(sw.By.Body) ? sw.By.Body.GlobalPosition + sw.By.Body.GlobalBasis.Z * 2.5f : _player.GlobalPosition + Vector3.Right * 2;
        c.GlobalPosition = at with { Y = City.FloorAt(at) + 0.5f };
        c.ProcessMode = ProcessModeEnum.Inherit;
        c.Visible = true;
        if (c.Stats.Health > c.Stats.MaxHealth * 0.3) c.Stats.Lose(c.Stats.Health - c.Stats.MaxHealth * 0.3);
        c.RefreshPlate();
        Effects.Burst(this, at + Vector3.Up, DamageKind.Poison, 2);
        _hud.Toast($"Gorrumaw heaves, and {c.Stats.Name} comes back up, alive, filthy and hurt.", 6);
    }

    void TendSwallowed()
    {
        if (_swallowed is { } sw && (Clock > sw.Until || !IsInstanceValid(sw.By.Body) || sw.By.Body.State == EnemyState.Dead)) SpitOut();
    }

    void Ensnare(SinFoe foe, double seconds)
    {
        _snaredUntil = Clock + seconds;
        _player.Frozen = true;
        _vine ??= new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.05f, Height = 1 }, MaterialOverride = Glowing("#b05ad0", 1.5f) };
        if (_vine.GetParent() is null) AddChild(_vine);
        _snareTick = 0;
    }

    void Unsnare()
    {
        if (_snaredUntil <= 0) return;
        _snaredUntil = 0;
        _player.Frozen = false;
        if (_vine is not null && IsInstanceValid(_vine)) { _vine.QueueFree(); _vine = null; }
    }

    void Charm(Enemy c, double seconds)
    {
        Uncharm();
        _charmed = (c, Clock + seconds, 1);
        c.Stunned = Math.Max(c.Stunned, seconds); // it won't fight her
        c.AddChild(new Label3D { Name = "Charmed", Text = "charmed", Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 64, OutlineSize = 8, PixelSize = 0.008f, Modulate = new Color("#e070f0"), Position = new Vector3(0, 2.3f, 0) });
    }

    void Uncharm()
    {
        if (_charmed is not { } ch) return;
        _charmed = null;
        if (!IsInstanceValid(ch.Companion)) return;
        ch.Companion.Stunned = 0;
        ch.Companion.GetNodeOrNull("Charmed")?.QueueFree();
    }

    void TendCharm(double delta)
    {
        if (_snaredUntil > 0)
        {
            if (Clock <= _snaredUntil) _player.Frozen = true; // held fast (the game frees the hero every moment it isn't talking)
            if (Clock > _snaredUntil || !_sins.TryGetValue("lust", out var lust) || !IsInstanceValid(lust.Body) || lust.Body.State == EnemyState.Dead) Unsnare();
            else
            {
                var root = lust.Body.GlobalPosition + Vector3.Up * 1.2f;
                var to = _player.GlobalPosition + Vector3.Up * 1f;
                if (_vine is not null && root.DistanceTo(to) > 0.1f)
                {
                    _vine.GlobalPosition = (root + to) / 2;
                    _vine.LookAt(to, Mathf.Abs((to - root).Normalized().Dot(Vector3.Up)) > 0.95f ? Vector3.Right : Vector3.Up);
                    _vine.RotateObjectLocal(Vector3.Right, Mathf.Pi / 2);
                    _vine.Scale = new Vector3(1, root.DistanceTo(to), 1);
                }
                if ((_snareTick -= delta) <= 0)
                {
                    _snareTick = 0.5;
                    var drink = _player.Stats.MaxHealth * 0.03;
                    if (!_player.Downed) _player.TakeHit(drink, DamageKind.Poison, AttackKind.Spell, false, lust.Body);
                    lust.Body.Stats.Heal(drink);
                    lust.Body.RefreshPlate();
                }
            }
        }
        if (_charmed is not { } ch) return;
        if (!IsInstanceValid(ch.Companion) || Clock > ch.Until || !_sins.ContainsKey("lust")) { Uncharm(); return; }
        // It fights for her: a blow at you now and then, while it's near.
        var blow = ch.BlowIn - delta;
        if (blow <= 0)
        {
            blow = 1.5;
            if (ch.Companion.GlobalPosition.DistanceTo(_player.GlobalPosition) < 6 && !_player.Downed && _sins.TryGetValue("lust", out var her) && IsInstanceValid(her.Body))
            {
                ch.Companion.Figure.Attack();
                _player.TakeHit(ch.Companion.Stats.Outgoing(AttackKind.Weapon, ch.Companion.Kind.Damage, _lootRng, out _) * 0.5, ch.Companion.Kind.DamageKind, AttackKind.Weapon, false, her.Body);
            }
        }
        _charmed = (ch.Companion, ch.Until, blow);
    }

    /// <summary>A hero's blow on one of them: Greed's coin-mail knocked loose, Gluttony's belly made to give up what's in it.</summary>
    void SinStruck(SinFoe foe, double dealt)
    {
        var e = foe.Body;
        if (!IsInstanceValid(e)) return;
        if (foe.Sin.Id == "greed" && foe.Coins > 0 && dealt > e.Stats.MaxHealth * 0.02)
        {
            var off = Math.Min(foe.Coins, Math.Max(10, foe.Coins / 3));
            foe.Coins -= off;
            e.Stats.Armor = Math.Max(0, e.Stats.Armor - off);
            if (foe.Coins <= 0) _hud.Toast("The last of the coin-mail rings off him onto the ground.", 3);
        }
        if (foe.Sin.Id == "gluttony" && _swallowed is { } sw && sw.By == foe && dealt > e.Stats.MaxHealth * 0.04) SpitOut();
    }

    /// <summary>A blow from one of them landed on the hero: Envy takes your potions for herself; Greed takes a few crowns more.</summary>
    void OnSinLanded(Enemy by, Enemy? on)
    {
        if (on is not null || Sins.OfKind(by.Kind.Id) is not { } s) return;
        if (s.Id == "envy" && _player.StealBuffs())
        {
            by.Stats.DamageMult *= 1.1;
            _hud.Toast("Sythra's touch, and the warmth of your potion goes out of you and into her.", 4);
        }
        if (s.Id == "greed" && _player.Crowns > 0)
        {
            var take = Math.Min(_player.Crowns, 5 + _city.SinLevel("greed"));
            _player.Crowns -= take;
            DoCity(CityAction.SinTithe(take));
        }
    }

    // ---- who wins -----------------------------------------------------------------------------------------------------

    void OnSinSlain(Enemy victim, Enemy? killer, bool byCompany)
    {
        if (_sins.Values.FirstOrDefault(f => f.Body == victim) is not { } foe) return;
        if (!foe.Unbound) { SinRises(foe); return; }
        var s = foe.Sin;
        _sins.Remove(s.Id);
        Unsin(foe);
        var level = _player.Hero.Level;
        var spill = s.Id == "greed" ? _city.SinHoard + 500 + 50 * _city.SinLevel("greed") : 0; // all he took, and more
        if (spill > 0) { _player.Crowns += spill; Effects.Burst(this, victim.GlobalPosition + Vector3.Up, DamageKind.Sun, 5); }
        if (foe.Assailant && AssailantSlain(victim))
        {
            _hud.Toast($"{s.Falls} The town's free.{(spill > 0 ? $" (+{spill} crowns from his hoard)" : "")}", 11);
            Save();
            return;
        }
        DoCity(CityAction.SinFell(s.Id, _player.Company));
        var pay = 900 + 40 * level;
        _player.Crowns += pay;
        GainXp(180 + 25 * level);
        Sound.Ui("coin", -2);
        _hud.Toast($"{s.Falls} (+{pay + spill} crowns)", 10);
        Save();
    }

    /// <summary>The hero went down to one of them: it's the stronger for it, and lets them live to know it.</summary>
    void OnSinWin()
    {
        var p = _player.GlobalPosition;
        foreach (var foe in _sins.Values.ToList())
        {
            if (!IsInstanceValid(foe.Body) || foe.Body.State == EnemyState.Dead || foe.Body.GlobalPosition.DistanceTo(p) > 60) continue;
            DoCity(CityAction.SinWon(foe.Sin.Id, _player.Company));
            _hud.Toast($"{foe.Sin.Name} stands over you a moment, and then goes, laughing. Somewhere, the Sin of {foe.Sin.Sin} grows.", 8);
            _sins.Remove(foe.Sin.Id);
            Unsin(foe);
            if (foe.Assailant) continue; // the town's business (see AssailantWon)
            var body = foe.Body;
            GetTree().CreateTimer(3).Timeout += () => { if (IsInstanceValid(body)) body.QueueFree(); };
        }
        Unsnare();
    }

    // ---- for the self-test ----------------------------------------------------------------------------------------------

    public Enemy? SinBodyForTest(string id) => _sins.TryGetValue(id, out var f) && IsInstanceValid(f.Body) ? f.Body : null;
    public bool SinUnboundForTest(string id) => _sins.TryGetValue(id, out var f) && f.Unbound;
    public Enemy RaiseSinForTest(string id, Vector3 at) => RaiseSin(Sins.Get(id)!, at, false, provoke: true).Body;

    /// <summary>A Sin stood still for its portrait (the picture tour): raised and dressed as in the Depths, not coming for anyone.</summary>
    public Enemy PoseSin(string id, Vector3 at, bool unbound)
    {
        var e = RaiseSin(Sins.Get(id)!, at, unbound, provoke: false).Body;
        _sins.Remove(id); // not one of the Sins the world is keeping track of
        e.Roam = 0;
        e.Stunned = 1e6;
        return e;
    }
    public void SinSignatureForTest(string id) { if (_sins.TryGetValue(id, out var f)) Signature(f); }
    public void TendSinsForTest(double delta = 0.05) { _sinTick = 0; TendSins(delta); }
    public void TendSinFightsForTest(double delta) => TendSinFights(delta);
    public Vector3 SinHomeForTest(string id) => SinHome(Sins.Get(id)!);
    public int SinBurnsForTest => _sinBurns;
    public string? MirroredForTest => _mirrored;
    public Enemy? SwallowedForTest => _swallowed?.Companion;
    public Enemy? CharmedForTest => _charmed?.Companion;
    public bool SnaredForTest => _snaredUntil > Clock;
    public bool AsleepForTest(Enemy c) => _asleep.ContainsKey(c);
    public int LullsForTest => _lulls.Count;
    public double SinCoinsForTest(string id) => _sins.TryGetValue(id, out var f) ? f.Coins : 0;
    public void DismissSinForTest(string id) { if (_sins.TryGetValue(id, out var f)) DismissSin(f); }
    public void SinHuntLaterForTest() => _sinHuntAt = double.MaxValue;
}

public partial class Enemy
{
    /// <summary>Sythra, the Sin of Envy, wears the face of whoever she's fighting.</summary>
    public void Mimic(Body body) => Restyle(LookId, () => body);
}
