using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Shape = Tristinwold.Game.Effects.Shape;

namespace Tristinwold.Game;

/// <summary>
/// Everything a move's look needs to know: where it's made (<see cref="World"/>), who's making it and where they stand
/// and face, the foe it's aimed at (its feet), every foe it reaches (their feet, in the order reached), how far it
/// reaches, its element and its colour. <see cref="Variant"/> is anything more a move picks by (the element an
/// Elemental Form takes).
/// </summary>
public sealed record FxCast(Node World, Node3D Caster, Vector3 Feet, Vector3 Hand, Vector3 Forward, Vector3? Target,
    IReadOnlyList<Vector3> Foes, float Radius, DamageKind Kind, Color Colour, string? Variant = null)
{
    /// <summary>Where it's going: the foe aimed at, or a spot ahead.</summary>
    public Vector3 Aim => Target ?? Feet + Forward * Math.Clamp(Radius * 0.5f, 4, 10);

    /// <summary>Everything it reaches, or the one foe, or nothing.</summary>
    public IReadOnlyList<Vector3> Hit => Foes.Count > 0 ? Foes : Target is { } t ? new[] { t } : Array.Empty<Vector3>();

    public static Vector3 Chest(Vector3 feet) => feet + Vector3.Up;
    public Vector3 Side => Forward.Cross(Vector3.Up).Normalized();
}

/// <summary>
/// Every special move its own look. Signature moves, limit breaks and the moves a class comes into as it levels each
/// have a recipe here, built out of the pieces in <see cref="Effects"/>: a burning rock that falls out of the sky and
/// leaves a crater, a rain of little stars, a ring of fire racing out, spears of ice, a sword of light plunging down,
/// wolves of cold light bounding out to the foe, a golden tome opening over a poet. A recipe is keyed by the move's id,
/// or by class and id where two classes share a move's id but not its look (the wizard's Elemental Blast and the
/// druid's Wrath of the Wild). Anything without a recipe keeps its element's plain look.
/// <para>Everything a recipe makes hangs under one node in the world, in the "movefx" group, freed when the recipe's
/// done: the self-test counts them.</para>
/// </summary>
public static class MoveFx
{
    sealed record Recipe(double Lasts, Action<FxCast> Play);

    static readonly Dictionary<string, Recipe> Recipes = [];
    static readonly RandomNumberGenerator Rng = new();

    /// <summary>The recipes played lately, by key (the self-test reads this).</summary>
    public static readonly List<string> Played = [];

    /// <summary>Which recipe a class's move plays: its own for that class, else the move's, else none.</summary>
    public static string? KeyFor(string classId, string abilityId) =>
        Recipes.ContainsKey($"{classId}/{abilityId}") ? $"{classId}/{abilityId}" : Recipes.ContainsKey(abilityId) ? abilityId : null;

    public static bool Has(string classId, string abilityId) => KeyFor(classId, abilityId) is not null;

    public static IEnumerable<string> Keys => Recipes.Keys;

    /// <summary>How long a recipe's look goes on (its pieces are all gone a moment after).</summary>
    public static double Lasts(string key) => Recipes.TryGetValue(key, out var r) ? r.Lasts : 0;

    /// <summary>The effect pieces still in the world, of one recipe or of all.</summary>
    public static int Live(Node anywhere, string? key = null) =>
        anywhere.GetTree().GetNodesInGroup("movefx").Count(n => GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion() && (key is null || (string)n.GetMeta("fx", "") == key));

    /// <summary>How many pieces a recipe's look has in the world just now.</summary>
    public static int Pieces(Node anywhere, string key) =>
        anywhere.GetTree().GetNodesInGroup("movefx").Where(n => GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion() && (string)n.GetMeta("fx", "") == key).Sum(n => n.GetChildCount());

    /// <summary>Plays a move's look, if it has one of its own; false if not (the caller shows the plain one).</summary>
    public static bool Play(string classId, string abilityId, FxCast c) => KeyFor(classId, abilityId) is { } key && PlayKey(key, c);

    /// <summary>Plays one recipe by its key (the picture tour goes through them all this way).</summary>
    public static bool PlayKey(string key, FxCast c)
    {
        if (!Recipes.TryGetValue(key, out var r) || !GodotObject.IsInstanceValid(c.World) || !c.World.IsInsideTree()) return false;
        var root = new Node3D { Name = "MoveFx", TopLevel = true };
        c.World.AddChild(root);
        root.GlobalTransform = Transform3D.Identity;
        root.AddToGroup("movefx");
        root.SetMeta("fx", key);
        root.GetTree().CreateTimer(r.Lasts + 1.5).Timeout += root.QueueFree;
        Played.Add(key);
        if (Played.Count > 64) Played.RemoveAt(0);
        r.Play(c with { World = root });
        return true;
    }

    // ---- small helpers ---------------------------------------------------------------------------------------------

    static void Add(string key, double lasts, Action<FxCast> play) => Recipes[key] = new Recipe(lasts, play);
    static void After(FxCast c, double seconds, Action act) => Effects.After(c.World, seconds, act);
    static Vector3 Chest(Vector3 feet) => FxCast.Chest(feet);
    static Color C(string hex, float a = 1) => new(hex) { A = a };
    static bool Alive(Node3D n) => GodotObject.IsInstanceValid(n) && n.IsInsideTree();

    /// <summary>A spot at random within a disc round a point.</summary>
    static Vector3 Within(Vector3 feet, float radius)
    {
        var a = Rng.Randf() * Mathf.Tau;
        var r = radius * Mathf.Sqrt(Rng.Randf());
        return feet + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
    }

    /// <summary>Spots round the caster when there's nothing to aim at: so an empty-handed cast still shows.</summary>
    static IReadOnlyList<Vector3> HitOrRound(FxCast c, int count, float radius)
    {
        if (c.Hit.Count > 0) return c.Hit;
        return Enumerable.Range(0, count).Select(i => c.Feet + new Vector3(Mathf.Cos(i * Mathf.Tau / count), 0, Mathf.Sin(i * Mathf.Tau / count)) * radius).ToList();
    }

    static double Flight(Vector3 a, Vector3 b, float speed, double min = 0.12, double max = 0.7) => Math.Clamp(a.DistanceTo(b) / speed, min, max);

    /// <summary>The camera shakes, for whoever's playing near enough to feel it.</summary>
    public static void Shake(Vector3 at, float strength, double seconds)
    {
        if (Player.Local is not { } p || !GodotObject.IsInstanceValid(p) || !p.IsInsideTree() || p.GlobalPosition.DistanceTo(at) > 45) return;
        var cam = p.Camera;
        if (!GodotObject.IsInstanceValid(cam)) return;
        var t = 0.0;
        void Step()
        {
            if (!GodotObject.IsInstanceValid(cam) || !cam.IsInsideTree()) return;
            t += 1.0 / 60;
            if (t > seconds) { (cam.HOffset, cam.VOffset) = (0, 0); return; }
            var k = strength * (float)(1 - t / seconds);
            (cam.HOffset, cam.VOffset) = ((float)GD.RandRange(-k, k), (float)GD.RandRange(-k, k));
            cam.GetTree().CreateTimer(1.0 / 60, ignoreTimeScale: true).Timeout += Step;
        }
        Step();
    }

    /// <summary>A class's own colour, for the moves that aren't any element's.</summary>
    public static Color ClassColour(string classId) => classId switch
    {
        "MartialArtist" => C("#ffd27a"),
        "Barbarian" => C("#ff4a32"),
        "Paladin" => C("#fff0a0"),
        "Ranger" => C("#9be07a"),
        "Thief" => C("#ffcc33"),
        "Assassin" => C("#b07aff"),
        "Wizard" => C("#ff8a2a"),
        "Warlock" => C("#9a5aff"),
        "Sorcerer" => C("#ff5a1a"),
        "Poet" => C("#ffd86a"),
        "Scribe" => C("#7ad8ff"),
        "Musician" => C("#ff9ad0"),
        "Alchemist" => C("#86e04a"),
        "EtherAeronaut" => C("#7ae8ff"),
        "Stormdruid" => C("#8ad0a0"),
        "Shapeshifter" => C("#a0c860"),
        "Spiritcaller" => C("#a8e8ff"),
        "Saboteur" => C("#ff9a40"),
        _ => C("#f0e8d8"),
    };

    static readonly Color Gold = C("#ffd27a"), Blood = C("#e0283a"), Ember = C("#ff7a2a"), Ice = C("#9ad8ff"), Violet = C("#c8b4ff"),
        Venom = C("#86e04a"), Sun = C("#ffe48a"), Ghost = C("#a8e8ff"), Dusk = C("#9a5aff"), Leaf = C("#7ad04a"), Steel = C("#e8ecf4");

    // ---- the recipes ------------------------------------------------------------------------------------------------

    static MoveFx()
    {
        Signatures();
        Limits();
        Levelled();
    }

    static void Signatures()
    {
        // The martial artist's Flying Kick: a golden comet, ghosts of them strung along the leap, a starburst where the foot lands.
        Add("MartialArtist/flying_kick", 1.2, c =>
        {
            for (var i = 0; i < 4; i++) After(c, i * 0.05, () => { if (Alive(c.Caster)) Effects.Ghost(c.World, c.Caster.GlobalPosition, c.Forward, Gold, 1.8f, 0.35); });
            After(c, 0.22, () =>
            {
                var hit = Chest(c.Aim);
                Effects.Slash(c.World, hit, c.Forward, Gold, 1.1f, -60, 0.3, 70);
                Effects.Rays(c.World, hit, Gold, 1.8f, 8, 0.4);
                Effects.Pop(c.World, hit, Gold, 0.8f, 20);
                Effects.Shockwave(c.World, c.Aim, 2.5f, Gold, 0.4, tall: 0.6f);
                Sound.At("melee/crit", hit, -2);
            });
        });

        // The shapeshifter's Pounce: a low green blur of a beast, and three claws raked across the foe.
        Add("Shapeshifter/flying_kick", 1.2, c =>
        {
            for (var i = 0; i < 3; i++) After(c, i * 0.06, () => { if (Alive(c.Caster)) Effects.Ghost(c.World, c.Caster.GlobalPosition, c.Forward, Leaf, 1.1f, 0.3); });
            After(c, 0.24, () =>
            {
                var hit = Chest(c.Aim);
                for (var k = -1; k <= 1; k++) Effects.Slash(c.World, hit + c.Side * k * 0.22f + Vector3.Up * k * 0.08f, c.Forward, C("#f0f8d0"), 0.75f, 68, 0.28, 50, 0.06f);
                Effects.Pop(c.World, hit, Blood, 0.6f, 16);
                Effects.Shockwave(c.World, c.Aim, 2, C("#a08a5a"), 0.4, tall: 0.4f);
                Sound.At("melee/hit_bone", hit, -2);
            });
        });

        // The barbarian's Leap Slam: they come down like a falling hill; a crater, rock thrust up all round, a shockwave and the ground shaking.
        Add("leap_slam", 1.8, c =>
        {
            Effects.Ghost(c.World, c.Feet, c.Forward, C("#ff6a3a"), 1.8f, 0.4);
            After(c, 0.45, () =>
            {
                var at = Alive(c.Caster) ? c.Caster.GlobalPosition : c.Aim;
                Effects.Crater(c.World, at, 3, C("#ff6a3a"));
                Effects.Spikes(c.World, at, 3, 9, Effects.Spike.Rock, 0.9, 1.1f);
                Effects.Shockwave(c.World, at, 5, C("#ff6a3a"), 0.5);
                Effects.Blaze(c.World, at + Vector3.Up, C("#ff6a3a"), 4, 9, 0.4);
                Sound.At("magic/fire_boom", at, 0, 0.55f, 50);
                Sound.At("melee/hit_stone", at, -2);
                Shake(at, 0.25f, 0.35);
            });
        });

        // The paladin's Holy Light: a shaft of sunlight out of the sky, a circle of gold at their feet, rays bursting off them.
        Add("holy_light", 2.0, c =>
        {
            Effects.Runes(c.World, c.Feet, 3, Sun, 1.2, 8, 90);
            Effects.Beam(c.World, c.Feet + Vector3.Up * 16, c.Feet, Sun, 0.9f, 0.9);
            Effects.Rays(c.World, Chest(c.Feet), Sun, 3.5f, 14, 0.9);
            Effects.Shockwave(c.World, c.Feet, Math.Max(4, c.Radius), Sun, 0.6, dust: false);
            Sound.At("magic/holy", c.Feet, 0);
        });

        // The ranger's Volley: bolts fanned out from the crossbow, fletched in green, each to its foe.
        Add("volley", 1.2, c =>
        {
            Sound.At("melee/bow", c.Hand, -1);
            var marks = c.Hit.Count > 0 ? c.Hit : new[] { c.Aim, c.Aim + c.Side * 2.5f, c.Aim - c.Side * 2.5f };
            for (var i = 0; i < marks.Count; i++)
            {
                var to = Chest(marks[i]);
                var delay = i * 0.06;
                After(c, delay, () => Effects.Fly(c.World, c.Hand, to, Shape.Arrow, Leaf, 1, Flight(c.Hand, to, 45), 0.5f, () => { Effects.Pop(c.World, to, Leaf, 0.5f); Sound.At("melee/arrow_hit", to, -6); }));
            }
            Effects.Runes(c.World, c.Hand, 0.6f, Leaf, 0.4, 6, 180, c.Forward);
        });

        // The thief's Pilfer: a quick gold slash, and coins leaping from the foe's purse into the thief's hand.
        Add("pilfer", 1.1, c =>
        {
            var at = Chest(c.Aim);
            Effects.Slash(c.World, at, c.Forward, C("#ffcc33"), 0.8f, -25, 0.25, 50, 0.08f);
            for (var i = 0; i < 6; i++)
            {
                var from = at + new Vector3(Rng.RandfRange(-0.3f, 0.3f), Rng.RandfRange(-0.2f, 0.3f), Rng.RandfRange(-0.3f, 0.3f));
                After(c, 0.05 + i * 0.05, () => Effects.Fly(c.World, from, Alive(c.Caster) ? Chest(c.Caster.GlobalPosition) : c.Hand, Shape.Coin, Gold, 0.08f, 0.4, 0.6f));
            }
            Sound.At("melee/hit_metal", at, -6, 1.7f);
        });

        // The assassin's Shadowstep: they come apart into violet shadow where they stood, a dark streak, and out of it behind the foe.
        Add("shadowstep", 1.4, c =>
        {
            var origin = c.Feet;
            Effects.Smoke(c.World, origin + Vector3.Up, 1.4f, C("#2a1a3a", 0.8f));
            Effects.Ghost(c.World, origin, c.Forward, Dusk, 1.8f, 0.5);
            Effects.Vortex(c.World, origin, 0.8f, Dusk, 0.3, true, 2, 30);
            After(c, 0.03, () =>
            {
                var there = Alive(c.Caster) ? c.Caster.GlobalPosition : c.Aim;
                Effects.Beam(c.World, Chest(origin), Chest(there), Dusk, 0.12f, 0.25);
                Effects.Smoke(c.World, there + Vector3.Up, 1.0f, C("#2a1a3a", 0.7f));
                if (c.Target is { } t) { Effects.Slash(c.World, Chest(t), t - there, Dusk, 1.0f, 30, 0.3, 60); Effects.Pop(c.World, Chest(t), Dusk, 0.7f, 18); }
            });
        });

        // The wizard's Elemental Blast: a circle drawn in the air, a disc of runes and an orb flung down it, and where it
        // lands a circle on the ground that pulls in and blows out, in the wizard's element.
        Add("Wizard/blast", 2.2, c =>
        {
            var col = Effects.Of(c.Kind);
            var to = Chest(c.Aim);
            var seconds = Flight(c.Hand, to, 32, 0.25, 0.7);
            Effects.Runes(c.World, c.Hand, 0.8f, col, 0.5, 8, 200, c.Forward);
            Effects.Fly(c.World, c.Hand, to, Shape.Rune, col, 0.45f, seconds);
            Effects.Fly(c.World, c.Hand, to, Shape.Orb, col, 0.3f, seconds, light: true);
            After(c, seconds, () =>
            {
                Effects.Runes(c.World, c.Aim, 4.5f, col, 0.5, 12, -120);
                Effects.Vortex(c.World, c.Aim, 3.5f, col, 0.25, true, 1, 50);
            });
            After(c, seconds + 0.25, () =>
            {
                Effects.Burst(c.World, to, c.Kind, 3.5f);
                switch (c.Kind)
                {
                    case DamageKind.Fire: Effects.FireRing(c.World, c.Aim, 5, col, 0.6); Effects.Crater(c.World, c.Aim, 3, col); break;
                    case DamageKind.Frost: Effects.Spikes(c.World, c.Aim, 4, 12, Effects.Spike.Ice, 1.4, 1.6f); break;
                    case DamageKind.Shock:
                        for (var i = 0; i < 6; i++) Effects.Lightning(c.World, to, Chest(c.Aim + new Vector3(Mathf.Cos(i * 1.05f), 0, Mathf.Sin(i * 1.05f)) * 4.5f), col, 0.35, 0.05f);
                        break;
                    default: Effects.Shockwave(c.World, c.Aim, 5, col, 0.5); break;
                }
                Effects.Shockwave(c.World, c.Aim, 5.5f, col, 0.5, dust: c.Kind != DamageKind.Frost);
            });
        });

        // The druid's Wrath of the Wild: nothing leaves their hand; the weather itself comes down on the foe. A storm cloud
        // gathers; fire bursts up out of the ground, or hail comes down, or lightning strikes out of the cloud.
        Add("Stormdruid/blast", 2.4, c =>
        {
            var col = Effects.Of(c.Kind);
            var at = c.Aim;
            Effects.Vortex(c.World, c.Feet, 0.9f, Leaf, 0.5, false, 3, 30, 0.14f);
            Effects.Cloud(c.World, at + Vector3.Up * 10, 4.5f, c.Kind == DamageKind.Fire ? new Color(0.25f, 0.18f, 0.15f, 0.55f) : new Color(0.3f, 0.32f, 0.38f, 0.6f), 2.2);
            switch (c.Kind)
            {
                case DamageKind.Fire:
                    After(c, 0.3, () =>
                    {
                        Effects.Crater(c.World, at, 3.5f, col);
                        Effects.Cone(c.World, at, Vector3.Up, DamageKind.Fire, 7);
                        Effects.FireRing(c.World, at, 4, col, 0.5);
                        Shake(at, 0.15f, 0.3);
                    });
                    break;
                case DamageKind.Frost:
                    for (var i = 0; i < 12; i++)
                    {
                        var spot = Within(at, 4);
                        After(c, 0.25 + i * 0.05, () => Effects.Fly(c.World, spot + new Vector3(Rng.RandfRange(-1, 1), 10, Rng.RandfRange(-1, 1)), spot, Shape.IceSpear, col, 0.16f, 0.3, 0, () => Effects.Pop(c.World, spot + Vector3.Up * 0.2f, col, 0.6f, 10)));
                    }
                    After(c, 0.6, () => { Effects.Spikes(c.World, at, 2.5f, 6, Effects.Spike.Ice, 1.0, 1.1f); Sound.At("magic/frost_shatter", at, 0); });
                    break;
                case DamageKind.Shock:
                    for (var i = 0; i < 4; i++)
                    {
                        var spot = i == 0 ? at : Within(at, 3.5f);
                        After(c, 0.25 + i * 0.12, () => { Effects.Lightning(c.World, spot + Vector3.Up * 10, spot, col, 0.3, 0.12f); Effects.Pop(c.World, spot + Vector3.Up * 0.3f, col, 1, 16); });
                    }
                    After(c, 0.25, () => { Effects.Shockwave(c.World, at, 5, col, 0.5); Sound.At("magic/thunder", at, 0, range: 80); });
                    break;
                default:
                    After(c, 0.3, () => { Effects.Spikes(c.World, at, 3.5f, 12, Effects.Spike.Thorn, 1.2, 1.6f); Effects.Burst(c.World, Chest(at), DamageKind.Poison, 3); });
                    break;
            }
        });

        // The warlock's Drain Life: a writhing green rope of stolen life from the foe to the hand, grinning skulls carried along it.
        Add("Warlock/drain_life", 1.8, c =>
        {
            var from = Chest(c.Aim);
            var caster = c.Caster;
            var hand = c.Hand - c.Feet;
            Effects.Tether(c.World, () => from, () => Alive(caster) ? caster.GlobalPosition + hand : c.Hand, Venom, 1.1, 0.08f);
            Effects.Vortex(c.World, c.Aim, 0.9f, Dusk, 0.8, true, 2, 30, 0.15f);
            for (var i = 0; i < 4; i++)
                After(c, 0.1 + i * 0.18, () => Effects.Fly(c.World, from, Alive(caster) ? caster.GlobalPosition + hand : c.Hand, Shape.Skull, Dusk, 0.16f, 0.45, 0.6f));
            After(c, 0.9, () => { if (Alive(caster)) Effects.Rise(caster, DamageKind.Poison, 1.6f, Venom); });
            Sound.At("magic/poison", from, -2, 0.7f);
        });

        // The spiritcaller's Soul Tether: a pale chain of light, wisps of the foe's spirit drifting down it, its ghost lifting out of it.
        Add("Spiritcaller/drain_life", 1.8, c =>
        {
            var from = Chest(c.Aim);
            var caster = c.Caster;
            var hand = c.Hand - c.Feet;
            Effects.Tether(c.World, () => from, () => Alive(caster) ? caster.GlobalPosition + hand : c.Hand, Ghost, 1.1, 0.05f);
            var ghost = Effects.Ghost(c.World, c.Aim, -c.Forward, Ghost, 1.8f, 1.0);
            ghost.CreateTween().TweenProperty(ghost, "global_position", c.Aim + Vector3.Up * 1.5f, 1.0);
            for (var i = 0; i < 5; i++)
                After(c, 0.1 + i * 0.15, () => Effects.Fly(c.World, from, Alive(caster) ? caster.GlobalPosition + hand : c.Hand, Shape.Wisp, Ghost, 0.12f, 0.5, 0.4f));
            Effects.Pop(c.World, from, Ice, 0.8f);
            Sound.At("magic/frost_cast", from, -2, 0.6f);
        });

        // The sorcerer's Chain Lightning: a thick crackling bolt jumping foe to foe, each one lit up as it's struck.
        Add("chain_lightning", 1.2, c =>
        {
            var col = Effects.Of(DamageKind.Shock);
            var points = new List<Vector3> { c.Hand };
            points.AddRange(c.Hit.Select(Chest));
            if (points.Count == 1) points.Add(Chest(c.Aim));
            Effects.Runes(c.World, c.Hand, 0.6f, col, 0.35, 6, 300, c.Forward);
            Effects.Lash(c.World, points, col, 0.07, 0.1f);
            Effects.Lash(c.World, points, C("#ffffff"), 0.07, 0.03f);
            for (var i = 1; i < points.Count; i++)
            {
                var at = points[i];
                After(c, (i - 1) * 0.07, () => { Effects.Pop(c.World, at, col, 0.9f, 18); Sound.At("magic/shock", at, -4, 0.9f + Rng.Randf() * 0.3f); });
            }
        });

        // The poet's Rousing Ode: a golden song, and words of light rising off the poet like sparks off a fire.
        Add("rousing_ode", 2.4, c =>
        {
            Effects.Song(c.World, c.Feet, Effects.Of(DamageKind.Sun), 6, 8);
            Effects.Rays(c.World, Chest(c.Feet) + Vector3.Up * 0.4f, Sun, 2.5f, 10, 1.0);
            for (var i = 0; i < 6; i++)
            {
                var a = i * Mathf.Tau / 6;
                var to = Chest(c.Feet) + new Vector3(Mathf.Cos(a) * 2.2f, 1.8f + Rng.Randf(), Mathf.Sin(a) * 2.2f);
                After(c, i * 0.07, () => Effects.Fly(c.World, Chest(c.Feet), to, Shape.Word, Sun, 0.5f, 0.6, 0.4f));
            }
        });

        // The scribe's Glyph of Warding: a rune thrown from the quill, the glyph written under the foe, and a column of light when it goes.
        Add("glyph", 2.4, c =>
        {
            var col = Effects.Of(DamageKind.Shock);
            Effects.Runes(c.World, c.Hand, 0.5f, ClassColour("Scribe"), 0.35, 6, 200, c.Forward);
            Effects.Fly(c.World, c.Hand, Chest(c.Aim), Shape.Rune, ClassColour("Scribe"), 0.3f, 0.25);
            Effects.Glyph(c.World, c.Aim, col, 4, 0.8, DamageKind.Shock);
            After(c, 0.8, () => Effects.Beam(c.World, c.Aim, c.Aim + Vector3.Up * 7, ClassColour("Scribe"), 0.7f, 0.45));
        });

        // The musician's Thunderous Chord: the wave of sound, the ground thrown up under it, a flash and a jolt.
        Add("thunder_chord", 1.6, c =>
        {
            Effects.Wave(c.World, c.Hand, c.Forward, c.Colour, Math.Max(6, c.Radius));
            Effects.Shockwave(c.World, c.Feet + c.Forward * c.Radius * 0.5f, c.Radius * 0.6f, c.Colour, 0.5);
            Effects.Rays(c.World, c.Hand, c.Colour, 1.5f, 8, 0.3);
            Shake(c.Feet, 0.12f, 0.25);
        });

        // The alchemist's Hazard Flask: a flask turning end over end, smashed where it lands into a bubbling pool of the element.
        Add("hazard_flask", 2.6, c =>
        {
            var col = Effects.Of(c.Kind);
            var to = c.Aim + Vector3.Up * 0.3f;
            Effects.Fly(c.World, c.Hand, to, Shape.Flask, col, 0.14f, 0.5, 1.2f, () =>
            {
                Effects.Pop(c.World, to, C("#e8f4ff"), 0.6f, 20);
                Effects.Burst(c.World, to, c.Kind, 2);
                Effects.Crater(c.World, c.Aim, 3.2f, col, 6, false);
                Effects.Vortex(c.World, c.Aim, 1.8f, col, 1.6, false, 1.5f, 24, 0.14f);
                Sound.At("melee/hit_metal", to, -4, 2.2f);
            });
        });

        // The aeronaut's Anchor Shot: a beam of ether down the line, an anchor-sign burned into the ground, chains of light holding the foe down.
        Add("anchor", 1.8, c =>
        {
            var col = ClassColour("EtherAeronaut");
            var at = Chest(c.Aim);
            Effects.Beam(c.World, c.Hand, at, col, 0.08f, 0.35);
            Effects.Lightning(c.World, c.Hand, at, col, 0.3, 0.04f);
            After(c, 0.12, () =>
            {
                Effects.Runes(c.World, c.Aim, 1.8f, col, 1.4, 4, 45);
                for (var i = 0; i < 4; i++)
                {
                    var a = i * Mathf.Tau / 4 + 0.4f;
                    Effects.Beam(c.World, c.Aim + new Vector3(Mathf.Cos(a), 0.05f, Mathf.Sin(a)) * 1.6f, at, col, 0.04f, 1.2);
                }
                Effects.Pop(c.World, at, col, 0.8f, 18);
                Sound.At("melee/hit_metal", at, -2, 0.7f);
            });
            Sound.At("magic/shock", c.Hand, -4, 0.8f);
        });

        // The saboteur's Smoke Caltrops: a low brown smoke rolling out, and iron caltrops scattering across the ground in it.
        Add("caltrops", 3.0, c =>
        {
            Effects.Smoke(c.World, c.Feet + Vector3.Up * 0.4f, Math.Max(2, c.Radius * 0.55f), new Color(0.5f, 0.45f, 0.38f, 0.65f));
            Effects.Scatter(c.World, c.Feet, Math.Max(2.5f, c.Radius * 0.8f), 14, 2.2);
            Effects.Shockwave(c.World, c.Feet, Math.Max(3, c.Radius), C("#ff9a40"), 0.4, tall: 0.3f);
            Sound.At("melee/hit_metal", c.Feet, -6, 1.4f);
        });
    }

    static void Limits()
    {
        // The martial artist's Guardian Spirit (the spirit is its own): a lotus of gold at their feet, light breaking behind them where it rises.
        Add("hundred_fists", 1.6, c =>
        {
            Effects.Runes(c.World, c.Feet, 3, Gold, 1.2, 16, 120);
            Effects.Rays(c.World, c.Feet - c.Forward * 2.4f + Vector3.Up * 6, Gold, 5, 16, 1.2);
            Effects.Shockwave(c.World, c.Feet, 6, Gold, 0.6);
        });

        // The barbarian's Berserker Rage: flame whirling up round them, the ground cracking under their feet, a roar that shakes it.
        Add("whirlwind", 2.0, c =>
        {
            Effects.Vortex(c.World, c.Feet, 1.3f, C("#ff4a20"), 1.4, false, 5, 100, 0.3f);
            Effects.Crater(c.World, c.Feet, 2.5f, C("#ff3a1a"));
            Effects.Shockwave(c.World, c.Feet, 7, C("#ff4a32"), 0.6, tall: 2);
            Effects.Rays(c.World, Chest(c.Feet), C("#ff6a3a"), 2.5f, 10, 0.6);
            Sound.At("magic/fire_boom", c.Feet, 2, 0.45f, 60);
            Shake(c.Feet, 0.3f, 0.5);
        });

        // The paladin's Divine Judgement: a great sword of light plunges out of the sky before them; where it strikes the ground, light runs out over everything.
        Add("judgement", 2.8, c =>
        {
            var at = c.Feet + c.Forward * 3;
            Effects.Sword(c.World, at, C("#fff0a0"), 1, 0.35, 1.2);
            After(c, 0.35, () =>
            {
                Effects.Shockwave(c.World, at, Math.Max(8, c.Radius), Sun, 0.7, tall: 2.5f);
                Effects.Rays(c.World, at + Vector3.Up, Sun, 5, 18, 1.0);
                Effects.Crater(c.World, at, 3, Sun);
                Effects.Burst(c.World, at + Vector3.Up * 0.5f, DamageKind.Sun, 2);
                Effects.Beam(c.World, c.Feet + Vector3.Up * 18, c.Feet, Sun, 1.2f, 0.8);
                Shake(at, 0.4f, 0.5);
            });
        });

        // The ranger's Rain of Bolts: a dark cloud of them overhead, then they come down, and stand in the ground where they fell.
        Add("rain_of_bolts", 2.8, c =>
        {
            var at = c.Aim;
            Effects.Cloud(c.World, at + Vector3.Up * 14, 5, new Color(0.25f, 0.24f, 0.22f, 0.55f), 1.6);
            Sound.At("melee/bow", c.Hand, 0, 0.8f);
            for (var i = 0; i < 18; i++)
            {
                var spot = i < 3 && c.Hit.Count > i ? c.Hit[i] : Within(at, 5);
                var from = spot + new Vector3(Rng.RandfRange(-3, 3), 22, Rng.RandfRange(-3, 3));
                After(c, 0.2 + i * 0.05, () => Effects.Fly(c.World, from, spot, Shape.Arrow, Leaf, 1, 0.32, 0, () =>
                {
                    Effects.Stuck(c.World, spot, spot - from, Leaf, 2);
                    Effects.Pop(c.World, spot + Vector3.Up * 0.2f, C("#b0a080"), 0.4f, 8);
                    if (Rng.Randf() < 0.3f) Sound.At("melee/arrow_hit", spot, -4);
                }));
            }
        });

        // The thief's Grand Heist: a spinning ring of golden cuts round them, and every foe's coin pouring into their hands.
        Add("grand_heist", 2.2, c =>
        {
            var chest = Chest(c.Feet);
            for (var k = 0; k < 3; k++) { var roll = k * 120f; After(c, k * 0.06, () => Effects.Slash(c.World, chest, c.Forward, C("#ffcc33"), 2.4f, roll, 0.35, 120, 0.06f)); }
            Effects.Shockwave(c.World, c.Feet, Math.Max(5, c.Radius), Gold, 0.5, tall: 0.6f);
            foreach (var foe in HitOrRound(c, 4, 4))
                for (var i = 0; i < 6; i++)
                {
                    var from = Chest(foe) + new Vector3(Rng.RandfRange(-0.3f, 0.3f), Rng.RandfRange(-0.2f, 0.4f), Rng.RandfRange(-0.3f, 0.3f));
                    After(c, 0.15 + i * 0.06, () => Effects.Fly(c.World, from, Alive(c.Caster) ? Chest(c.Caster.GlobalPosition) : chest, Shape.Coin, Gold, 0.09f, 0.55, 1.2f));
                }
            After(c, 0.8, () => { Effects.Rays(c.World, chest, Gold, 2, 10, 0.5); Effects.Pop(c.World, chest, Gold, 1, 24); Sound.At("melee/hit_metal", chest, -2, 1.9f); });
            Sound.At("melee/swing", chest, 0, 0.8f);
        });

        // The assassin's Death Mark: a crimson sign hangs over the foe, a skull in a turning ring; then a great cross cut, and the sign shatters.
        Add("death_mark", 1.8, c =>
        {
            var at = Chest(c.Aim);
            Effects.Sigil(c.World, c.Aim + Vector3.Up * 2.7f, Blood, 0.45);
            After(c, 0.55, () =>
            {
                Effects.Slash(c.World, at, c.Forward, Blood, 1.6f, 45, 0.35, 30, 0.09f);
                Effects.Slash(c.World, at, c.Forward, Blood, 1.6f, -45, 0.35, -30, 0.09f);
                Effects.Pop(c.World, at, Blood, 1.2f, 30);
                Effects.Blaze(c.World, at, Blood, 5, 8, 0.5);
                Sound.At("melee/crit", at, 2);
                Shake(at, 0.3f, 0.35);
            });
        });

        // The wizard's Meteor: a ring of warning on the ground, then a burning rock comes down out of the sky trailing fire
        // and smoke, and where it strikes: a crater, a ring of fire, a shockwave, the ground shaking.
        Add("meteor", 2.6, c =>
        {
            var at = c.Aim;
            Effects.Runes(c.World, at, 5, Ember, 0.9, 10, 90);
            Effects.Fly(c.World, at + new Vector3(10, 40, 10), at + Vector3.Up * 0.5f, Shape.Rock, Ember, 1.2f, 0.9, 0, () =>
            {
                Effects.Crater(c.World, at, 6, Ember, 6);
                Effects.Burst(c.World, at + Vector3.Up, DamageKind.Fire, 5);
                Effects.FireRing(c.World, at, 8, Ember, 0.8);
                Effects.Shockwave(c.World, at, 10, C("#ffb060"), 0.7, tall: 2.5f);
                Effects.Blaze(c.World, at + Vector3.Up * 2, Ember, 10, 30, 1.0);
                Sound.At("magic/fire_boom", at, 4, 0.5f, 90);
                Shake(at, 0.6f, 0.8);
            }, light: true);
            Sound.At("magic/fire_cast", at + Vector3.Up * 20, 0, 0.5f, 90);
        });

        // The warlock's Soul Harvest: a dark swirl drawn in round them, and out of every foe a grinning skull, flying to them.
        Add("soul_harvest", 2.6, c =>
        {
            Effects.Vortex(c.World, c.Feet, 3, Dusk, 1.4, true, 2, 80);
            Effects.Runes(c.World, c.Feet, 2.5f, Dusk, 1.3, 9, -140);
            var i = 0;
            foreach (var foe in HitOrRound(c, 5, 6))
            {
                var from = Chest(foe);
                var ghost = Effects.Ghost(c.World, foe, c.Feet - foe, Venom, 1.8f, 0.8);
                ghost.CreateTween().TweenProperty(ghost, "global_position", foe + Vector3.Up, 0.8);
                After(c, 0.25 + i++ * 0.1, () => Effects.Fly(c.World, from + Vector3.Up, Alive(c.Caster) ? Chest(c.Caster.GlobalPosition) : Chest(c.Feet), Shape.Skull, Venom, 0.22f, 0.7, 1.5f));
            }
            After(c, 1.1, () => { if (Alive(c.Caster)) Effects.Rise(c.Caster, DamageKind.Poison, 2, Venom); });
            Sound.At("magic/poison", c.Feet, 0, 0.5f);
        });

        // The sorcerer's Dragonfire: a draconic seal before their hands, wings of fire unfolding from their back, and the fire pouring out.
        Add("dragonfire", 2.2, c =>
        {
            Effects.Runes(c.World, c.Hand, 1.1f, Ember, 1.0, 10, 360, c.Forward);
            Effects.Wings(c.World, c.Feet + Vector3.Up * 1.2f - c.Forward * 0.3f, c.Forward, C("#ff6a1a"), 2.6f, 1.0);
            Effects.Cone(c.World, c.Hand, c.Forward, DamageKind.Fire, Math.Max(8, c.Radius));
            Shake(c.Feet, 0.2f, 0.8);
        });

        // The poet's Epic of Ages: a great golden book opens over them, its pages fly to every foe, and the song goes out.
        Add("epic_of_ages", 3.0, c =>
        {
            var book = c.Feet + Vector3.Up * 4.5f;
            Effects.Tome(c.World, book, Sun, 1.3f, 2.4);
            Effects.Song(c.World, c.Feet, Sun, Math.Max(6, c.Radius), 12);
            Effects.Rays(c.World, book, Sun, 4, 14, 1.4);
            var i = 0;
            foreach (var foe in HitOrRound(c, 6, 6))
            {
                var to = Chest(foe);
                After(c, 0.4 + i++ * 0.08, () => Effects.Fly(c.World, book, to, Shape.Page, Sun, 0.5f, 0.6, 0.8f, () => Effects.Pop(c.World, to, Sun, 0.8f, 14)));
            }
            After(c, 1.0, () => Effects.Shockwave(c.World, c.Feet, Math.Max(8, c.Radius), Sun, 0.7, dust: false, tall: 2));
        });

        // The scribe's Words of Unmaking: two circles of runes turning against each other, the words torn up out of every
        // foe, a drawing-in, and then it all comes undone at once.
        Add("unmaking", 2.2, c =>
        {
            var r = Math.Max(6, c.Radius);
            Effects.Runes(c.World, c.Feet, r, c.Colour, 0.6, 20, 160);
            Effects.Runes(c.World, c.Feet, r * 0.6f, C("#2a3a8a"), 0.6, 12, -200);
            Effects.Vortex(c.World, c.Feet, r * 0.5f, c.Colour, 0.5, true, 2, 60);
            foreach (var foe in HitOrRound(c, 5, r * 0.6f))
            {
                var from = Chest(foe);
                for (var k = 0; k < 2; k++) Effects.Fly(c.World, from, from + new Vector3(Rng.RandfRange(-1, 1), 3, Rng.RandfRange(-1, 1)), Shape.Word, c.Colour, 0.4f, 0.6, 0.3f);
                After(c, 0.5, () => { Effects.Beam(c.World, from - Vector3.Up, from + Vector3.Up * 4, c.Colour, 0.35f, 0.35); Effects.Pop(c.World, from, c.Colour, 0.9f); });
            }
            After(c, 0.5, () => { Effects.Shockwave(c.World, c.Feet, r, c.Colour, 0.5, tall: 2); Effects.Blaze(c.World, Chest(c.Feet), c.Colour, 6, r * 2, 0.6); Shake(c.Feet, 0.25f, 0.35); });
        });

        // The musician's Crescendo: three beats, each bigger than the last; walls of sound go out, the ground shakes harder each time, and the last one blazes.
        Add("crescendo", 2.0, c =>
        {
            var r = Math.Max(6, c.Radius);
            for (var beat = 0; beat < 3; beat++)
            {
                var b = beat;
                After(c, b * 0.45, () =>
                {
                    var at = Alive(c.Caster) ? c.Caster.GlobalPosition : c.Feet;
                    Effects.Song(c.World, at, c.Colour, r * (0.5f + b * 0.25f), 3 + b * 3);
                    Effects.Shockwave(c.World, at, r * (0.5f + b * 0.25f), c.Colour, 0.5, tall: 1 + b * 0.8f);
                    Shake(at, 0.1f + b * 0.12f, 0.3);
                    if (b == 2) { Effects.Rays(c.World, Chest(at), c.Colour, 4, 16, 0.7); Effects.Blaze(c.World, Chest(at), c.Colour, 7, r * 2, 0.7); }
                });
            }
        });

        // The alchemist's Reagent Storm: every vial on the belt thrown up at once, every colour, coming down on every foe.
        Add("reagent_storm", 2.4, c =>
        {
            var colours = new[] { Effects.Of(c.Kind), Ember, Ice, Venom, Violet };
            Effects.Vortex(c.World, c.Feet, 1.2f, Effects.Of(c.Kind), 0.6, false, 4, 40);
            var spots = HitOrRound(c, 6, 5).ToList();
            for (var i = spots.Count; i < 8; i++) spots.Add(Within(c.Feet, Math.Max(4, c.Radius * 0.8f)));
            for (var i = 0; i < spots.Count; i++)
            {
                var (to, col) = (spots[i] + Vector3.Up * 0.3f, colours[i % colours.Length]);
                After(c, i * 0.05, () => Effects.Fly(c.World, Chest(c.Feet) + Vector3.Up * 0.5f, to, Shape.Flask, col, 0.13f, 0.6, 3, () =>
                {
                    Effects.Pop(c.World, to, col, 1.1f, 18);
                    Effects.Crater(c.World, to, 1.6f, col, 3, false);
                }));
            }
            After(c, 0.65, () => Sound.At("magic/poison", c.Feet, 0, 0.8f));
        });

        // The aeronaut's Overdrive: brass cogs wheeling round them, steam roaring off them, arcs of ether jumping, a rush of wind.
        Add("overdrive", 2.0, c =>
        {
            var col = ClassColour("EtherAeronaut");
            Effects.Cogs(c.Caster, col, 1.8);
            Effects.Gust(c.Caster, col, 1.6);
            for (var i = 0; i < 4; i++)
            {
                var a = i * Mathf.Tau / 4 + 0.6f;
                Effects.Steam(c.World, Chest(c.Feet), new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)), 2, 0.6);
                After(c, i * 0.1, () => Effects.Lightning(c.World, Chest(c.Feet), Chest(c.Feet) + new Vector3(Mathf.Cos(a + 1), Rng.RandfRange(-0.5f, 1), Mathf.Sin(a + 1)) * 2.2f, col, 0.25, 0.04f));
            }
            Effects.Shockwave(c.World, c.Feet, 4, col, 0.5);
            Sound.At("magic/shock", c.Feet, 0, 0.6f);
        });

        // The druid's Elemental Form: the element whirls up round them as they become it: rock thrust up, flame,
        // lightning out of the sky, water pouring round, ice.
        Add("heart_of_the_storm", 2.6, c =>
        {
            var col = c.Colour;
            Effects.Vortex(c.World, c.Feet, 1.6f, col, 1.4, false, 6, 110, 0.3f);
            Effects.Shockwave(c.World, c.Feet, 6, col, 0.6, tall: 2);
            switch (c.Variant)
            {
                case "earth": Effects.Spikes(c.World, c.Feet, 3, 12, Effects.Spike.Rock, 1.6, 2); Effects.Crater(c.World, c.Feet, 3, C("#c0a070")); Shake(c.Feet, 0.3f, 0.5); break;
                case "fire": Effects.FireRing(c.World, c.Feet, 5, col, 0.7); Effects.Cone(c.World, c.Feet, Vector3.Up, DamageKind.Fire, 6); break;
                case "storm":
                    for (var i = 0; i < 4; i++) { var spot = c.Feet + new Vector3(Mathf.Cos(i * 1.6f), 0, Mathf.Sin(i * 1.6f)) * 1.5f; After(c, i * 0.12, () => Effects.Lightning(c.World, spot + Vector3.Up * 14, spot, col, 0.3, 0.12f)); }
                    Sound.At("magic/thunder", c.Feet, 0, range: 80);
                    break;
                case "water": Effects.Vortex(c.World, c.Feet, 2.2f, C("#e0f4ff"), 1.2, true, 4, 60, 0.22f); Effects.Smoke(c.World, c.Feet + Vector3.Up, 2, new Color(0.6f, 0.8f, 0.95f, 0.5f)); break;
                default: Effects.Spikes(c.World, c.Feet, 3, 12, Effects.Spike.Ice, 1.6, 2); Sound.At("magic/frost_shatter", c.Feet, 0); break;
            }
        });

        // The shapeshifter's Half-Form: leaves and dust whirled up, the beast's claws raked through the air, a roar that shoves the air out.
        Add("half_form", 2.0, c =>
        {
            Effects.Vortex(c.World, c.Feet, 1.4f, Leaf, 1.0, false, 4, 70, 0.22f);
            for (var k = -1; k <= 1; k++) Effects.Slash(c.World, Chest(c.Feet) + c.Forward * 1.2f + c.Side * k * 0.3f, c.Forward, C("#e8f0c0"), 1.1f, 70, 0.35, 60, 0.07f);
            Effects.Shockwave(c.World, c.Feet, 6, C("#a08a5a"), 0.6, tall: 1.6f);
            Sound.At("magic/fire_boom", c.Feet, -2, 0.4f);
            Shake(c.Feet, 0.2f, 0.4);
        });

        // The spiritcaller's The Pack Returns: a ring of frost at their feet, and wolves of cold light bounding out to every foe.
        Add("pack_returns", 2.6, c =>
        {
            Effects.Runes(c.World, c.Feet, 2.5f, Ice, 1.4, 10, 120);
            Effects.Smoke(c.World, c.Feet + Vector3.Up * 0.5f, 2.5f, new Color(0.85f, 0.93f, 1, 0.45f));
            var marks = HitOrRound(c, 5, Math.Max(5, c.Radius * 0.7f));
            for (var i = 0; i < Math.Max(5, marks.Count); i++)
            {
                var to = marks[i % marks.Count];
                var start = c.Feet + new Vector3(Mathf.Cos(i * 1.3f), 0, Mathf.Sin(i * 1.3f)) * 1.2f;
                After(c, i * 0.08, () => Effects.Bound(c.World, start, to, Ghost, 1.1f, 0.7));
                After(c, 0.7 + i * 0.08, () => Effects.Pop(c.World, Chest(to), Ice, 0.9f, 16));
            }
            After(c, 0.7, () => Effects.Shockwave(c.World, c.Feet, Math.Max(8, c.Radius), Ice, 0.6));
            Sound.At("magic/frost_cast", c.Feet, 2, 0.55f, 60);
        });

        // The saboteur's Demolition: charges tossed out round them, a fizzing pause, each going off in turn, then the big one.
        Add("demolition", 2.6, c =>
        {
            var spots = Enumerable.Range(0, 5).Select(i => c.Feet + new Vector3(Mathf.Cos(i * Mathf.Tau / 5 + 0.3f), 0, Mathf.Sin(i * Mathf.Tau / 5 + 0.3f)) * Math.Max(3, c.Radius * 0.45f)).ToList();
            for (var i = 0; i < spots.Count; i++)
            {
                var at = spots[i];
                Effects.Fly(c.World, Chest(c.Feet), at + Vector3.Up * 0.25f, Shape.Bomb, Ember, 0.22f, 0.35, 1);
                After(c, 0.6 + i * 0.08, () => { Effects.Burst(c.World, at + Vector3.Up * 0.4f, DamageKind.Fire, 1.8f); Effects.Crater(c.World, at, 1.5f, Ember, 4); });
            }
            After(c, 1.05, () =>
            {
                Effects.Burst(c.World, Chest(c.Feet), DamageKind.Fire, 4);
                Effects.Shockwave(c.World, c.Feet, Math.Max(8, c.Radius), C("#ffb060"), 0.6, tall: 2);
                Effects.Smoke(c.World, c.Feet + Vector3.Up * 2, 4, new Color(0.25f, 0.23f, 0.22f, 0.7f));
                Shake(c.Feet, 0.5f, 0.7);
            });
        });
    }

    static void Levelled()
    {
        // ---- the strikes ----
        Add("rising_kick", 1.0, c =>
        {
            var at = Chest(c.Aim);
            Effects.Slash(c.World, at, c.Forward, Gold, 1.2f, 90, 0.3, -110, 0.1f);
            Effects.Ghost(c.World, c.Feet, c.Forward, Gold, 1.8f, 0.3);
            Effects.Pop(c.World, at + Vector3.Up * 0.5f, Gold, 0.7f);
            Effects.Shockwave(c.World, c.Aim, 1.8f, Gold, 0.35, tall: 0.4f);
        });
        Add("skull_splitter", 1.2, c =>
        {
            var at = Chest(c.Aim) + Vector3.Up * 0.3f;
            Effects.Slash(c.World, at, c.Forward, C("#ff4a32"), 1.4f, 90, 0.3, 120, 0.12f);
            Effects.Crater(c.World, c.Aim, 1.3f, C("#ff4a32"), 3);
            Sound.At("melee/hit_bone", at, -2, 0.8f);
            Shake(at, 0.15f, 0.2);
        });
        Add("hammer_of_dawn", 1.3, c =>
        {
            var at = Chest(c.Aim);
            Effects.Fly(c.World, at + Vector3.Up * 4, at + Vector3.Up * 0.3f, Shape.Hammer, Sun, 0.3f, 0.18, 0, () =>
            {
                Effects.Rays(c.World, at, Sun, 2.2f, 10, 0.5);
                Effects.Shockwave(c.World, c.Aim, 3, Sun, 0.4);
                Effects.Pop(c.World, at, Sun, 1);
                Sound.At("magic/holy", at, -2, 0.8f);
            });
        });
        Add("piercing_arrow", 1.0, c =>
        {
            var at = Chest(c.Aim);
            var beyond = at + (at - c.Hand).Normalized() * 10;
            Effects.Fly(c.World, c.Hand, beyond, Shape.Arrow, Leaf, 1, Flight(c.Hand, beyond, 70));
            Effects.Beam(c.World, c.Hand, beyond, C("#e0ffe0"), 0.04f, 0.3);
            After(c, Flight(c.Hand, at, 70), () => Effects.Pop(c.World, at, Leaf, 0.7f, 16));
            Sound.At("melee/bow", c.Hand, 0, 0.8f);
        });
        Add("cheap_shot", 1.6, c =>
        {
            var at = Chest(c.Aim) - Vector3.Up * 0.5f;
            Effects.Slash(c.World, at, c.Forward, C("#ffcc33"), 0.8f, -10, 0.2, 40, 0.08f);
            Effects.Dizzy(c.World, c.Aim + Vector3.Up * 2.1f, C("#ffe060"), 1.4);
        });
        Add("hamstring", 1.2, c =>
        {
            var at = c.Aim + Vector3.Up * 0.4f;
            Effects.Slash(c.World, at, c.Forward, Venom, 0.8f, 10, 0.25, 50, 0.08f);
            Effects.Burst(c.World, at, DamageKind.Poison, 0.7f);
        });
        Add("frost_lance", 1.6, c =>
        {
            var at = Chest(c.Aim);
            var seconds = Flight(c.Hand, at, 45);
            Sound.At("magic/frost_cast", c.Hand, -2);
            Effects.Fly(c.World, c.Hand, at, Shape.IceSpear, Ice, 0.35f, seconds, 0, () =>
            {
                Effects.Spikes(c.World, c.Aim, 1.4f, 7, Effects.Spike.Ice, 1.0, 1.2f);
                Effects.Burst(c.World, at, DamageKind.Frost, 1.4f);
            }, light: true);
        });
        Add("hex_bolt", 1.3, c =>
        {
            var at = Chest(c.Aim);
            Effects.Fly(c.World, c.Hand, at, Shape.Skull, C("#b07aff"), 0.22f, Flight(c.Hand, at, 32), 0, () =>
            {
                Effects.Runes(c.World, c.Aim, 1.3f, C("#b07aff"), 0.6, 6, 200);
                Effects.Pop(c.World, at, C("#b07aff"), 0.9f, 18);
                Sound.At("magic/shock", at, -4, 0.6f);
            });
        });
        Add("arc_lash", 1.0, c =>
        {
            var at = Chest(c.Aim);
            var bend = c.Side * Math.Min(3, c.Hand.DistanceTo(at) * 0.3f);
            var points = Enumerable.Range(0, 7).Select(i => { var k = i / 6f; return c.Hand.Lerp(at, k) + bend * 4 * k * (1 - k); }).ToList();
            Effects.Lash(c.World, points, Violet, 0.02, 0.08f);
            After(c, 0.12, () => { Effects.Pop(c.World, at, Violet, 0.9f, 18); Sound.At("magic/shock", at, -2, 1.2f); });
        });
        Add("cutting_verse", 1.2, c =>
        {
            var at = Chest(c.Aim);
            Sound.At("bard/chant", c.Hand, -6, 1.3f);
            for (var i = 0; i < 3; i++)
            {
                var start = c.Hand + c.Side * (i - 1) * 0.4f;
                After(c, i * 0.08, () => Effects.Fly(c.World, start, at, Shape.Word, ClassColour("Poet"), 0.45f, Flight(start, at, 30), 0, () => Effects.Slash(c.World, at, c.Forward, ClassColour("Poet"), 0.6f, Rng.RandfRange(-60, 60), 0.2, 40, 0.06f)));
            }
        });
        Add("word_of_binding", 1.8, c =>
        {
            var at = Chest(c.Aim);
            Sound.At("bard/quill", c.Hand, -2);
            Effects.Fly(c.World, c.Hand, at, Shape.Rune, Sun, 0.35f, Flight(c.Hand, at, 30), 0, () => { Effects.Bind(c.World, c.Aim, Sun, 1.2); Effects.Pop(c.World, at, Sun, 0.7f); });
        });
        Add("sharp_note", 1.2, c =>
        {
            var at = Chest(c.Aim);
            Sound.At("bard/lute", c.Hand, -2, 2);
            Effects.Fly(c.World, c.Hand, at, Shape.Note, ClassColour("Musician"), 0.3f, Flight(c.Hand, at, 30), 0, () =>
            {
                Effects.Wave(c.World, at - c.Forward * 0.5f, c.Forward, ClassColour("Musician"), 2.5f);
                Effects.Pop(c.World, at, ClassColour("Musician"), 0.8f);
            });
        });
        Add("acid_flask", 2.2, c =>
        {
            var to = c.Aim + Vector3.Up * 0.3f;
            Effects.Fly(c.World, c.Hand, to, Shape.Flask, Venom, 0.13f, 0.45, 1, () =>
            {
                Effects.Pop(c.World, to, Venom, 0.8f, 18);
                Effects.Crater(c.World, c.Aim, 2, Venom, 4, false);
                Effects.Vortex(c.World, c.Aim, 1, Venom, 1.2, false, 1.2f, 20, 0.12f);
                Sound.At("magic/poison", to, -2, 1.4f);
            });
        });
        Add("ether_lance", 1.2, c =>
        {
            var col = ClassColour("EtherAeronaut");
            var at = Chest(c.Aim);
            Effects.Runes(c.World, c.Hand, 0.6f, col, 0.4, 6, 300, c.Forward);
            Effects.Beam(c.World, c.Hand, at, col, 0.25f, 0.5);
            Effects.Lightning(c.World, c.Hand, at, Colors.White, 0.4, 0.03f);
            Effects.Pop(c.World, at, col, 1, 20);
            Sound.At("magic/shock", c.Hand, -2, 0.7f);
            Shake(c.Hand, 0.1f, 0.2);
        });
        Add("thorn_lash", 1.6, c =>
        {
            Effects.Spikes(c.World, c.Feet + c.Forward * 0.8f, 0, 9, Effects.Spike.Thorn, 0.9, 1.3f, c.Aim);
            After(c, 0.35, () => { Effects.Spikes(c.World, c.Aim, 1.2f, 6, Effects.Spike.Thorn, 0.9, 1.8f); Effects.Pop(c.World, Chest(c.Aim), Leaf, 0.7f); });
            Sound.At("magic/poison", c.Aim, -4, 0.6f);
        });
        Add("rending_bite", 1.0, c =>
        {
            var at = Chest(c.Aim);
            Effects.Slash(c.World, at + Vector3.Up * 0.25f, c.Forward, C("#f8f0e0"), 0.7f, 0, 0.25, 30, 0.1f);
            Effects.Slash(c.World, at - Vector3.Up * 0.25f, c.Forward, C("#f8f0e0"), 0.7f, 180, 0.25, 30, 0.1f);
            Effects.Pop(c.World, at, Blood, 0.7f, 18);
        });
        Add("ghost_lance", 1.6, c =>
        {
            var at = Chest(c.Aim);
            Effects.Fly(c.World, c.Hand, at, Shape.Wisp, Ghost, 0.3f, Flight(c.Hand, at, 35), 0, () =>
            {
                Effects.Burst(c.World, at, DamageKind.Frost, 1.2f);
                var g = Effects.Ghost(c.World, c.Aim, -c.Forward, Ghost, 1.8f, 0.8);
                g.CreateTween().TweenProperty(g, "global_position", c.Aim + Vector3.Up * 1.4f, 0.8);
            }, light: true);
            Sound.At("magic/frost_cast", c.Hand, -2, 0.6f);
        });
        Add("shrapnel_shot", 1.0, c =>
        {
            var at = Chest(c.Aim);
            Effects.Smoke(c.World, c.Hand, 0.5f, new Color(0.5f, 0.45f, 0.4f, 0.6f));
            for (var i = 0; i < 10; i++)
            {
                var to = at + new Vector3(Rng.RandfRange(-1, 1), Rng.RandfRange(-0.6f, 0.8f), Rng.RandfRange(-1, 1));
                Effects.Fly(c.World, c.Hand, to, Shape.Orb, C("#ffb060"), 0.05f, Flight(c.Hand, to, 60, 0.08, 0.3), 0, () => Effects.Pop(c.World, to, C("#ffb060"), 0.3f, 6));
            }
            Sound.At("melee/hit_metal", at, -2, 1.3f);
        });

        // ---- the bursts round the hero ----
        Add("thousand_palms", 1.2, c =>
        {
            var chest = Chest(c.Feet);
            for (var i = 0; i < 18; i++)
            {
                var a = Rng.Randf() * Mathf.Tau;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var at = chest + dir * Rng.RandfRange(1, Math.Max(1.5f, c.Radius * 0.6f)) + Vector3.Up * Rng.RandfRange(-0.4f, 0.6f);
                After(c, i * 0.035, () => { Effects.Slash(c.World, at, dir, Gold, 0.5f, Rng.RandfRange(-90, 90), 0.18, 50, 0.08f); Effects.Pop(c.World, at, Gold, 0.35f, 6); });
            }
            for (var k = 0; k < 3; k++) After(c, k * 0.2, () => Sound.At("melee/punch", chest, -2, 1 + Rng.Randf() * 0.3f));
            Effects.Shockwave(c.World, c.Feet, Math.Max(4, c.Radius), Gold, 0.5, tall: 0.6f);
        });
        Add("earthshaker", 1.8, c =>
        {
            var r = Math.Max(4, c.Radius);
            Effects.Crater(c.World, c.Feet, 3, C("#ff8a40"));
            Effects.Spikes(c.World, c.Feet, r * 0.75f, 14, Effects.Spike.Rock, 1.0, 1.5f);
            Effects.Shockwave(c.World, c.Feet, r, C("#c0a070"), 0.5);
            Sound.At("magic/fire_boom", c.Feet, 0, 0.5f, 50);
            Shake(c.Feet, 0.35f, 0.45);
        });
        Add("aura_of_dawn", 1.6, c =>
        {
            var r = Math.Max(4, c.Radius);
            Effects.Rays(c.World, Chest(c.Feet), Sun, r * 0.8f, 18, 0.9, true);
            Effects.Runes(c.World, c.Feet, r * 0.5f, Sun, 0.7, 12, 90);
            Effects.Shockwave(c.World, c.Feet, r, Sun, 0.6, dust: false, tall: 1.5f);
            Effects.Blaze(c.World, Chest(c.Feet), Sun, 5, r * 2, 0.7);
            Sound.At("magic/holy", c.Feet, 0);
        });
        Add("hail_of_arrows", 2.4, c =>
        {
            var r = Math.Max(5, c.Radius * 0.7f);
            for (var i = 0; i < 3; i++) Effects.Fly(c.World, c.Hand, c.Hand + new Vector3(Rng.RandfRange(-1, 1), 14, Rng.RandfRange(-1, 1)), Shape.Arrow, Leaf, 1, 0.3);
            Sound.At("melee/bow", c.Hand, 0, 0.9f);
            for (var i = 0; i < 14; i++)
            {
                var spot = i < c.Hit.Count ? c.Hit[i] : Within(c.Feet, r);
                var from = spot + new Vector3(Rng.RandfRange(-2, 2), 18, Rng.RandfRange(-2, 2));
                After(c, 0.35 + i * 0.04, () => Effects.Fly(c.World, from, spot, Shape.Arrow, Leaf, 1, 0.28, 0, () => { Effects.Stuck(c.World, spot, spot - from, Leaf, 1.4); Effects.Pop(c.World, spot + Vector3.Up * 0.2f, C("#b0a080"), 0.35f, 6); }));
            }
        });
        Add("fan_of_knives", 1.0, c =>
        {
            var chest = Chest(c.Feet);
            var r = Math.Max(4, c.Radius * 0.8f);
            for (var i = 0; i < 12; i++)
            {
                var a = i * Mathf.Tau / 12;
                Effects.Fly(c.World, chest, chest + new Vector3(Mathf.Cos(a), -0.05f, Mathf.Sin(a)) * r, Shape.Knife, Steel, 1, 0.3);
            }
            Effects.Shockwave(c.World, c.Feet, r, Steel, 0.35, dust: false, tall: 0.4f);
            Sound.At("melee/swing", chest, 0, 1.3f);
        });
        Add("death_blossom", 1.4, c =>
        {
            var chest = Chest(c.Feet);
            for (var k = 0; k < 6; k++)
            {
                var a = k * Mathf.Tau / 6;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                After(c, k * 0.04, () => Effects.Slash(c.World, chest + dir * 1.3f, dir.Cross(Vector3.Up), Venom, 1.1f, 15, 0.3, 80, 0.09f));
            }
            Effects.Vortex(c.World, c.Feet, 1.5f, Venom, 0.4, false, 1, 40, 0.15f);
            Effects.Burst(c.World, chest, DamageKind.Poison, 2);
        });
        Add("starfall", 2.2, c =>
        {
            var r = Math.Max(5, c.Radius * 0.65f);
            var col = C("#ffc070");
            Effects.Cloud(c.World, c.Feet + Vector3.Up * 13, r * 0.8f, new Color(0.18f, 0.16f, 0.3f, 0.45f), 1.6);
            for (var i = 0; i < 16; i++)
            {
                var spot = i < c.Hit.Count ? c.Hit[i] : Within(c.Feet, r);
                var from = spot + new Vector3(Rng.RandfRange(-5, 5), 15 + Rng.Randf() * 4, Rng.RandfRange(-5, 5));
                var loud = i % 4 == 0;
                After(c, i * 0.06, () => Effects.Fly(c.World, from, spot + Vector3.Up * 0.2f, Shape.Star, col, 0.3f, 0.45, 0, () =>
                {
                    Effects.Pop(c.World, spot + Vector3.Up * 0.3f, col, 0.9f, 14);
                    Effects.Shockwave(c.World, spot, 1.4f, col, 0.3, dust: false, tall: 0.3f);
                    if (loud) Sound.At("magic/fire_boom", spot, -6, 1.4f);
                }));
            }
        });
        Add("dark_harvest", 1.8, c =>
        {
            var r = Math.Max(4, c.Radius * 0.7f);
            var col = C("#6a7aff");
            Effects.Vortex(c.World, c.Feet, r * 0.6f, col, 1.0, true, 1.5f, 70);
            Effects.Runes(c.World, c.Feet, 1.6f, col, 1.0, 8, -160);
            var i = 0;
            foreach (var foe in HitOrRound(c, 5, r))
            {
                var from = Chest(foe);
                After(c, i++ * 0.08, () => Effects.Fly(c.World, from, Alive(c.Caster) ? Chest(c.Caster.GlobalPosition) : Chest(c.Feet), Shape.Wisp, col, 0.18f, 0.6, 0.8f));
            }
            Sound.At("magic/frost_cast", c.Feet, -2, 0.5f);
        });
        Add("ring_of_fire", 1.8, c =>
        {
            Effects.FireRing(c.World, c.Feet, Math.Max(5, c.Radius), Ember, 0.9);
            Sound.At("magic/fire_cast", c.Feet, 0, 0.8f);
            Sound.At("magic/fire_boom", c.Feet, -4, 1.2f);
        });
        Add("epic_refrain", 1.8, c =>
        {
            var r = Math.Max(5, c.Radius * 0.7f);
            Effects.Song(c.World, c.Feet, ClassColour("Poet"), r, 6);
            for (var i = 0; i < 8; i++)
            {
                var a = i * Mathf.Tau / 8;
                Effects.Fly(c.World, Chest(c.Feet), Chest(c.Feet) + new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a)) * r, Shape.Word, ClassColour("Poet"), 0.45f, 0.45);
            }
            Effects.Shockwave(c.World, c.Feet, r, ClassColour("Poet"), 0.5, dust: false);
            Sound.At("bard/chant", c.Feet, -2, 0.9f);
        });
        Add("final_draft", 1.8, c =>
        {
            var r = Math.Max(4, c.Radius * 0.7f);
            var col = ClassColour("Scribe");
            Effects.Runes(c.World, c.Feet, r, col, 0.7, 16, 120);
            After(c, 0.35, () =>
            {
                Effects.Slash(c.World, Chest(c.Feet), c.Forward, Sun, r * 0.75f, 0, 0.4, 30, 0.04f);
                foreach (var foe in c.Hit) Effects.Pop(c.World, Chest(foe), col, 0.8f);
                Sound.At("bard/page", c.Feet, 0, 0.8f);
            });
        });
        Add("final_chorus", 1.6, c =>
        {
            var r = Math.Max(4, c.Radius * 0.8f);
            var col = ClassColour("Musician");
            Effects.Song(c.World, c.Feet, col, r, 6);
            for (var k = 0; k < 3; k++) { var b = k; After(c, b * 0.2, () => { Effects.Shockwave(c.World, Alive(c.Caster) ? c.Caster.GlobalPosition : c.Feet, r * (0.6f + b * 0.2f), col, 0.45, dust: b == 2, tall: 2.5f); Sound.At("bard/drum", c.Feet, -2, 0.9f + b * 0.1f); }); }
            After(c, 0.4, () => Shake(c.Feet, 0.15f, 0.3));
        });
        Add("grand_detonation", 2.0, c =>
        {
            var colours = new[] { Ember, Venom, Ice, Violet, Sun, Ember };
            for (var i = 0; i < 6; i++)
            {
                var to = c.Feet + new Vector3(Mathf.Cos(i * Mathf.Tau / 6), 0.3f, Mathf.Sin(i * Mathf.Tau / 6)) * 3;
                var col = colours[i];
                Effects.Fly(c.World, Chest(c.Feet), to, Shape.Flask, col, 0.12f, 0.35, 1.2f, () => { Effects.Pop(c.World, to, col, 1, 16); Effects.Crater(c.World, to, 1.2f, col, 3, false); });
            }
            After(c, 0.55, () =>
            {
                Effects.Burst(c.World, Chest(c.Feet), DamageKind.Fire, 3);
                Effects.FireRing(c.World, c.Feet, Math.Max(5, c.Radius * 0.8f), Ember, 0.6);
                Shake(c.Feet, 0.3f, 0.4);
            });
        });
        Add("boiler_burst", 1.6, c =>
        {
            for (var i = 0; i < 6; i++)
            {
                var a = i * Mathf.Tau / 6;
                Effects.Steam(c.World, Chest(c.Feet), new Vector3(Mathf.Cos(a), 0.15f, Mathf.Sin(a)), Math.Max(2.5f, c.Radius * 0.4f), 0.5);
            }
            Effects.Cogs(c.Caster, C("#ffb040"), 1.0);
            Effects.Burst(c.World, Chest(c.Feet), DamageKind.Fire, 2);
            Effects.Shockwave(c.World, c.Feet, Math.Max(5, c.Radius), C("#ffb060"), 0.5);
            Sound.At("magic/fire_boom", c.Feet, -2, 0.8f);
        });
        Add("earthquake", 2.0, c =>
        {
            var r = Math.Max(5, c.Radius * 0.75f);
            Effects.Crater(c.World, c.Feet, 3.5f, C("#c08050"));
            Effects.Shockwave(c.World, c.Feet, r * 1.2f, C("#c0a070"), 0.7);
            for (var k = 0; k < 8; k++)
            {
                var spot = k < c.Hit.Count ? c.Hit[k] : Within(c.Feet, r);
                After(c, k * 0.12, () => { Effects.Spikes(c.World, spot, 1, 4, Effects.Spike.Rock, 0.8, 1.2f); Effects.Pop(c.World, spot + Vector3.Up * 0.3f, C("#b0a080"), 0.5f, 6); });
            }
            Sound.At("magic/fire_boom", c.Feet, 0, 0.4f, 60);
            Shake(c.Feet, 0.3f, 1.0);
        });
        Add("primal_roar", 1.4, c =>
        {
            var r = Math.Max(5, c.Radius);
            Effects.Shockwave(c.World, c.Feet, r, C("#c0b080"), 0.5, tall: 2);
            After(c, 0.15, () => Effects.Shockwave(c.World, c.Feet, r * 0.8f, Leaf, 0.45, dust: false, tall: 1.4f));
            Effects.Vortex(c.World, c.Feet, 1, Leaf, 0.4, false, 2, 40, 0.15f);
            Sound.At("magic/fire_boom", c.Feet, -2, 0.35f);
            Shake(c.Feet, 0.2f, 0.4);
        });
        Add("wailing_host", 1.8, c =>
        {
            var r = Math.Max(5, c.Radius * 0.8f);
            for (var i = 0; i < 10; i++)
            {
                var a = i * Mathf.Tau / 10;
                var to = Chest(c.Feet) + new Vector3(Mathf.Cos(a + 0.6f), 0.4f, Mathf.Sin(a + 0.6f)) * r;
                After(c, i * 0.04, () => Effects.Fly(c.World, Chest(c.Feet), to, Shape.Wisp, Ghost, 0.16f, 0.6, 1.2f));
            }
            for (var k = 0; k < 3; k++)
            {
                var g = Effects.Ghost(c.World, Within(c.Feet, r * 0.6f), c.Forward, Ghost, 1.8f, 0.9);
                g.CreateTween().TweenProperty(g, "position:y", 1.5f, 0.9).AsRelative();
            }
            Effects.Burst(c.World, Chest(c.Feet), DamageKind.Frost, 2);
            Sound.At("magic/frost_cast", c.Feet, -2, 0.45f);
        });
        Add("blast_charge", 1.6, c =>
        {
            var at = c.Feet + c.Forward * 1.2f;
            Effects.Fly(c.World, c.Hand, at + Vector3.Up * 0.25f, Shape.Bomb, Ember, 0.25f, 0.25, 0.5f);
            After(c, 0.5, () =>
            {
                Effects.Burst(c.World, at + Vector3.Up * 0.5f, DamageKind.Fire, Math.Max(3, c.Radius * 0.4f));
                Effects.Crater(c.World, at, 2.5f, Ember);
                Effects.Shockwave(c.World, at, Math.Max(5, c.Radius), C("#ffb060"), 0.5);
                Shake(at, 0.3f, 0.4);
            });
        });

        // ---- the mending, warding and quickening moves: one look each, in the class's colour ----
        foreach (var advance in Advances.Everything)
            switch (advance.Style)
            {
                case MoveStyle.Mend:
                    Add(advance.Move.Id, 1.6, c =>
                    {
                        Effects.Runes(c.World, c.Feet, 1.3f, c.Colour, 1.0, 8, 120);
                        if (Alive(c.Caster)) Effects.Rise(c.Caster, DamageKind.Sun, 2, c.Colour);
                        Effects.Pop(c.World, Chest(c.Feet), c.Colour, 0.8f);
                    });
                    break;
                case MoveStyle.Ward:
                    Add(advance.Move.Id, 1.8, c =>
                    {
                        if (Alive(c.Caster)) Effects.Dome(c.Caster, c.Colour, 1.3f, 1.6);
                        Effects.Runes(c.World, c.Feet, 1.6f, c.Colour, 0.9, 8, 90);
                        Sound.At("magic/cast", c.Feet, -4, 0.7f);
                    });
                    break;
                case MoveStyle.Haste:
                    Add(advance.Move.Id, 1.6, c =>
                    {
                        if (Alive(c.Caster)) Effects.Gust(c.Caster, c.Colour, 1.4);
                        Effects.Shockwave(c.World, c.Feet, 2.5f, c.Colour, 0.4, tall: 0.3f);
                        Sound.At("melee/swing", c.Feet, -4, 0.7f);
                    });
                    break;
            }
    }
}
