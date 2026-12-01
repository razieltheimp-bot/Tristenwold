using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Trouble on the land. Out on the roads, away from the towns, a band of robbers comes out of the trees every few
/// minutes of travel, ahead of the hero or behind them (see <see cref="Brigands"/>): bandits, or in the cold north and
/// the crags, barbarians. And along the coast, pirates have come ashore (see <see cref="Coves"/>): their ship anchored
/// off a beach, their tents and fire on the sand, their plunder stacked about, and their captain's chest, to be had by
/// whoever clears the camp. Found, a camp goes on the map; in a few days it's gone, and pitched somewhere else.
/// </summary>
public partial class Main
{
    double _landTick;

    /// <summary>The land's troubles, seen to twice a second.</summary>
    void TendLand(double delta)
    {
        if ((_landTick -= delta) > 0) return;
        _landTick = 0.5;
        TendBands(0.5);
        TendCoves();
        TendChests();
    }

    // ---- bands on the road -------------------------------------------------------------------------------

    readonly Rng _bandRng = new((ulong)Random.Shared.NextInt64());
    /// <summary>How long the hero's been on the road since the last band, and how long until the next.</summary>
    double _bandTravel, _bandNext = -1, _bandQuietUntil;
    Vector3 _bandLastPos;
    List<Enemy>? _band;

    /// <summary>Out on the open road, on foot or mounted: not at sea, aboard, indoors or underground, nor guarding a wagon (that has its own robbers).</summary>
    bool OnTheOpenRoad(Vector3 pos) =>
        _atSea is null && _indoors is null && _cave is null && !AboardShip && !_player.Downed && _guarded is null
        && Brigands.Roadside(_world, pos.X, pos.Z);

    void TendBands(double step)
    {
        var pos = _player.GlobalPosition;
        var moved = new Vector2(pos.X - _bandLastPos.X, pos.Z - _bandLastPos.Z).Length();
        var heading = (pos - _bandLastPos) with { Y = 0 };
        _bandLastPos = pos;
        if (_band is { } band)
        {
            var alive = band.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).ToList();
            if (alive.Count == 0)
            {
                _band = null;
                _bandQuietUntil = _clock + Brigands.Cooldown;
                return;
            }
            // Left far behind: they go back into the trees.
            if (alive.All(e => e.GlobalPosition.DistanceTo(pos) > 320))
            {
                foreach (var e in alive) e.QueueFree();
                _band = null;
                _bandQuietUntil = _clock + Brigands.Cooldown;
            }
            return;
        }
        if (_bandNext < 0) _bandNext = Brigands.Wait(_bandRng, first: true);
        // Only time spent travelling the roads counts: standing about, or a leap across the map, doesn't.
        if (moved / step < 1.5 || moved > 60 || !OnTheOpenRoad(pos)) return;
        _bandTravel += step;
        if (_bandTravel < _bandNext || _clock < _bandQuietUntil || _player.InFight) return;
        if (SpringBand(pos, heading) is null) return;
        _bandTravel = 0;
        _bandNext = Brigands.Wait(_bandRng);
    }

    /// <summary>
    /// A band comes out of the trees, ahead of the hero or behind, a little off the road: never on top of them, never on
    /// the water, never in a town. Null if there was nowhere for them to come from.
    /// </summary>
    List<Enemy>? SpringBand(Vector3 pos, Vector3 heading)
    {
        var dir = heading.LengthSquared() > 0.01f ? heading.Normalized() : (-_player.GlobalTransform.Basis.Z with { Y = 0 }).Normalized();
        if (dir.LengthSquared() < 0.01f) dir = Vector3.Forward;
        var side = new Vector3(-dir.Z, 0, dir.X);
        var ahead = _bandRng.Chance(0.6);
        Vector3? found = null;
        foreach (var (front, s) in new[] { (ahead, 1f), (ahead, -1f), (!ahead, 1f), (!ahead, -1f) })
        {
            var spot = pos + dir * Brigands.Ahead * (front ? 1 : -1) + side * Brigands.Aside * s;
            if (_world.Height(spot.X, spot.Z) < WorldGen.WaterLevel + 0.6 || Brigands.InTown(_world, spot.X, spot.Z)) continue;
            found = spot;
            ahead = front;
            break;
        }
        if (found is not { } at) return null;
        _terrain.EnsureAround(at, 1);
        var barbarian = Brigands.Barbarian(_world.BiomeAt(pos.X, pos.Z)); // the country the hero's travelling through, not the far side of a border 44 m off
        var level = Brigands.Level(_player.Hero.Level, at.X, at.Z);
        var n = Brigands.Size(level, at.X, at.Z, _bandRng);
        var (chief, man) = Brigands.Kinds(barbarian);
        var danger = Northwood.DangerFor(level);
        var band = new List<Enemy>();
        for (var i = 0; i < n; i++)
        {
            var a = i * Mathf.Tau / n;
            var spot = i == 0 ? at : at + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.6f;
            var e = Enemy.Create(Bestiary.Get(i == 0 ? chief : man), spot with { Y = City.FloorAt(spot) + 0.5f }, danger);
            e.Roam = 8;
            AddEnemy(e);
            e.Provoke(_player);
            band.Add(e);
        }
        _band = band;
        var where = ahead ? "ahead" : "behind you";
        _hud.Toast(barbarian
            ? $"Barbarians! {Count(n)} of them come down out of the rocks {where}, painted for war, their warchief roaring them on."
            : $"Bandits! {Count(n)} of them come out of the trees {where}, a chief at their head. \"Your purse, or your life.\"", 7);
        _hud.Log($"Roads: {(barbarian ? "barbarians" : "bandits")} on the road, {n} of them.");
        return band;
    }

    static string Count(int n) => n switch { 3 => "Three", 4 => "Four", 5 => "Five", 6 => "Six", _ => n.ToString() };

    // ---- pirates ashore ----------------------------------------------------------------------------------

    /// <summary>A pirate camp drawn near the hero: the camp, its crew once they're close, and where the captain's chest stands.</summary>
    sealed class CoveCamp(Cove cove, Node3D root, Vector3 chest, int tents)
    {
        public Cove Cove => cove;
        public Node3D Root => root;
        public Vector3 Chest => chest;
        public int Tents => tents;
        public List<Enemy>? Crew { get; set; }
    }

    CoveCamp? _coveCamp;
    const float CovesDrawnWithin = 420, CoveCrewWithin = 170;

    static string CoveFound(Cove c) => $"{c.Id}:found";
    static string CoveCleared(Cove c) => $"{c.Id}:cleared";
    static string CoveLooted(Cove c) => $"{c.Id}:looted";
    bool Cleared(Cove c) => _pursuits.Counters.ContainsKey(CoveCleared(c));

    void TendCoves()
    {
        var pos = _player.GlobalPosition;
        var camps = Coves.Camps(_world, _city.Day);
        // Struck camp and sailed, or left behind.
        if (_coveCamp is { } gone && (!camps.Contains(gone.Cove) || gone.Cove.DistanceTo(pos.X, pos.Z) > CovesDrawnWithin * 1.2f)) DropCove();
        // What's known of camps long since struck is forgotten.
        var period = $"cove:{Coves.Period(_city.Day)}:";
        foreach (var old in _pursuits.Counters.Keys.Where(k => k.StartsWith("cove:") && !k.StartsWith(period)).ToList()) _pursuits.Counters.Remove(old);
        if (_coveCamp is null && _atSea is null && _indoors is null && _cave is null
            && camps.Where(c => c.DistanceTo(pos.X, pos.Z) < CovesDrawnWithin).OrderBy(c => c.DistanceTo(pos.X, pos.Z)).FirstOrDefault() is { } near
            && _terrain.HasGround(new Vector3((float)near.X, 0, (float)near.Z)))
            _coveCamp = PitchCove(near);
        if (_coveCamp is not { } camp) return;
        var c = camp.Cove;
        var d = c.DistanceTo(pos.X, pos.Z);
        if (d < Coves.SeenWithin && !_pursuits.Counters.ContainsKey(CoveFound(c)))
        {
            _pursuits.Counters[CoveFound(c)] = _city.Day;
            _hud.Toast($"Pirates ashore at {c.Name}: a ship at anchor off the beach, tents and a fire on the sand, and a crew of {c.Crew} with their captain. Their plunder's in the captain's chest. It's on your map.", 9);
            _hud.Log($"Found: pirates camped at {c.Name}.");
            Save();
        }
        if (Cleared(c)) return;
        if (camp.Crew is null && d < CoveCrewWithin) camp.Crew = CoveCrew(camp);
        if (camp.Crew is { } crew && crew.All(e => !IsInstanceValid(e) || e.State == EnemyState.Dead))
        {
            _pursuits.Counters[CoveCleared(c)] = 1;
            _city.Renown += 2;
            _standing.Good(1, $"cleared the pirates out of {c.Name}");
            Sound.Ui("quest", -4);
            _hud.Toast($"The last of the pirates at {c.Name} is down. The captain's chest is yours for the opening.", 8);
            Save();
        }
    }

    /// <summary>The camp on the sand: tents on the landward side, the fire in the middle, crates and barrels of plunder, the captain's chest, and the ship lying off.</summary>
    CoveCamp PitchCove(Cove c)
    {
        var root = new Node3D { Name = $"Cove_{c.Id.Replace(':', '_')}" };
        AddChild(root);
        var centre = new Vector3((float)c.X, 0, (float)c.Z);
        _terrain.EnsureAround(centre, 1);
        var sea = new Vector3((float)c.SeaX, 0, (float)c.SeaZ).Normalized();
        var along = new Vector3(-sea.Z, 0, sea.X);
        Vector3 On(Vector3 at) => at with { Y = City.FloorAt(at) };
        var yaw = (float)c.Seaward;
        var tentAt = new[] { centre - sea * 6 + along * 5.5f, centre - sea * 7.5f, centre - sea * 6 - along * 5.5f };
        foreach (var (t, i) in tentAt.Select((t, i) => (t, i)))
            Models.Place(root, "medieval/props/tent.gltf", On(t), 7, yaw + (i - 1) * 0.5f);
        var fire = On(centre);
        Models.Place(root, "ph:fire_pit.glb", fire, 1, solid: false);
        root.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.4f, BottomRadius = 0.5f, Height = 0.25f }, Position = fire + new Vector3(0, 0.12f, 0), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#3a2a1a"), EmissionEnabled = true, Emission = new Color("#ff6a1a"), EmissionEnergyMultiplier = 2 } });
        root.AddChild(new OmniLight3D { Position = fire + new Vector3(0, 1.5f, 0), LightColor = new Color("#ff9a4a"), LightEnergy = 3f, OmniRange = 16, ShadowEnabled = false });
        foreach (var (x, z, model) in new[] { (3.5f, 1.5f, "dungeon/crates_stacked.glb"), (4.6f, -0.6f, "dungeon/barrel_large.glb"), (-3.6f, 1.8f, "dungeon/barrel_large.glb"), (-4.4f, 0.2f, "dungeon/crates_stacked.glb"), (-3.2f, -0.9f, "dungeon/barrel_small.glb") })
            Models.Place(root, model, On(centre + along * x + sea * z), 0.9f, yaw + x, solid: false);
        var chest = On(centre - sea * 3.2f);
        Models.Place(root, "dungeon/chest_gold.glb", chest, 0.9f, yaw, solid: false);
        // Her: at anchor off the beach, side on to it, her boat run up on the sand.
        var ship = new OwnVessel(this) { Called = $"the pirates' ship off {c.Name}", Moored = true };
        root.AddChild(ship);
        ship.GlobalPosition = new Vector3((float)c.ShipX, (float)WorldGen.WaterLevel, (float)c.ShipZ);
        ship.Rotation = new Vector3(0, yaw + Mathf.Pi / 2, 0);
        Models.Place(root, Cargo + "crate_apples.glb", On(centre + sea * 6.5f + along * 2), 1.1f, yaw, solid: false);
        return new CoveCamp(c, root, chest, tentAt.Length);
    }

    /// <summary>The crew about their fire, and their captain.</summary>
    List<Enemy> CoveCrew(CoveCamp camp)
    {
        var c = camp.Cove;
        var centre = new Vector3((float)c.X, 0, (float)c.Z);
        var danger = WorldGen.Danger(centre.X, centre.Z) * (1 + 0.05 * _player.Hero.Level);
        var crew = new List<Enemy>();
        for (var i = 0; i <= c.Crew; i++)
        {
            var a = i * Mathf.Tau / (c.Crew + 1);
            var spot = i == 0 ? camp.Chest + new Vector3(0, 0, 1.4f) : centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 3.4f;
            var e = Enemy.Create(Bestiary.Get(i == 0 ? "pirate_captain" : "pirate"), spot with { Y = City.FloorAt(spot) + 0.5f }, danger);
            e.Roam = 6;
            AddEnemy(e);
            crew.Add(e);
        }
        return crew;
    }

    void DropCove()
    {
        if (_coveCamp is not { } camp) return;
        foreach (var e in camp.Crew ?? []) if (IsInstanceValid(e) && e.State != EnemyState.Dead) e.QueueFree();
        if (IsInstanceValid(camp.Root)) camp.Root.QueueFree();
        _coveCamp = null;
    }

    /// <summary>At the captain's chest: guarded while the crew stand, the plunder once they're down, and empty once it's had.</summary>
    (string Verb, Action Act)? CoveAction(Vector3 pos)
    {
        if (_coveCamp is not { } camp || pos.DistanceTo(camp.Chest with { Y = pos.Y }) > 2.4f) return null;
        var c = camp.Cove;
        if (!Cleared(c)) return ("look at the captain's chest", () => _hud.Toast("Not with its crew still on their feet. Clear the camp first.", 4));
        if (_pursuits.Counters.ContainsKey(CoveLooted(c))) return ("look in the captain's chest", () => _hud.Toast("Empty. You've had everything worth having out of it.", 4));
        return ("open the captain's chest", () => OpenCoveChest(camp));
    }

    void OpenCoveChest(CoveCamp camp)
    {
        var c = camp.Cove;
        var (crowns, goods) = Coves.Chest(Brigands.Level(_player.Hero.Level, c.X, c.Z), new Rng(_world.Seed ^ (ulong)WorldGen.StableHash(c.Id)));
        _player.Crowns += crowns;
        foreach (var (id, n) in goods) _player.Pack.Add(id, n);
        _pursuits.Counters[CoveLooted(c)] = 1;
        Sound.Ui("coin", -2);
        _hud.Toast($"The captain's chest: {crowns} crowns, {string.Join(", ", goods.Select(g => Items.Count(g.Id, g.N)))}.", 8);
        _hud.Log($"Plunder from {c.Name}: {crowns} crowns.");
        Save();
    }

    /// <summary>The pirate camps the hero has found, for the map, while they're there.</summary>
    IEnumerable<(double X, double Z, string Name)> CoveMarks() =>
        Coves.Camps(_world, _city.Day).Where(c => _pursuits.Counters.ContainsKey(CoveFound(c))).Select(c => (c.X, c.Z, $"{c.Name} (pirates)"));

    /// <summary>Whatever the hero's at on the land: a chest of their own or someone else's, or a pirate captain's.</summary>
    (string Verb, Action Act)? LandAction(Vector3 pos) => ChestAction(pos) ?? CoveAction(pos);

    // ---- for the self-test ----

    public IReadOnlyList<Enemy> BandForTest => _band ?? [];
    public IReadOnlyList<Enemy>? SpringBandForTest() => OnTheOpenRoad(_player.GlobalPosition) ? SpringBand(_player.GlobalPosition, -_player.GlobalTransform.Basis.Z) : null;
    public bool OnTheOpenRoadForTest(Vector3 at) => OnTheOpenRoad(at);
    public void ClearBandForTest()
    {
        foreach (var e in _band ?? []) if (IsInstanceValid(e)) e.QueueFree();
        _band = null;
    }
    public void TendLandForTest() { _landTick = 0; TendLand(0.5); }
    public (Cove Cove, int Tents, IReadOnlyList<Enemy> Crew, Vector3 Chest, bool Ship)? CoveForTest =>
        _coveCamp is { } c ? (c.Cove, c.Tents, c.Crew ?? [], c.Chest, c.Root.GetChildren().OfType<OwnVessel>().Any()) : null;
    public bool CoveFoundForTest(Cove c) => _pursuits.Counters.ContainsKey(CoveFound(c));
    public IEnumerable<(double X, double Z, string Name)> CoveMarksForTest => CoveMarks();
    public string? LandVerbForTest => LandAction(_player.GlobalPosition)?.Verb;
    public void LandActForTest() => LandAction(_player.GlobalPosition)?.Act();
}
