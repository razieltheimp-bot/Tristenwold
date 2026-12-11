using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Pictures of what's past the edge of the map, for looking at without playing:
///   --shots dir --beyond-sea   the helm's two views, a sea trench, the Sunken Gate, the Elderwild and its great beasts
///   --shots dir --beyond-void  the dark between the worlds: the ship and her fighters, her deck, a reavers' hulk and a
///                              fight, a living world's ground, an imperial seat, and an orbital colony outside and in
/// </summary>
public partial class Shots
{
    /// <summary>Whatever would kill the hero taking the picture stands still for it instead.</summary>
    static void Still(IEnumerable<Enemy> foes)
    {
        foreach (var e in foes.Where(e => GodotObject.IsInstanceValid(e))) e.ProcessMode = ProcessModeEnum.Disabled;
    }

    /// <summary>Tristinwold's streets from over the town and from down in them, and Soren's crew come ashore and marching in.</summary>
    async Task BeyondStreets()
    {
        var p = main.PlayerNode;
        var cam = new Camera3D { Far = 3000 };
        main.AddChild(cam);
        async Task Wait(int frames)
        {
            for (var i = 0; i < frames; i++) { if (!p.Downed) p.Stats.Heal(1e9); await Frames(1); }
        }
        async Task Seen(string name, Vector3 eye, Vector3 look, Vector3? up = null)
        {
            cam.GlobalPosition = eye;
            cam.LookAt(look, up ?? Vector3.Up);
            cam.MakeCurrent();
            await Wait(20);
            await Shot(name);
            p.Camera.MakeCurrent();
        }
        p.GlobalPosition = new Vector3(56, 1, 56);
        await Wait(120);
        await Seen("40-streets-from-over-the-town", new Vector3(0, 235, 0), Vector3.Zero, Vector3.Forward);
        await Seen("41-streets-the-south-east-quarter", new Vector3(120, 70, 120), new Vector3(45, 0, 45));
        await Seen("42-streets-the-north-west-quarter", new Vector3(-120, 70, -120), new Vector3(-45, 0, -45));
        // Down in them: between the two rows of the lower ring, looking along the street.
        foreach (var (name, deg) in new[] { ("43-streets-down-in-the-south-east", 50f), ("44-streets-down-in-the-north", 285f), ("45-streets-down-in-the-south-west", 130f) })
        {
            var a = Mathf.DegToRad(deg);
            var at = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 79;
            var along = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a));
            p.GlobalPosition = at + Vector3.Up;
            await Wait(40);
            await Seen(name, at - along * 9 + Vector3.Up * 3.2f, at + along * 20 + Vector3.Up * 1.5f);
        }
        // Soren's siege: the Red Reckoning off the docks, his crew ashore, and then marching in on the east square.
        main.Economy.Siege = new PirateSiege { Town = ReputationBook.Capital, Ends = main.Economy.Day + 3 };
        p.GlobalPosition = new Vector3(62, 1, -30);
        for (var i = 0; i < 600 && main.LegendsNode?.Soren is null; i++) await Wait(1);
        await Wait(30);
        await Seen("46-soren-ashore-and-the-red-reckoning", new Vector3(72, 26, 44), new Vector3(118, 0, 22));
        await Wait(360);
        await Seen("47-soren-marching-in", new Vector3(58, 22, 26), new Vector3(86, 0, 6));
        await Wait(480);
        await Seen("48-soren-holding-the-east-square", new Vector3(56, 18, 14), new Vector3(78, 0, 0));
        GetTree().Quit();
    }

    /// <summary>Below decks in a closed hull: her bridge, the chart, her hall, and each room from its doorway.</summary>
    static async Task BelowDecks(Main main, string prefix, Func<string, Vector3, Vector3, Task> seen)
    {
        if (main.ShipInsideNode is not { } inside) { GD.Print("nothing below decks"); return; }
        inside.TendNow();
        var (wheel, foot) = (inside.WheelAt, inside.FootOfLadder);
        await seen($"{prefix}-her-bridge", wheel + new Vector3(1.3f, 0.9f, 4.6f), wheel + new Vector3(0, 0.5f, -2));
        await seen($"{prefix}-the-chart", wheel + new Vector3(2.4f, 0.6f, 0.4f), wheel + new Vector3(-4.2f, 0.6f, -1.4f));
        await seen($"{prefix}-her-glass", wheel + new Vector3(-2.4f, 0.6f, 0.4f), wheel + new Vector3(4.2f, 0.6f, -1.4f));
        await seen($"{prefix}-her-hall-from-the-ladder", foot + new Vector3(0.5f, 1.5f, 0.9f), wheel + new Vector3(0, 0.3f, 0));
        await seen($"{prefix}-her-hall-from-the-bridge", wheel + new Vector3(0.4f, 0.7f, 2.6f), foot + new Vector3(0, 1.2f, 0));
        foreach (var ((name, at), door) in inside.Rooms.Zip(inside.Doors))
            await seen($"{prefix}-{name.ToLowerInvariant().Replace(' ', '-')}", new Vector3(foot.X + (door.X - foot.X) * 0.55f, door.Y + 1.5f, door.Z + 0.6f), at + Vector3.Up * 0.8f);
    }

    /// <summary>--shots dir --below-decks: a sloop, a pinnace and a galleon, each from her hatch on deck down to her hall, her beds, the captain's quarters and her rooms.</summary>
    async Task BelowDecksTour()
    {
        var (p, sea) = (main.PlayerNode, main.Sea);
        var cam = new Camera3D { Far = 3000 };
        main.AddChild(cam);
        async Task Wait(int frames)
        {
            for (var i = 0; i < frames; i++) { if (!p.Downed) p.Stats.Heal(1e9); await Frames(1); }
        }
        async Task Seen(string name, Vector3 eye, Vector3 look)
        {
            cam.GlobalPosition = eye;
            cam.LookAt(look, Vector3.Up);
            cam.MakeCurrent();
            await Wait(20);
            await Shot(name);
            p.Camera.MakeCurrent();
        }
        foreach (var (size, tag) in new[] { (ShipSize.Small, "50-sloop"), (ShipSize.Medium, "51-pinnace"), (ShipSize.Large, "52-galleon") })
        {
            (sea.OwnShip, sea.ShipName, sea.Size, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Dives, sea.Voids) = (true, "the Wren", size, 100, null, false, false, false, false);
            (sea.ShipX, sea.ShipZ) = (Main.ShipBerth.X, Main.ShipBerth.Z);
            p.GlobalPosition = new Vector3(138, 2, 0);
            await Wait(40);
            main.GoAboardForTest();
            await Wait(30);
            if (main.VesselNode is not { } ship) { GD.Print("no ship"); break; }
            if (size == ShipSize.Small)
            {
                Vector3 Hull(float x, float y, float z) => ship.GlobalPosition + ship.GlobalTransform.Basis * new Vector3(x, y, z);
                p.GlobalPosition = ship.HatchAt + ship.GlobalTransform.Basis * new Vector3(0.9f, 0, 0.6f);
                await Wait(30);
                await Seen("50-sloop-at-her-hatch-on-deck", Hull(3.4f, 4.6f, 1.5f), Hull(0, 1.6f, -3.2f));
                await Shot("50-sloop-at-her-hatch-the-prompt");
            }
            main.GoBelowForTest();
            await Wait(60);
            if (main.ShipInsideNode is not { } inside) { GD.Print("nothing below decks"); break; }
            var (foot, door, cabin) = (inside.FootOfLadder, inside.CabinDoor, inside.CabinAt);
            await Shot($"{tag}-down-the-hatch-as-the-hero-sees-it");
            await Seen($"{tag}-her-hall-from-the-ladder", foot + new Vector3(0.4f, 1.7f, 1.0f), door + Vector3.Up * 1.0f);
            await Seen($"{tag}-her-hall-from-the-captains-door", door + new Vector3(0.4f, 1.6f, 0.9f), foot + Vector3.Up * 1.2f);
            await Seen($"{tag}-the-captains-quarters", door + new Vector3(0.3f, 1.8f, -0.5f), cabin + new Vector3(-0.6f, 0.7f, -3.0f));
            await Seen($"{tag}-the-captains-quarters-from-her-stern", cabin + new Vector3(3.2f, 2.0f, -3.0f), cabin + new Vector3(-1.5f, 0.6f, 1.2f));
            foreach (var ((name, at), way) in inside.Rooms.Zip(inside.Doors).Where(r => r.First.Name != "Captain's quarters"))
                await Seen($"{tag}-{name.ToLowerInvariant().Replace(' ', '-')}", new Vector3(foot.X + (way.X - foot.X) * 0.55f, way.Y + 1.5f, way.Z + 0.6f), at + Vector3.Up * 0.8f);
            main.UpTheHatchForTest();
            await Wait(40);
            main.LeaveVesselForTest();
            await Wait(20);
        }
        GetTree().Quit();
    }

    async Task BeyondSea()
    {
        var (p, sea, world) = (main.PlayerNode, main.Sea, main.World);
        var cam = new Camera3D { Far = 3000 };
        main.AddChild(cam);
        async Task Wait(int frames)
        {
            for (var i = 0; i < frames; i++) { if (!p.Downed) p.Stats.Heal(1e9); await Frames(1); }
        }
        async Task Seen(string name, Vector3 eye, Vector3 look)
        {
            cam.GlobalPosition = eye;
            cam.LookAt(look, Vector3.Up);
            cam.MakeCurrent();
            await Wait(20);
            await Shot(name);
            p.Camera.MakeCurrent();
        }
        (sea.OwnShip, sea.ShipName, sea.Size, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Dives, sea.Fuel) = (true, "the Wren", ShipSize.Large, 100, null, true, true, true, 5000);
        (sea.ShipX, sea.ShipZ) = (Main.ShipBerth.X, Main.ShipBerth.Z);
        Main.HelmEyes = false;
        p.GlobalPosition = new Vector3(138, 2, 0);
        await Wait(40);
        main.BoardVesselForTest();
        if (main.VesselNode is not { } ship) { GetTree().Quit(); return; }
        // Out of the cove a little, so there's water ahead of her.
        Input.ActionPress("move_forward");
        await Wait(240);
        Input.ActionRelease("move_forward");
        await Wait(30);
        await Shot("01-helm-behind-her-stern");
        main.ToggleHelmViewForTest();
        await Wait(30);
        await Shot("02-helm-own-eyes-V");
        main.ToggleHelmViewForTest();

        // The deep water, and down.
        Vector3? found = null;
        for (var ring = 2700f; ring < 5600 && found is null; ring += 150)
            for (var a = 0; a < 64 && found is null; a++)
            {
                var at = new Vector3(Mathf.Cos(a * Mathf.Tau / 64) * ring, 0, Mathf.Sin(a * Mathf.Tau / 64) * ring);
                if (DeepSea.Deep(at.X, at.Z) >= 0.999 && world.Height(at.X, at.Z) < DeepSea.Floor + 25) found = at;
            }
        if (found is null) { GD.Print("no deep water found"); GetTree().Quit(); return; }
        var deep = found.Value with { Y = (float)WorldGen.WaterLevel };
        main.TerrainNode.EnsureAround(deep, 1);
        ship.GlobalPosition = deep;
        ship.Rotation = Vector3.Zero;
        ship.Halt();
        await Wait(90);
        await Shot("03-deep-water-from-the-helm");
        if (main.VesselNode is { } made) // made over for the deep: no mast, a hatch, a screw under her stern
        {
            Vector3 Hull(float x, float y, float z) => made.GlobalPosition + made.GlobalTransform.Basis * new Vector3(x, y, z);
            await Seen("03b-made-over-for-the-deep", Hull(13, 7, 11), Hull(0, 1.5f, -1));
            await Seen("03c-her-hatch", Hull(4.5f, 5, -0.5f), Hull(0, 1.8f, -3.2f));
        }
        main.TryDiveForTest();
        await Wait(90);
        await BelowDecks(main, "03d-the-deep", Seen);
        if (main.ShipInsideNode is { } sub) main.ShipInsideActionForTest(sub.LadderAt)?.Act(); // out through her hatch
        await Wait(60);
        if (main.IndoorsNode is { Kind: Main.SeaTrenchKind } trench)
        {
            Still(main.TrenchFoesForTest);
            await Shot("04-sea-trench-by-the-pool");
            var pool = main.TrenchPoolForTest;
            await Seen("05-sea-trench-the-pool-and-the-ship", pool + new Vector3(7, 4.5f, 9), pool + Vector3.Up * 2);
            var gate = main.TrenchGateForTest;
            p.GlobalPosition = gate + new Vector3(0, 1, 16);
            await Wait(60);
            await Seen("06-the-sunken-gate-and-its-warden", gate + new Vector3(9, 5, 22), gate + Vector3.Up * 4);
            GD.Print($"chests {main.TrenchChestsForTest.Count}");
            if (main.TrenchChestsForTest.Count > 0)
            {
                var chest = main.TrenchChestsForTest[0].At;
                p.GlobalPosition = chest + new Vector3(2, 1, 3);
                await Wait(60);
                await Seen("07-a-sea-chest-in-the-trench", chest + new Vector3(5, 3.5f, 7), chest + Vector3.Up);
            }
            p.GlobalPosition = gate + new Vector3(0, 1, 8);
            await Wait(20);
            GD.Print($"warden {main.GateWardenForTest is not null}");
            if (main.GateWardenForTest is { } warden) { main.DeepSlainForTest(warden); warden.QueueFree(); }
            await Wait(20);
            GD.Print($"gate: {main.DeepSeaActionForTest(gate + new Vector3(0, 0, 5))?.Verb}");
            main.DeepSeaActionForTest(gate + new Vector3(0, 0, 5))?.Act();
            GD.Print("through");
            await Wait(120);
            GD.Print($"out at {p.GlobalPosition}");
        }
        // The Elderwild: the shore, a herd of the great beasts, and the dinosaurs in a row with the hero for scale.
        var here = p.GlobalPosition;
        if (Elderwild.Inside(here.X, here.Z))
        {
            await Shot("08-elderwild-the-first-shore");
            await Seen("09-elderwild-the-gate-s-twin", main.ElderGateForTest + new Vector3(12, 6, 20), main.ElderGateForTest + Vector3.Up * 4);
            Herd? herd = null;
            for (var south = 300; south < 4000 && herd is null; south += 150)
                herd = Wildlife.Near(world, here.X, here.Z + south, 120).FirstOrDefault(h => Elderwild.Great(h.KindId) && world.Height(h.X, h.Z) > WorldGen.WaterLevel + 1);
            if (herd is not null)
            {
                await Go(new Vector3((float)herd.X + 26, 0, (float)herd.Z), 1);
                for (var i = 0; i < 150; i++) { Still(main.WildsNode.Creatures); await Wait(1); }
                var beast = main.WildsNode.Creatures.Where(e => e.State != EnemyState.Dead && Elderwild.Great(e.Kind.Id)).MinBy(e => e.GlobalPosition.DistanceTo(p.GlobalPosition));
                if (beast is not null)
                {
                    p.Face(beast.GlobalPosition);
                    await Wait(20);
                    await Shot($"10-elderwild-a-herd-{herd.KindId}");
                    await Seen($"11-elderwild-{beast.Kind.Id}-close", beast.GlobalPosition + new Vector3(9, 4, 12), beast.GlobalPosition + Vector3.Up * 2.5f);
                }
            }
            var row = p.GlobalPosition + new Vector3(60, 0, 0);
            main.TerrainNode.EnsureAround(row, 1);
            var n = 0;
            foreach (var kind in Elderwild.Saurians.Order())
            {
                var body = Body.For(kind);
                main.AddChild(body);
                var at = row + new Vector3(n++ * 13, 0, 0);
                body.GlobalPosition = at with { Y = City.FloorAt(at) };
            }
            var mid = row + new Vector3((n - 1) * 6.5f, 0, 0);
            p.GlobalPosition = (row + new Vector3(-5, 0, 2)) with { Y = City.FloorAt(row) + 1 };
            await Wait(60);
            await Seen("12-elderwild-the-dinosaurs-and-a-hero-for-scale", mid with { Y = City.FloorAt(mid) + 9 } + new Vector3(-8, 0, 40), mid with { Y = City.FloorAt(mid) + 3 });
            n = 0;
            var grown = row + new Vector3(0, 0, -60);
            main.TerrainNode.EnsureAround(grown, 1);
            foreach (var kind in Elderwild.Grown.Keys.Order())
            {
                var body = Body.For(kind);
                main.AddChild(body);
                var at = grown + new Vector3(n++ * 11, 0, 0);
                body.GlobalPosition = at with { Y = City.FloorAt(at) };
            }
            var midGrown = grown + new Vector3((n - 1) * 5.5f, 0, 0);
            p.GlobalPosition = (grown + new Vector3(-5, 0, 2)) with { Y = City.FloorAt(grown) + 1 };
            await Wait(60);
            await Seen("13-elderwild-the-giant-animals-and-a-hero-for-scale", midGrown with { Y = City.FloorAt(midGrown) + 8 } + new Vector3(-8, 0, 38), midGrown with { Y = City.FloorAt(midGrown) + 2.5f });
        }
        GetTree().Quit();
    }

    async Task BeyondVoid()
    {
        var (p, sea) = (main.PlayerNode, main.Sea);
        var book = main.VoidBookForTest;
        var cam = new Camera3D { Far = 3000 };
        main.AddChild(cam);
        async Task Wait(int frames)
        {
            for (var i = 0; i < frames; i++) { if (!p.Downed) p.Stats.Heal(1e9); await Frames(1); }
        }
        async Task Seen(string name, Vector3 eye, Vector3 look)
        {
            cam.GlobalPosition = eye;
            cam.LookAt(look, Vector3.Up);
            cam.MakeCurrent();
            await Wait(12);
            await Shot(name);
            p.Camera.MakeCurrent();
        }
        void At(double x, double y, double z)
        {
            (book.X, book.Y, book.Z) = (x, y, z);
            main.TendVoidForTest();
            main.TendVoidForTest();
        }
        async Task Up()
        {
            main.VoidActionForTest(main.StarShipForTest + new Vector3(8, 0, 0))?.Act();
            await Wait(40);
        }
        (sea.OwnShip, sea.ShipName, sea.Size, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Voids, sea.Fuel) = (true, "the Wren", ShipSize.Large, 100, null, true, true, true, 5000);
        (sea.ShipX, sea.ShipZ) = (Main.ShipBerth.X, Main.ShipBerth.Z);
        Main.HelmEyes = false;
        book.Reaved.Clear();
        p.GlobalPosition = new Vector3(138, 2, 0);
        await Wait(40);
        main.BoardVesselForTest();
        await Wait(30);
        if (main.VesselNode is { } home) // sealed, at home: no mast, her hatch, her rockets, her eye
        {
            Vector3 Hull(float x, float y, float z) => home.GlobalPosition + home.GlobalTransform.Basis * new Vector3(x, y, z);
            await Seen("18-sealed-for-the-dark-at-home", Hull(13, 7, 11), Hull(0, 1.5f, -1));
            await Seen("18b-her-hatch-and-her-eye", Hull(4.5f, 5, 0.5f), Hull(0, 1.8f, -4.5f));
            main.LeaveWheelForTest(); // at home her wheel's below too
            await Wait(40);
            await BelowDecks(main, "19-at-home", Seen);
            var take = main.ShipInsideNode is { } under ? main.ShipInsideActionForTest(under.WheelAt) : null;
            take?.Act();
            await Wait(60);
        }
        main.TryAscendForTest();
        await Wait(60);
        if (!main.InVoid || main.VesselNode is not { } ship) { GD.Print("not in the void"); GetTree().Quit(); return; }
        Vector3 Ship(float x, float y, float z) => ship.GlobalPosition + ship.GlobalTransform.Basis * new Vector3(x, y, z);

        // Home ahead of her, from the wheel; then her fighters at her sides, and her deck walked.
        ship.Rotation = Vector3.Zero;
        At(0, 260, 2500);
        p.LookToward(0, OwnVessel.HelmPitch);
        await Wait(60);
        await Shot("20-the-dark-home-from-the-helm");
        await Seen("21-the-dark-her-fighters-at-her-sides", Ship(16, 9, 12), Ship(0, 3, -1));
        await Seen("22-the-dark-the-ship-and-home", Ship(-22, 9, 30), Ship(0, 4, -20));
        main.LeaveWheelForTest();
        await Wait(60);
        await Shot("23-the-dark-off-the-wheel-on-her-bridge");
        cam.CullMask &= ~Main.FarNames; // as the hero sees it below decks: the worlds' names are on her screen, not hung in the air
        await BelowDecks(main, "23-the-dark", Seen);
        cam.CullMask |= Main.FarNames;
        main.BoardVesselForTest();
        await Wait(20);

        // A neighbour world from close by.
        var verdance = TheVoid.Neighbours[1];
        At(verdance.X, verdance.Y + 60, verdance.Z + verdance.Radius + 700);
        p.LookToward(0, OwnVessel.HelmPitch);
        await Wait(60);
        await Shot("24-the-dark-verdance-ahead");

        // The reavers' hulk, and a fight.
        var hulk = TheVoid.NearHulk;
        At(hulk.X, hulk.Y + 10, hulk.Z + 330);
        await Wait(60);
        await Shot("25-the-dark-a-reavers-hulk");
        main.VoidHelmActionForTest()?.Act();
        await Wait(150);
        await Shot("26-the-dark-fighters-away");
        // Over a fighter's shoulder at the reaver she's after, then the other way about, then from the ship.
        async Task Duel(string name, int view)
        {
            cam.MakeCurrent();
            for (var n = 0; n < 14; n++)
            {
                if (main.DuelForTest is not { } duel) break;
                var (near, far) = view == 1 ? (duel.Theirs, duel.Ours) : (duel.Ours, duel.Theirs);
                var along = (far - near).Normalized();
                var side = along.Cross(Vector3.Up).Normalized();
                cam.Fov = view == 2 ? 28 : 60;
                cam.GlobalPosition = view == 2 ? Ship(0, 11, 14) : near - along * 11 + side * 3.5f + Vector3.Up * 3;
                cam.LookAt(view == 2 ? (near + far) / 2 : near + along * 14, Vector3.Up);
                await Wait(1);
            }
            GetViewport().GetTexture().GetImage().SavePng($"{dir}/{name}.png"); // no settling: they're doing sixty metres a second
            GD.Print($"shot {name}");
            cam.Fov = 75;
            p.Camera.MakeCurrent();
        }
        for (var i = 0; i < 6; i++)
        {
            await Wait(45);
            await Duel($"27-the-dark-the-fight-{i + 1}", i % 3);
        }
        main.LeaveWheelForTest();
        await Wait(40);
        cam.CullMask &= ~Main.FarNames;
        if (main.ShipInsideNode is { } watching)
            await Seen("28-the-dark-watching-the-fight-on-her-screen", watching.WheelAt + new Vector3(0.9f, 0.8f, 3.4f), watching.WheelAt + new Vector3(0, 0.7f, -2));
        cam.CullMask |= Main.FarNames;
        main.BoardVesselForTest();
        main.WeakenReaversForTest();
        for (var i = 0; i < 1500 && main.ReavingForTest.On; i++) await Wait(1);
        await Wait(30);

        // A living world's ground.
        At(verdance.X, verdance.Y + verdance.Radius + 120, verdance.Z);
        main.VoidHelmActionForTest()?.Act();
        await Wait(10);
        Still(main.StarFoesForTest);
        await Wait(110);
        await Shot("30-verdance-set-down");
        var heart = main.StarHeartForTest;
        p.GlobalPosition = heart + new Vector3(0, 1, 16);
        await Wait(60);
        await Seen("31-verdance-the-people-and-their-elder", heart + new Vector3(10, 7, 30), heart + Vector3.Up * 2);
        if (main.StarFoesForTest.FirstOrDefault(e => GodotObject.IsInstanceValid(e) && e.State != EnemyState.Dead) is { } foe)
        {
            var (kind, at) = (foe.Kind.Id, foe.GlobalPosition);
            await Seen($"32-verdance-{kind}", at + new Vector3(6, 3, 9), at + Vector3.Up * 1.5f);
        }
        p.GlobalPosition = main.StarShipForTest + new Vector3(11, 1, 0);
        await Wait(20);
        await Up();

        // A dead world.
        var cinder = TheVoid.Neighbours[0];
        At(cinder.X, cinder.Y + cinder.Radius + 120, cinder.Z);
        main.VoidHelmActionForTest()?.Act();
        await Wait(10);
        Still(main.StarFoesForTest);
        await Wait(110);
        await Shot("33-cinder-a-barren-waste");
        await Up();

        // An empire's seat.
        var lumen = TheVoid.Neighbours[3];
        At(lumen.X, lumen.Y + lumen.Radius + 120, lumen.Z);
        main.VoidHelmActionForTest()?.Act();
        await Wait(10);
        Still(main.StarFoesForTest);
        await Wait(110);
        heart = main.StarHeartForTest;
        p.GlobalPosition = heart + new Vector3(0, 1, 10);
        await Wait(60);
        await Seen("34-the-lumen-seat-the-legions-drawn-up", heart + new Vector3(8, 9, 22), heart + new Vector3(0, 5, -80));
        p.GlobalPosition = main.StarShipForTest + new Vector3(11, 1, 0);
        await Wait(20);
        await Up();

        // An orbital colony, outside and in.
        book.Orbital = true;
        var ring = Main.OrbitalAtForTest(p.Company);
        if (main.VesselNode is { } now) now.Rotation = Vector3.Zero;
        At(ring.X, ring.Y + 25, ring.Z + 135);
        p.LookToward(0, OwnVessel.HelmPitch);
        await Wait(90);
        await Shot("35-the-orbital-colony-from-the-helm");
        main.VoidHelmActionForTest()?.Act();
        await Wait(120);
        await Shot("36-the-orbital-colony-inside");
        var desk = main.OrbitalDeskForTest;
        await Seen("37-the-orbital-colony-the-steward-s-desk", desk + new Vector3(4, 3, 8), desk + Vector3.Up * 1.2f);
        GetTree().Quit();
    }

    /// <summary>
    /// --shots dir --hands: the hero's hands in first person, with each kind of thing in them (fists; a sword and a shield;
    /// a sword and an axe; two swords; a greatsword; a greataxe; a staff and a book; a wand; a bow; a crossbow; a hammer and
    /// a dagger), each at rest and part-way through a blow.
    /// </summary>
    async Task HandsTour()
    {
        var p = main.PlayerNode;
        var was = Player.FirstPersonWanted;
        Player.FirstPersonWanted = true;
        var stand = City.PlayerStart + new Vector3(0, 0, 6);
        p.GlobalPosition = stand with { Y = City.FloorAt(stand) + 0.5f };
        var sets = new (string Name, string[] Wear, string? Off)[]
        {
            ("fists", [], null), ("sword-and-shield", ["iron_sword", "iron_shield"], null), ("sword-and-axe", ["iron_sword"], "iron_axe"), ("two-swords", ["steel_sword"], "steel_sword"),
            ("greatsword", ["iron_greatsword"], null), ("greataxe", ["iron_greataxe"], null), ("staff-and-book", ["apprentice_staff", "spellbook"], null), ("wand", ["oak_wand"], null),
            ("bow", ["wooden_bow"], null), ("crossbow", ["hunting_crossbow"], null), ("hammer-and-dagger", ["iron_hammer"], "iron_dagger"),
        };
        var n = 80;
        foreach (var (name, wear, off) in sets)
        {
            foreach (var slot in new[] { Tristinwold.Gameplay.Slot.Weapon, Tristinwold.Gameplay.Slot.Offhand }) p.Pack.Unequip(slot);
            foreach (var id in wear) { p.Pack.Add(id); p.Pack.Equip(id); }
            if (off is not null) { p.Pack.Add(off); p.Pack.EquipOffhand(off); }
            p.Dress();
            p.LookToward(p.Rotation.Y, 0);
            for (var i = 0; i < 30; i++) { p.Stats.Heal(1e9); await Frames(1); }
            await Shot($"{n++}-hands-{name}");
            p.Figure.Attack();
            await Frames(2);
            await Shot($"{n++}-hands-{name}-swing");
            await Frames(40);
        }
        Player.FirstPersonWanted = was;
        GetTree().Quit();
    }

    /// <summary>
    /// --shots dir --dragon-neck: a dragon knight's young green dragon standing by the hero, bare and then in a helm and
    /// barding, seen from each side with the hero in front of it, beside it and behind it.
    /// </summary>
    async Task DragonNeckTour()
    {
        var p = main.PlayerNode;
        p.Frozen = true;
        var cam = new Camera3D { Far = 2000, Fov = 40 };
        main.AddChild(cam);
        var hero = Poise.Hero;
        var mark = new Node3D();
        main.AddChild(mark);
        // A green dragon facing north on the harbour stones, held clear of the crowd; what it looks at is a mark put where a hero would stand.
        var at = City.PlayerStart + new Vector3(0, 0, 6);
        at = at with { Y = City.FloorAt(at) };
        var n = 0;
        foreach (var (tag, where) in new (string, Vector3?)[] { ("1-nobody-near", null), ("2-hero-in-front", new Vector3(0, 0, -5.5f)), ("3-hero-at-its-right", new Vector3(5, 0, -1.5f)), ("4-hero-front-left", new Vector3(-4, 0, -4)), ("5-hero-close-under-its-chin", new Vector3(0.6f, 0, -2.6f)) })
        {
            var body = Body.For("dragon_green");
            main.AddChild(body);
            body.GlobalPosition = at;
            Poise.Hero = where is null ? null : mark;
            if (where is { } off) mark.GlobalPosition = at + off;
            p.GlobalPosition = at + new Vector3(0, 0, 40);
            await Frames(140);
            var head = body.GlobalPosition + new Vector3(0, 3.0f, -1.6f);
            foreach (var (view, eye) in new[] { ("from-its-right", new Vector3(8, 0.3f, -0.3f)), ("from-the-front", new Vector3(2, 0.2f, -8)), ("from-behind", new Vector3(-2.5f, 1.5f, 8)) })
            {
                cam.GlobalPosition = head + eye;
                cam.LookAt(head - Vector3.Up * 0.5f, Vector3.Up);
                cam.MakeCurrent();
                await Frames(6);
                await Shot($"neck-{tag}-{view}");
                n++;
            }
            body.QueueFree();
            await Frames(4);
        }
        Poise.Hero = hero;
        GD.Print($"NECK {n} pictures");
        GetTree().Quit();
    }

    /// <summary>--shots dir --sky-pirates: a sky pirates' airship in the air over the country, from her beam, her bow quarter, below her, and close over her deck.</summary>
    async Task SkyPirateTour()
    {
        var p = main.PlayerNode;
        p.Frozen = true;
        main.RoversRoam = false;
        var cam = new Camera3D { Far = 3000, Fov = 45 };
        main.AddChild(cam);
        // Out over the open sea east of the harbour, where there's nothing to stand in front of her.
        var at = new Vector3(390, 0, 225);
        p.GlobalPosition = at with { Y = (float)WorldGen.WaterLevel + 1 };
        main.HudNode.Visible = false;
        await Frames(160);
        var ship = main.PutOutRoverForTest(at with { Y = OwnVessel.Floor(at) + 70 }, Tristinwold.World.SeaRover.OfTheSky(new Tristinwold.Deviant.Rng(3), 12, 2000), 0);
        ship.Now = RoverShip.Doing.Held;
        await Frames(30);
        var mid = ship.GlobalPosition + Vector3.Up * 12;
        var n = 0;
        foreach (var (view, eye) in new[] { ("1-beam", new Vector3(62, 6, 0)), ("2-bow-quarter", new Vector3(38, 14, -48)), ("3-from-below", new Vector3(34, -34, 30)), ("4-over-her-deck", new Vector3(16, 4, 12)) })
        {
            cam.GlobalPosition = mid + eye;
            cam.LookAt(mid, Vector3.Up);
            cam.MakeCurrent();
            await Frames(8);
            await Shot($"sky-pirates-{view}");
            n++;
        }
        GD.Print($"SKYPIRATES {n} pictures");
        GetTree().Quit();
    }

    /// <summary>
    /// --shots dir --star-folk: the peoples of six worlds stood in rows on open land (three of each, so their sizes and
    /// shades show), all together and each world's close to; then a shrine to a faith kept in the open with its flock at
    /// prayer, and a cult's beside it.
    /// </summary>
    async Task StarFolkTour()
    {
        var p = main.PlayerNode;
        p.Frozen = true;
        main.RoversRoam = false;
        var cam = new Camera3D { Far = 3000, Fov = 40 };
        main.AddChild(cam);
        // Open land out past the walls (north of the city: east of it is the sea).
        var at = new Vector3(Mathf.Cos(1.7f), 0, Mathf.Sin(1.7f)) * (City.OuterRadius + 260);
        at = at with { Y = City.FloorAt(at) };
        p.GlobalPosition = at + new Vector3(0, 1, 30);
        main.HudNode.Visible = false;
        await Frames(160);
        at = at with { Y = City.FloorAt(at) };
        var room = new Node3D();
        main.AddChild(room);
        var worlds = Tristinwold.World.TheVoid.Neighbours.Take(6).ToList();
        var n = 0;
        for (var i = 0; i < worlds.Count; i++)
        {
            var people = Tristinwold.World.StarPeoples.Of(worlds[i]);
            GD.Print($"STARFOLK {worlds[i].Name}: {people}");
            for (var j = 0; j < 3; j++)
            {
                var spot = at + new Vector3((i - (worlds.Count - 1) / 2f) * 3.4f + (j - 1) * 0.9f, 0, -j * 1.5f);
                Main.StarFolk(room, people, j, spot with { Y = City.FloorAt(spot) }, Mathf.Pi, 1, j == 2 && worlds[i].Kind == Tristinwold.World.StarWorldKind.Imperial ? new Color("#c8a040") : null);
            }
        }
        await Frames(20);
        async Task Look(string name, Vector3 mid, Vector3 eye)
        {
            cam.GlobalPosition = mid + eye;
            cam.LookAt(mid, Vector3.Up);
            cam.MakeCurrent();
            await Frames(8);
            await Shot(name);
            n++;
        }
        await Look("star-folk-1-six-peoples", at + new Vector3(0, 1.1f, -1), new Vector3(0, 2.2f, 17));
        for (var i = 0; i < worlds.Count; i++)
            await Look($"star-folk-{i + 2}-{worlds[i].Name.ToLowerInvariant().Replace(' ', '-')}", at + new Vector3((i - (worlds.Count - 1) / 2f) * 3.4f, 1.15f, -1), new Vector3(0.6f, 0.4f, 4.6f));
        await Look("star-folk-8-from-behind", at + new Vector3(0, 1.1f, -1), new Vector3(3, 2.6f, -14));

        // A shrine in the open, with its flock; and a cult's.
        var city = main.Economy;
        var (open, dark) = (at + new Vector3(0, 0, 110), at + new Vector3(-90, 0, 150));
        city.Apply(Tristinwold.Gameplay.CityAction.FaithFound("Blain", "Blain", "the Ashen Road", "the Drowned King", false, open.X, open.Z));
        city.Apply(Tristinwold.Gameplay.CityAction.FaithFound("Chadan", "Chadan", "the Ninth Bell", "", true, dark.X, dark.Z));
        foreach (var s in city.Shrines) s.Flock = 40;
        p.GlobalPosition = open + new Vector3(0, 1, 40);
        await Frames(120);
        GD.Print($"SHRINES shown {main.ShownShrinesForTest}");
        await Frames(20);
        open = open with { Y = City.FloorAt(open) };
        dark = dark with { Y = City.FloorAt(dark) };
        await Look("shrine-1-a-faith-in-the-open", open + Vector3.Up * 2, new Vector3(4, 4.5f, 15));
        await Look("shrine-2-its-flock", open + Vector3.Up * 1.4f, new Vector3(-7, 2.6f, 8));
        p.GlobalPosition = dark + new Vector3(0, 1, 40);
        await Frames(60);
        await Look("shrine-3-a-cult", dark + Vector3.Up * 2, new Vector3(4, 4.5f, 15));
        GD.Print($"STARFOLK {n} pictures");
        GetTree().Quit();
    }

    /// <summary>
    /// --shots dir --map-names: the full map of a company that's been everywhere (every place for six kilometres
    /// found): bare of names, with the pointer on a town, on a camp, on a heap of marks, and with every name written out.
    /// </summary>
    /// <summary>The orbital colony's inside (--orbital): its walk, each of its rooms with the crew at their stations, and its map.</summary>
    async Task OrbitalTour()
    {
        var (p, hud) = (main.PlayerNode, main.HudNode);
        main.RoversRoam = false;
        await Frames(60);
        main.VoidBookForTest.Orbital = true;
        foreach (var name in new[] { "Orla", "Tobin", "Kessa", "Bram", "Sefa", "Odd" })
        {
            var b = new Tristinwold.Gameplay.Bond { Name = name, KindId = "apprentice", Role = Tristinwold.Gameplay.BondRole.Apprentice, Trains = p.Class.Id, Level = 3 };
            main.AddBondForTest(b);
            main.PostToCrew(b, Tristinwold.World.TheVoid.OrbitalPost);
        }
        main.DockOrbitalForTest();
        await Frames(60);
        hud.Visible = false;
        p.Frozen = true;
        var cam = new Camera3D { Far = 400, Fov = 64 };
        main.AddChild(cam);
        var stage = Indoors.StageAt;
        async Task Look(string name, Vector3 eye, Vector3 at)
        {
            cam.GlobalPosition = stage + eye;
            cam.LookAt(stage + at, Vector3.Up);
            cam.MakeCurrent();
            await Frames(10);
            await Shot(name);
        }
        await Look("ring-1-the-walk-from-the-lock", new Vector3(1.2f, 2.8f, 33), new Vector3(0, 2.4f, 0));
        await Look("ring-2-the-charging-hall", new Vector3(8.5f, 2.6f, 32), new Vector3(18, 2.6f, 21));
        await Look("ring-3-the-crews-quarters", new Vector3(-8.5f, 2.6f, 11.5f), new Vector3(-24, 1.4f, 24));
        await Look("ring-4-the-counting-room", new Vector3(-8.5f, 2.6f, 8), new Vector3(-18, 1.2f, -2));
        await Look("ring-5-the-mess", new Vector3(8.5f, 2.8f, 8.5f), new Vector3(19, 1, -4));
        await Look("ring-6-the-chart-room", new Vector3(8.5f, 2.8f, -13.5f), new Vector3(16.5f, 1.2f, -23));
        await Look("ring-7-the-stores", new Vector3(-8.5f, 2.8f, -13.5f), new Vector3(-22, 1.2f, -26));
        await Look("ring-8-the-gallery", new Vector3(0.8f, 2.6f, -20), new Vector3(0, 2.9f, -34));
        cam.Current = false;
        hud.Visible = true;
        hud.ToggleMap();
        await Frames(20);
        await Shot("ring-9-its-map");
        GetTree().Quit();
    }

    /// <summary>
    /// The hero in the water by Mirewatch (--in-water; run it with --graphics Low for what a small machine draws):
    /// wading in the shallows and then swimming out of their depth, seen as the player sees it, and a run of frames one
    /// after another while they push on through it, to show anything that comes and goes.
    /// </summary>
    async Task InWaterTour()
    {
        var p = main.PlayerNode;
        main.RoversRoam = false;
        var gen = Tristinwold.World.WorldGen.Default;
        var water = (float)Tristinwold.World.WorldGen.WaterLevel;
        // The nearest water to Mirewatch: somewhere to wade (knee deep), and somewhere out of the hero's depth.
        Vector3? Find(float least, float most)
        {
            for (var r = 40f; r < 1600; r += 20)
                for (var a = 0f; a < Mathf.Tau; a += 0.15f)
                {
                    var (x, z) = (-1450 + Mathf.Cos(a) * r, -2450 + Mathf.Sin(a) * r);
                    var deep = water - (float)gen.Height(x, z);
                    if (deep > least && deep < most) return new Vector3(x, (float)gen.Height(x, z), z);
                }
            return null;
        }
        var (shallow, deepWater) = (Find(0.5f, 1.0f), Find(2.5f, 30));
        if (OS.GetCmdlineUserArgs().Contains("--deep")) { await DeepWaterLog(Find(OS.GetCmdlineUserArgs().Contains("--deeper") ? 36 : 12, 400)); GetTree().Quit(); return; }
        GD.Print($"INWATER shallow {shallow} deep {deepWater} biome {main.World.BiomeAt(-1450, -2450)}");
        var n = 0;
        foreach (var (name, at) in new[] { ("wading", shallow), ("swimming", deepWater) })
        {
            if (at is not { } spot) continue;
            p.GlobalPosition = spot + Vector3.Up * 0.4f;
            p.Velocity = Vector3.Zero;
            main.TerrainNode.EnsureAround(spot, 2);
            if (GetViewport().GetCamera3D()?.GetParent()?.GetParent() is Node3D pivot) pivot.Rotation = pivot.Rotation with { X = -0.45f };
            await Frames(240);
            GD.Print($"INWATER {name}: hero at {p.GlobalPosition}, depth {p.Depth:0.00}, swimming {p.Swimming}");
            await Shot($"water-{++n}-{name}-standing");
            Input.ActionPress("move_forward");
            await Frames(40);
            await Shot($"water-{++n}-{name}-moving");
            if (GetViewport().GetCamera3D()?.GetParent()?.GetParent() is Node3D side)
            {
                // And from the side, to see how they lie in it.
                var was = side.Rotation;
                side.Rotation = new Vector3(-0.3f, was.Y + 1.2f, 0);
                await Frames(20);
                await Shot($"water-{++n}-{name}-moving-from-the-side");
                side.Rotation = was;
            }
            GD.Print($"INWATER {name} after: hero at {p.GlobalPosition}, depth {p.Depth:0.00}, swimming {p.Swimming}, fps {Engine.GetFramesPerSecond():0}");
            Input.ActionRelease("move_forward");
            await Frames(10);
        }
        GetTree().Quit();
    }

    /// <summary>The hero swimming on over really deep water at the game's own pace, every frame's numbers written
    /// down (where they are, where the camera is, the fog and the light), and the picture kept every third frame.</summary>
    async Task DeepWaterLog(Vector3? where)
    {
        var p = main.PlayerNode;
        if (where is not { } spot) { GD.Print("DEEP none found"); return; }
        p.GlobalPosition = spot with { Y = (float)Tristinwold.World.WorldGen.WaterLevel - 1.9f };
        p.Velocity = Vector3.Zero;
        main.TerrainNode.EnsureAround(spot, 2);
        await Frames(300);
        GD.Print($"DEEP at {p.GlobalPosition} bed {Tristinwold.World.WorldGen.Default.Height(spot.X, spot.Z):0.0} sea {Tristinwold.World.Northwood.Sea(spot.X, spot.Z):0.00} fps {Engine.GetFramesPerSecond():0}");
        // Looking down on them from above and behind, the way a player holds the view when swimming.
        if (GetViewport().GetCamera3D()?.GetParent()?.GetParent() is Node3D pivot) pivot.Rotation = pivot.Rotation with { X = -0.85f };
        Input.ActionPress("move_forward");
        await Frames(90);
        var kept = new List<(int, Image)>();
        var every = OS.GetCmdlineUserArgs().Contains("--every") ? 1 : 3;
        for (var i = 0; i < 150; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var cam = GetViewport().GetCamera3D();
            GD.Print($"DEEPF {i} t {Time.GetTicksMsec()} y {p.GlobalPosition.Y:0.000} x {p.GlobalPosition.X:0.00} z {p.GlobalPosition.Z:0.00} vy {p.Velocity.Y:0.00} swim {p.Swimming} floor {p.IsOnFloor()} camy {cam.GlobalPosition.Y:0.000} camd {cam.GlobalPosition.DistanceTo(p.GlobalPosition):0.000} pitch {cam.GlobalRotation.X:0.000} fog {City.Sky.FogDensity:0.00000} amb {City.Sky.AmbientLightEnergy:0.000} sun {City.Sun.LightEnergy:0.000} shut {City.Shut} chunks {main.TerrainNode.Count} built {main.TerrainNode.HasGround(p.GlobalPosition)}");
            if (i % every == 0) kept.Add((i, GetViewport().GetTexture().GetImage()));
        }
        Input.ActionRelease("move_forward");
        foreach (var (i, image) in kept) image.SavePng($"{dir}/deep-{i:000}.png");
        GD.Print($"DEEP done fps {Engine.GetFramesPerSecond():0}");
    }

    async Task AreaMapsTour()
    {
        var (hud, p) = (main.HudNode, main.PlayerNode);
        MapView.AreaWanted = true;
        main.RoversRoam = false;
        await Frames(120);
        hud.ToggleMap();
        await Frames(20);
        await Shot("area-1-the-city");
        hud.SetAreaMap(false);
        await Frames(10);
        await Shot("area-2-the-world-tristinwold");
        hud.SetAreaMap(true);
        hud.ToggleMap();
        // A dungeon, walked from the door to the far end and into a side way or two.
        main.GoInsideForTest("catacombs", 4242, p.GlobalPosition);
        await Frames(30);
        var room = main.IndoorsNode!;
        var maze = room.Maze!;
        for (var r = maze.Rows - 1; r >= 2; r--)
            for (var c = 1; c < maze.Cols - 1; c += 2)
            {
                p.GlobalPosition = room.CellMiddle((c + r) % maze.Cols, r) + Vector3.Up * 0.6f;
                p.Velocity = Vector3.Zero;
                await Frames(14);
            }
        hud.ToggleMap();
        await Frames(20);
        await Shot("area-3-a-dungeon-half-walked");
        hud.ToggleMap();
        await Frames(5);
        await Shot("area-4-dungeon-mini-map");
        main.GoOutsideForTest();
        await Frames(20);
        main.GoHellsForTest(1);
        await Frames(60);
        hud.ToggleMap();
        await Frames(20);
        await Shot("area-5-a-hell");
        GetTree().Quit();
    }

    async Task MapNamesTour()
    {
        var (hud, w) = (main.HudNode, main.World);
        var was = MapView.AllNames;
        MapView.AllNames = false; // not through the switch, which would be remembered on this machine
        var places = w.SettlementsNear(0, 0, 6000).ToList();
        foreach (var s in places) { main.Explored.Discovered.Add(s.Id); hud.MapRevealed(main.Explored.Reveal(s.X, s.Z, 260)); }
        foreach (var s in w.SettlementsNear(0, 0, 9000).Where(s => !main.Explored.Discovered.Contains(s.Id)).Take(12)) main.Explored.Rumored.Add(s.Id);
        hud.ToggleMap();
        await Frames(10);
        var map = hud.FullMapForTest!;
        map.MetresPerPixel = 12;
        var p = main.PlayerNode.GlobalPosition;
        Vector2 On(Settlement s) => new Vector2((float)s.X - p.X, (float)s.Z - p.Z) / map.MetresPerPixel + map.Size / 2;
        bool Seen(Settlement s) => On(s) is var at && at.X > 60 && at.Y > 60 && at.X < map.Size.X - 60 && at.Y < map.Size.Y - 120;
        map.PointerForTest = new Vector2(30, 60);
        await Frames(30);
        await Shot("01-map-no-names");
        if (places.Where(s => s.IsCity && Seen(s) && s.DistanceTo(p.X, p.Z) > 300).OrderBy(s => s.DistanceTo(p.X, p.Z)).FirstOrDefault() is { } town)
        {
            map.PointerForTest = On(town) + new Vector2(2, 1);
            await Frames(20);
            await Shot("02-map-pointing-at-a-town");
        }
        if (places.Where(s => s.Hostile && Seen(s)).OrderBy(s => s.DistanceTo(p.X, p.Z)).FirstOrDefault() is { } camp)
        {
            map.PointerForTest = On(camp);
            await Frames(20);
            await Shot("03-map-pointing-at-a-camp");
        }
        if (places.Where(s => !s.IsCity && !s.Hostile && Seen(s)).OrderByDescending(s => On(s).X).FirstOrDefault() is { } far)
        {
            map.PointerForTest = On(far); // by the right-hand edge: the note turns back onto the map
            await Frames(20);
            await Shot("04-map-pointing-by-the-edge");
        }
        // Two other companies' colonies, one on country nobody here has seen.
        var here = new Tristinwold.Gameplay.Hall { Owner = "The Far Riders", Hero = "Chadan", Kind = Tristinwold.Gameplay.HallKind.Colony, Name = "Chadan's Rest", X = p.X - 2600, Z = p.Z + 900 };
        var there = new Tristinwold.Gameplay.Hall { Owner = "Vann-Uno", Hero = "Vann", Kind = Tristinwold.Gameplay.HallKind.Colony, Name = "Vann's Landing", X = p.X + 1700, Z = p.Z + 2300, Number = 2 };
        main.Economy.Halls[here.Key] = here;
        main.Economy.Halls[there.Key] = there;
        map.PointerForTest = new Vector2((float)here.X - p.X, (float)here.Z - p.Z) / map.MetresPerPixel + map.Size / 2;
        await Frames(20);
        await Shot("04b-map-another-companys-colony");
        map.MetresPerPixel = 40;
        map.PointerForTest = map.Size / 2 + new Vector2(0, 4);
        await Frames(30);
        await Shot("05-map-far-out-marks-heaped");
        map.MetresPerPixel = 12;
        MapView.AllNames = true;
        map.PointerForTest = new Vector2(30, 60);
        await Frames(30);
        await Shot("06-map-all-names-as-before");
        (MapView.AllNames, map.PointerForTest) = (was, null);
        main.Economy.Halls.Remove(here.Key);
        main.Economy.Halls.Remove(there.Key);
        hud.ToggleMap();
        GetTree().Quit();
    }

    /// <summary>--shots dir --party: the company screen (P) with a mixed company: apprentices, pets and a horse, some with the hero and some left behind.</summary>
    async Task PartyTour()
    {
        var p = main.PlayerNode;
        var stand = City.PlayerStart + new Vector3(0, 0, 6);
        p.GlobalPosition = stand with { Y = City.FloorAt(stand) + 0.5f };
        foreach (var kind in new[] { "wolf", "fox", "bear" }) main.AdoptForTest(kind);
        main.AdoptForTest("boar").Following = false;
        main.AdoptForTest("horse");
        foreach (var (name, trains, with) in new[] { ("Liv", "EtherAeronaut", true), ("Torsten", "Knight", true), ("Asa", "Wizard", false) })
        {
            var lad = new Tristinwold.Gameplay.Bond { Id = $"shot/{name}", KindId = "tinker", Role = Tristinwold.Gameplay.BondRole.Apprentice, Trains = trains, Name = name, Level = 6, Race = "human", JoinAge = 14, Following = with };
            main.AddBondForTest(lad);
            if (with) main.BringForTest(lad);
        }
        await Frames(60);
        var hud = main.HudNode;
        main.ShowParty();
        await Frames(20);
        await Shot("90-company-apprentices-tab");
        hud.Choose("+  Liv");
        await Frames(20);
        await Shot("91-company-one-opened");
        foreach (var b in main.Bonds.Where(b => b.Role == Tristinwold.Gameplay.BondRole.Pet && b.Following).Take(2)) b.Fed = 22;
        hud.Choose("Pets (");
        await Frames(20);
        await Shot("92-company-pets-tab-hungry");
        hud.EndTalk();
        // The map, with its switches; and with the towns switched off (not through the switch, which would be remembered on this machine).
        hud.ToggleMap();
        await Frames(20);
        await Shot("93-map-switches");
        MapView.Off.Add("towns");
        await Frames(20);
        await Shot("94-map-towns-off");
        MapView.Off.Clear();
        hud.ToggleMap();
        // The skyboat with the company in her: from outside, from the helm, and from the thwart with an apprentice at the helm.
        var sea = main.Sea;
        main.FittedForTest(Tristinwold.Gameplay.Engines.Skyboat, 10);
        sea.SkyFuel = 600;
        p.GlobalPosition = new Vector3((float)sea.SkyX + 3, 0, (float)sea.SkyZ) with { Y = City.FloorAt(new Vector3((float)sea.SkyX + 3, 0, (float)sea.SkyZ)) + 0.5f };
        await Frames(30);
        main.TendSkyboatForTest();
        await Frames(10);
        if (main.SkyboatNode is { } boat)
        {
            main.BoardSkyboatForTest();
            Input.ActionPress("jump");
            await Frames(120);
            Input.ActionRelease("jump");
            await Frames(30);
            await Shot("95-skyboat-from-the-helm");
            var cam = new Camera3D { Far = 3000 };
            main.AddChild(cam);
            cam.GlobalPosition = boat.GlobalPosition + boat.GlobalTransform.Basis * new Vector3(5.5f, 3.2f, -4.5f);
            cam.LookAt(boat.GlobalPosition + Vector3.Up * 1.2f, Vector3.Up);
            cam.MakeCurrent();
            await Frames(20);
            await Shot("96-skyboat-company-aboard");
            main.ToggleSkyHelm();
            await Frames(20);
            await Shot("97-skyboat-apprentice-at-the-helm");
            p.Camera.MakeCurrent();
            await Frames(20);
            await Shot("98-skyboat-sat-forward");
            boat.Flame(-boat.GlobalTransform.Basis.Z);
        }
        GetTree().Quit();
    }

    /// <summary>--shots dir --gang-cellars: each gang's long hall and its trap door, the cellars under it room by room, and the one who leads the gang at the far end.</summary>
    async Task GangCellarTour()
    {
        var p = main.PlayerNode;
        var cam = new Camera3D { Far = 3000 };
        main.AddChild(cam);
        async Task Wait(int frames)
        {
            for (var i = 0; i < frames; i++) { if (!p.Downed) p.Stats.Heal(1e9); await Frames(1); }
        }
        async Task Seen(string name, Vector3 eye, Vector3 look)
        {
            cam.GlobalPosition = eye;
            cam.LookAt(look, Vector3.Up);
            cam.MakeCurrent();
            await Wait(20);
            await Shot(name);
            p.Camera.MakeCurrent();
        }
        var n = 60;
        foreach (var gang in Gangs.All)
        {
            var tag = $"{n++}-{gang.Id.Replace('_', '-')}";
            var first = gang == Gangs.LanternBoys;
            var house = City.GangPlaces[gang.Id].House;
            var front = new Vector3(-house.X, 0, -house.Z).Normalized();
            var stand = house + front * 12;
            p.GlobalPosition = stand with { Y = City.FloorAt(stand) + 1 };
            await Wait(60);
            Still(main.GangCrewsForTest.Values.SelectMany(c => c.Crew));
            var step = Buildings.DoorsWithin(house with { Y = City.FloorAt(house) }, 26).OrderBy(d => d.DistanceTo(house)).FirstOrDefault();
            if (Buildings.DoorNear(step) is not { } door) { GD.Print($"no door at {gang.House}"); continue; }
            await Seen($"{tag}-the-house-from-the-street", house + front * 24 + Vector3.Up * 8, house + Vector3.Up * 3);
            main.GoInsideForTest(door.Kind, door.Seed, door.Step);
            await Wait(40);
            var trap = Main.TrapDoorAt;
            if (first)
            {
                await Seen($"{tag}-the-long-hall-and-its-trap-door", trap + new Vector3(-4.5f, 2.8f, 4), trap + new Vector3(0.5f, 0, -0.5f));
                await Seen($"{tag}-the-trap-door-close", trap + new Vector3(-1.8f, 1.8f, 1.6f), trap);
                p.GlobalPosition = trap + new Vector3(-1.1f, 0.5f, 0.9f);
                p.Face(trap);
                await Wait(30);
                await Shot($"{tag}-at-the-trap-door-as-the-hero-sees-it");
            }
            main.GangLeaderForced = true;
            main.GangBaseActionForTest(trap + new Vector3(0.4f, 0.4f, 0.3f))?.Act();
            await Wait(40);
            if (main.IndoorsNode is not { Maze: not null, Kind: Main.GangCellarKind } room) { GD.Print($"no cellars under {gang.House}"); continue; }
            Still(main.CellarFoesForTest);
            if (first)
            {
                await Shot($"{tag}-down-the-ladder-as-the-hero-sees-it");
                await Seen($"{tag}-the-foot-of-the-ladder", room.WayIn + new Vector3(3.2f, 1.6f, -3.4f), room.WayOut + Vector3.Up * 1.6f);
                await Seen($"{tag}-a-passage", room.WayIn + new Vector3(0, 1.2f, -1.5f), room.WayIn + new Vector3(0, 1, -12));
            }
            foreach (var (m, i) in room.SideRooms.Select((m, i) => (m, i)))
            {
                if (!first && i > 0) break;
                var (at, size) = room.RoomSpan(m);
                await Seen($"{tag}-side-room-{i + 1}", at + new Vector3(size.X / 2 - 0.7f, 2.7f, size.Y / 2 - 0.7f), at + new Vector3(-0.5f, 0.7f, -0.5f));
            }
            var (end, endSize) = room.RoomSpan(room.Maze.Rooms.First(r => r.Id == "boss"));
            await Seen($"{tag}-the-leaders-room", end + new Vector3(endSize.X / 2 - 1, 2.8f, endSize.Y / 2 - 0.6f), end + new Vector3(-1, 0.9f, -endSize.Y * 0.25f));
            await Seen($"{tag}-the-leaders-room-from-the-other-side", end + new Vector3(-endSize.X / 2 + 1, 2.8f, endSize.Y / 2 - 0.6f), end + new Vector3(1, 0.9f, -endSize.Y * 0.25f));
            if (main.GangLeaderForTest is { } boss)
                await Seen($"{tag}-{gang.Leader.ToLowerInvariant().Replace(' ', '-')}", boss.GlobalPosition + new Vector3(1.4f, 1.5f, 3.2f), boss.GlobalPosition + Vector3.Up * 1.1f);
            else GD.Print($"{gang.Leader} isn't in");
            main.GangBaseActionForTest(room.WayOut + new Vector3(0, 0.3f, -0.5f))?.Act();
            await Wait(20);
            main.GoOutsideForTest();
            await Wait(20);
        }
        main.GangLeaderForced = null;
        GetTree().Quit();
    }
}
