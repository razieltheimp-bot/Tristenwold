using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Going down under the world's places (see <see cref="Dungeons"/>): a barrow's tomb, catacombs, a bandits' hideout
/// in old cellars, a goblin warren, an old dwarf hall. E at the way in takes the hero down; whoever keeps the place is
/// waiting in its rooms, the master of it at the far end by a chest; a fetch quest for a barrow finds its thing in the
/// burial chamber. Clear one out and it stays quiet a few days, then something moves back in.
/// </summary>
public partial class Main
{
    Settlement? _dungeonSite;
    Enemy? _dungeonBoss;
    readonly List<Enemy> _dungeonFoes = [];
    readonly List<Pickup> _dungeonPickups = [];
    List<(Settlement Site, DungeonKind Kind, Vector3 Door)> _doorsNear = [];
    Vector3 _doorsFrom = new(float.MaxValue, 0, 0);

    /// <summary>The place whose dungeon the hero is down in, if they are.</summary>
    public Settlement? DungeonSite => _indoors is not null ? _dungeonSite : null;
    IEnumerable<Pickup> DungeonPickups => _dungeonPickups.Where(IsInstanceValid);

    public bool DungeonCleared(string siteId) => _pursuits.Counters.ContainsKey(Dungeons.ClearedKey(siteId, _city.Day));

    /// <summary>The ways down near here, looked up again only once the hero has gone a little way.</summary>
    List<(Settlement Site, DungeonKind Kind, Vector3 Door)> DoorsNear(Vector3 pos)
    {
        var here = pos with { Y = 0 };
        if (_doorsFrom.DistanceTo(here) < 20) return _doorsNear;
        _doorsFrom = here;
        _doorsNear = [];
        foreach (var s in _world.SitesNear(pos.X, pos.Z, 90))
            if (Dungeons.Of(_world, s) is { } kind)
            {
                var (x, z) = Dungeons.Door(s, kind);
                _doorsNear.Add((s, kind, new Vector3((float)x, 0, (float)z)));
            }
        return _doorsNear;
    }

    (string Verb, Action Act)? DungeonAction(Vector3 pos)
    {
        if (_indoors is not null) return HoardAction(pos);
        if (_cave is not null || _atSea is { UnderWay: true } || _player.Mount is not null) return null;
        foreach (var (site, kind, door) in DoorsNear(pos))
            if (new Vector2(door.X - pos.X, door.Z - pos.Z).Length() < 2.8f)
                return ($"{Dungeons.Verb(kind)} ({site.Name})", () => EnterDungeon(site));
        return null;
    }

    /// <summary>Down the way in, coming back up in front of it.</summary>
    public void EnterDungeon(Settlement site)
    {
        if (Dungeons.Of(_world, site) is not { } kind) return;
        var (x, z) = Dungeons.Door(site, kind);
        var step = new Vector3((float)x, 0, (float)z + 2.4f); // every way in faces south
        step.Y = (float)_world.Height(step.X, step.Z);
        _dungeonSite = site;
        _explored.Rumored.Remove(site.Id);
        _explored.Discovered.Add(site.Id);
        GoInside(Dungeons.Indoor(kind), Dungeons.Seed(site), step);
        _hud.Toast(DungeonCleared(site.Id)
            ? $"The {Dungeons.Called(kind)} under {site.Name} is quiet. Whatever kept it is gone, for now."
            : kind switch
            {
                DungeonKind.Tomb => $"Down into {site.Name}. The air is cold and old, and something in the dark has heard you.",
                DungeonKind.Catacombs => $"The catacombs under {site.Name} go on further than the barrow has any right to.",
                DungeonKind.Hideout => $"Old cellars under {site.Name}: lamplight, and voices, and the smell of stolen ale.",
                DungeonKind.Warren => $"The goblin warren under {site.Name} stinks of smoke and worse. Mind your head.",
                _ => $"An old dwarf hall, under {site.Name}. The stone is cut true still. Something heavy moves deep inside.",
            }, 7);
    }

    /// <summary>
    /// Whoever keeps the place, set out room by room as the hero comes down (nobody, if it's been cleared this while),
    /// and, in a barrow, anything a fetch quest sent the hero for.
    /// </summary>
    public void PeopleTheDungeon(Indoors room, DungeonKind kind)
    {
        _dungeonFoes.Clear();
        _dungeonPickups.Clear();
        _dungeonBoss = null;
        if (_dungeonSite is not { } site || Dungeons.Of(_world, site) != kind || room.Maze is null) return;
        if (Dungeons.FindBelow(site) && room.FindAt is { } find)
        {
            var finds = _journal.Open.Where(e => e.Quest.TargetId == site.Id && e.Quest.Kind == QuestKind.Fetch && e.Stage == QuestStage.Active).ToList();
            for (var i = 0; i < finds.Count; i++)
            {
                var thing = new Pickup { QuestId = finds[i].Quest.Id, Item = finds[i].Quest.Item!, Position = find + new Vector3(i * 0.9f - (finds.Count - 1) * 0.45f, 0, 0) };
                room.AddChild(thing);
                _dungeonPickups.Add(thing);
            }
        }
        if (DungeonCleared(site.Id)) return;
        var danger = WorldGen.Danger(site.X, site.Z) * Dungeons.Toughness(kind) + _player.Hero.Level * 0.03;
        var rooms = room.Maze.Rooms.ToDictionary(r => r.Id);
        foreach (var group in Dungeons.Foes(kind, site, room.SideRooms, room.Seed).GroupBy(f => f.Room))
        {
            if (!rooms.TryGetValue(group.Key, out var m)) continue;
            var (at, size) = room.RoomSpan(m);
            var them = group.OrderBy(f => f.Boss).ToList();
            var minions = them.Count(f => !f.Boss);
            var spread = Math.Min(2.2f, (size.X - 1.5f) / Math.Max(1, minions));
            for (var i = 0; i < them.Count; i++)
            {
                var f = them[i];
                var spot = f.Boss
                    ? at + new Vector3(0, 0.3f, -size.Y * 0.22f)
                    : at + new Vector3((i - (minions - 1) / 2f) * spread, 0.3f, size.Y * (group.Key == "boss" ? 0.05f : 0.08f));
                var e = Enemy.Create(Bestiary.Get(f.KindId), spot, danger * (f.Boss ? 1.1 : 1), site.Id);
                e.Roam = 2;
                AddEnemy(e);
                _dungeonFoes.Add(e);
                if (f.Boss) _dungeonBoss = e;
            }
        }
    }

    /// <summary>Gone back up (or away): whoever was down there is put away until next time.</summary>
    public void LeftTheDungeon()
    {
        foreach (var e in _dungeonFoes.Where(IsInstanceValid)) e.QueueFree();
        _dungeonFoes.Clear();
        _dungeonPickups.Clear();
        _dungeonBoss = null;
        _dungeonSite = null;
    }

    /// <summary>The last of them down: the place is quiet, and stays so a few days.</summary>
    void TendDungeon()
    {
        if (_dungeonFoes.Count == 0 || _dungeonSite is not { } site || _dungeonFoes.Any(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) return;
        _dungeonFoes.Clear();
        _pursuits.Counters[Dungeons.ClearedKey(site.Id, _city.Day)] = 1;
        var kind = Dungeons.Of(_world, site) ?? DungeonKind.Tomb;
        GainXp((int)((kind == DungeonKind.Tomb ? 30 : 80) * Dungeons.Toughness(kind)) + 6 * _player.Hero.Level);
        Sound.Ui("quest");
        _hud.Toast($"The {Dungeons.Called(kind)} under {site.Name} is quiet. It'll stay so a few days, before something moves back in.", 8);
        Save();
    }

    /// <summary>A new job at a place sends you back to it: whatever was cleared out of it is back.</summary>
    void RestockDungeon(string siteId) => _pursuits.Counters.Remove(Dungeons.ClearedKey(siteId, _city.Day));

    /// <summary>The chest at the far end: shut while its keeper stands, emptied once each time the place fills again.</summary>
    (string Verb, Action Act)? HoardAction(Vector3 pos)
    {
        if (_indoors?.HoardAt is not { } chest || _dungeonSite is not { } site || pos.DistanceTo(chest) > 2.6f) return null;
        if (_pursuits.Counters.ContainsKey(Dungeons.ChestKey(site.Id, _city.Day))) return null;
        return ("open the chest", () => OpenHoard(site));
    }

    void OpenHoard(Settlement site)
    {
        var kind = Dungeons.Of(_world, site) ?? DungeonKind.Tomb;
        var keeper = _dungeonBoss is { } b && IsInstanceValid(b) && b.State != EnemyState.Dead ? b
            : _dungeonBoss is null ? _dungeonFoes.FirstOrDefault(e => IsInstanceValid(e) && e.State != EnemyState.Dead) : null;
        if (keeper is not null)
        {
            _hud.Toast($"Not with the {keeper.Stats.Name} still standing over it.", 3);
            return;
        }
        _pursuits.Counters[Dungeons.ChestKey(site.Id, _city.Day)] = 1;
        var (crowns, items) = Dungeons.Hoard(kind, WorldGen.LevelAt(site.X, site.Z));
        _player.Crowns += crowns;
        foreach (var (id, n) in items) _player.Pack.Add(id, n);
        Sound.Ui("pickup");
        _hud.Toast($"In the chest: {crowns} crowns, {string.Join(", ", items.Select(i => Items.Count(i.Id, i.N)))}.", 9);
        Save();
    }

    // For the self-test.
    public IReadOnlyList<Enemy> DungeonFoes => _dungeonFoes;
    public Enemy? DungeonBoss => _dungeonBoss;
    public IEnumerable<Pickup> DungeonPickupsForTest => DungeonPickups;
    public (string Verb, Action Act)? DungeonActionForTest(Vector3 at) => DungeonAction(at);
}

/// <summary>The rooms under the world, furnished by kind.</summary>
public partial class Indoors
{
    /// <summary>Where the chest at the far end is, and where a fetch quest's find is laid (a barrow's sarcophagus).</summary>
    public Vector3? HoardAt { get; private set; }
    public Vector3? FindAt { get; private set; }

    Vector3 L(Vector3 global) => global - Stage;

    static StandardMaterial3D Fire(string colour = "#ffb040", string glow = "#ff6a10") =>
        new() { AlbedoColor = new Color(colour), EmissionEnabled = true, Emission = new Color(glow), EmissionEnergyMultiplier = 2.6f };

    /// <summary>An iron bowl of coals on a stand, alight.</summary>
    void Brazier(Vector3 at, string glow = "#ff9a4a")
    {
        var iron = Lairfolk.Plain("#2e2e32", 0.5f, 0.8f);
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.12f, Height = 0.9f }, MaterialOverride = iron, Position = at + new Vector3(0, 0.45f, 0) });
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.22f, Height = 0.3f }, MaterialOverride = iron, Position = at + new Vector3(0, 1.0f, 0) });
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.36f, BottomRadius = 0.36f, Height = 0.06f }, MaterialOverride = Fire(), Position = at + new Vector3(0, 1.14f, 0) });
        Light(L(at) + new Vector3(0, 1.8f, 0), 1.3f, 9, glow);
    }

    /// <summary>A clay urn, and its lid.</summary>
    void Urn(Vector3 at, float size = 1, string clay = "#8a5a3a")
    {
        var m = Lairfolk.Plain(clay, 0.9f);
        AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.2f * size, Height = 0.46f * size }, MaterialOverride = m, Position = at + new Vector3(0, 0.22f * size, 0) });
        AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.1f * size, BottomRadius = 0.12f * size, Height = 0.14f * size }, MaterialOverride = m, Position = at + new Vector3(0, 0.48f * size, 0) });
    }

    /// <summary>A stone coffin with its lid on (or shoved half off).</summary>
    void Sarcophagus(Vector3 at, float yaw, bool ajar)
    {
        Block(at + new Vector3(0, 0.45f, 0), new Vector3(1.2f, 0.9f, 2.4f), Surface.Stone);
        AddChild(new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(1.35f, 0.18f, 2.55f) }, MaterialOverride = Photo(Surface.DarkStone),
            Position = at + new Vector3(ajar ? 0.35f : 0, 0.99f, ajar ? 0.3f : 0), Rotation = new Vector3(0, yaw + (ajar ? 0.25f : 0), 0),
        });
    }

    /// <summary>Squared pillars along both walls of a room and a lintel across between each pair: the low vaults of an old tomb.</summary>
    void Vaults(Vector3 at, Vector2 size, float high, float every)
    {
        for (var z = -size.Y / 2 + every / 2; z < size.Y / 2; z += every)
        {
            foreach (var side in new[] { -1f, 1f })
                Block(at + new Vector3(side * (size.X / 2 - 0.3f), high / 2, z), new Vector3(0.6f, high, 0.6f), Surface.Stone);
            Part(L(at) + new Vector3(0, high - 0.2f, z), new Vector3(size.X, 0.4f, 0.55f), Surface.Stone);
        }
    }

    void Scatter(Vector3 at, Vector2 size, Rng rng, string[] what, int n, float scale = 1.1f)
    {
        for (var i = 0; i < n; i++)
            Put(rng.Pick(what), at.X - Stage.X + ((float)rng.NextDouble() - 0.5f) * (size.X - 2), at.Z - Stage.Z + ((float)rng.NextDouble() - 0.5f) * (size.Y - 2), scale, (float)rng.NextDouble() * 6, solid: false);
    }

    static readonly string[] Bones = ["halloween/bone_A.gltf", "halloween/bone_B.gltf", "halloween/bone_C.gltf", "halloween/skull.gltf", "halloween/ribcage.gltf"];

    void FurnishDungeon(DungeonKind d, float wide, float deep, float high)
    {
        if (Maze is null) return;
        var rng = new Rng((ulong)Math.Abs(seed) + 0xD0);
        var rooms = Maze.Rooms.ToDictionary(r => r.Id);
        Sign(new Vector3(0, 2.6f, deep / 2 - 0.8f), "The way out");
        if (d == DungeonKind.Tomb) TombRooms(rooms["ante"], rooms["burial"], high, rng);
        else
        {
            foreach (var (m, i) in SideRooms.Select((m, i) => (m, i))) SideRoom(d, m, i, high, rng);
            BossRoom(d, rooms["boss"], high, rng);
            var (door, _) = RoomSpan(rooms["door"]);
            Light(L(door) + new Vector3(0, 2.4f, 0), 1, 9, "#ffb070");
        }
        main.PeopleTheDungeon(this, d);
    }

    /// <summary>A barrow's tomb: the antechamber with its niches of urns and its coffins, the burial chamber with the king's sarcophagus between two braziers.</summary>
    void TombRooms(WarrenRoom ante, WarrenRoom burial, float high, Rng rng)
    {
        var (a, asz) = RoomSpan(ante);
        Vaults(a, asz, high, 2.6f);
        foreach (var side in new[] { -1f, 1f })
        {
            // Niches in the walls: a stone shelf, and urns on it.
            for (var z = -asz.Y / 2 + 1.3f; z < asz.Y / 2 - 1; z += 2.6f)
            {
                Part(L(a) + new Vector3(side * (asz.X / 2 - 0.35f), 1.0f, z), new Vector3(0.5f, 0.1f, 1.6f), Surface.DarkStone);
                Urn(a + new Vector3(side * (asz.X / 2 - 0.35f), 1.05f, z - 0.4f), 0.8f);
                if (rng.Chance(0.6)) Urn(a + new Vector3(side * (asz.X / 2 - 0.35f), 1.05f, z + 0.4f), 0.7f, "#6a4a3a");
            }
            Put("halloween/coffin.gltf", a.X - Stage.X + side * (asz.X / 2 - 1.4f), a.Z - Stage.Z - 0.6f, 1.1f, Mathf.Pi / 2, solid: false);
            Put("dungeon/torch_mounted.glb", a.X - Stage.X + side * (asz.X / 2 - 0.1f), a.Z - Stage.Z + 1.2f, 1, -side * Mathf.Pi / 2, solid: false, y: 1.7f);
        }
        Scatter(a, asz, rng, Bones, 5);
        Light(L(a) + new Vector3(0, 2.2f, 0.5f), 0.9f, 9, "#ff9a4a");

        var (b, bsz) = RoomSpan(burial);
        Vaults(b, bsz, high, 3.2f);
        Sarcophagus(b + new Vector3(0, 0, -0.6f), 0, ajar: false);
        FindAt = b + new Vector3(0, 1.08f, -0.6f); // laid on the lid
        foreach (var side in new[] { -1f, 1f })
        {
            Brazier(b + new Vector3(side * 2, 0, -0.6f), "#ff8a3a");
            Urn(b + new Vector3(side * (bsz.X / 2 - 1), 0, -bsz.Y / 2 + 0.8f), 1.3f);
            Put("halloween/candle_triple.gltf", b.X - Stage.X + side * 1.1f, b.Z - Stage.Z + 1.2f, 1.2f, solid: false);
        }
        Put("dungeon/chest.glb", b.X - Stage.X + bsz.X / 2 - 1.2f, b.Z - Stage.Z + 0.6f, 0.75f, -Mathf.Pi / 2);
        HoardAt = b + new Vector3(bsz.X / 2 - 2.2f, 0, 0.6f);
        Put("dungeon/coin_stack_medium.glb", b.X - Stage.X - bsz.X / 2 + 1.2f, b.Z - Stage.Z + 0.8f, 0.8f, solid: false);
        Sign(L(b) + new Vector3(0, 2.4f, -bsz.Y / 2 + 0.6f), "Here the first kings lie");
        Scatter(b, bsz, rng, Bones, 3);
    }

    /// <summary>A side room, dressed by what the place is.</summary>
    void SideRoom(DungeonKind d, WarrenRoom m, int i, float high, Rng rng)
    {
        var (at, size) = RoomSpan(m);
        var (x, z) = (at.X - Stage.X, at.Z - Stage.Z);
        switch (d)
        {
            case DungeonKind.Catacombs:
                // Shelves of the dead along the back wall, skulls in rows; a coffin or two; candles.
                for (var row = 0; row < 3; row++)
                {
                    Part(new Vector3(x, 0.5f + row * 0.8f, z - size.Y / 2 + 0.35f), new Vector3(size.X - 1, 0.1f, 0.5f), Surface.DarkStone);
                    for (var k = -2; k <= 2; k++)
                        if (rng.Chance(0.7)) Put("halloween/skull.gltf", x + k * (size.X - 1.6f) / 5, z - size.Y / 2 + 0.35f, 0.8f, (float)rng.NextDouble() - 0.5f, solid: false, y: 0.56f + row * 0.8f);
                }
                Put(rng.Chance(0.5) ? "halloween/coffin.gltf" : "halloween/coffin_decorated.gltf", x + size.X / 4, z + 0.4f, 1.1f, (float)rng.NextDouble() * 0.4f, solid: false);
                Put("halloween/candle_triple.gltf", x - size.X / 4, z + size.Y / 4, 1.1f, solid: false);
                Scatter(at, size, rng, Bones, 3);
                Glow(at + Vector3.Up * 2.5f, "#8ac8b0", 0.9f, 9);
                break;
            case DungeonKind.Hideout:
                switch (i % 3)
                {
                    case 0: // the store: crates, barrels, kegs of stolen ale
                        Put("dungeon/crates_stacked.glb", x - size.X / 2 + 1.1f, z - size.Y / 2 + 1.1f, 0.8f, 0.3f);
                        Put("dungeon/barrel_large.glb", x + size.X / 2 - 1, z - size.Y / 2 + 1, 0.6f);
                        Put("dungeon/keg.glb", x + size.X / 2 - 1.1f, z + 0.6f, 0.7f, 1.2f);
                        Put("medieval/props/sack.gltf", x - size.X / 2 + 1.2f, z + 0.8f, 1.5f, solid: false);
                        break;
                    case 1: // where they sleep: bedrolls round a lamp
                        foreach (var s in new[] { -1f, 1f })
                            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.8f, 0.12f, 1.9f) }, MaterialOverride = Lairfolk.Plain(s < 0 ? "#6a5a3a" : "#4a5a6a", 1), Position = at + new Vector3(s * (size.X / 2 - 1), 0.06f, -0.4f) });
                        Put("dungeon/trunk_medium_A.glb", x, z - size.Y / 2 + 0.9f, 0.6f);
                        break;
                    default: // where they drink and dice
                        Put("dungeon/table_medium.glb", x, z - 0.3f, 0.8f);
                        Put("dungeon/stool.glb", x - 1.3f, z - 0.3f, 0.7f, solid: false);
                        Put("dungeon/stool.glb", x + 1.3f, z - 0.3f, 0.7f, solid: false);
                        Put("dungeon/candle_lit.glb", x, z - 0.3f, 1, solid: false, y: 0.85f);
                        Put("dungeon/barrel_small_stack.glb", x + size.X / 2 - 1, z - size.Y / 2 + 1, 0.7f);
                        break;
                }
                Glow(at + Vector3.Up * 2.4f, "#ffc070", 1.1f, 9);
                break;
            case DungeonKind.Warren:
                // Junk heaps, gnawed bones and a smoky cooking fire.
                for (var k = 0; k < 3; k++)
                    Block(at + new Vector3(((float)rng.NextDouble() - 0.5f) * (size.X - 2.5f), 0.3f, -size.Y / 2 + 0.9f + (float)rng.NextDouble() * 0.6f), new Vector3(0.9f + (float)rng.NextDouble(), 0.6f + (float)rng.NextDouble() * 0.5f, 0.9f), Surface.DarkStone);
                Put("dungeon/rubble_large.glb", x - size.X / 4, z + size.Y / 4, 0.6f, (float)rng.NextDouble() * 6, solid: false);
                Put("dungeon/box_small.glb", x + size.X / 4, z - size.Y / 4, 0.7f, (float)rng.NextDouble(), solid: false);
                AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.55f, Height = 0.16f }, MaterialOverride = Fire("#ffa030", "#ff5a10"), Position = at + new Vector3(0, 0.08f, 0.3f) });
                Scatter(at, size, rng, Bones, 4);
                Glow(at + Vector3.Up * 1.6f, "#ff8a3a", 1.1f, 8);
                break;
            default: // the dwarf hall: dressed stone, old tables, pillars; a forge gone cold in one, rune-light in another
                foreach (var sx in new[] { -1f, 1f })
                    foreach (var sz in new[] { -1f, 1f })
                        Put("dungeon/pillar.glb", x + sx * (size.X / 2 - 1), z + sz * (size.Y / 2 - 1), 1.5f, solid: false);
                if (i % 2 == 0)
                {
                    Slab(new Vector3(x, 0.45f, z - 0.4f), new Vector3(1.4f, 0.9f, 3), Surface.Stone); // a long stone table
                    Put("dungeon/table_long_decorated_A.glb", x, z + size.Y / 2 - 1.2f, 0.7f, Mathf.Pi / 2, solid: false);
                    Glow(at + Vector3.Up * 3, "#ffc890", 1, 11);
                }
                else
                {
                    var rune = new StandardMaterial3D { AlbedoColor = new Color("#8ac8ff"), EmissionEnabled = true, Emission = new Color("#4aa0ff"), EmissionEnergyMultiplier = 2.4f, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
                    for (var k = 0; k < 5; k++) AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.14f + k % 3 * 0.05f, 0.34f, 0.03f) }, MaterialOverride = rune, Position = at + new Vector3(-1 + k * 0.5f, 2.4f, -size.Y / 2 + 0.05f) });
                    Block(at + new Vector3(0, 0.6f, -size.Y / 2 + 1), new Vector3(1.6f, 1.2f, 1), Surface.DarkStone);
                    Glow(at + Vector3.Up * 3, "#8ac8ff", 1, 11);
                }
                Scatter(at, size, rng, ["dungeon/rubble_large.glb", "halloween/bone_A.gltf", "halloween/skull.gltf"], 3, 0.7f);
                break;
        }
    }

    /// <summary>The room at the end: the master's seat, the chest behind it, and light to fight by.</summary>
    void BossRoom(DungeonKind d, WarrenRoom m, float high, Rng rng)
    {
        var (at, size) = RoomSpan(m);
        var (x, z) = (at.X - Stage.X, at.Z - Stage.Z);
        var back = z - size.Y / 2 + 1.1f;
        HoardAt = Stage + new Vector3(x, 0, back + 1.1f);
        switch (d)
        {
            case DungeonKind.Catacombs:
                Slab(new Vector3(x, 0.15f, back + 0.4f), new Vector3(5, 0.3f, 2.6f), Surface.DarkStone); // the dais
                Sarcophagus(Stage + new Vector3(x - 2.6f, 0.3f, back + 0.4f) with { Y = Stage.Y }, 0, ajar: true);
                Put("dungeon/chest_gold.glb", x, back, 0.7f);
                foreach (var s in new[] { -1f, 1f })
                {
                    Brazier(at + new Vector3(s * (size.X / 2 - 1.4f), 0, 0), "#7ad8c0");
                    Put("halloween/pillar.gltf", x + s * (size.X / 2 - 0.8f), z + size.Y / 2 - 1, 1.3f, solid: false);
                }
                Sign(new Vector3(x, 3.2f, back), "The barrow-king's hall");
                Scatter(at, size, rng, Bones, 6);
                break;
            case DungeonKind.Hideout:
                Put("dungeon/table_long_decorated_A.glb", x, z, 0.9f, Mathf.Pi / 2);
                Put("dungeon/banner_red.glb", x - 1.5f, back - 0.7f, 1.4f, solid: false, y: 1.2f);
                Put("dungeon/banner_red.glb", x + 1.5f, back - 0.7f, 1.4f, solid: false, y: 1.2f);
                Put("medieval/props/weaponrack.gltf", x + size.X / 2 - 0.8f, z, 1.6f, -Mathf.Pi / 2);
                Put("dungeon/chest_gold.glb", x, back, 0.7f);
                Put("dungeon/coin_stack_medium.glb", x + 1, back + 0.3f, 0.8f, solid: false);
                foreach (var s in new[] { -1f, 1f }) Put("dungeon/torch_mounted.glb", x + s * (size.X / 2 - 0.1f), z, 1, -s * Mathf.Pi / 2, solid: false, y: 1.7f);
                Glow(at + Vector3.Up * 2.6f, "#ffc070", 1.6f, 13);
                Sign(new Vector3(x, 2.8f, back), "The chief's table");
                break;
            case DungeonKind.Warren:
                // A throne of junk: crates, a cart wheel's worth of planks, bones, and a stolen banner over it.
                Block(at + new Vector3(0, 0.5f, -size.Y / 2 + 1.2f), new Vector3(2.4f, 1, 1.4f), Surface.Planks);
                Block(at + new Vector3(0, 1.4f, -size.Y / 2 + 0.7f), new Vector3(2.4f, 1.8f, 0.4f), Surface.Planks);
                Put("dungeon/banner_patternA_red.glb", x, back - 0.9f, 1.4f, solid: false, y: 2);
                Put("dungeon/crates_stacked.glb", x - size.X / 2 + 1.2f, back, 0.8f, 0.4f);
                Put("dungeon/chest.glb", x + 2.2f, back + 0.2f, 0.75f);
                HoardAt = Stage + new Vector3(x + 2.2f, 0, back + 1.2f);
                AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.7f, BottomRadius = 0.8f, Height = 0.2f }, MaterialOverride = Fire("#ffa030", "#ff5a10"), Position = at + new Vector3(0, 0.1f, 1) });
                Glow(at + new Vector3(0, 1.8f, 1), "#ff8a3a", 1.6f, 12);
                Scatter(at, size, rng, Bones, 6);
                break;
            default:
                // The hall's great forge, its anvil, and the hoard of the last smiths.
                Slab(new Vector3(x, 0.8f, back - 0.2f), new Vector3(4, 1.6f, 1.6f), Surface.Stone);
                AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(3, 0.12f, 1.1f) }, MaterialOverride = Fire("#ff7a20", "#ff4010"), Position = at + new Vector3(0, 1.66f, -size.Y / 2 + 0.9f) });
                Block(at + new Vector3(-3, 0.4f, -size.Y / 2 + 3), new Vector3(0.5f, 0.8f, 1.0f), Surface.DarkStone);
                Part(L(at) + new Vector3(-3, 0.86f, -size.Y / 2 + 3), new Vector3(0.6f, 0.12f, 1.3f), Surface.DarkStone);
                foreach (var sx in new[] { -1f, 1f })
                    for (var k = 0; k < 2; k++) Put("dungeon/pillar.glb", x + sx * (size.X / 2 - 1.2f), z - size.Y / 4 + k * size.Y / 2, 2.2f, solid: false);
                Put("dungeon/chest_gold.glb", x + 3, back + 0.6f, 0.75f);
                HoardAt = Stage + new Vector3(x + 3, 0, back + 1.7f);
                Glow(at + new Vector3(0, 3, -size.Y / 2 + 2), "#ff8a3a", 2, 16);
                Sign(new Vector3(x, 4.2f, back), "The deep forge");
                break;
        }
    }
}

/// <summary>The ways down, out in the world.</summary>
public partial class Places
{
    void DungeonDoor(Node3D root, Settlement s)
    {
        if (Dungeons.Of(world, s) is not { } kind) return;
        var (x, z) = Dungeons.Door(s, kind);
        var at = Ground(x, z);
        var dark = new StandardMaterial3D { AlbedoColor = Colors.Black, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
        void Solid(Vector3 p, Vector3 size, Material m, Node3D? to = null)
        {
            var body = new StaticBody3D { Position = p };
            body.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size }, MaterialOverride = m });
            body.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = size } });
            (to ?? root).AddChild(body);
        }
        void Shape(Mesh mesh, Material m, Vector3 p, Vector3? turn = null) => root.AddChild(new MeshInstance3D { Mesh = mesh, MaterialOverride = m, Position = p, Rotation = turn ?? Vector3.Zero });
        switch (kind)
        {
            case DungeonKind.Tomb or DungeonKind.Catacombs:
            {
                // The mound, grassed over, and the way in at its foot: two standing stones, a lintel, steps down into the dark.
                var mound = new SphereMesh { Radius = 5, Height = 5.6f, RadialSegments = 24, Rings = 12 };
                var body = new StaticBody3D { Position = at + new Vector3(0, -0.6f, -5.4f) };
                body.AddChild(new MeshInstance3D { Mesh = mound, MaterialOverride = Lairfolk.Plain("#56603a", 1) });
                body.AddChild(new CollisionShape3D { Shape = mound.CreateConvexShape() });
                root.AddChild(body);
                var stone = BuildingMaterials.For(Surface.Stone);
                foreach (var side in new[] { -1f, 1f }) Solid(at + new Vector3(side * 0.95f, 1.1f, -0.2f), new Vector3(0.55f, 2.4f, 0.7f), stone);
                Solid(at + new Vector3(0, 2.5f, -0.2f), new Vector3(2.6f, 0.5f, 0.85f), stone);
                Shape(new BoxMesh { Size = new Vector3(1.35f, 2.2f, 0.05f) }, dark, at + new Vector3(0, 1.1f, -0.45f));
                for (var i = 0; i < 3; i++) Shape(new BoxMesh { Size = new Vector3(1.35f, 0.18f, 0.4f) }, BuildingMaterials.For(Surface.DarkStone), at + new Vector3(0, 0.05f - i * 0.12f, 0.2f - i * 0.25f));
                if (kind == DungeonKind.Catacombs) Models.Place(root, "halloween/post_skull.gltf", at + new Vector3(1.8f, 0, 0.6f), 2, solid: false);
                root.AddChild(new OmniLight3D { Position = at + new Vector3(0, 1.4f, 0.8f), LightColor = new Color("#6ad0c8"), LightEnergy = 0.6f, OmniRange = 5 });
                break;
            }
            case DungeonKind.Hideout:
            {
                // A hatch in the ground in a frame of old timber, its lid thrown back, and a torch by it.
                var timber = BuildingMaterials.For(Surface.Timber);
                Shape(new BoxMesh { Size = new Vector3(1.6f, 0.04f, 1.6f) }, dark, at + new Vector3(0, 0.03f, 0));
                foreach (var side in new[] { -1f, 1f })
                {
                    Shape(new BoxMesh { Size = new Vector3(0.25f, 0.22f, 2.1f) }, timber, at + new Vector3(side * 0.92f, 0.08f, 0));
                    Shape(new BoxMesh { Size = new Vector3(2.1f, 0.22f, 0.25f) }, timber, at + new Vector3(0, 0.08f, side * 0.92f));
                }
                Shape(new BoxMesh { Size = new Vector3(1.6f, 0.1f, 1.6f) }, BuildingMaterials.For(Surface.Planks), at + new Vector3(0, 0.75f, -1.2f), new Vector3(-1.2f, 0, 0));
                Models.Place(root, "dungeon/torch_lit.glb", at + new Vector3(1.4f, 0, 0.6f), 1.2f, solid: false);
                break;
            }
            case DungeonKind.Warren:
            {
                // A hole dug in under a rock, shored up with sticks, a skull on a post to say whose it is.
                Shape(new CylinderMesh { TopRadius = 0.9f, BottomRadius = 0.9f, Height = 0.04f }, dark, at + new Vector3(0, 0.03f, 0));
                Solid(at + new Vector3(0, 0.9f, -1.3f), new Vector3(3, 1.8f, 1.2f), BuildingMaterials.For(Surface.Stone));
                foreach (var side in new[] { -1f, 1f }) Shape(new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.09f, Height = 1.6f }, BuildingMaterials.For(Surface.Timber), at + new Vector3(side * 0.85f, 0.7f, -0.5f), new Vector3(0, 0, side * 0.2f));
                Models.Place(root, "halloween/post_skull.gltf", at + new Vector3(-1.6f, 0, 0.5f), 1.8f, solid: false);
                break;
            }
            default:
                DwarfDoor.Build(root, at, 0, "An old dwarf door\n(something knocks below)");
                break;
        }
    }
}
