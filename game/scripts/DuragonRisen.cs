using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Duragon, Lord of the Seven, as his deaths have made him (see <see cref="Sins.DuragonTitles"/>): every time he climbs
/// back out of the Rift he's a level up, a step stronger, and further gone into the demon, by the count of his deaths the
/// whole server shares, so everyone meets the same Duragon. And the chest on the steps of his throne when he falls: crowns,
/// gems and ingots, pieces off the Rift's own forge, and the sigil of the Sin his death let out, one share for every hero
/// who struck him in the fight.
/// </summary>
public partial class Main
{
    /// <summary>The count of his deaths his body was last built for (his look reads it: see <see cref="UndyingAvatar"/>).</summary>
    static int _duragonRisen;
    bool _duragonStruck;
    Node3D? _duragonChest;
    int _duragonChestFall;

    /// <summary>Where his throne stands in the Depths, and the steps before it, where his chest is left.</summary>
    static Vector3 DuragonThrone => Indoors.StageAt + new Vector3(0, 0.05f, -50);
    static Vector3 DuragonSteps => DuragonThrone + new Vector3(2.6f, 0, 3.4f);

    /// <summary>His look, as his deaths have made it: dusky red from the first, the dragon blood in him turned to fire.</summary>
    static Avatar DuragonLookAt(int deaths) => deaths >= 1 ? DuragonLook with { Dragon = "Red", Eyes = "Red" } : DuragonLook;

    Enemy RaiseDuragon(Vector3 at)
    {
        var deaths = _city.DuragonDeaths;
        _duragonRisen = deaths;
        var level = _city.DuragonLevel;
        var d = Enemy.Create(Bestiary.Get("duragon"), at, Northwood.DangerFor(level), look: "duragon");
        d.Stats.Name = $"{Sins.DuragonTitle(deaths)} (level {level})";
        (d.Faction, d.Roam) = (Hell, 12);
        AddEnemy(d);
        var might = Sins.DuragonMight(deaths);
        d.Stats.SetPools(d.Stats.MaxHealth * might, d.Stats.MaxMana, d.Stats.MaxStamina);
        d.Stats.Heal(1e12);
        d.Stats.DamageMult *= might;
        d.Scale = Vector3.One * Sins.DuragonScale(deaths);
        d.RefreshPlate();
        Aura(d, new Color("#ff3030"), 4);
        DuragonMarks(d, deaths);
        _duragonStruck = false;
        // Whoever strikes him has a share of his chest if he dies this fight: the city keeps the count, for everyone.
        d.Struck = (_, _, _, _) =>
        {
            if (_duragonStruck) return;
            _duragonStruck = true;
            DoCity(CityAction.DuragonStruck(_player.Company));
        };
        return d;
    }

    /// <summary>Every stage he's been through, on him at once.</summary>
    void DuragonMarks(Enemy d, int deaths)
    {
        var body = BonesOf(d);
        var bone = new StandardMaterial3D { AlbedoColor = new Color("#e8e0d0"), Roughness = 0.6f, RimEnabled = true, Rim = 0.3f };
        var fire = Glowing("#ff5a10", 3);
        if (deaths >= 1)
        {
            var mark = Mark(d, "Mark_Risen");
            // His horns kept pale as bone, whatever the blood in him's turned to; and his eyes burning.
            if (body?.Head is { } head) foreach (var m in head.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) m.MaterialOverride = bone;
            var eyes = Glowing("#ff2a10", 6);
            var lit = false;
            foreach (var side in new[] { "LeftEye", "RightEye" })
                if (body?.Attach(side, $"Mark_Risen_{side}") is { } eye) { eye.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.018f, Height = 0.036f }, MaterialOverride = eyes, Position = new Vector3(0, 0, 0.012f) }); lit = true; }
            var at = body is { } b && b.Rest("Head") is { } h ? h.Origin + new Vector3(0, b.Size * 0.45f, b.Size * 0.4f) : new Vector3(0, 2.3f, 0.3f);
            var glow = Lairfolk.Light("#ff2a10", lit ? 1.2f : 2f, 2.5f, flicker: 0.15f);
            if (body?.Space("Head", "Mark_Risen_Glow") is { } face) face.AddChild(Placed(glow, at)); else mark.AddChild(Placed(glow, at));
        }
        if (deaths >= 2)
        {
            // Horns grown huge, and a second, smaller pair under them.
            var mark = body?.Space("Head", "Mark_Horned") ?? Mark(d, "Mark_Horned");
            if (body?.Head is { } head) foreach (var m in head.GetChildren().OfType<Node3D>().Where(n => !n.Name.ToString().StartsWith("Mark_"))) m.Visible = false;
            var size = body?.Size ?? 0.25f;
            var crown = body?.Rest("Head") is { } r ? r.Origin + new Vector3(0, size * 0.8f, -0.01f) : new Vector3(0, 2.2f, 0);
            foreach (var side in new[] { -1f, 1f })
            {
                var root = crown + new Vector3(side * size * 0.42f, 0, 0);
                mark.AddChild(Spike(root, new Vector3(side * 0.8f, 0.9f, -0.5f), size * 2.4f, size * 0.24f, bone));
                mark.AddChild(Spike(root + new Vector3(0, -size * 0.35f, size * 0.2f), new Vector3(side * 1, 0.25f, 0.3f), size * 1.1f, size * 0.13f, bone));
            }
        }
        if (deaths >= 3)
        {
            // Spiked bone at his shoulders (he's a step bigger too: see Sins.DuragonScale).
            foreach (var side in new[] { "Left", "Right" })
            {
                var sign = side == "Left" ? 1f : -1f;
                var shoulder = body?.Space($"{side}UpperArm", $"Mark_Towering_{side}");
                var at = body?.Rest($"{side}UpperArm") is { } r ? r.Origin + new Vector3(0, 0.05f, 0) : new Vector3(sign * 0.45f, 1.9f, 0);
                var holder = shoulder ?? Mark(d, $"Mark_Towering_{side}");
                var plate = new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.14f, Height = 0.14f }, MaterialOverride = bone, Position = at };
                holder.AddChild(plate);
                for (var k = 0; k < 3; k++)
                    holder.AddChild(Spike(at + new Vector3(sign * 0.04f * k, 0.05f, -0.06f + 0.06f * k), new Vector3(sign * 0.5f, 1, -0.2f + 0.2f * k), 0.2f, 0.035f, bone));
            }
            Mark(d, "Mark_Towering");
        }
        if (deaths >= 4)
        {
            // Afire: a burning aura, embers, and his cloak smouldering.
            var mark = Mark(d, "Mark_Burning");
            Aura(mark, new Color("#ff7a20"), 3.5f);
            mark.AddChild(Placed(Lairfolk.Motes(new Color(1f, 0.55f, 0.15f, 0.95f), 0.06f, 70, new Vector3(0.7f, 1.2f, 0.7f), 2.2f), new Vector3(0, 1.4f, 0)));
            var smoulder = new StandardMaterial3D { AlbedoColor = new Color("#3a0c08"), EmissionEnabled = true, Emission = new Color("#ff4010"), EmissionEnergyMultiplier = 0.8f, Roughness = 0.9f };
            foreach (var slot in d.FindChildren("Garment_*", "", true, false).Where(n => n.Name.ToString().Contains("Cloak", StringComparison.OrdinalIgnoreCase)))
                foreach (var m in slot.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()) m.MaterialOverride = smoulder;
        }
        if (deaths >= 5)
        {
            // Great bat wings: leather between long bones.
            var mark = Mark(d, "Mark_Winged");
            var leather = new StandardMaterial3D { AlbedoColor = new Color("#2a0a0a"), CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = 0.9f, RimEnabled = true, Rim = 0.4f, RimTint = 0.8f };
            var spar = new StandardMaterial3D { AlbedoColor = new Color("#4a1a14"), Roughness = 0.7f };
            foreach (var side in new[] { -1f, 1f })
            {
                var wing = new Node3D { Position = new Vector3(side * 0.35f, 1.75f, -0.3f), RotationDegrees = new Vector3(0, side * 28, 0) };
                mark.AddChild(wing);
                for (var k = 0; k < 3; k++)
                {
                    var tilt = 25 - k * 28;
                    wing.AddChild(new MeshInstance3D { Mesh = new QuadMesh { Size = new Vector2(1.6f, 0.9f - k * 0.15f) }, MaterialOverride = leather, Position = new Vector3(side * 0.85f, 0.25f - k * 0.38f, 0), RotationDegrees = new Vector3(0, 0, side * tilt) });
                    wing.AddChild(Spike(new Vector3(0, 0.1f, 0), new Vector3(side * 1, 0.7f - k * 0.55f, 0), 1.9f - k * 0.2f, 0.04f, spar));
                }
            }
        }
        if (deaths >= 6)
        {
            // Hellborn: lava in the cracks of his skin, and a crown of fire.
            var mark = Mark(d, "Mark_Hellborn");
            var lava = new StandardMaterial3D
            {
                AlbedoTexture = Cracks(), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                EmissionEnabled = true, Emission = new Color("#ff5a10"), EmissionEnergyMultiplier = 2.5f, EmissionTexture = Cracks(), Uv1Triplanar = true, Uv1Scale = new Vector3(3, 3, 3),
            };
            foreach (var m in d.Figure.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Skin is not null)) m.MaterialOverlay = lava;
            var size = body?.Size ?? 0.25f;
            var top = body?.Rest("Head") is { } r ? r.Origin + new Vector3(0, size * 1.05f, 0) : new Vector3(0, 2.5f, 0);
            var holder = body?.Space("Head", "Mark_Hellborn_Crown") ?? mark;
            for (var k = 0; k < 7; k++)
            {
                var a = k * Mathf.Tau / 7;
                holder.AddChild(Spike(top + new Vector3(Mathf.Cos(a) * size * 0.5f, 0, Mathf.Sin(a) * size * 0.5f), new Vector3(Mathf.Cos(a) * 0.2f, 1, Mathf.Sin(a) * 0.2f), size * 0.5f, size * 0.07f, fire));
            }
            holder.AddChild(Placed(Lairfolk.Motes(new Color(1f, 0.5f, 0.1f, 0.95f), 0.04f, 30, new Vector3(size * 0.5f, 0.05f, size * 0.5f), 1.4f), top));
        }
    }

    /// <summary>Cracks of light for lava skin: the edges between cells, bright; the rest, clear.</summary>
    static NoiseTexture2D Cracks()
    {
        var ramp = new Gradient();
        ramp.SetColor(0, new Color(1f, 0.55f, 0.1f, 1));
        ramp.SetOffset(0, 0);
        ramp.SetColor(1, new Color(1f, 0.3f, 0f, 0));
        ramp.SetOffset(1, 0.08f);
        ramp.AddPoint(1, new Color(0, 0, 0, 0));
        return new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true, ColorRamp = ramp,
            Noise = new FastNoiseLite { NoiseType = FastNoiseLite.NoiseTypeEnum.Cellular, CellularReturnType = FastNoiseLite.CellularReturnTypeEnum.Distance2Sub, Frequency = 0.03f },
        };
    }

    static StandardMaterial3D Glowing(string hex, float energy) => new()
    {
        AlbedoColor = new Color(hex), EmissionEnabled = true, Emission = new Color(hex), EmissionEnergyMultiplier = energy, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
    };

    static Node3D Mark(Node3D on, string name)
    {
        var n = new Node3D { Name = name };
        on.AddChild(n);
        return n;
    }

    /// <summary>A horn, a spike or a spar: a cone from its root along a direction.</summary>
    static MeshInstance3D Spike(Vector3 root, Vector3 dir, float length, float radius, Material m)
    {
        var d = dir.Normalized();
        var up = Mathf.Abs(d.Dot(Vector3.Forward)) > 0.95f ? Vector3.Right : Vector3.Forward;
        var basis = new Basis(up.Cross(d).Normalized(), d, up.Cross(d).Normalized().Cross(d)).Orthonormalized();
        return new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = radius, Height = length, RadialSegments = 8, Rings = 1 }, MaterialOverride = m,
            Transform = new Transform3D(basis, root + d * length / 2),
        };
    }

    /// <summary>A real body's bones, to hang things on (null for a figure that isn't one).</summary>
    sealed class BodyBones(Skeleton3D skeleton, float size)
    {
        public float Size => size;
        public Transform3D? Rest(string bone) => skeleton.FindBone(bone) is var i and >= 0 ? skeleton.GetBoneGlobalRest(i) : null;
        /// <summary>The horns the body was built with, if any.</summary>
        public Node3D? Head => skeleton.FindChild("Adorn_Head", true, false) as Node3D;

        /// <summary>Something that follows a bone, in the skeleton's own rest space.</summary>
        public Node3D? Space(string bone, string name)
        {
            if (skeleton.FindBone(bone) is var i && i < 0) return null;
            var slot = new BoneAttachment3D { BoneName = bone };
            skeleton.AddChild(slot);
            var space = new Node3D { Name = name, Transform = skeleton.GetBoneGlobalRest(i).AffineInverse() };
            slot.AddChild(space);
            return space;
        }

        /// <summary>Something right on a bone.</summary>
        public Node3D? Attach(string bone, string name)
        {
            if (skeleton.FindBone(bone) < 0) return null;
            var slot = new BoneAttachment3D { BoneName = bone, Name = name };
            skeleton.AddChild(slot);
            return slot;
        }
    }

    static BodyBones? BonesOf(Enemy e)
    {
        if (e.Figure.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().FirstOrDefault() is not { } sk || sk.FindBone("Head") is var head && head < 0) return null;
        var top = e.Figure.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>().Where(m => m.Skin is not null && m.Mesh is not null).Select(m => m.Mesh.GetAabb().End.Y).DefaultIfEmpty(0).Max();
        var rest = sk.GetBoneGlobalRest(head).Origin.Y;
        return new BodyBones(sk, top > rest ? top - rest : 0.25f);
    }

    // ---- his fall, and his chest ----------------------------------------------------------------------------------------

    /// <summary>He's down: the city's told (the next Sin climbs out past him), and his chest is left on his throne's steps.</summary>
    void DuragonSlain()
    {
        _duragon = null;
        var released = _city.SinsReleased;
        var title = Sins.DuragonTitle(_city.DuragonDeaths);
        DoCity(CityAction.DuragonFell(_player.Company));
        var level = _player.Hero.Level;
        GainXp(400 + 50 * level);
        Sound.Ui("coin", -2);
        var sin = _city.SinsReleased > released ? Sins.All[_city.SinsReleased - 1] : null;
        _hud.Toast($"{title} falls into his own Rift, laughing, and the fire swallows him. He'll climb back out, and worse." +
            (sin is not null ? $" And past him, up out of the Rift, climbs {sin.Name}, the Sin of {sin.Sin}." : "") +
            " On the steps of his throne there's an iron-bound chest.", 12);
        if (sin is not null) _hud.Log($"{sin.Name}, the Sin of {sin.Sin}, is out of the Rift.");
        TendDuragonChest();
        Save();
    }

    DuragonSpoil? MySpoil => _city.DuragonSpoils.FirstOrDefault(s => s.Hero == _player.Company);

    /// <summary>A share of his chest owed to this hero: it waits for them on the steps, in the Depths.</summary>
    void TendDuragonChest()
    {
        var spoil = _indoors?.Kind == "depths" ? MySpoil : null;
        if (_duragonChest is not null && (!IsInstanceValid(_duragonChest) || spoil is null || spoil.Fall != _duragonChestFall))
        {
            if (IsInstanceValid(_duragonChest)) _duragonChest.QueueFree();
            _duragonChest = null;
        }
        if (spoil is null || _duragonChest is not null || _indoors is null) return;
        _duragonChest = new Node3D { Name = "DuragonChest", Position = DuragonSteps };
        _indoors.AddChild(_duragonChest);
        _duragonChestFall = spoil.Fall;
        var iron = new StandardMaterial3D { AlbedoColor = new Color("#2a2622"), Metallic = 0.8f, Roughness = 0.45f };
        var wood = new StandardMaterial3D { AlbedoColor = new Color("#3a2418"), Roughness = 0.9f };
        _duragonChest.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.8f, 1) }, MaterialOverride = wood, Position = new Vector3(0, 0.4f, 0) });
        _duragonChest.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.5f, BottomRadius = 0.5f, Height = 1.6f }, MaterialOverride = wood, Position = new Vector3(0, 0.8f, 0), RotationDegrees = new Vector3(0, 0, 90) });
        foreach (var x in new[] { -0.6f, 0, 0.6f })
            _duragonChest.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.12f, 1.36f, 1.04f) }, MaterialOverride = iron, Position = new Vector3(x, 0.66f, 0) });
        _duragonChest.AddChild(Placed(Lairfolk.Light("#ffc060", 1.2f, 5, flicker: 0.05f), new Vector3(0, 1.6f, 0.6f)));
        _duragonChest.AddChild(Placed(Lairfolk.Motes(new Color(1f, 0.85f, 0.4f, 0.8f), 0.04f, 20, new Vector3(0.7f, 0.2f, 0.4f), 0.6f), new Vector3(0, 1.1f, 0)));
    }

    (string Verb, Action Act)? DuragonChestAction(Vector3 pos) =>
        _duragonChest is { } c && IsInstanceValid(c) && pos.DistanceTo(c.GlobalPosition with { Y = pos.Y }) < 3 ? ("open Duragon's chest", OpenDuragonChest) : null;

    void OpenDuragonChest()
    {
        if (MySpoil is not { } spoil) return;
        var rng = new Rng((ulong)WorldGen.StableHash($"{spoil.Hero}|{spoil.Fall}") ^ 0xD0A6);
        var loot = Sins.ChestSpoils(rng, spoil.Level, spoil.Sigil.Length > 0 ? spoil.Sigil : null);
        var crowns = Sins.ChestCrowns(spoil.Level);
        _player.Crowns += crowns;
        foreach (var (id, n) in loot) _player.Pack.Add(id, n);
        DoCity(CityAction.DuragonSpoilsTaken(spoil.Hero, spoil.Fall));
        Sound.Ui("coin");
        Effects.Burst(this, DuragonSteps + Vector3.Up, DamageKind.Fire, 2);
        _hud.Toast($"The lid comes up hard. Inside: {crowns} crowns, and {string.Join(", ", loot.Select(l => Items.Count(l.Id, l.N)))}.", 14);
        TendDuragonChest();
        Save();
    }

    /// <summary>Somebody else on the server has killed him: he's gone into the Rift here too.</summary>
    void TendDuragonGone()
    {
        if (_duragon is not { } d || !IsInstanceValid(d) || d.State == EnemyState.Dead || !_city.DuragonDown) return;
        _duragon = null;
        _deepFoes.Remove(d);
        Effects.Burst(this, d.GlobalPosition + Vector3.Up, DamageKind.Fire, 4);
        d.QueueFree();
        _hud.Toast("Duragon reels, struck down somewhere by someone else, and topples back into his Rift. If you struck him today, there's a share of his chest on the steps for you.", 10);
    }

    // ---- for the self-test ----------------------------------------------------------------------------------------------

    public Node3D? DuragonChestForTest => _duragonChest is { } c && IsInstanceValid(c) ? c : null;
    public (string Verb, Action Act)? DuragonChestActionForTest => _duragonChest is { } c && IsInstanceValid(c) ? DuragonChestAction(c.GlobalPosition) : null;
    public void TendDuragonChestForTest() => TendDuragonChest();
}
