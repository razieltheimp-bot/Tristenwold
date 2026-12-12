using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The Nine Hells (see <see cref="Hells"/>), through the Rift behind Duragon's throne in the Dark Depths, once two of
/// the Sins are loose. Nine great levels, one under the next: each a country of cinder or ash or ice under a burning
/// sky, with pools that burn, poison or freeze whoever wades in, and the demons that live there. The first is the
/// gate, with demon colonies crowded right up against the way in, and the ninth is the Regent's. Nobody down there
/// likes a living soul, but nobody goes for one either until they draw blood: then there's a price on them, and
/// every demon in the nine comes for it (see HellsStanding for all of that: the legions, tribute, a hold of the
/// hero's own, the hunters). Demi-crowns off the dead and out of a colony's coffers; Skrell the Turncoat, hiding at
/// the gate, changes them.
/// </summary>
public partial class Main
{
    sealed class HellColony
    {
        public int Index;
        public string Name = "";
        public Vector3 At, Coffer;
        public readonly List<Enemy> Folk = [];
        public Label3D? Sign;
    }

    public const string HellsKind = "hells";
    public const float HellWide = 440, HellDeep = 520, HellHigh = 90;
    const int RiftCrystalDemi = 60_000;

    int _hellLevel;
    readonly List<Enemy> _hellFoes = [];
    readonly List<HellColony> _hellColonies = [];
    readonly List<(Vector3 At, float Radius)> _hellPools = [];
    Enemy? _regent;
    Vector3 _hellDown, _turncoatAt;
    double _hellTick, _poolSaidAt = -10;

    static string Ordinal(int n) => n switch { 1 => "first", 2 => "second", 3 => "third", 4 => "fourth", 5 => "fifth", 6 => "sixth", 7 => "seventh", 8 => "eighth", _ => "ninth" };
    static string Capitalised(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
    static float Flat2(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();

    /// <summary>The Rift's burning floor and the sheet of fire standing over it, in the Depths: where a hero steps through.</summary>
    static bool AtTheRift(Vector3 pos)
    {
        var rift = Indoors.StageAt + new Vector3(0, 0, -58);
        return Mathf.Abs(pos.X - rift.X) < 21 && pos.Z > rift.Z - 8 && pos.Z < rift.Z + 5;
    }

    (string Verb, Action Act)? HellsAction(Vector3 pos)
    {
        if (_indoors is { Kind: "depths" } && AtTheRift(pos))
            return Hells.Open(_city) ? ("step through the Rift into the Nine Hells", () => GoHells(1)) : ("look into the Rift", () => _hud.Toast(Hells.Shut(_city), 10));
        if (_indoors is not { Kind: HellsKind } room) return null;
        if (Flat2(pos, room.WayOut) < 3.6f)
            return (_hellLevel == 1 ? "climb back up through the Rift" : $"climb up to {Hells.Level(_hellLevel - 1).Name}", () => HellStairs(down: false));
        if (_hellLevel < Hells.Levels && Flat2(pos, _hellDown) < 8)
            return ($"go down to {Hells.Level(_hellLevel + 1).Name}", () => HellStairs(down: true));
        if (_hellLevel == 1 && Flat2(pos, _turncoatAt) < 4)
            return ("deal with Skrell the Turncoat", TurncoatTalk);
        foreach (var c in _hellColonies)
            if (Flat2(pos, c.Coffer) < 3 && Flat2(pos, c.Coffer) <= Flat2(pos, c.At))
                return c.Folk.Any(e => IsInstanceValid(e) && e.State != EnemyState.Dead)
                    ? ($"try the coffers of {c.Name}", () => _hud.Toast($"{c.Name}'s demons watch your hand on their coffers. Not while they're standing.", 5))
                    : ($"empty the coffers of {c.Name}", () => SackColony(c));
        return HellStandingAction(pos);
    }

    /// <summary>Through the Rift, or down or up the stairs between the levels: onto a level of the Hells.</summary>
    /// <param name="fromBelow">Climbing up from the level under it: they come out at its way down.</param>
    void GoHells(int level, bool fromBelow = false)
    {
        if (_player.Mount is not null) { Sound.Ui("error"); _hud.Toast("Not on a mount. Leave it up top.", 4); return; }
        level = Math.Clamp(level, 1, Hells.Levels);
        var book = _standing.Hells;
        var first = book.Deepest == 0;
        _hud.EndTalk();
        if (_indoors is { } old) { RemoveChild(old); old.QueueFree(); }
        _hellLevel = level;
        _indoors = new Indoors(this, HellsKind, level);
        AddChild(_indoors);
        _player.GlobalPosition = fromBelow ? _hellDown + new Vector3(0, 0.6f, 12) : _indoors.WayIn;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        Hells.Reached(book, level);
        var l = Hells.Level(level);
        Sound.Ui("equip", -8);
        // Only short words stay on the screen (the rest wait in the journal), so what a newcomer has to know goes in the banner.
        var stranger = !book.Met && !Hells.Hunted(book);
        book.Met = true;
        _hud.Banner(level == 1 && !fromBelow ? "THE NINE HELLS" : $"THE {Ordinal(level).ToUpperInvariant()} HELL", stranger
            ? $"{Capitalised(l.Name)}. Everything here stops and looks at you: nothing living ever came IN through the Rift. Nobody likes you, and nobody reaches for a blade. Draw blood, and that changes."
            : $"{Capitalised(l.Name)}. {l.Line}", stranger ? 12 : 7);
        if (Hells.Hunted(book) && (first || (level == 1 && !fromBelow)))
        {
            _hud.Warn($"The posters are up: {Hells.Bounty(book):N0} Demi-crowns on you. They'll come on sight.");
            _hud.Log($"{(first ? "You step through the Rift" : "Back at the gate of the Hells")}, and the posters are up. {Hells.Poster(_player.Company, book)}");
        }
        else if (stranger)
            _hud.Toast(l.Line + " " + "You step through the Rift, and the fire doesn't burn you. On the other side, everything stops and looks. Nothing living has ever come IN this way, and they don't know what to make of you. "
                + $"Nobody likes you (you're {Hells.Standing(book)}), but nobody's reaching for a blade. What you make of that is yours: a muster-captain by the gate takes anything that will fight, the colonies' fires take tribute, and there's ground to be bought. "
                + "Draw blood, and there'll be a price on you in Demi-crowns and every demon in the nine after it.", 22);
        else if (level == 1 && !fromBelow)
            _hud.Toast($"They stop and look, as always. You're {Hells.Standing(book)}.", 8);
        Save();
    }

    /// <summary>The stairs between the levels: they run on to every level the hero has been to.</summary>
    void HellStairs(bool down)
    {
        var book = _standing.Hells;
        var ways = new List<(string, Action)>();
        if (down)
            for (var n = _hellLevel + 1; n <= Math.Max(_hellLevel + 1, book.Deepest); n++)
            {
                var to = n;
                ways.Add(($"Down to {Hells.Level(n).Name}{(n == _hellLevel + 1 ? "" : $" (the {Ordinal(n)})")}", () => GoHells(to)));
            }
        else
        {
            for (var n = _hellLevel - 1; n >= 1; n--)
            {
                var to = n;
                ways.Add(($"Up to {Hells.Level(n).Name}{(n == _hellLevel - 1 ? "" : $" (the {Ordinal(n)})")}", () => GoHells(to, fromBelow: true)));
            }
            ways.Add(("Back up through the Rift, to the Dark Depths", BackThroughRift));
        }
        ways.Add(("Stay here.", _hud.EndTalk));
        if (ways.Count == 2) { ways[0].Item2(); return; } // just the one way
        _hud.Talk(down ? "The way down" : "The way up", down
            ? "Stairs cut into the rock go down into the heat. They know you, and they run on to every level you've walked."
            : "The stairs climb, and the air cools a little with every turn.", [.. ways]);
    }

    void BackThroughRift()
    {
        _hud.EndTalk();
        GoDeep("depths", null);
        _player.GlobalPosition = Indoors.StageAt + new Vector3(16, 0.6f, -48);
        _player.ResetPhysicsInterpolation();
        _hud.Toast("Back out of the Rift, into the Dark Depths, smelling of brimstone.", 6);
    }

    // ---- building a level ---------------------------------------------------------------------------------------------

    public void FurnishHells(Indoors room, int level)
    {
        var stage = Indoors.StageAt;
        var l = Hells.Level(level);
        var book = _standing.Hells;
        _hellLevel = level;
        _hellFoes.Clear();
        _hellColonies.Clear();
        _hellPools.Clear();
        _regent = null;
        var rng = new Rng((ulong)(0x4E11 + level * 977));
        City.ShutOutSky(new Color(l.Glow).Darkened(0.35f), 0.6f, 0.0045f);
        var (wide, deep) = (HellWide, HellDeep);
        _hellDown = stage + new Vector3(0, 0, -deep / 2 + 12);
        var floor = new Color(l.Floor);

        // The ground, and the burning sky over it.
        room.AddChild(new MeshInstance3D { Mesh = new PlaneMesh { Size = new Vector2(wide, deep) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = floor, Roughness = 1 }, Position = stage + Vector3.Up * 0.03f });
        room.AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(wide, deep) }, Position = stage + Vector3.Up * (HellHigh - 2),
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(l.Sky), EmissionEnabled = true, Emission = new Color(l.Sky), EmissionEnergyMultiplier = 0.8f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled },
        });
        foreach (var x in new[] { -140f, 0, 140 })
            foreach (var z in new[] { -170f, 0, 170 })
                room.AddChild(Lairfolk.Placed(Lairfolk.Light(l.Glow, 1.5f, 140, flicker: 0.12f), stage + new Vector3(x, 34, z)));

        // Its colonies: at the gate, crowded up against the way in; further down, out in the wastes.
        for (var i = 0; i < l.Colonies; i++)
        {
            var side = i % 2 == 0 ? -1 : 1;
            // At the gate, in rings round the way in, either side of the road: close, closer, and out along the wall.
            var (ring, bearing) = (i / 2) switch { 0 => (62f, 30f), 1 => (95f, 60f), _ => (120f, 12f) };
            var round = Mathf.DegToRad(bearing);
            var at = level == 1
                ? new Vector3(stage.X + side * ring * Mathf.Cos(round), stage.Y, room.WayIn.Z - ring * Mathf.Sin(round) - 6)
                : stage + new Vector3(side * (70 + rng.Next(100)), 0, -140 + rng.Next(260));
            for (var nudge = 0; nudge < 3 && HellSiteNear(at, 24); nudge++) at.Z += 64; // clear of the bare rise and of where the Unbowed camp
            BuildColony(room, level, i, at, rng);
        }

        // The way through it: a road of braziers from the stairs up to the stairs down.
        var iron = new StandardMaterial3D { AlbedoColor = new Color("#1a1412"), Roughness = 0.7f, Metallic = 0.6f };
        var flame = new StandardMaterial3D { AlbedoColor = new Color(l.Glow), EmissionEnabled = true, Emission = new Color(l.Glow), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        for (var z = -deep / 2 + 30; z < deep / 2 - 20; z += 36)
            foreach (var side in new[] { -9f, 9f })
            {
                if (_hellColonies.Any(c => Flat2(c.At, stage + new Vector3(side, 0, z)) < 20)) continue;
                room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.25f, Height = 2.4f }, MaterialOverride = iron, Position = stage + new Vector3(side, 1.2f, z) });
                room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.55f, Height = 0.9f }, MaterialOverride = flame, Position = stage + new Vector3(side, 2.6f, z) });
            }

        // Its pools: fire, poison or ice, whatever burns in this one.
        if (l.Hazard is { } hazard)
        {
            var (colour, emits) = hazard switch { DamageKind.Poison => ("#4ac030", 1.6f), DamageKind.Frost => ("#a8e0ff", 0.8f), _ => ("#ff5010", 3f) };
            var pool = new StandardMaterial3D { AlbedoColor = new Color(colour), EmissionEnabled = true, Emission = new Color(colour), EmissionEnergyMultiplier = emits, Roughness = 0.2f };
            var count = level == 3 ? 22 : level == 4 ? 18 : 12;
            for (var tries = 0; _hellPools.Count < count && tries < 200; tries++)
            {
                var at = stage + new Vector3(rng.Next((int)wide - 40) - (wide - 40) / 2, 0, rng.Next((int)deep - 100) - (deep - 100) / 2);
                var r = 4 + rng.Next(level == 4 ? 12 : 8);
                if (Mathf.Abs(at.X - stage.X) < r + 12 || Crowded(at, r + 6)) continue;
                _hellPools.Add((at, r));
                room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = r, BottomRadius = r, Height = 0.08f, RadialSegments = 24 }, MaterialOverride = pool, Position = at + Vector3.Up * 0.07f });
            }
            for (var i = 0; i < Math.Min(4, _hellPools.Count); i++) room.Glow(_hellPools[i].At + Vector3.Up * 3, colour, 1.4f, 30);
        }

        // Rock, and what this level grows instead of trees.
        var rock = new StandardMaterial3D { AlbedoColor = floor.Darkened(0.35f), Roughness = 1 };
        var spires = level switch { 7 => 60, 8 => 90, 6 => 50, _ => 55 };
        var (spireMat, spireTall) = level switch
        {
            7 => (new StandardMaterial3D { AlbedoColor = new Color("#c8e8ff"), Roughness = 0.15f, Metallic = 0.1f }, 1.4f),
            6 => (new StandardMaterial3D { AlbedoColor = new Color("#e8c890"), Roughness = 0.05f, Metallic = 0.5f }, 0.8f),
            8 => (rock, 2.2f),
            _ => (rock, 1f),
        };
        for (var i = 0; i < spires; i++)
        {
            var at = stage + new Vector3(rng.Next((int)wide - 16) - (wide - 16) / 2, 0, rng.Next((int)deep - 70) - (deep - 70) / 2);
            var r = 1.5f + rng.Next(5);
            if (Mathf.Abs(at.X - stage.X) < r + 14 || Crowded(at, r + 4)) continue;
            var h = (5 + rng.Next(22)) * spireTall;
            Solid(room, new CylinderMesh { TopRadius = 0, BottomRadius = r, Height = h, RadialSegments = 7 }, spireMat, at + Vector3.Up * (h / 2), new CylinderShape3D { Radius = r * 0.6f, Height = h });
        }
        if (level == 5) BoneOrchard(room, stage, rng);
        if (level == 4) Furnaces(room, stage, rng);
        if (level == 2) Burnt(room, stage, rng);

        // Its stairs: the way up behind you, and the way down at the far end.
        var gold = new StandardMaterial3D { AlbedoColor = new Color("#c89a40"), Metallic = 0.8f, Roughness = 0.35f };
        Sign3D(room, room.WayOut + new Vector3(0, 6, -1), level == 1 ? "Back up through the Rift" : $"Up to {Hells.Level(level - 1).Name}", "#f0d8b0", 40);
        if (level < Hells.Levels)
        {
            foreach (var side in new[] { -11f, 11f })
                Solid(room, new BoxMesh { Size = new Vector3(5, 30, 5) }, rock, _hellDown + new Vector3(side, 15, -6), new BoxShape3D { Size = new Vector3(5, 30, 5) });
            room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(28, 4, 6) }, MaterialOverride = rock, Position = _hellDown + new Vector3(0, 31, -6) });
            room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(17, 28, 0.3f) }, MaterialOverride = flame, Position = _hellDown + new Vector3(0, 14, -7) });
            room.AddChild(Lairfolk.Placed(Lairfolk.Light(l.Glow, 3, 50, flicker: 0.3f), _hellDown + new Vector3(0, 8, 0)));
            Sign3D(room, _hellDown + new Vector3(0, 36, -6), $"Down to {Hells.Level(level + 1).Name}", "#ffb080", 90);
        }

        // Who lives here: the demons of the level, the wardens on the road and at the stairs, and the posters with your face.
        var common = Northwood.DangerFor(Math.Max(12 + level * 2, _player.Hero.Level + level / 2));
        var hard = Northwood.DangerFor(Math.Max(18 + level * 2, _player.Hero.Level + 2 + level / 2));
        var roamers = 16 + level * 2;
        for (var i = 0; i < roamers; i++)
        {
            var kind = l.Kinds[Math.Min(l.Kinds.Count - 1, (int)(Math.Pow(rng.NextDouble(), 1.6) * l.Kinds.Count))];
            var at = stage + new Vector3(rng.Next((int)wide - 40) - (wide - 40) / 2, 0.4f, -deep / 2 + 50 + rng.Next((int)deep - (level == 1 ? 200 : 110)));
            HellFoe(kind, at, common, roam: 16);
        }
        var wardensLeft = l.Wardens;
        foreach (var side in new[] { -6f, 6f })
            if (level < Hells.Levels && wardensLeft-- > 0) HellFoe("hell_warden", _hellDown + new Vector3(side, 0.4f, 14), hard, roam: 6);
        foreach (var c in _hellColonies)
            if (wardensLeft-- > 0) c.Folk.Add(HellFoe("hell_warden", c.At + new Vector3(4, 0.4f, 4), hard, roam: 14));
        for (var z = deep / 2 - 90; wardensLeft-- > 0; z -= 70)
            HellFoe("hell_warden", stage + new Vector3(rng.Chance(0.5) ? -16 : 16, 0.4f, Math.Max(-deep / 2 + 40, z)), hard, roam: 20);
        if (level == 1) Turncoat(room, stage);
        if (level == Hells.Levels) Throne(room, stage, rock, gold, book);
        FurnishHellStanding(room, level);
    }

    bool Crowded(Vector3 at, float clear) =>
        _hellColonies.Any(c => Flat2(c.At, at) < 24 + clear) || _hellPools.Any(p => Flat2(p.At, at) < p.Radius + clear) || Flat2(at, _hellDown) < 30 + clear || HellSiteNear(at, clear)
        || at.Z > Indoors.StageAt.Z + HellDeep / 2 - 30 || (_hellLevel == 1 && Flat2(at, Indoors.StageAt + new Vector3(190, 0, -40)) < 16 + clear);

    static void Solid(Node3D room, Mesh mesh, Material mat, Vector3 at, Shape3D shape)
    {
        var body = new StaticBody3D { Position = at };
        body.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = mat });
        body.AddChild(new CollisionShape3D { Shape = shape });
        room.AddChild(body);
    }

    static Label3D Sign3D(Node3D room, Vector3 at, string text, string colour, int size)
    {
        var sign = new Label3D { Text = text, Position = at, Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = size, OutlineSize = Math.Max(8, size / 6), PixelSize = 0.02f, Modulate = new Color(colour) };
        room.AddChild(sign);
        return sign;
    }

    Enemy HellFoe(string kind, Vector3 at, double danger, float roam)
    {
        var e = Enemy.Create(Bestiary.Get(kind), at, danger);
        (e.Faction, e.Roam) = (Hell, roam);
        e.Peaceable = !Hells.Hunted(_standing.Hells); // they leave a living soul be, until there's a price on it
        e.Struck = (_, _, _, _) => HellBlooded(e);
        AddEnemy(e);
        _hellFoes.Add(e);
        return e;
    }

    void BuildColony(Indoors room, int level, int index, Vector3 at, Rng rng)
    {
        var c = new HellColony { Index = index, Name = Hells.ColonyName(level, index), At = at, Coffer = at + new Vector3(0, 0, -3.5f) };
        _hellColonies.Add(c);
        var wall = new StandardMaterial3D { AlbedoColor = new Color("#2a1612"), Roughness = 0.95f };
        var roof = new StandardMaterial3D { AlbedoColor = new Color("#5a1a12"), Roughness = 0.8f };
        var huts = 5 + rng.Next(3);
        for (var k = 0; k < huts; k++)
        {
            var a = k * Mathf.Tau / huts + (float)rng.NextDouble() * 0.3f;
            var p = at + new Vector3(Mathf.Cos(a) * 13, 0, Mathf.Sin(a) * 13);
            var (w, h) = (4.5f + rng.Next(3), 3.2f + rng.Next(3));
            var hut = new StaticBody3D { Position = p + Vector3.Up * (h / 2), Rotation = new Vector3(0, -a, 0) };
            hut.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w, h, w) }, MaterialOverride = wall });
            hut.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = w * 0.78f, Height = h * 1.3f, RadialSegments = 4 }, MaterialOverride = roof, Position = Vector3.Up * (h / 2 + h * 0.65f), RotationDegrees = new Vector3(0, 45, 0) });
            hut.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(w, h, w) } });
            room.AddChild(hut);
        }
        var l = Hells.Level(level);
        room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.2f, BottomRadius = 0.8f, Height = 1.2f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#1a1210"), Metallic = 0.5f }, Position = at + Vector3.Up * 0.6f });
        room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 1.4f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(l.Glow), EmissionEnabled = true, Emission = new Color(l.Glow), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, Position = at + Vector3.Up * 1.5f });
        room.AddChild(Lairfolk.Placed(Lairfolk.Light(l.Glow, 2, 28, flicker: 0.3f), at + Vector3.Up * 4));
        c.Sign = Sign3D(room, at + new Vector3(0, 11, 0), ColonySign(c), l.Glow, 60);
        // The coffers: an iron-bound chest by the fire.
        var coffer = new StandardMaterial3D { AlbedoColor = new Color("#3a1a10"), Roughness = 0.8f };
        room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.9f, 1f) }, MaterialOverride = coffer, Position = c.Coffer + Vector3.Up * 0.45f });
        room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.7f, 0.12f, 1.1f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#c89a40"), Metallic = 0.8f }, Position = c.Coffer + Vector3.Up * 0.95f });
        // Its people: imps underfoot, a dire imp or two, and a brute who keeps them.
        var danger = Northwood.DangerFor(Math.Max(12 + level * 2, _player.Hero.Level + level / 2));
        for (var k = 0; k < 3 + level / 3; k++) c.Folk.Add(HellFoe("imp", at + new Vector3(rng.Next(14) - 7, 0.4f, rng.Next(14) - 7), danger, roam: 9));
        c.Folk.Add(HellFoe("dire_imp", at + new Vector3(-5, 0.4f, 3), danger, roam: 9));
        c.Folk.Add(HellFoe("demon_grunt", at + new Vector3(3, 0.4f, -5), danger, roam: 9));
    }

    void SackColony(HellColony c)
    {
        var got = Hells.Sack(_standing.Hells, _hellLevel, c.Index);
        if (got == 0) { _hud.Toast($"{c.Name}'s coffers are empty: you emptied them before.", 5); return; }
        if (c.Sign is { } sign && IsInstanceValid(sign)) sign.Text = $"{c.Name}\n(its coffers emptied)";
        Sound.Ui("pickup", -2);
        _hud.Toast($"You break open {c.Name}'s coffers: {got:N0} Demi-crowns, black coins stamped with a horned face. Word will get round. The price on you is {Hells.Bounty(_standing.Hells):N0} now.", 9);
        HellsMood();
        Save();
    }

    /// <summary>Skrell, an imp who sold out his own colony and hides from it in a crack in the rock at the gate's edge.</summary>
    void Turncoat(Indoors room, Vector3 stage)
    {
        _turncoatAt = stage + new Vector3(190, 0, -40);
        var den = new StandardMaterial3D { AlbedoColor = new Color("#22140f"), Roughness = 1 };
        Solid(room, new BoxMesh { Size = new Vector3(10, 7, 2) }, den, _turncoatAt + new Vector3(0, 3.5f, -5), new BoxShape3D { Size = new Vector3(10, 7, 2) });
        Solid(room, new BoxMesh { Size = new Vector3(2, 7, 8) }, den, _turncoatAt + new Vector3(-5, 3.5f, -1), new BoxShape3D { Size = new Vector3(2, 7, 8) });
        room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3, 1, 1.4f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#4a2a18") }, Position = _turncoatAt + new Vector3(0, 0.5f, -2.5f) });
        var imp = Body.For("imp");
        imp.Position = _turncoatAt + new Vector3(0, 0, -3.4f);
        room.AddChild(imp);
        room.AddChild(Lairfolk.Placed(Lairfolk.Light("#ffb060", 1.2f, 10), _turncoatAt + new Vector3(0, 3, -1)));
        Sign3D(room, _turncoatAt + new Vector3(0, 4, -3), "Skrell the Turncoat\n(changes coin, no questions)", "#ffd8a0", 28);
    }

    void TurncoatTalk()
    {
        var book = _standing.Hells;
        var lot = Hells.DemiPerCrown * 100;
        var ways = new List<(string, Action)>();
        if (book.Demi >= lot) ways.Add(($"Change {lot:N0} Demi-crowns for 100 crowns", () => ChangeDemi(lot)));
        if (book.Demi >= Hells.DemiPerCrown * 2 && book.Demi > lot) ways.Add(($"Change all of it: {book.Demi:N0} Demi-crowns for {Hells.CrownsFor(book.Demi):N0} crowns", () => ChangeDemi(book.Demi - book.Demi % Hells.DemiPerCrown)));
        if (book.Demi >= RiftCrystalDemi) ways.Add(($"Buy a Rift Crystal off him ({RiftCrystalDemi:N0} Demi-crowns)", BuyRiftCrystal));
        ways.AddRange(TurncoatExtras());
        ways.Add(("Leave him to it.", _hud.EndTalk));
        var hunted = Hells.Hunted(book);
        _hud.Talk("Skrell the Turncoat", (book.Demi > 0 ? $"\"Demi-crowns! {book.Demi:N0} of them{(hunted ? $", and you with {Hells.Bounty(book):N0} on your head" : "")}. " : hunted ? "\"You. The one on the posters. " : "\"You. The living one they're all staring at. ")
            + $"I sold out my own colony, so we're friends, you and I. Coin for coin: {Hells.DemiPerCrown} of theirs for one of yours, and I don't ask where you got them. Or I sell them: {Hells.DemiForCrown} to the crown.\"", [.. ways]);
    }

    void ChangeDemi(long demi)
    {
        var book = _standing.Hells;
        demi = Math.Min(demi, book.Demi);
        var crowns = Hells.CrownsFor(demi);
        book.Demi -= (long)crowns * Hells.DemiPerCrown;
        _player.Crowns += crowns;
        Sound.Ui("pickup", -4);
        _hud.EndTalk();
        _hud.Toast($"Skrell counts it twice, bites one, and pays you {crowns:N0} crowns.", 6);
        Save();
    }

    void BuyRiftCrystal()
    {
        var book = _standing.Hells;
        if (book.Demi < RiftCrystalDemi) return;
        book.Demi -= RiftCrystalDemi;
        Take([("rift_crystal", 1)]);
        _hud.EndTalk();
        _hud.Toast("\"Off the Regent's own table, that.\" A Rift Crystal, violet and veined with gold, and it whispers.", 7);
        Save();
    }

    /// <summary>The ninth: a hall of black pillars to the Regent's throne, and his treasury behind it.</summary>
    void Throne(Indoors room, Vector3 stage, Material rock, Material gold, HellsBook book)
    {
        for (var z = HellDeep / 2 - 60; z > -HellDeep / 2 + 50; z -= 30)
            foreach (var side in new[] { -16f, 16f })
            {
                Solid(room, new CylinderMesh { TopRadius = 1.6f, BottomRadius = 2, Height = 34 }, rock, stage + new Vector3(side, 17, z), new CylinderShape3D { Radius = 2, Height = 34 });
                room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 2.2f, BottomRadius = 1.6f, Height = 1.6f }, MaterialOverride = gold, Position = stage + new Vector3(side, 34.8f, z) });
            }
        var seat = stage + new Vector3(0, 0, -HellDeep / 2 + 30);
        Solid(room, new BoxMesh { Size = new Vector3(26, 2, 14) }, rock, seat + new Vector3(0, 1, -4), new BoxShape3D { Size = new Vector3(26, 2, 14) });
        room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(5, 3, 3) }, MaterialOverride = gold, Position = seat + new Vector3(0, 3.5f, -8) });
        room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(5, 12, 1) }, MaterialOverride = gold, Position = seat + new Vector3(0, 8, -10) });
        room.AddChild(Lairfolk.Placed(Lairfolk.Light("#ffb040", 3, 60, flicker: 0.2f), seat + new Vector3(0, 12, 0)));
        Sign3D(room, seat + new Vector3(0, 20, -8), Hells.RegentSits(book, _city.Day) ? "The Regent's Throne" : "The Regent's Throne (empty: he'll be back)", "#ffd080", 80);
        if (!Hells.RegentSits(book, _city.Day)) return;
        _regent = HellFoe("hell_regent", seat + new Vector3(0, 2.4f, 2), Northwood.DangerFor(Math.Max(40, _player.Hero.Level + 8)), roam: 18);
        foreach (var side in new[] { -9f, 9f }) HellFoe("hell_warden", seat + new Vector3(side, 2.4f, 4), Northwood.DangerFor(Math.Max(36, _player.Hero.Level + 4)), roam: 14);
    }

    void BoneOrchard(Indoors room, Vector3 stage, Rng rng)
    {
        var bone = new StandardMaterial3D { AlbedoColor = new Color("#e0d4bc"), Roughness = 0.7f };
        for (var x = -190f; x <= 190; x += 24)
            for (var z = -200f; z <= 200; z += 30)
            {
                var at = stage + new Vector3(x + rng.Next(6) - 3, 0, z + rng.Next(6) - 3);
                if (Mathf.Abs(at.X - stage.X) < 18 || Crowded(at, 3)) continue;
                var h = 6 + rng.Next(5);
                Solid(room, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.6f, Height = h }, bone, at + Vector3.Up * (h / 2f), new CylinderShape3D { Radius = 0.6f, Height = h });
                for (var k = 0; k < 3; k++)
                    room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.22f, Height = 3.4f }, MaterialOverride = bone, Position = at + new Vector3(0, h - 0.6f, 0), Rotation = new Vector3(0.9f, k * Mathf.Tau / 3, 0) });
            }
    }

    void Furnaces(Indoors room, Vector3 stage, Rng rng)
    {
        var iron = new StandardMaterial3D { AlbedoColor = new Color("#2a2622"), Metallic = 0.7f, Roughness = 0.5f };
        var mouth = new StandardMaterial3D { AlbedoColor = new Color("#ff7a20"), EmissionEnabled = true, Emission = new Color("#ff6010"), EmissionEnergyMultiplier = 3.5f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        for (var i = 0; i < 6; i++)
        {
            var side = i % 2 == 0 ? -1 : 1;
            var at = stage + new Vector3(side * (60 + rng.Next(110)), 0, -180 + i * 64);
            if (Crowded(at, 14)) continue;
            Solid(room, new BoxMesh { Size = new Vector3(22, 16, 18) }, iron, at + Vector3.Up * 8, new BoxShape3D { Size = new Vector3(22, 16, 18) });
            room.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(8, 5, 0.3f) }, MaterialOverride = mouth, Position = at + new Vector3(0, 3, 9.1f) });
            room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 2, BottomRadius = 2.6f, Height = 22 }, MaterialOverride = iron, Position = at + new Vector3(6, 27, -4) });
            room.Glow(at + new Vector3(0, 4, 14), "#ff7020", 2.2f, 30);
        }
    }

    void Burnt(Indoors room, Vector3 stage, Rng rng)
    {
        var char_ = new StandardMaterial3D { AlbedoColor = new Color("#141010"), Roughness = 1 };
        for (var i = 0; i < 70; i++)
        {
            var at = stage + new Vector3(rng.Next((int)HellWide - 20) - (HellWide - 20) / 2, 0, rng.Next((int)HellDeep - 80) - (HellDeep - 80) / 2);
            if (Mathf.Abs(at.X - stage.X) < 14 || Crowded(at, 2)) continue;
            var h = 3 + rng.Next(7);
            room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.15f, BottomRadius = 0.5f, Height = h }, MaterialOverride = char_, Position = at + Vector3.Up * (h / 2f), Rotation = new Vector3((float)rng.NextDouble() * 0.3f, 0, (float)rng.NextDouble() * 0.3f) });
        }
    }

    /// <summary>When the Rift will take the living, it shows: a ring of fire about the standing sheet, and a word over it.</summary>
    public void HellGateLooks(Indoors room, Vector3 rift)
    {
        if (!Hells.Open(_city)) return;
        var ring = new StandardMaterial3D { AlbedoColor = new Color("#ffb040"), EmissionEnabled = true, Emission = new Color("#ff8020"), EmissionEnergyMultiplier = 4, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        room.AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 8.4f, OuterRadius = 9.2f, Rings = 48 }, MaterialOverride = ring, Position = rift + new Vector3(0, 9, -3.8f), RotationDegrees = new Vector3(90, 0, 0) });
        room.AddChild(Lairfolk.Placed(Lairfolk.Light("#ffa040", 3, 40, flicker: 0.25f), rift + new Vector3(0, 9, -1)));
        room.AddChild(new Label3D { Text = "The Rift stands open\n(the way to the Nine Hells)", Position = rift + new Vector3(0, 21, -3), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 60, OutlineSize = 10, PixelSize = 0.02f, Modulate = new Color("#ffc080") });
    }

    // ---- living there --------------------------------------------------------------------------------------------------

    /// <summary>A demon put down by the hero in the Hells: its Demi-crowns, and the price on them goes up.</summary>
    void HellSlain(Enemy e)
    {
        if (_indoors is not { Kind: HellsKind }) return;
        var book = _standing.Hells;
        if (_hellRebels.Contains(e))
        {
            if (!_hellTallied.Add(e.GetInstanceId())) return;
            _hud.Log($"+{Hells.RebelSlain(book, e.Kind.Id, _hellLevel):N0} Demi-crowns off one of the Unbowed.");
            return;
        }
        if (!_hellFoes.Contains(e) || !_hellTallied.Add(e.GetInstanceId())) return;
        if (e == _regent)
        {
            var got = Hells.RegentDown(book, _city.Day);
            GainXp(400 + 60 * _player.Hero.Level);
            _hud.Banner("THE REGENT FALLS", $"Vael Moragh goes down on the steps of his own throne. His treasury is yours: {got:N0} Demi-crowns. The Hells will want a new Regent, and there's {Hells.Bounty(book):N0} on your head for the old one.", 9);
            Repute.Deed(5, null);
            _regent = null;
            HellsMood(quiet: true);
            Save();
            return;
        }
        var was = Hells.Bounty(book);
        var demi = Hells.Slain(book, e.Kind.Id, _hellLevel);
        _hud.Log($"+{demi:N0} Demi-crowns off the {e.Kind.Name}. The price on you: {Hells.Bounty(book):N0}.");
        if (e.Kind.Id == "hell_warden" && was > 0) _hud.Toast($"A warden down. {demi:N0} Demi-crowns on it, and {Hells.PriceFor(e.Kind.Id, _hellLevel):N0} more on your head: {Hells.Bounty(book):N0}.", 6);
        HellsMood();
    }

    void TendHells(double delta)
    {
        if (_indoors is not { Kind: HellsKind }) return;
        var book = _standing.Hells;
        var l = Hells.Level(_hellLevel);
        var pos = _player.GlobalPosition;
        if (!_player.Downed && l.Hazard is { } hazard)
            foreach (var (at, r) in _hellPools)
                if (Flat2(at, pos) < r)
                {
                    _player.Stats.Lose(_player.Stats.MaxHealth * 0.07 * delta);
                    var now = Time.GetTicksMsec() / 1000.0;
                    if (now - _poolSaidAt > 6)
                    {
                        _poolSaidAt = now;
                        _hud.Toast(hazard switch { DamageKind.Poison => "The black water eats at you. Get out of it.", DamageKind.Frost => "The ice bites to the bone. Get out of it.", _ => "It burns! Get out of the fire." }, 3);
                    }
                    break;
                }
        if ((_hellTick -= delta) > 0) return;
        _hellTick = 0.5;
        _hellFoes.RemoveAll(e => !IsInstanceValid(e));
        TendHellStanding(0.5);
        // With a price on you, every demon down here is after it: the wardens come from far off, the rest when you're close.
        if (!_player.Downed && Hells.Hunted(book))
            foreach (var e in _hellFoes)
                if (e.State == EnemyState.Idle && Flat2(e.GlobalPosition, pos) < (e.Kind.Id is "hell_warden" or "hell_regent" ? 55 : 26))
                    e.Provoke(_player);
        _hud.HellsLine($"{Capitalised(l.Name)}, the {Ordinal(_hellLevel)} of the Nine Hells\n{book.Demi:N0} Demi-crowns   ·   {Hells.Standing(book)}"
            + (Hells.Hunted(book) ? $"   ·   wanted for {Hells.Bounty(book):N0}" : Hells.Sworn(book) ? $"   ·   {Hells.RankTitle(book.Rank)}{(book.Muster is { } m ? m.Done ? " (report to Vhorr)" : $" (muster: {Hells.Level(m.Level).Name})" : "")}" : ""));
    }

    public void LeftTheHells()
    {
        foreach (var e in _hellFoes.Concat(_hellRebels).Concat(_hellSquad).Concat(_hellPlatoon).Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) e.QueueFree();
        _hellFoes.Clear();
        _hellRebels.Clear();
        _hellSquad.Clear();
        _hellPlatoon.Clear();
        _hellHunters.Clear();
        _hellBlooded.Clear();
        _hellPosters.Clear();
        _hellColonies.Clear();
        _hellPools.Clear();
        _regent = null;
        _hud.HellsLine(null);
    }

    // ---- for the self-test ----
    public void GoHellsForTest(int level, bool fromBelow = false) => GoHells(level, fromBelow);
    public (string Verb, Action Act)? HellsActionForTest(Vector3 at) => HellsAction(at);
    public int HellLevelForTest => _hellLevel;
    public IReadOnlyList<Enemy> HellFoesForTest => _hellFoes;
    public Enemy? RegentForTest => _regent;
    public Vector3 HellDownForTest => _hellDown;
    public Vector3 TurncoatForTest => _turncoatAt;
    public IReadOnlyList<(Vector3 At, float Radius)> HellPoolsForTest => _hellPools;
    public IReadOnlyList<(string Name, Vector3 Coffer, int Standing)> HellColoniesForTest =>
        [.. _hellColonies.Select(c => (c.Name, c.Coffer, c.Folk.Count(e => IsInstanceValid(e) && e.State != EnemyState.Dead)))];
    public void HellSlainForTest(Enemy e) => HellSlain(e);
    public void TendHellsForTest() { _hellTick = 0; TendHells(0.01); }
    public HellsBook HellsBookForTest => _standing.Hells;
}
