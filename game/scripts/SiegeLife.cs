using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A town under siege (see <see cref="Siege"/>), in the world. Come near and it's on: a storm over the town, fires in
/// its streets on the side they're coming from, the town's guards turned out at the gate, and the host forming up out
/// on the fields. They come in three waves, each bigger than the last, marching on the gate and through it for the
/// square, and fighting whatever stands in the way; the third brings the bandits' warlord, or the demons' deviants.
/// The guards go where the hero tells them (O): hold the gate, line the walls, fall back to the square, or charge.
/// Break a wave and the next forms up; break the third and the siege is lifted for everyone, and the town pays.
/// </summary>
public partial class Main
{
    public enum SiegeOrder { Gate, Walls, Square, Charge }

    /// <summary>The two sides in a siege, as the creatures see it (the demons are hell's, whoever they fight).</summary>
    const string TownSide = "siege:town", BanditSide = "siege:bandits";
    /// <summary>How near the town's edge a siege is on for you, and how far out the host forms up past the gate.</summary>
    public const float SiegeNear = 220, MusterOut = 80;

    string? _siegeId;
    Vector3 _siegeCentre, _siegeGate, _siegeOut;
    float _siegeReach;
    bool _siegeCapital;
    int _siegeWaveUp;
    double _siegeTick, _siegeNext;
    SiegeOrder _siegeOrder = SiegeOrder.Gate;
    readonly List<Enemy> _siegeFoes = [], _siegeGuards = [];
    readonly List<Node3D> _siegeFires = [];

    /// <summary>Where a besieged town is and how far it reaches: Tristinwold, a settlement, or a town on the roads.</summary>
    (Vector3 Centre, float Reach, bool Capital)? SiegeSpot(Siege s)
    {
        if (s.Town == CityEconomy.Capital) return (Vector3.Zero, City.OuterRadius, true);
        if (_world.Find(s.Town) is Settlement st) return (new Vector3((float)st.X, 0, (float)st.Z), Math.Max(25, (float)st.Radius), false);
        if (_city.Roads.Towns.TryGetValue(s.Town, out var m)) return (new Vector3((float)m.X, 0, (float)m.Z), 40, false);
        return null;
    }

    /// <summary>Twice a second: the siege near the hero begun or let go, the waves sent, marched and counted, the guards where they're told.</summary>
    void TendSiege(double delta)
    {
        if ((_siegeTick -= delta) > 0) return;
        _siegeTick = 0.5;
        var pos = _player.GlobalPosition;
        Siege? here = null;
        (Vector3 Centre, float Reach, bool Capital) spot = default;
        if (_indoors is null && _cave is null && _atSea is null)
            foreach (var s in _city.Sieges.Where(s => !s.Lifted))
                if (SiegeSpot(s) is { } sp && Flat(sp.Centre, pos) < sp.Reach + SiegeNear && (here is null || Flat(sp.Centre, pos) < Flat(spot.Centre, pos)))
                    (here, spot) = (s, sp);
        if (here?.Id != _siegeId) EndSiegeHere();
        if (here is null) return;
        if (_siegeId is null) BeginSiegeHere(here, spot);

        _siegeFoes.RemoveAll(e => !IsInstanceValid(e) || e.State == EnemyState.Dead);
        _siegeGuards.RemoveAll(e => !IsInstanceValid(e) || e.State == EnemyState.Dead);
        if (_siegeWaveUp > 0 && here.Wave != _siegeWaveUp) // someone else broke it, on the server
        {
            ClearSiegeFoes();
            (_siegeWaveUp, _siegeNext) = (0, 6);
        }
        if (_siegeWaveUp == 0)
        {
            if ((_siegeNext -= 0.5) <= 0) SendWave(here);
        }
        else if (_siegeFoes.Count == 0) WaveBroken(here);
        else March();
        PostGuards();
        _hud.SiegeLine($"{(here.By == SiegeFoe.Demons ? "Demons" : $"{here.Leader}'s bandits")} at {here.TownName}: {(_siegeWaveUp > 0 ? $"wave {Roman(_siegeWaveUp)} of {Sieges.Waves}, {_siegeFoes.Count} left" : $"wave {Roman(here.Wave)} forming up")}\nOrder: {OrderName(_siegeOrder)}{(TouchMode ? "" : "   (O to change)")}");
    }

    void BeginSiegeHere(Siege s, (Vector3 Centre, float Reach, bool Capital) spot)
    {
        (_siegeId, _siegeCentre, _siegeReach, _siegeCapital) = (s.Id, spot.Centre, spot.Reach, spot.Capital);
        if (spot.Capital) _siegeOut = Vector3.Left; // Tristinwold's land gate faces west; the east one's on the docks
        else
        {
            var a = s.Bearing(spot.Centre.X, spot.Centre.Z);
            // Off dry land: come round till the fields in front of the gate aren't the sea.
            for (var k = 0; k < 18; k++)
            {
                var dir = new Vector3((float)Math.Cos(a + k * 0.35), 0, (float)Math.Sin(a + k * 0.35));
                var field = spot.Centre + dir * (spot.Reach + MusterOut);
                if (_world.Height(field.X, field.Z) > WorldGen.WaterLevel + 0.8 || k == 17) { _siegeOut = dir; break; }
            }
        }
        _siegeGate = spot.Centre + _siegeOut * spot.Reach;
        (_siegeWaveUp, _siegeNext, _siegeOrder) = (0, 8, SiegeOrder.Gate);
        _skies?.Besiege(true, s.By == SiegeFoe.Demons);
        TurnOutGuards(s);
        LightFires(s);
        _hud.Banner(s.TownName.ToUpperInvariant() + " UNDER SIEGE", s.By == SiegeFoe.Demons
            ? $"Demons out of {s.Leader} are forming up before the gate"
            : $"{s.Leader}'s bandits are forming up before the gate", 6);
        _hud.Toast($"{s.TownName} is under siege. They'll come at the gate in {Sieges.Waves} waves; the guards are turned out to hold it. O gives them their orders: the gate, the walls, the square, or a charge.", 10);
        Sound.Ui("quest", -2);
    }

    void EndSiegeHere()
    {
        if (_siegeId is null) return;
        ClearSiegeFoes();
        foreach (var g in _siegeGuards.Where(IsInstanceValid)) g.QueueFree();
        _siegeGuards.Clear();
        foreach (var f in _siegeFires.Where(IsInstanceValid)) f.QueueFree();
        _siegeFires.Clear();
        _skies?.Besiege(false, false);
        _hud.SiegeLine(null);
        (_siegeId, _siegeWaveUp) = (null, 0);
    }

    void ClearSiegeFoes()
    {
        foreach (var e in _siegeFoes.Where(IsInstanceValid)) e.QueueFree();
        _siegeFoes.Clear();
    }

    /// <summary>The town's guards, out of the barracks and down to the gate: as many as it has, every wave, to make up the fallen.</summary>
    void TurnOutGuards(Siege s)
    {
        var want = _siegeCapital ? 10 : 6;
        var level = Math.Max(6, _player.Hero.Level - 1);
        for (var i = _siegeGuards.Count; i < want; i++)
        {
            var at = _siegeCentre + (_siegeGate - _siegeCentre) * 0.6f + Across * (i - want / 2f) * 2.2f;
            var g = Enemy.Create(Bestiary.Get("bandit_chief"), at with { Y = City.FloorAt(at) + 0.5f }, Northwood.DangerFor(level), look: "guard");
            g.Stats.Name = _siegeCapital ? "Tristinwold Guard" : $"Guard of {s.TownName}";
            (g.Allied, g.Faction, g.Foe, g.Roam) = (true, TownSide, s.By == SiegeFoe.Demons ? Hell : BanditSide, 3);
            AddEnemy(g);
            g.RefreshPlate();
            _siegeGuards.Add(g);
        }
    }

    /// <summary>Where the host makes for once it's through the gate, and the guards fall back to: the town's square, or in Tristinwold the streets inside the land gate (the inner ring's walled off).</summary>
    Vector3 SiegeSquare => _siegeCapital ? _siegeCentre + _siegeOut * (City.InnerRadius + 16) : _siegeCentre;

    /// <summary>Across the gate: the line the guards stand along.</summary>
    Vector3 Across => new(-_siegeOut.Z, 0, _siegeOut.X);

    /// <summary>The next wave, out on the fields in a column before the gate, and the banner for it.</summary>
    void SendWave(Siege s)
    {
        TurnOutGuards(s);
        var n = Sieges.WaveSize(s.Wave, _siegeCapital);
        var muster = _siegeGate + _siegeOut * MusterOut;
        var spots = new List<Vector3>();
        for (var i = 0; i < n; i++)
        {
            var at = muster + _siegeOut * (i / 4) * 2.4f + Across * (i % 4 - 1.5f) * 2.4f;
            spots.Add(at with { Y = City.FloorAt(at) + 0.5f });
        }
        var level = Math.Max(4, _player.Hero.Level + s.Wave - 2);
        if (s.By == SiegeFoe.Demons)
            foreach (var e in DemonHorde(spots, 6, deviants: s.Wave == Sieges.Waves ? 2 : 0, foe: TownSide)) _siegeFoes.Add(e);
        else
            for (var i = 0; i < spots.Count; i++)
            {
                var warlord = i == 0 && s.Wave == Sieges.Waves;
                var captain = !warlord && i % 6 == 5;
                var e = Enemy.Create(Bestiary.Get(warlord || captain ? "bandit_chief" : "bandit"), spots[i], Northwood.DangerFor(level + (warlord ? 4 : captain ? 2 : 0)));
                (e.Faction, e.Foe) = (BanditSide, TownSide);
                AddEnemy(e);
                if (warlord || captain) { e.Stats.Name = warlord ? s.Leader : "Bandit captain"; e.RefreshPlate(); }
                _siegeFoes.Add(e);
            }
        foreach (var e in _siegeFoes) (e.Raider, e.Roam, e.March) = (true, 2.5f, _siegeGate with { Y = City.FloorAt(_siegeGate) });
        _siegeWaveUp = s.Wave;
        _hud.Banner($"WAVE {Roman(s.Wave)}", s.Wave == Sieges.Waves
            ? s.By == SiegeFoe.Demons ? "The last of them, with deviants at their head" : $"The last of them, {s.Leader} at their head"
            : $"{n} {(s.By == SiegeFoe.Demons ? "demons" : "bandits")} coming for the gate of {s.TownName}", 5);
        Sound.Ui("quest", -2);
    }

    /// <summary>The wave walks on the gate, and through it for the square, shoulder to shoulder; anything in the way, they fight.</summary>
    void March()
    {
        foreach (var e in _siegeFoes)
        {
            if (e.State != EnemyState.Idle) continue;
            var at = e.GlobalPosition;
            var outside = (at - _siegeCentre).Dot(_siegeOut) > _siegeReach - 3;
            var goal = outside ? _siegeGate : SiegeSquare;
            e.March = goal with { Y = City.FloorAt(goal) };
            e.Wander(at); // home is wherever it's got to: a hero it chases isn't let go of for being far from where it started
        }
    }

    /// <summary>The guards to where they've been told, when they're not fighting.</summary>
    void PostGuards()
    {
        var n = _siegeGuards.Count;
        for (var i = 0; i < n; i++)
        {
            var g = _siegeGuards[i];
            if (g.State != EnemyState.Idle) continue;
            var side = i - (n - 1) / 2f;
            var post = _siegeOrder switch
            {
                SiegeOrder.Walls => _siegeCentre + (_siegeOut.Rotated(Vector3.Up, side * 0.09f) * (_siegeReach - 4)),
                SiegeOrder.Square => SiegeSquare + Across * side * 2f,
                SiegeOrder.Charge => _siegeGate + _siegeOut * 28 + Across * side * 3f,
                _ => _siegeGate - _siegeOut * 4 + Across * side * 2.2f,
            };
            g.Roam = _siegeOrder == SiegeOrder.Charge ? 14 : 3;
            g.March = post with { Y = City.FloorAt(post) };
            g.Wander(g.March.Value);
        }
    }

    /// <summary>O: the next order for the guards.</summary>
    void TendOrderKey()
    {
        if (!Keys.Pressed("siege_order") || _siegeId is null) return;
        GiveOrder((SiegeOrder)(((int)_siegeOrder + 1) % 4));
    }

    void GiveOrder(SiegeOrder order)
    {
        _siegeOrder = order;
        _siegeTick = 0; // they go at once
        _hud.Toast($"Order: {OrderName(order)}.", 3);
        Sound.Ui("equip", -6);
    }

    static string OrderName(SiegeOrder o) => o switch
    {
        SiegeOrder.Walls => "line the walls",
        SiegeOrder.Square => "fall back to the square",
        SiegeOrder.Charge => "charge them",
        _ => "hold the gate",
    };

    /// <summary>The wave's down: word to the city (the third lifts the siege, for everyone), and the next forming up.</summary>
    void WaveBroken(Siege s)
    {
        var (wave, town, by) = (s.Wave, s.Town, s.By);
        _siegeWaveUp = 0;
        _siegeNext = 12;
        DoCity(CityAction.SiegeWave(s.Id, _player.Company));
        if (wave < Sieges.Waves)
        {
            _hud.Banner($"WAVE {Roman(wave)} BROKEN", $"Wave {Roman(wave + 1)} is forming up out on the fields", 4);
            Sound.Ui("coin", -6);
            return;
        }
        var crowns = Sieges.Reward(_player.Hero.Level);
        _player.Crowns += crowns;
        GainXp(120 + 25 * _player.Hero.Level);
        _standing.Good(3, $"lifted the siege of {s.TownName}");
        Repute.Deed(3, town);
        _hud.Banner("SIEGE LIFTED", $"{s.TownName} is saved", 6);
        _hud.Toast($"The last of them is down: {(by == SiegeFoe.Demons ? "the demons are broken" : $"{s.Leader}'s bandits are scattered")}, and {s.TownName} is saved. The town's thanks: {crowns} crowns.", 9);
        Sound.Ui("quest", -2);
        Save();
    }

    static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", _ => n.ToString() };

    /// <summary>Fires in the streets on the side they're coming from: wreckage and thatch burning, smoke going up.</summary>
    void LightFires(Siege s)
    {
        var count = _siegeCapital ? 7 : 5;
        var rng = new Random(s.Id.GetHashCode());
        for (var i = 0; i < count; i++)
        {
            var a = (float)(rng.NextDouble() * 1.6 - 0.8);
            var at = _siegeCentre + _siegeOut.Rotated(Vector3.Up, a) * _siegeReach * (0.35f + 0.5f * (float)rng.NextDouble());
            var fire = new SiegeFire(s.By == SiegeFoe.Demons);
            AddChild(fire);
            fire.GlobalPosition = at with { Y = City.FloorAt(at) };
            _siegeFires.Add(fire);
        }
    }

    // ---- for the self-test ----

    public void TendSiegeForTest() { _siegeTick = 0; TendSiege(0); }
    public string? SiegeHereForTest => _siegeId;
    public IReadOnlyList<Enemy> SiegeFoesForTest => _siegeFoes;
    public IReadOnlyList<Enemy> SiegeGuardsForTest => _siegeGuards;
    public int SiegeFiresForTest => _siegeFires.Count(IsInstanceValid);
    public Vector3 SiegeGateForTest => _siegeGate;
    public Vector3 SiegeSquareForTest => SiegeSquare;
    public Vector3 SiegeOutForTest => _siegeOut;
    public void SendWaveNowForTest() { _siegeNext = 0; _siegeTick = 0; TendSiege(0); }
    public void GiveOrderForTest(SiegeOrder o) => GiveOrder(o);
    public SiegeOrder SiegeOrderForTest => _siegeOrder;
}

/// <summary>A fire in a besieged town's street: flames, a column of smoke, and a flickering light; demon fire burns redder.</summary>
public partial class SiegeFire(bool hellish) : Node3D
{
    OmniLight3D? _light;
    float _t;

    public override void _Ready()
    {
        var flame = hellish ? new Color(1f, 0.32f, 0.12f) : new Color(1f, 0.6f, 0.2f);
        AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.5f, 1.1f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#2a2018"), Roughness = 1 }, Position = new Vector3(0, 0.25f, 0), RotationDegrees = new Vector3(0, 30, 6) });
        AddChild(new CpuParticles3D
        {
            Amount = 40, Lifetime = 0.9f, Position = new Vector3(0, 0.4f, 0), EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.6f,
            Direction = Vector3.Up, Spread = 12, Gravity = new Vector3(0, 2.5f, 0), InitialVelocityMin = 1.2f, InitialVelocityMax = 2.4f,
            ScaleAmountMin = 0.5f, ScaleAmountMax = 1.1f, ColorRamp = new Gradient { Offsets = [0f, 0.5f, 1f], Colors = [flame.Lightened(0.4f), flame, new Color(flame, 0)] },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new QuadMesh { Size = new Vector2(0.7f, 0.9f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles } },
        });
        AddChild(new CpuParticles3D
        {
            Amount = 26, Lifetime = 6, Position = new Vector3(0, 1.6f, 0), EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.5f,
            Direction = Vector3.Up, Spread = 10, Gravity = new Vector3(0.6f, 0.8f, 0), InitialVelocityMin = 1.5f, InitialVelocityMax = 2.5f,
            ScaleAmountMin = 2, ScaleAmountMax = 4.5f, ColorRamp = new Gradient { Offsets = [0f, 0.3f, 1f], Colors = [new Color(0.15f, 0.13f, 0.12f, 0), new Color(0.18f, 0.16f, 0.15f, 0.55f), new Color(0.3f, 0.29f, 0.3f, 0)] },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Mesh = new QuadMesh { Size = new Vector2(1.4f, 1.4f), Material = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles } },
        });
        AddChild(_light = new OmniLight3D { LightColor = flame, LightEnergy = 2.2f, OmniRange = 9, Position = new Vector3(0, 1.2f, 0), ShadowEnabled = false });
    }

    public override void _Process(double delta)
    {
        if (_light is null) return;
        _t += (float)delta;
        _light.LightEnergy = 2.2f + Mathf.Sin(_t * 13) * 0.35f + Mathf.Sin(_t * 7.3f) * 0.25f;
    }
}
