using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A gang's base (see <see cref="Gangs"/>): its house in Tristinwold's outer ring is a long hall, and in the long
/// hall's floor is a trap door. Down it are the gang's cellars: the foot of the ladder, passages, four side rooms with
/// more of the gang in each, and across the far end the room where the one who leads them keeps a table and a
/// strongbox.
/// <para>The leader is only down there one day in four (the same day for every hero), stands well over the level of
/// whoever comes down, and hits like nothing else in the city. Beaten, they lie low for a while. The rest of the
/// gang, cut down, are back by the next day. Nobody has to go down: the trap door is there for those who look.</para>
/// <para>A gang driven out of the city leaves its cellars empty.</para>
/// </summary>
public partial class Main
{
    public const string GangCellarKind = "gangcellar";
    public const float GangCellarWide = 26, GangCellarDeep = 42, GangCellarHigh = 3.8f;

    /// <summary>Where the trap door lies in a gang's long hall: by the east wall, clear of the tables.</summary>
    public static Vector3 TrapDoorAt => Indoors.StageAt + new Vector3(5.2f, 0, 0.3f);

    Gang? _hallGang, _cellarGang;
    int _gangHallSeed;
    readonly List<Enemy> _cellarFoes = [];
    Enemy? _gangLeader;
    bool _cellarCrewUp;

    /// <summary>The gang whose cellars the hero is down in (or is just being let down into).</summary>
    public Gang? CellarGang => _cellarGang;

    /// <summary>For the self-test and the pictures: the leader in, or out, whatever the day says.</summary>
    public bool? GangLeaderForced { get; set; }

    /// <summary>A leader the hero has beaten keeps out of the way for a while.</summary>
    public bool GangLeaderLyingLow(Gang gang) => Gangs.LyingLow(_pursuits.Counters.GetValueOrDefault(Gangs.LeaderBeatenKey(gang.Id)), _city.Day);

    /// <summary>Whether the gang's leader is down in the cellars today.</summary>
    public bool GangLeaderIn(Gang gang) =>
        !_city.GangOut(gang.Id) && (GangLeaderForced ?? (Gangs.LeaderIn(gang.Id, _city.Day) && !GangLeaderLyingLow(gang)));

    bool GangCellarCleared(Gang gang) => _pursuits.Counters.ContainsKey(Gangs.CellarClearedKey(gang.Id, _city.Day));

    /// <summary>A long hall, as the hero steps into it: if it's a gang's house, the trap door is in its floor.</summary>
    public void GangHall(Indoors room)
    {
        _hallGang = GangHallAt(_outside, room.Seed); // one of Tristinwold's three, or a walled place's own (see TownGangs)
        if (_hallGang is not null) room.TrapDoor(TrapDoorAt);
    }

    public void LeftTheGangHall() => _hallGang = null;

    (string Verb, Action Act)? GangBaseAction(Vector3 pos)
    {
        if (_indoors is not { } room) return null;
        if (room.Kind == "longhall" && _hallGang is { } gang && room.TrapDoorIn is { } trap)
            return pos.DistanceTo(trap with { Y = pos.Y }) < 2.2f ? ("climb down through the trap door", () => GoDownToCellar(gang)) : null;
        if (room.Kind != GangCellarKind || _cellarGang is not { } below) return null;
        if (pos.DistanceTo(room.WayOut) < 2.4f) return ("climb back up into the long hall", ClimbUpFromCellar);
        if (room.HoardAt is { } box && pos.DistanceTo(box) < 2.6f && !_city.GangOut(below.Id)
            && !_pursuits.Counters.ContainsKey(Gangs.StrongboxKey(below.Id, _city.Day)))
            return ("open the strongbox", () => OpenStrongbox(below, box));
        return null;
    }

    static int CellarSeed(Gang gang) =>
        Gangs.All.ToList().IndexOf(gang) is var i && i >= 0 ? 9001 + i * 613 : 20011 + (int)(Gangs.Hash(gang.Id) % 50000);

    /// <summary>Down the ladder: the long hall is put away and the cellars under it built, the street door remembered for the way back out.</summary>
    void GoDownToCellar(Gang gang)
    {
        if (_indoors is not { } hall) return;
        var seed = hall.Seed;
        RemoveChild(hall);
        hall.QueueFree();
        // Yesterday's marks are no use to anyone: the save keeps today's only.
        var day = _city.Day;
        foreach (var old in _pursuits.Counters.Keys.Where(k => (k.StartsWith("gang-cellar:", StringComparison.Ordinal) || k.StartsWith("gang-chest:", StringComparison.Ordinal)) && !k.EndsWith($":{day}", StringComparison.Ordinal)).ToList())
            _pursuits.Counters.Remove(old);
        (_cellarGang, _gangHallSeed) = (gang, seed);
        _indoors = new Indoors(this, GangCellarKind, CellarSeed(gang));
        AddChild(_indoors);
        _player.GlobalPosition = _indoors.WayIn;
        _player.Rotation = Vector3.Zero;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        Sound.Sfx("door_open", null, -6);
        var leader = _gangLeader is not null;
        _hud.Toast(_city.GangOut(gang.Id)
            ? $"The cellars under the Watch's barracks are bare: {gang.Name} took what they could carry when they were driven out."
            : _cellarFoes.Count == 0
                ? $"The cellars under {gang.House} are quiet. {char.ToUpper(gang.Name[0])}{gang.Name[1..]} will be back down here by tomorrow."
                : $"Down the ladder, under {gang.House}: lamplight, low voices, and more of {gang.Name} than the street ever shows. "
                  + (leader ? $"{gang.Leader} is in today, at the far end. Think twice." : $"{gang.Leader} isn't in today."), 9);
    }

    /// <summary>Back up the ladder into the long hall, by the trap door.</summary>
    void ClimbUpFromCellar()
    {
        if (_indoors is not { } cellar) return;
        var seed = _gangHallSeed;
        RemoveChild(cellar);
        cellar.QueueFree();
        _indoors = new Indoors(this, "longhall", seed);
        AddChild(_indoors);
        _player.GlobalPosition = TrapDoorAt + new Vector3(-1.3f, 0.6f, 0);
        _player.Rotation = Vector3.Zero;
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
        Sound.Sfx("door_close", null, -8);
    }

    /// <summary>
    /// Who's down there, set out as the hero comes down the ladder: two or three of the gang in each side room, two
    /// more by the leader's table, and on one day in four the leader. A crew cut down today stays down till tomorrow;
    /// the leader is there or not by the day, whatever became of the crew.
    /// </summary>
    public void PeopleTheGangCellar(Indoors room)
    {
        _cellarFoes.Clear();
        _gangLeader = null;
        _cellarCrewUp = false;
        if (_cellarGang is not { } gang || room.Maze is null || _city.GangOut(gang.Id)) return;
        var kind = Bestiary.Get(gang.Kind);
        var level = _player.Hero.Level;
        var danger = Northwood.DangerFor(Math.Max(2, level * 0.5));
        var end = room.Maze.Rooms.FirstOrDefault(r => r.Id == "boss");
        void Stand(Vector3 at, double d)
        {
            var e = Enemy.Create(kind, at, d);
            (e.Faction, e.Roam) = (gang.Id, 2);
            AddEnemy(e);
            e.Stats.Name = gang.Member;
            e.RefreshPlate();
            _cellarFoes.Add(e);
        }
        if (!GangCellarCleared(gang))
        {
            var rng = new Rng((ulong)(Math.Abs(room.Seed) + (long)_city.Day * 131 + 0x6A));
            foreach (var m in room.SideRooms)
            {
                var (at, size) = room.RoomSpan(m);
                var n = 2 + (rng.Chance(0.5) ? 1 : 0);
                var spread = Math.Min(2.2f, (size.X - 1.5f) / n);
                for (var i = 0; i < n; i++) Stand(at + new Vector3((i - (n - 1) / 2f) * spread, 0.3f, size.Y * 0.08f), danger);
            }
            if (end is not null)
            {
                var (at, size) = room.RoomSpan(end);
                foreach (var side in new[] { -1f, 1f }) Stand(at + new Vector3(side * 2.4f, 0.3f, size.Y * 0.12f), danger * 1.2);
            }
            _cellarCrewUp = true;
        }
        if (end is null || !GangLeaderIn(gang)) return;
        {
            var (at, size) = room.RoomSpan(end);
            var over = Northwood.DangerFor(Math.Max(level + Gangs.LeaderLevelsOver, Gangs.LeaderLeastLevel));
            var e = Enemy.Create(kind, at + new Vector3(0, 0.3f, -size.Y * 0.22f), over);
            var scale = Math.Pow(over, 0.8);
            e.Stats.Grow(Gangs.LeaderHealth * scale / e.Stats.MaxHealth);
            e.Stats.DamageMult = scale * Gangs.LeaderDamage / kind.Damage;
            (e.Faction, e.Roam) = (gang.Id, 3);
            AddEnemy(e);
            e.Crown(gang.Leader);
            _cellarFoes.Add(e);
            _gangLeader = e;
        }
    }

    /// <summary>Gone back up (or away): whoever was down there is put away until next time.</summary>
    public void LeftTheGangCellar()
    {
        foreach (var e in _cellarFoes.Where(IsInstanceValid)) e.QueueFree();
        _cellarFoes.Clear();
        (_gangLeader, _cellarGang, _cellarCrewUp) = (null, null, false);
    }

    /// <summary>The leader beaten, or the last of the crew down: marked, and paid for.</summary>
    void TendGangCellar()
    {
        if (_cellarGang is not { } gang || _indoors is not { Kind: GangCellarKind }) return;
        static bool Down(Enemy e) => !IsInstanceValid(e) || e.State == EnemyState.Dead;
        var level = _player.Hero.Level;
        if (_gangLeader is { } leader && Down(leader))
        {
            _gangLeader = null;
            _pursuits.Counters[Gangs.LeaderBeatenKey(gang.Id)] = _city.Day + 1;
            var purse = Gangs.LeaderPurse(level);
            _player.Crowns += purse;
            GainXp(150 + 12 * level);
            _standing.Good(2, $"beat {gang.Leader} of {gang.Name} in their own cellars");
            Sound.Ui("quest");
            _hud.Toast($"{gang.Leader} is beaten, in {gang.Name}' own cellars. +{purse} crowns off them. They'll lie low a good while before anyone sees them down here again.", 10);
            _hud.Log($"Beat {gang.Leader}, who leads {gang.Name}, under {gang.House}: +{purse} crowns.");
            Save();
        }
        if (!_cellarCrewUp || _cellarFoes.Any(e => !Down(e))) return;
        _cellarCrewUp = false;
        _cellarFoes.Clear();
        _pursuits.Counters[Gangs.CellarClearedKey(gang.Id, _city.Day)] = 1;
        GainXp(60 + 6 * level);
        Sound.Ui("quest", -4);
        _hud.Toast($"The cellars under {gang.House} are quiet. {char.ToUpper(gang.Name[0])}{gang.Name[1..]} will have more down here by tomorrow.", 8);
        Save();
    }

    /// <summary>The strongbox by the leader's table: shut while any of them stand near it, emptied once a day.</summary>
    void OpenStrongbox(Gang gang, Vector3 box)
    {
        if (_cellarFoes.FirstOrDefault(e => IsInstanceValid(e) && e.State != EnemyState.Dead && e.GlobalPosition.DistanceTo(box) < 14) is { } keeper)
        {
            _hud.Toast($"Not with {(keeper.Named ? keeper.Stats.Name : $"the {keeper.Stats.Name}")} still standing over it.", 3);
            return;
        }
        _pursuits.Counters[Gangs.StrongboxKey(gang.Id, _city.Day)] = 1;
        var crowns = Gangs.StrongboxCrowns(_player.Hero.Level);
        (string Id, int N)[] items = [("healing_draught", 2), ("steel_ingot", 1)];
        _player.Crowns += crowns;
        foreach (var (id, n) in items) _player.Pack.Add(id, n);
        Sound.Ui("pickup");
        _hud.Toast($"In {gang.Name}' strongbox: {crowns} crowns, {string.Join(", ", items.Select(i => Items.Count(i.Id, i.N)))}.", 9);
        Save();
    }

    // ---- for the self-test and the pictures ----
    public Gang? HallGangForTest => _hallGang;
    public IReadOnlyList<Enemy> CellarFoesForTest => _cellarFoes;
    public Enemy? GangLeaderForTest => _gangLeader;
    public (string Verb, Action Act)? GangBaseActionForTest(Vector3 at) => GangBaseAction(at);
    public void TendGangCellarForTest() => TendGangCellar();
}

/// <summary>The trap door in a gang's long hall, and the cellars under it.</summary>
public partial class Indoors
{
    /// <summary>Where the trap door is in this room's floor, if it has one.</summary>
    public Vector3? TrapDoorIn { get; private set; }

    /// <summary>A trap door let into the floor: a timber frame, the hatch of planks bound in iron, and its ring.</summary>
    public void TrapDoor(Vector3 at)
    {
        TrapDoorIn = at;
        var l = at - Stage;
        var iron = Lairfolk.Plain("#2e2e32", 0.5f, 0.8f);
        Part(l + new Vector3(0, 0.02f, 0), new Vector3(1.8f, 0.05f, 1.8f), Surface.Timber);
        Part(l + new Vector3(0, 0.05f, 0), new Vector3(1.5f, 0.05f, 1.5f), Surface.Planks);
        foreach (var z in new[] { -0.45f, 0.45f })
            AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.54f, 0.03f, 0.12f) }, MaterialOverride = iron, Position = at + new Vector3(0, 0.09f, z) });
        AddChild(new MeshInstance3D { Mesh = new TorusMesh { InnerRadius = 0.09f, OuterRadius = 0.14f }, MaterialOverride = iron, Position = at + new Vector3(0.45f, 0.11f, 0) });
        Sign(l + new Vector3(0, 1.5f, 0), "Trap door");
    }

    void FurnishGangCellar(float deep, float high)
    {
        if (Maze is null) return;
        var gang = main.CellarGang;
        var rng = new Rng((ulong)Math.Abs(seed) + 0x6C);
        // The ladder up to the long hall, against the wall the hero came down by, and the hatch over it.
        var foot = new Vector3(0, 0, deep / 2 - 0.4f);
        foreach (var side in new[] { -1f, 1f }) Part(foot + new Vector3(side * 0.32f, high / 2, 0), new Vector3(0.08f, high, 0.08f), Surface.Timber);
        for (var y = 0.35f; y < high; y += 0.4f) Part(foot + new Vector3(0, y, 0), new Vector3(0.62f, 0.05f, 0.06f), Surface.Timber);
        Part(new Vector3(0, high - 0.03f, deep / 2 - 0.9f), new Vector3(1.5f, 0.06f, 1.5f), Surface.Planks);
        Sign(new Vector3(0, 2.6f, deep / 2 - 0.9f), "The ladder up");
        Light(new Vector3(0, 2.4f, deep / 2 - 2.2f), 1, 9, "#ffb070");
        // The side rooms: a store of what's been lifted, where they sleep, where they drink and dice.
        foreach (var (m, i) in SideRooms.Select((m, i) => (m, i))) SideRoom(DungeonKind.Hideout, m, i, high, rng);
        // The room at the end: the leader's table, the gang's colours behind it, and the strongbox.
        if (Maze.Rooms.FirstOrDefault(r => r.Id == "boss") is { } end)
        {
            var (at, size) = RoomSpan(end);
            var (x, z) = (at.X - Stage.X, at.Z - Stage.Z);
            var back = z - size.Y / 2 + 1.1f;
            // Tristinwold's three have their own colours; a walled town's gang has one of the three, by which gang it is.
            var known = gang is null ? 0 : Gangs.All.ToList().IndexOf(gang);
            var colours = gang is null ? 2 : known >= 0 ? (known + 2) % 3 : (int)(Gangs.Hash(gang.Id) % 3);
            var (banner, glow) = colours == 1 ? ("dungeon/banner_thin_blue.glb", "#70b0ff")
                : colours == 0 ? ("dungeon/banner_shield_brown.glb", "#ffc060") : ("dungeon/banner_red.glb", "#ff8060");
            HoardAt = Stage + new Vector3(x, 0, back + 1.1f);
            Put("dungeon/table_long_decorated_A.glb", x, z + 0.6f, 0.9f, Mathf.Pi / 2);
            foreach (var side in new[] { -1f, 1f })
            {
                Put(banner, x + side * 1.6f, back - 0.7f, 1.4f, solid: false, y: 1.2f);
                Put("dungeon/torch_mounted.glb", x + side * (size.X / 2 - 0.1f), z, 1, -side * Mathf.Pi / 2, solid: false, y: 1.7f);
            }
            Put("medieval/props/weaponrack.gltf", x + size.X / 2 - 0.8f, z + 1, 1.6f, -Mathf.Pi / 2);
            Put("dungeon/chest_gold.glb", x, back, 0.7f);
            Put("dungeon/coin_stack_medium.glb", x + 1, back + 0.3f, 0.8f, solid: false);
            Put("dungeon/keg.glb", x - size.X / 2 + 1, back, 0.7f);
            Glow(at + Vector3.Up * 2.6f, glow, 1.6f, 13);
            Sign(new Vector3(x, 2.8f, back), gang is null ? "The boss's table" : $"{gang.Leader}'s table");
        }
        main.PeopleTheGangCellar(this);
    }
}
