using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The helm's two views, walking a ship's deck out in the dark, and fighting there (--reave-only). V at the wheel
/// swaps the view between behind her stern and the hero's own eyes, and it's remembered. Out past the sky a pinnace
/// or a galleon can be walked about (and nobody goes over her rail); a sloop can't be got up from. A pinnace carries
/// two fighters and a galleon four. A reavers' hulk hangs near home and leaves a ship alone until she closes with it
/// on purpose; then the ship's fighters cast off and fight for her, and come home. Shot up, they limp back and she
/// breaks off with nothing lost. A beaten hulk pays a prize and lies dark for some days. A sloop fights with her own
/// bow chasers, and is never shot below what a yard can mend.
/// </summary>
public partial class SelfTest
{
    async Task ReaveTest()
    {
        var (p, hud, city, sea) = (main.PlayerNode, main.HudNode, main.Economy, main.Sea);
        main.VoidPiratesRoam = false; // nobody comes up on her out there but what the test puts there
        await Frames(10);
        var book = main.VoidBookForTest;
        async Task Hold(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                if (!p.Downed) p.Stats.Heal(1e9);
                await Frames(1);
            }
        }
        var hulk = TheVoid.NearHulk;
        void Off(double far) // put her this far off the hulk
        {
            (book.X, book.Y, book.Z) = (hulk.X, hulk.Y, hulk.Z + far);
            main.TendVoidForTest();
            main.TendVoidForTest();
        }
        void Step(double seconds) { for (var t = 0.0; t < seconds; t += 0.05) main.ReaveStepForTest(0.05); }

        // As it was, to put back.
        var wasSea = (sea.OwnShip, sea.ShipName, sea.Size, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Voids, sea.Fuel, sea.ShipX, sea.ShipZ);
        var (wasCrowns, wasDay, wasEyes, wasVoidDay, wasVoidBy, wasFlights) = (p.Crowns, city.Day, Main.HelmEyes, city.VoidDay, city.VoidBy, book.Flights);
        var wasReaved = book.Reaved.ToDictionary();
        var wasMetal = p.Pack.Count("star_metal");
        var wasRelics = p.Pack.Count("void_relic");
        book.Reaved.Clear();
        Main.HelmEyes = false;
        // Not sealed yet: the helm's two views are an open ship's, the hero at the wheel on her quarterdeck. She's sealed before she goes up.
        (sea.OwnShip, sea.ShipName, sea.Size, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Voids, sea.Fuel) = (true, "the Wren", ShipSize.Medium, 100, null, true, true, false, 5000);
        (sea.ShipX, sea.ShipZ) = (Main.ShipBerth.X, Main.ShipBerth.Z);

        // ---- the helm's two views ----
        await Teleport(new Vector3(138, 0, 0));
        await Frames(10);
        main.BoardVesselForTest();
        var ship = main.VesselNode;
        Check(ship is not null && main.AboardShip, "at her wheel");
        if (ship is null) return;
        await Hold(20);
        Check(p.SeenSeated && p.Figure.Visible && Mathf.Abs(p.ViewForTest.Arm - OwnVessel.HelmView.Back) < 0.01f, $"at the wheel she's seen from behind her stern, the hero in plain sight (arm {p.ViewForTest.Arm:0.0})");
        main.ToggleHelmViewForTest();
        await Hold(20);
        Check(Main.HelmEyes && !p.SeenSeated && !p.Figure.Visible && p.ViewForTest.Arm == 0 && p.Seat is not null && main.AboardShip,
            $"V at the wheel: through the hero's own eyes, still at it (arm {p.ViewForTest.Arm:0.0})");
        var (yaw, heading) = (p.Rotation.Y, ship.Rotation.Y);
        Input.ActionPress("move_left");
        await Hold(40);
        Input.ActionRelease("move_left");
        Check(Mathf.Abs(ship.Rotation.Y - heading) > 0.2f && Mathf.Abs((p.Rotation.Y - yaw) - (ship.Rotation.Y - heading)) < 0.05f,
            $"and the view comes round with her as she turns ({ship.Rotation.Y - heading:0.00} and {p.Rotation.Y - yaw:0.00})");
        main.LeaveWheelForTest();
        await Hold(20);
        main.BoardVesselForTest();
        await Hold(20);
        Check(main.AboardShip && !p.SeenSeated && p.ViewForTest.Arm == 0, "it's remembered: the wheel taken again, and it's still the hero's own eyes");
        main.ToggleHelmViewForTest();
        await Hold(20);
        Check(!Main.HelmEyes && p.SeenSeated && p.Figure.Visible && Mathf.Abs(p.ViewForTest.Arm - OwnVessel.HelmView.Back) < 0.01f, "V again: back out behind her stern");

        // ---- out past the sky: her fighters, and her bridge ----
        main.LeaveWheelForTest();
        await Hold(5);
        sea.Voids = true; // the yard seals her: no mast, and her wheel's below now
        await Hold(5);
        main.BoardVesselForTest();
        await Hold(5);
        Check(main.AboardShip && ship.Closed && !ship.Masted && !p.Figure.Visible, $"sealed, she's driven from her bridge: no mast, and nobody seen out on her (mast {ship.Masted}, figure {p.Figure.Visible})");
        main.TryAscendForTest();
        await Hold(20);
        Check(main.InVoid && main.AboardShip, $"out into the dark ({main.IndoorsNode?.Kind})");
        if (!main.InVoid) return;
        ship = main.VesselNode!;
        main.TendVoidForTest();
        await Hold(20);
        Check(main.FightersForTest == 2 && main.ReavingForTest.Docked == 2 && main.FighterAtForTest(0) is { } bay && bay.DistanceTo(ship.GlobalPosition) < 8,
            $"a pinnace has two fighters slung at her sides ({main.FightersForTest}, {main.FighterAtForTest(0)?.DistanceTo(ship.GlobalPosition):0.0} m from her)");
        main.LeaveWheelForTest();
        await Hold(20);
        var inside = main.ShipInsideNode;
        Check(main.InVoid && !main.AboardShip && p.Seat is null && inside is not null && inside.Holds(p.GlobalPosition) && !ship.OnDeck(p.GlobalPosition),
            $"the wheel let go out there: the hero's on their feet on her bridge, below decks ({p.GlobalPosition - ship.GlobalPosition})");
        Check(main.ShipInsideActionForTest(p.GlobalPosition)?.Verb == "take the wheel" && main.VesselVerbForTest is null, $"E by the wheel takes it again ({main.ShipInsideActionForTest(p.GlobalPosition)?.Verb})");
        if (inside is not null)
        {
            p.GlobalPosition = inside.FootOfLadder;
            await Hold(20);
            Check(inside.Holds(p.GlobalPosition) && Mathf.Abs(p.GlobalPosition.Y - inside.FootOfLadder.Y) < 0.7f, "walked down her hall to the ladder: solid under them");
        }
        p.GlobalPosition = ship.GlobalPosition + new Vector3(30, 2, 0);
        await Hold(20);
        Check(inside is not null && inside.Holds(p.GlobalPosition), $"nobody goes out into the dark: they're back on her bridge (aboard {ship.Aboard}, valid {GodotObject.IsInstanceValid(ship)}, same {main.VesselNode == ship})");
        main.BoardVesselForTest();
        await Hold(20);
        Check(main.AboardShip && main.InVoid, "and the wheel again");
        sea.Size = ShipSize.Large;
        await Hold(20);
        Check(main.FightersForTest == 4 && main.ReavingForTest.Docked == 4, $"a galleon has four ({main.FightersForTest})");
        sea.Size = ShipSize.Small;
        await Hold(20);
        main.LeaveWheelForTest();
        await Hold(20);
        Check(main.FightersForTest == 0 && !main.AboardShip && main.BelowDecks, $"a sloop has none (she's her own fighter), and a bridge below like any other ({main.FightersForTest})");
        main.BoardVesselForTest();
        await Hold(10);
        sea.Size = ShipSize.Medium;
        await Hold(20);

        // ---- a reavers' hulk: hers to close with, or leave alone ----
        Off(3000);
        Check(main.VoidHulksForTest.Contains(hulk.Id) && main.VoidNearForTest != hulk.Id, $"{hulk.Name} hangs in sight of home, a long way off ({string.Join(", ", main.VoidHulksForTest)})");
        Off(300);
        Check(main.VoidNearForTest == hulk.Id && main.VoidHelmActionForTest()?.Verb == $"close with {hulk.Name} and fight her reavers" && hud.HellsLineShowing?.Contains("They stay in her unless you do") == true,
            $"close by her, the wheel offers a fight ({main.VoidHelmActionForTest()?.Verb})");
        await Hold(90);
        Input.ActionPress("descend");
        await Hold(6);
        Input.ActionRelease("descend");
        await Hold(10);
        Check(!main.ReavingForTest.On && main.InVoid, "and nothing comes out of her for hanging about, or for C: only for asking");
        Off(300);

        // ---- shot up: they limp home, and she breaks off with nothing lost ----
        var crowns = p.Crowns;
        main.VoidHelmActionForTest()?.Act();
        var r = main.ReavingForTest;
        Check(r is { On: true, Over: false, Away: 2 } && r.Flying == hulk.Reavers && hud.BannerShowing == "REAVERS" && main.InReaveFight,
            $"E: {hulk.Reavers} reavers out of her, and the pinnace's two cast off to meet them ({r})");
        await Hold(30);
        Check(main.FighterAtForTest(0) is { } gone && gone.DistanceTo(ship.GlobalPosition) > 8, $"they're off her sides and flying ({main.FighterAtForTest(0)?.DistanceTo(ship.GlobalPosition):0} m)");
        Check(main.VoidHelmActionForTest()?.Verb == "break off from the fight" && hud.HellsLineShowing?.Contains("still flying") == true, $"the wheel offers to break off ({main.VoidHelmActionForTest()?.Verb})");
        main.LeaveWheelForTest();
        await Hold(20);
        Check(!main.AboardShip && main.BelowDecks && main.ShipInsideNode is { ScreensLive: true } && main.ReavingForTest.On, "the hero can leave the wheel and watch on her bridge's screen: the fighters do her fighting");
        main.BoardVesselForTest();
        var hulls = main.ReaverHullsForTest;
        Step(12);
        Check(main.ReaverHullsForTest < hulls || main.ReavingForTest.Flying < hulk.Reavers, $"her fighters are hitting them ({hulls:0} to {main.ReaverHullsForTest:0}, {main.ReavingForTest.Flying} flying)");
        if (main.ReavingForTest is { On: true, Over: false })
        {
            main.SpendFightersForTest();
            Step(20);
        }
        r = main.ReavingForTest;
        Check((r.Over || !r.On) && (r.Won || p.Crowns == crowns), $"with both fighters shot through she breaks off, and there's no prize for it ({r})");
        Step(30);
        Check(!main.ReavingForTest.On && main.ReavingForTest.Docked == 2 && main.ReavingForTest.Spent == 0 && sea.Hull >= Reaving.HullFloor,
            $"they come home to their bays and are mended, and she's whole enough ({main.ReavingForTest}, hull {sea.Hull:0})");

        // ---- beaten: the prize, and the hulk dark for some days ----
        book.Reaved.Clear();
        sea.Hull = 100;
        Off(300);
        (crowns, var metal) = (p.Crowns, p.Pack.Count("star_metal"));
        main.VoidHelmActionForTest()?.Act();
        Check(main.ReavingForTest is { On: true, Away: 2 }, "at her again");
        Step(8);
        main.WeakenReaversForTest();
        for (var i = 0; i < 60 && !main.ReavingForTest.Over; i++) Step(2);
        r = main.ReavingForTest;
        var prize = Reaving.Prize(hulk, city.Day);
        Check((r.Won || !r.On) && p.Crowns == crowns + prize.Crowns && p.Pack.Count("star_metal") > metal && book.Reaved.ContainsKey(hulk.Id) && hud.BannerShowing == "THE HULK IS YOURS",
            $"the last reaver down: her hold is the hero's ({p.Crowns - crowns:N0} crowns of {prize.Crowns:N0}, {p.Pack.Count("star_metal") - metal} star-metal; {hud.BannerShowing})");
        Step(30);
        main.TendVoidForTest();
        main.TendVoidForTest();
        Check(!main.ReavingForTest.On && main.ReavingForTest.Docked == 2 && main.VoidNearForTest != hulk.Id && main.VoidHelmActionForTest() is null && main.VoidWheelForTest() is null,
            $"the fighters dock, and the hulk's stripped and dark: nothing to close with, and E at the wheel just lets go of it ({main.ReavingForTest}; {main.VoidHelmActionForTest()?.Verb})");
        city.Day += Reaving.Back;
        main.TendVoidForTest();
        main.TendVoidForTest();
        Check(main.VoidNearForTest == hulk.Id, $"{Reaving.Back} days on another crew has found her");
        city.Day = wasDay;

        // ---- a sloop is her own fighter ----
        book.Reaved.Clear();
        sea.Size = ShipSize.Small;
        await Hold(20);
        Off(300);
        main.VoidHelmActionForTest()?.Act();
        r = main.ReavingForTest;
        Check(r is { On: true, Away: 0 } && r.Flying == hulk.Reavers && main.FightersForTest == 0, $"a sloop closes with her alone ({r})");
        Step(25);
        Check(sea.Hull < 100 && sea.Hull >= Reaving.HullFloor, $"with nothing between them and her, the reavers shoot at her hull ({sea.Hull:0}%)");
        sea.Hull = 100;
        var downed = 0;
        for (var i = 0; i < 3000 && !main.ReavingForTest.Over; i++)
        {
            // Bring her bow onto the nearest of them, and fire.
            var marks = Enumerable.Range(0, hulk.Reavers).Select(n => main.ReaverFromShipForTest(n)).OfType<Vector3>().ToList();
            if (marks.Count == 0) break;
            var mark = marks.MinBy(m => m.Length());
            ship.Rotation = new Vector3(0, Mathf.Atan2(-mark.X, -mark.Z), 0);
            var before = main.ReavingForTest.Flying;
            main.FireChasersForTest();
            downed += before - main.ReavingForTest.Flying;
            sea.Hull = 100;
            main.ReaveStepForTest(0.05);
        }
        r = main.ReavingForTest;
        Check(downed == hulk.Reavers && book.Reaved.ContainsKey(hulk.Id) && !main.InReaveFight && hud.BannerShowing == "THE HULK IS YOURS",
            $"her bow chasers, laid on them one after another, bring them all down, and the hulk's hers ({downed} to her guns; {r})");
        Step(2);
        Check(!main.ReavingForTest.On, "and it's over");

        // ---- never shot below what a yard can mend ----
        book.Reaved.Clear();
        Off(300);
        main.VoidHelmActionForTest()?.Act();
        sea.Hull = 27;
        for (var i = 0; i < 200 && main.ReavingForTest is { On: true, Over: false }; i++) Step(1);
        Check(!main.InReaveFight && !book.Reaved.ContainsKey(hulk.Id) && sea.Hull >= Reaving.HullFloor && sea.Hull <= 27,
            $"shot up badly, she runs and they let her go: the ship's never lost ({sea.Hull:0}%)");
        Step(2);

        // ---- space pirates: a raider comes up on her well clear of home, and never near it ----
        book.Reaved.Clear();
        sea.Hull = 100;
        (book.X, book.Y, book.Z) = (0, TheVoid.HomeRadius + 600, 0);
        main.TendVoidForTest();
        main.VoidPiratesForTest();
        Check(!main.ReavingForTest.On, "near home no pirate comes up on her");
        (book.X, book.Y, book.Z) = (9000, 300, -500);
        main.TendVoidForTest();
        main.TendVoidForTest();
        main.VoidPiratesForTest();
        r = main.ReavingForTest;
        var raiderId = main.ReavingWithForTest ?? "";
        Check(r is { On: true, Over: false } && r.Flying >= 3 && r.Away == main.FightersForTest && raiderId.StartsWith(VoidPirates.Prefix) && hud.BannerShowing == "PIRATES" && main.VoidHulksForTest.Contains(raiderId),
            $"well clear of home a pirate raider comes up on her and puts her fighters out ({r}, {raiderId})");
        crowns = p.Crowns;
        // She's a sloop by now: her own bow chasers, laid on them one after another, as with the hulk.
        void ShootThemDown()
        {
            main.WeakenReaversForTest();
            for (var i = 0; i < 3000 && main.ReavingForTest is { On: true, Over: false }; i++)
            {
                var marks = Enumerable.Range(0, 8).Select(n => main.ReaverFromShipForTest(n)).OfType<Vector3>().ToList();
                if (marks.Count == 0) break;
                var mark = marks.MinBy(m => m.Length());
                ship.Rotation = new Vector3(0, Mathf.Atan2(-mark.X, -mark.Z), 0);
                main.FireChasersForTest();
                sea.Hull = 100;
                main.ReaveStepForTest(0.05);
            }
        }
        ShootThemDown();
        Check(p.Crowns > crowns && book.Reaved.ContainsKey(raiderId) && hud.BannerShowing == "THE RAIDER IS YOURS", $"beaten, what she'd taken is the hero's (+{p.Crowns - crowns} crowns)");
        for (var i = 0; i < 30 && main.ReavingForTest.On; i++) Step(1);
        main.VoidPiratesForTest();
        var again = main.ReavingWithForTest;
        Check(again is null || again != raiderId, $"and that raider doesn't come again for some days ({again ?? "nobody"})");
        if (main.InReaveFight) ShootThemDown();
        for (var i = 0; i < 30 && main.ReavingForTest.On; i++) Step(1);
        for (var i = 0; i < VoidPirates.Names.Count; i++) book.Reaved[VoidPirates.Prefix + i] = city.Day;
        main.VoidPiratesForTest();
        Check(!main.ReavingForTest.On, "with every raider beaten, the dark's quiet for a while");
        book.Reaved.Clear();

        // ---- leaving the dark ends it ----
        sea.Hull = 100;
        Off(300);
        main.VoidHelmActionForTest()?.Act();
        Check(main.InReaveFight, "one more");
        (book.X, book.Y, book.Z) = (0, TheVoid.HomeRadius + 100, 0);
        main.TendVoidForTest();
        Check(main.VoidNearForTest == "home", "over home");
        Input.ActionPress("descend");
        await Hold(6);
        Input.ActionRelease("descend");
        await Hold(30);
        ship = main.VesselNode;
        Check(main.IndoorsNode is null && !main.ReavingForTest.On && main.FightersForTest == 0 && main.AboardShip, "home out of the dark: nothing of it comes down with her");

        // ---- as it was ----
        if (ship is not null) ship.GlobalPosition = ship.GlobalPosition with { Y = OwnVessel.Floor(ship.GlobalPosition) };
        await Frames(5);
        main.LeaveWheelForTest(); // below, on her bridge
        await Frames(5);
        main.UpTheHatchForTest(); // and up onto her deck
        await Frames(5);
        (sea.OwnShip, sea.ShipName, sea.Size, sea.Hull, sea.Voyage, sea.Steam, sea.Flies, sea.Voids, sea.Fuel, sea.ShipX, sea.ShipZ) = wasSea;
        (p.Crowns, city.Day, Main.HelmEyes, city.VoidDay, city.VoidBy, book.Flights) = (wasCrowns, wasDay, wasEyes, wasVoidDay, wasVoidBy, wasFlights);
        book.Reaved.Clear();
        foreach (var (k, v) in wasReaved) book.Reaved[k] = v;
        foreach (var (id, was) in new[] { ("star_metal", wasMetal), ("void_relic", wasRelics) })
            if (p.Pack.Count(id) > was) p.Pack.Take(id, p.Pack.Count(id) - was);
        await Teleport(new Vector3(0, 0, 0));
        await Frames(10);
    }
}
