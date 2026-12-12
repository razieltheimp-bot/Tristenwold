using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Every sort of place has a map of its own (owner, 2026-12-11). The world's map is Tristinwold's, named for its first
/// city; inside a town's walls the map is the town's streets; down a mine, a dungeon, the Deep Trenches, the Dark Depths,
/// a sea trench or a gang's cellars it's the tunnels walked so far; in a Hell it's that Hell; on another world it's that
/// world's ground; out in the dark it's the chart of the dark; below decks it's the ship. Before this, every place away
/// from the land showed the land round the capital, with the hero's arrow wandering about on it.
///
/// A map here is for looking at and nothing else: nobody travels by it (all travel is on the real ground).
/// The map's "This place" switch turns back to the world the place lies in, with the hero marked at the door they came in by.
/// </summary>
public partial class Main
{
    /// <summary>The cells of each place of tunnels the hero has walked, by place: a dungeon's map is drawn as it's explored. Kept for the sitting, not in the save.</summary>
    readonly Dictionary<string, HashSet<int>> _plansSeen = [];

    /// <summary>What the land's map is called: the world is Tristinwold, as its first city is; past the Sunken Gate it's the Elderwild.</summary>
    public string MapTitle() => _inElderwild ? "The Elderwild" : "Tristinwold";

    bool Inside => _indoors is not null && _player.GlobalPosition.Y > Indoors.Threshold;

    /// <summary>Where the hero is on the world's map: out of doors, where they stand; inside something, at the door they came in by.</summary>
    public Vector3 MapSpot() => Inside && _cave is null ? _outside : _player.GlobalPosition;

    /// <summary>The map of the place the hero is in, if it has one of its own and they haven't asked for the world instead.</summary>
    public StructureChart? AreaChart()
    {
        if (!MapView.AreaWanted) return null;
        if (_cave?.Chart(_player) is { } mine) return mine;
        var pos = _player.GlobalPosition;
        return Inside ? IndoorChart(_indoors!, pos) : TownChart(pos);
    }

    public StructureChart? AreaChartForTest() => AreaChart();

    Vector2 Heading()
    {
        var f = -_player.GlobalTransform.Basis.Z;
        return new Vector2(f.X, f.Z);
    }

    static List<Vector2> Square(float wide, float deep) => [new(-wide / 2, -deep / 2), new(wide / 2, -deep / 2), new(wide / 2, deep / 2), new(-wide / 2, deep / 2)];

    static List<Vector2> Round(float radius, int points = 56) => [.. Enumerable.Range(0, points).Select(i => new Vector2(Mathf.Cos(i * Mathf.Tau / points), Mathf.Sin(i * Mathf.Tau / points)) * radius)];

    StructureChart? IndoorChart(Indoors room, Vector3 pos)
    {
        var stage = Indoors.StageAt;
        Vector2 P(Vector3 at) => new(at.X - stage.X, at.Z - stage.Z);
        var (wide, deep, _) = room.Size;
        var (me, facing) = (P(pos), Heading());
        switch (room.Kind)
        {
            case VoidKind when !BelowDecks: return DarkChart();
            case VoidKind or ShipInsideKind: return DeckChart(pos);
            case FarWorldKind when _starWorld is { } w: return WorldChart(w, P, me, facing);
            case HellsKind: return HellChart(room, P, me, facing);
        }
        if (room.Maze is { } maze) return WarrenChart(room, maze, me, facing);
        // A room and nothing more: its walls, the way out, and what a tavern has.
        var dots = new List<ChartDot> { new(P(room.WayOut), "The way out", "#a8f0b0") };
        if (room.IsTavern) dots.AddRange([new(P(room.Bar), "The bar"), new(P(room.Fireside), "The fire"), new(P(room.CardTable), "Cards"), new(P(room.DiceTable), "Dice")]);
        if (room.Kind == OrbitalKind) // the ring: its walk, its six rooms and the gallery
        {
            dots[0] = new(P(room.WayOut), "The lock", "#a8f0b0");
            dots.Add(new(P(_orbitalDeskAt), "Your steward"));
            dots.Add(new(P(_orbitalChargeAt), "The ether-boiler", "#7ae0ff"));
            var boxes = _orbitalRooms.Select(r => new ChartBox(r.At, r.Size, r.Name == "The walk" ? "" : r.Name, r.Name is "The walk" or "The gallery" ? "#59626c" : "#6f7984")).ToList();
            return new StructureChart("Your colony above the world", [], [], Square(wide, deep), [], me, facing, Mathf.Max(wide, deep) / 420f, Boxes: boxes, Dots: dots, Ground: "#3c434b");
        }
        var title = room.Kind == OrbitalKind ? "Your colony above the world" : Capital(City.BelowName?.Invoke(pos) ?? "Indoors");
        return new StructureChart(title, [], [], Square(wide, deep), [], me, facing, Mathf.Max(wide, deep) / 420f, Dots: dots, Ground: "#8a7458");
    }

    // ---- tunnels: mines, dungeons, the Deep Trenches, the Dark Depths, sea trenches, cellars -----------------------------

    string PlanKey(Indoors room) => $"{room.Kind}:{room.Seed}";

    /// <summary>The hero's been here: the cell they stand in goes on the place's map, the whole chamber if it's one, and as far as they can see down each open way.</summary>
    void NoteArea(Vector3 pos)
    {
        if (!Inside || _indoors is not { Maze: { } w } room) return;
        var stage = Indoors.StageAt;
        var (wide, deep, _) = room.Size;
        var (c, r) = ((int)Mathf.Floor((pos.X - stage.X + wide / 2) / (wide / w.Cols)), (int)Mathf.Floor((pos.Z - stage.Z + deep / 2) / (deep / w.Rows)));
        if (c < 0 || r < 0 || c >= w.Cols || r >= w.Rows) return;
        if (!_plansSeen.TryGetValue(PlanKey(room), out var seen)) _plansSeen[PlanKey(room)] = seen = [];
        void See(int col, int row)
        {
            if (w.RoomAt(col, row) is { } m)
            {
                for (var i = m.Col; i < m.Col + m.Cols; i++)
                    for (var j = m.Row; j < m.Row + m.Rows; j++) seen.Add(i + j * w.Cols);
            }
            else seen.Add(col + row * w.Cols);
        }
        See(c, r);
        foreach (var (dc, dr) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            if (w.Open(c, r, dc, dr) || w.RoomAt(c, r) is { } here && here.Holds(c + dc, r + dr)) See(c + dc, r + dr);
    }

    /// <summary>What a chamber every place of its kind has is called on the map.</summary>
    string ChamberName(Indoors room, string id) => id switch
    {
        "door" when room.Kind == SeaTrenchKind => $"The pool, and {_sea.ShipName}",
        "door" or "ante" => "The way out",
        "face" => "The face",
        "city" => _deepTrench?.City ?? "The city",
        "mouth" => "The Mouth, down to the Dark Depths",
        "rift" => "The Rift",
        "gate" => "The Sunken Gate",
        "boss" when room.Kind == GangCellarKind => "The leader's room",
        "boss" => "The deepest chamber",
        "burial" => "The burial chamber",
        _ => "",
    };

    string TunnelsTitle(Indoors room) => room.Kind switch
    {
        "mineshaft" => Shafts.TryGetValue(room.Seed, out var m) ? m.Name : "The mine",
        "trench" => _deepTrench is { } t ? $"{t.City}, in the Deep Trenches" : "The Deep Trenches",
        "depths" => "The Dark Depths",
        SeaTrenchKind => $"{DeepSea.TrenchName(_trenchSeed)}, under the sea",
        GangCellarKind => "The cellars under the long hall",
        _ => DungeonSite?.Name ?? Capital(City.BelowName?.Invoke(_player.GlobalPosition) ?? "Underground"),
    };

    StructureChart WarrenChart(Indoors room, Warren w, Vector2 me, Vector2 facing)
    {
        var (wide, deep, _) = room.Size;
        var (cw, cd) = (wide / w.Cols, deep / w.Rows);
        NoteArea(_player.GlobalPosition);
        var seen = _plansSeen.GetValueOrDefault(PlanKey(room)) ?? [];
        var dark = room.Kind is "depths" or SeaTrenchKind;
        var (floor, chamber) = dark ? ("#4a4458", "#5e5670") : ("#8a7458", "#a08a68");
        Vector2 Corner(int c, int r) => new(-wide / 2 + c * cw, -deep / 2 + r * cd);
        var boxes = new List<ChartBox>();
        var walls = new List<(Vector2, Vector2)>();
        for (var c = 0; c < w.Cols; c++)
            for (var r = 0; r < w.Rows; r++)
            {
                if (!seen.Contains(c + r * w.Cols)) continue;
                var inRoom = w.RoomAt(c, r);
                boxes.Add(new(Corner(c, r) + new Vector2(cw, cd) / 2, new Vector2(cw + 0.05f, cd + 0.05f), "", inRoom is null ? floor : chamber, false));
                bool Shut(int dc, int dr) => !(w.Open(c, r, dc, dr) || inRoom is not null && inRoom.Holds(c + dc, r + dr));
                if (Shut(1, 0)) walls.Add((Corner(c + 1, r), Corner(c + 1, r + 1)));
                if (Shut(-1, 0)) walls.Add((Corner(c, r), Corner(c, r + 1)));
                if (Shut(0, 1)) walls.Add((Corner(c, r + 1), Corner(c + 1, r + 1)));
                if (Shut(0, -1)) walls.Add((Corner(c, r), Corner(c + 1, r)));
            }
        var dots = new List<ChartDot>();
        foreach (var m in w.Rooms)
        {
            if (!seen.Contains(m.Col + m.Row * w.Cols)) continue;
            var name = ChamberName(room, m.Id);
            var mid = Corner(m.Col, m.Row) + new Vector2(m.Cols * cw, m.Rows * cd) / 2;
            if (name.Length > 0) dots.Add(new(mid, name, m.Id is "door" or "ante" ? "#a8f0b0" : "#ffd27a"));
        }
        if (room.Kind == "mineshaft") dots.Add(new(new Vector2(room.DeepDoorAt.X - Indoors.StageAt.X, room.DeepDoorAt.Z - Indoors.StageAt.Z), seen.Contains(w.Cols / 2) ? "The Deep Door" : "", "#8ac8ff"));
        return new StructureChart(TunnelsTitle(room), [], [], null, [], me, facing, Mathf.Max(wide, deep) / 520f, boxes, walls, Dots: [.. dots.Where(d => d.Name.Length > 0)],
            Paper: dark ? "#14121c" : "#2a241c", Note: "The ways you've walked so far. Scroll or pinch to zoom, drag to pan, M to close. Untick \"This place\" for the world above.");
    }

    // ---- the Nine Hells ---------------------------------------------------------------------------------------------------

    StructureChart HellChart(Indoors room, Func<Vector3, Vector2> p, Vector2 me, Vector2 facing)
    {
        var level = Hells.Level(_hellLevel);
        var rings = _hellPools.Select(pool => new ChartRing(p(pool.At), pool.Radius, "#ff7a30", true)).ToList();
        var (up, down) = (p(room.WayOut), p(_hellDown));
        var road = new List<(Vector2, Vector2)> { (new(-9, up.Y), new(-9, down.Y)), (new(9, up.Y), new(9, down.Y)) };
        var dots = new List<ChartDot> { new(up, _hellLevel == 1 ? "The way up, out of the Hells" : $"The way up, to {Hells.Level(_hellLevel - 1).Name}", "#a8f0b0", 4.5f) };
        if (_hellLevel < Hells.Levels) dots.Add(new(down, $"Down to {Hells.Level(_hellLevel + 1).Name}", "#ff9060", 4.5f));
        dots.AddRange(_hellColonies.Select(c => new ChartDot(p(c.At), c.Name, "#ffd27a", 4)));
        dots.Add(Hells.HoldOn(_standing.Hells, _hellLevel) is { } hold ? new(p(HoldSite), $"{hold.Name}, your hold", "#8ab4ff", 4.5f) : new(p(HoldSite), "A bare rise (ground for a hold)", "#c8c0b0", 3));
        if (_hellLevel == 1) dots.Add(new(p(CaptainSite), "Muster-Captain Vhorr (the legions)", "#ffb080", 3.5f));
        if (_hellLevel == 1) dots.Add(new(p(_turncoatAt), "Skrell the Turncoat", "#ffd8a0", 3));
        if (_hellRebels.Any(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) dots.Add(new(p(RebelSite), "The Unbowed (your muster)", "#b0ff80", 4.5f));
        return new StructureChart($"{Capital(level.Name)}: Hell {_hellLevel} of {Hells.Levels}", [], [], Square(HellWide, HellDeep), [], me, facing, HellDeep / 560f, Walls: road, Rings: rings, Dots: dots,
            Paper: "#140606", Ground: "#4a1a12", Note: "The road runs from the way up to the way down. Scroll or pinch to zoom, drag to pan, M to close.");
    }

    // ---- another world's ground, and the dark between the worlds ---------------------------------------------------------

    StructureChart WorldChart(StarWorld w, Func<Vector3, Vector2> p, Vector2 me, Vector2 facing)
    {
        var owner = ClaimOn(w);
        var people = StarPeoples.Of(w);
        var heart = owner is not null ? $"{owner}'s colony" : w.Kind switch
        {
            StarWorldKind.Barren => "The cairn",
            StarWorldKind.Inhabited => $"The elder of {people.Name}",
            StarWorldKind.Colonised => "The factor's hall",
            _ => "The Legate's seat",
        };
        var dots = new List<ChartDot> { new(p(_starShipAt), _sea.ShipName, "#a8f0b0", 4.5f), new(p(_starHeartAt), heart, "#ffd27a", 4.5f) };
        var kind = w.Kind switch
        {
            StarWorldKind.Barren => "nobody's world",
            StarWorldKind.Inhabited => $"the world of {people.Name}",
            StarWorldKind.Colonised => $"a port of {people.Name}",
            _ => $"the Empire's seat over {people.Name}",
        };
        return new StructureChart($"{Capital(w.Name)}, {kind}", [], [], Round(StarWorldWide / 2), [], me, facing, StarWorldWide / 520f, Dots: dots,
            Paper: w.Sky, Ground: w.Ground, Note: "As much of this world as you can walk. Scroll or pinch to zoom, drag to pan, M to close.");
    }

    /// <summary>The chart of the dark, as it hangs on the bridge: the ship at the middle, home, and every world found or in sight.</summary>
    StructureChart DarkChart()
    {
        var (ship, yaw, marks) = VoidChart();
        var reach = 5000f;
        foreach (var m in marks.Where(m => m.Found)) reach = Mathf.Max(reach, new Vector2(m.At.X - ship.X, m.At.Z - ship.Z).Length() * 1.12f);
        var me = new Vector2(ship.X, ship.Z);
        var rings = Enumerable.Range(1, 3).Select(i => new ChartRing(me, reach * i / 3, "#1e3458", false, "", 1.5f)).ToList();
        var dots = new List<ChartDot>();
        foreach (var m in marks.OrderBy(m => m.Found))
        {
            var at = new Vector2(m.At.X, m.At.Z);
            if (!m.Found) { dots.Add(new(at, "", "#8c99b3", 2.5f)); continue; }
            var high = m.At.Y - ship.Y;
            dots.Add(new(at, Mathf.Abs(high) > 400 ? $"{m.Name} {(high > 0 ? "(above)" : "(below)")}" : m.Name, "#" + m.Colour.ToHtml(false), m.Yours ? 6.5f : 5, m.Yours));
        }
        var found = marks.Count(m => m.Found);
        return new StructureChart("The dark between the worlds", [], [], null, [], me, new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw)), reach / 300f, Rings: rings, Dots: dots,
            Paper: "#081020", Note: $"{found} found, {marks.Count - found} in sight. Rings {reach / 3:N0} apart. Home is Tristinwold's own world.");
    }

    // ---- below decks ------------------------------------------------------------------------------------------------------

    StructureChart? DeckChart(Vector3 pos)
    {
        if (ShipInsideNode is not { } s) return null;
        Vector2 L(Vector3 at) { var l = s.ToLocal(at); return new Vector2(l.X, l.Z); }
        var (wheel, ladder) = (L(s.WheelAt), L(s.LadderAt));
        var fore = wheel.Y - 2.55f + ShipInside.BridgeDeep; // where the bridge ends and the hall begins
        var aft = ladder.Y + 0.35f;
        var boxes = new List<ChartBox>
        {
            new(new Vector2(0, (fore + aft) / 2), new Vector2(s.HallWidth, aft - fore), "", "#7a6448"),
            new(new Vector2(0, fore - ShipInside.BridgeDeep / 2), new Vector2(ShipInside.BridgeWide, ShipInside.BridgeDeep), "The bridge", "#8a7458"),
        };
        boxes.AddRange(s.Rooms.Select(r => new ChartBox(L(r.At), new Vector2(ShipInside.RoomWide, ShipInside.RoomDeep), r.Name, "#9a8460")));
        var dots = new List<ChartDot> { new(wheel, "The wheel"), new(ladder, "The ladder up", "#a8f0b0") };
        var f = s.GlobalTransform.Basis.Inverse() * -_player.GlobalTransform.Basis.Z;
        return new StructureChart($"Below decks, {_sea.ShipName}", [], [], null, [], L(pos), new Vector2(f.X, f.Z), s.Length / 440f, boxes, Dots: dots, Paper: "#2a241c",
            Note: "Her rooms, the hall between them and the bridge. Scroll or pinch to zoom, drag to pan, M to close.");
    }

    // ---- inside a town's walls --------------------------------------------------------------------------------------------

    /// <summary>What a door is the door of, on a town's plan, and its colour; a plain house has no name.</summary>
    static (string Name, string Colour) DoorMark(string kind) => kind switch
    {
        "tavern" => ("Tavern", "#ffb060"), "smithy" => ("Smithy", "#ff8a60"), "store" => ("Shop", "#a8d8ff"), "church" => ("Church", "#f0f0ff"), "keep" => ("Keep", "#d0c0a0"),
        "council" => ("Council", "#ffe0a0"), "longhall" => ("Long hall", "#d0b080"), "tower" => ("Tower", "#c0c0d0"), "warehouse" or "storehouse" => ("Warehouse", "#b0a080"),
        "barn" => ("Barn", "#b09060"), "mineshaft" => ("Mine", "#c0c0c0"), "crypt" => ("Crypt", "#c0b0d0"),
        _ when Dungeons.FromIndoor(kind) is { } d => (Capital(Dungeons.Called(d)), "#ff8080"),
        _ => ("", "#9a8a70"),
    };

    StructureChart? TownChart(Vector3 pos)
    {
        var flat = new Vector2(pos.X, pos.Z);
        var facing = Heading();
        if (flat.Length() < City.OuterRadius + 2)
        {
            // Tristinwold itself: its three rings, its gates, and every place in it that has a name.
            var rings = new List<ChartRing>
            {
                new(Vector2.Zero, City.OuterRadius, "#3a3026", false, "The outer ring", 4),
                new(Vector2.Zero, City.InnerRadius, "#3a3026", false, "The inner ring", 4),
                new(Vector2.Zero, City.CrownRadius, "#6a5a2a", false, "The Crown", 4),
            };
            var dots = new List<ChartDot> { new(new Vector2(City.OuterRadius, 0), "East gate", "#a8f0b0"), new(new Vector2(-City.OuterRadius, 0), "West gate", "#a8f0b0") };
            foreach (var z in City.Zones.Where(z => z.Radius < 25 && z.Center.Length() > 1 && new Vector2(z.Center.X, z.Center.Z).Length() < City.OuterRadius + 60))
                dots.Add(new(new Vector2(z.Center.X, z.Center.Z), z.Name));
            var houses = Buildings.DoorsNear(Vector3.Zero, City.OuterRadius + 4).Where(d => DoorMark(d.Kind).Name.Length == 0)
                .Select(d => new ChartBox(new Vector2(d.At.X, d.At.Z), new Vector2(5, 5), "", "#9a8a70")).ToList();
            return new StructureChart("Tristinwold, the city", [], [], Round(City.OuterRadius), [], flat, facing, City.OuterRadius * 2 / 520f, houses, Rings: rings, Dots: dots,
                Ground: "#b8a888", Note: "The city's own map. Scroll or pinch to zoom, drag to pan, M to close. Untick \"This place\" for the world's.");
        }
        var s = _world.SettlementsNear(pos.X, pos.Z, 400).Where(s => !s.Hostile && s.IsCity).FirstOrDefault(s => s.DistanceTo(pos.X, pos.Z) < s.Radius);
        if (s is null) return null;
        var mid = new Vector3((float)s.X, 0, (float)s.Z);
        var radius = (float)s.Radius;
        Vector2 T(Vector3 at) => new(at.X - mid.X, at.Z - mid.Z);
        var boxes = new List<ChartBox>();
        var named = new List<ChartDot>();
        foreach (var (at, kind) in Buildings.DoorsNear(mid, radius + 6))
        {
            var (name, colour) = DoorMark(kind);
            if (name.Length == 0) boxes.Add(new(T(at), new Vector2(5, 5), "", "#9a8a70"));
            else named.Add(new(T(at), name, colour, 4));
        }
        foreach (var (name, x, z) in new[] { ("North gate", 0f, -1f), ("East gate", 1f, 0f), ("South gate", 0f, 1f), ("West gate", -1f, 0f) })
            named.Add(new(new Vector2(x, z) * radius, name, "#a8f0b0"));
        return new StructureChart(s.Name, [], [], Round(radius), [], T(pos), facing, radius * 2 / 520f, boxes,
            Rings: [new(Vector2.Zero, radius, "#3a3026", false, "", 4)], Dots: named,
            Ground: "#b8a888", Note: "The town's own map. Scroll or pinch to zoom, drag to pan, M to close. Untick \"This place\" for the world's.");
    }
}
