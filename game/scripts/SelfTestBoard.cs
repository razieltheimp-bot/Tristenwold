using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// The job board (--jobs-only): the town's trades have notices up; one's taken at the board and handed in at it for
    /// its pay; a caught young beast goes to whoever asked for one; a hero's own notice costs its pay up front and what's
    /// handed in for it is collected at the board; and a notice in the hero's own words is paid when they say it's done.
    /// </summary>
    async Task JobBoardTest()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        main.BoardKeptForTest(true);
        await Teleport(Main.JobBoardAt + new Vector3(1.6f, 0, 1.6f));
        await Frames(5);
        Check(main.JobBoardVerbForTest == "read the job board", $"the Exchange's board is a job board to read ({main.JobBoardVerbForTest})");
        Check(city.Jobs.Count(j => j.Npc) >= 4 && city.Jobs.Any(j => j is { Npc: true, Kind: BoardKind.Make }) && city.Jobs.Any(j => j is { Npc: true, Kind: BoardKind.Grown }) && city.Jobs.Any(j => j is { Npc: true, Kind: BoardKind.Young }),
            $"the town's trades have notices up: things made, beasts grown, beasts caught ({string.Join("; ", city.Jobs.Select(j => $"{j.Owner}: {JobBoard.Describe(j)}"))})");

        // A made thing: taken at the board, and handed in at it.
        var make = city.Jobs.First(j => j is { Npc: true, Kind: BoardKind.Make });
        main.ShowJobBoard();
        Check(hud.Options.Any(o => o.StartsWith($"{make.Owner}: {JobBoard.Describe(make)}")) && hud.Options.Any(o => o.StartsWith("Pin up a notice")), $"it's listed, and there's room for the hero's own ({string.Join(" / ", hud.Options)})");
        hud.Choose($"{make.Owner}: {JobBoard.Describe(make)}");
        hud.Choose("Take it");
        Check(make.TakenBy == p.Company && main.JobLinesForTest.Any(l => l.Contains(make.Owner)), $"taken, it's the hero's to do, and on their tracker ({string.Join("; ", main.JobLinesForTest)})");
        var (had, crowns) = (p.Pack.Count(make.Want), p.Crowns);
        main.HandInForTest(make);
        Check(p.Crowns == crowns && make.TakenBy == p.Company && !make.Done, "it can't be handed in without the goods");
        p.Pack.Add(make.Want, make.N);
        main.HandInForTest(make);
        Check(p.Crowns == crowns + make.Pay && p.Pack.Count(make.Want) == had && city.JobOf(make.Id) is null, $"handed in with the goods, it pays ({make.Pay} crowns) and the goods are gone");

        // A young beast, caught alive: one of the hero's own company goes to whoever asked.
        city.Apply(CityAction.JobBeast("Mira", BoardKind.Young, "wolf", 180));
        var young = city.Jobs.Last();
        var pup = new Bond { Name = "Pup", KindId = "wolf", Role = BondRole.Pet, Level = 2 };
        main.JoinForTest(pup);
        await Frames(3);
        crowns = p.Crowns;
        main.HandInForTest(young);
        Check(young is { Done: true, Beast: "wolf", Level: 2, BeastName: "Pup" } && young.TakenBy == p.Company && !main.Bonds.Contains(pup) && p.Crowns == crowns + 180,
            $"a young wolf handed over: it's gone from the company, it waits at the board for Mira, and it pays (done: {young.Done}, beast: {young.Beast} {young.BeastName})");
        var old = new Bond { Name = "Old Grey", KindId = "wolf", Role = BondRole.Pet, Level = 8 };
        city.Apply(CityAction.JobBeast("Mira", BoardKind.Young, "wolf", 180));
        var second = city.Jobs.Last();
        main.JoinForTest(old);
        await Frames(3);
        main.HandInForTest(second);
        Check(!second.Done && main.Bonds.Contains(old), "a grown one doesn't answer a notice for a young one");
        city.Apply(CityAction.JobBeast("Mira", BoardKind.Grown, "wolf", 400));
        var grown = city.Jobs.Last();
        main.HandInForTest(grown);
        Check(grown.Done && !main.Bonds.Contains(old), "but it answers one for a full-grown beast, raised by hand");

        // The hero's own notice: the pay's left with it, and what's handed in is collected at the board.
        crowns = p.Crowns = Math.Max(p.Crowns, 2000);
        main.PinUpForTest(300, CityAction.JobBeast(p.Company, BoardKind.Grown, "bear", 300));
        var mine = city.Jobs.Last();
        Check(mine.Owner == p.Company && mine is { Kind: BoardKind.Grown, Want: "bear", Pay: 300 } && p.Crowns == crowns - 300, $"the hero's own notice goes up, its pay left with it ({JobBoard.Describe(mine)}, {crowns - p.Crowns} crowns)");
        Check(!city.Apply(CityAction.JobTake(mine.Id, p.Company)), "nobody takes their own notice");
        city.Apply(CityAction.JobTake(mine.Id, "Mira"));
        city.Apply(CityAction.JobBeastDone(mine.Id, "Mira", "bear", 7, "Bruno"));
        main.ShowJobBoard();
        Check(hud.Options.Any(o => o.StartsWith("Collect what Mira handed in")), $"handed in by another hero, it's there to collect ({string.Join(" / ", hud.Options)})");
        hud.Choose("Collect what Mira handed in");
        await Frames(3);
        Check(main.Bonds.FirstOrDefault(b => b.Name == "Bruno") is { KindId: "bear", Level: 7 } && city.JobOf(mine.Id) is null, "collected, the beast's the hero's, name and all, and the notice is down");

        // A made thing asked for by the hero, and one taken down unanswered.
        main.PinUpForTest(50, CityAction.JobMake(p.Company, make.Want, 2, 50));
        var asked = city.Jobs.Last();
        crowns = p.Crowns;
        main.ShowJobBoard();
        hud.Choose("Take down my notice");
        Check(city.JobOf(asked.Id) is null && p.Crowns == crowns + 50, "a notice nobody's answered comes down, and its pay comes back");

        // In the hero's own words: done when the asker says so.
        main.PinUpForTest(100, CityAction.JobAsk(p.Company, "Find the cat that got out of my house", 100));
        var words = city.Jobs.Last();
        Check(words is { Kind: BoardKind.Request, Text: "Find the cat that got out of my house" }, $"a notice in the hero's own words goes up as written ({words.Text})");
        city.Apply(CityAction.JobTake(words.Id, "Mira"));
        city.Apply(CityAction.JobDone(words.Id, "Mira"));
        main.ShowJobBoard();
        Check(hud.Options.Any(o => o.StartsWith("Mira says it's done")) && hud.Options.Any(o => o.StartsWith("It isn't done")), $"whoever took it says it's done, and the asker's asked ({string.Join(" / ", hud.Options)})");
        hud.Choose("Mira says it's done");
        Check(words.Settled, "agreed, the pay's waiting for them at the board");
        // And the other way about: someone else's request, done by the hero, paid once they agree.
        city.Apply(CityAction.JobAsk("Mira", "Bring word from the lighthouse", 250));
        var theirs = city.Jobs.Last();
        main.ShowJobBoard();
        hud.Choose($"Mira: {JobBoard.Describe(theirs)}");
        hud.Choose("Take it");
        crowns = p.Crowns;
        main.HandInForTest(theirs);
        Check(theirs is { Done: true, Settled: false } && p.Crowns == crowns, "the hero says it's done, and isn't paid yet");
        city.Apply(CityAction.JobSettle(theirs.Id));
        main.ShowJobBoard();
        hud.Choose("Take your pay from Mira");
        Check(p.Crowns == crowns + 250 && city.JobOf(theirs.Id) is null, "once Mira agrees, the pay's the hero's at the board");

        // Against an older server the board's left alone.
        main.BoardKeptForTest(false);
        main.ShowJobBoard();
        Check(hud.TalkText.Contains("older one") && !hud.Options.Any(o => o.StartsWith("Pin up")), "a server that doesn't keep the board yet: nothing's pinned up to be lost");
        main.BoardKeptForTest(null);
        hud.EndTalk();
    }

    /// <summary>
    /// Apprentices left aboard (--guards-only): one guards the skyboat and no more, every game's told of them, and they're
    /// seen standing by her; killed for her, they're dead in their owner's game, she's a beacon on the owner's map wherever
    /// she's taken, and getting her back is on their tracker. Another hero's guarded skyboat can't be taken till her guard's
    /// down, and taking her then puts a price on this hero's head.
    /// </summary>
    async Task VesselGuardsTest()
    {
        var (p, sea, hud) = (main.PlayerNode, main.Sea, main.HudNode);
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        if (!sea.Skyboat) main.FittedForTest(Engines.Skyboat, 10);
        (sea.SkyFuel, sea.SkyHull) = (600, 100);
        try
        {
            await Teleport(new Vector3((float)sea.SkyX + 3, 0, (float)sea.SkyZ + 40));
            (sea.SkyX, sea.SkyZ) = (p.GlobalPosition.X + 3, p.GlobalPosition.Z); // lying out of her berth, where she can be made off with
            await Frames(10);
            main.ServerVesselsForTest = true;
            main.HandleForTest(new Vessels([]));
            main.TendSkyboatForTest();
            await Frames(5);
            var nell = new Bond { Name = "Nell", KindId = "squire", Role = BondRole.Squire, Trains = "Paladin", Level = 6 };
            var tom = new Bond { Name = "Tom", KindId = "squire", Role = BondRole.Squire, Trains = "Paladin", Level = 4 };
            main.JoinForTest(nell);
            main.JoinForTest(tom);
            await Frames(3);
            Check(main.GuardOptionsForTest(nell).Any(o => o.Says == "Leave Nell to guard your skyboat"), $"an apprentice can be left to guard the skyboat ({string.Join(" / ", main.GuardOptionsForTest(nell).Select(o => o.Says))})");
            Check(main.PostAboard(nell, "skyboat") && nell.Posted == VesselGuards.Place("skyboat") && !nell.Following, "left aboard, they're off the road");
            Check(!main.PostAboard(tom, "skyboat") && tom.Posted is null, "the skyboat's a lifeboat: one guard, and no more");
            main.TendVesselsForTest();
            await Frames(3);
            VesselAt? Told() => link.Sent.OfType<VesselAt>().LastOrDefault();
            Check(Told() is { Vessel: { Kind: "skyboat", Guards: "Nell|6" } } && main.SkyboatNode is { } own0 && Main.GuardFiguresForTest(own0) == 1,
                $"every game's told who guards her, and she's seen standing by her ({Told()?.Vessel.Guards})");
            Check(main.GuardOptionsForTest(nell) is [{ Says: "Bring Nell off your skyboat" }], "and she can be brought off again");

            // Killed for her.
            var mine = Told()!.Vessel with { Owner = p.Company };
            main.HandleForTest(new Vessels([mine with { Holder = "Mira", Rev = 1, Guards = null, Slain = "Nell|Mira" }]));
            await Frames(3);
            Check(!main.Bonds.Contains(nell) && link.Sent.OfType<VesselSeen>().Any(s => s.Kind == "skyboat") && main.OwnHidden("skyboat") && hud.Heard("was killed by Mira"),
                "killed for her by another hero, the guard's dead here too, and the server's told it's been heard");
            Check(main.BelongingsForTest.FirstOrDefault(b => b.Kind == "stolen") is { Name: "Your skyboat (stolen)" } beacon && Math.Abs(beacon.X - mine.X) < 0.5 && main.StolenLinesForTest.Any(l => l.Contains("Mira has")),
                $"she's a beacon on the hero's map, and getting her back is on their tracker ({string.Join("; ", main.StolenLinesForTest)})");
            main.HandleForTest(new Vessels([mine with { Holder = "Mira", Rev = 1, X = mine.X + 300 }]));
            Check(main.BelongingsForTest.FirstOrDefault(b => b.Kind == "stolen") is var moved && Math.Abs(moved.X - (mine.X + 300)) < 0.5, "wherever she's taken, the beacon goes with her");
            main.HandleForTest(new Vessels([mine with { X = mine.X + 30, Z = mine.Z + 10, Rev = 2 }]));
            main.TendSkyboatForTest();
            await Frames(3);
            Check(!main.OwnHidden("skyboat") && main.StolenLinesForTest.Any(l => l.Contains("lies where Mira left her")), $"left lying, she's the hero's to go and get ({string.Join("; ", main.StolenLinesForTest)})");
            await Teleport(new Vector3((float)sea.SkyX + 2, 0, (float)sea.SkyZ));
            main.TendSkyboatForTest();
            await Frames(3);
            main.BoardSkyboatForTest();
            main.TendVesselGuardsForTest();
            Check(main.StolenLinesForTest.Count == 0, $"aboard her again, that's done ({string.Join("; ", main.StolenLinesForTest)})");
            main.LeaveSkyboatForTest();
            main.TendSkyboatForTest();
            await Frames(3);

            // Another hero's, guarded: not taken while her guard stands.
            var own = Told()!.Vessel with { Owner = p.Company, Rev = 2 };
            var theirs = new Vessel("Mira", "skyboat", "", "skyboat", p.GlobalPosition.X + 3, p.GlobalPosition.Z + 3, 0, 118, -30, 90, 77, Guards: "Bram|4");
            main.HandleForTest(new Vessels([own, theirs]));
            await Frames(3);
            main.TendVesselsForTest();
            await Frames(3);
            Check(main.LyingForTest == 1 && main.LyingNodeForTest("Mira", "skyboat") is { } lying && Main.GuardFiguresForTest(lying) == 1, "another hero's guard is seen standing by their skyboat");
            main.LookOverForTest();
            Check(hud.TalkText.Contains("Bram") && hud.Options.Any(o => o.StartsWith("Go at her guard")) && !hud.Options.Any(o => o.StartsWith("Make off")),
                $"she can't simply be made off with: her guard's in the way ({string.Join(" / ", hud.Options)})");
            hud.Choose("Go at her guard");
            await Frames(5);
            var guards = main.GuardBodiesForTest;
            Check(guards.Count == 1 && guards[0].Stats.Name.StartsWith("Bram, on guard for Mira") && link.Sent.OfType<TakeVessel>().Count() == 0, $"the guard comes at the hero ({string.Join(", ", guards.Select(g => g.Stats.Name))})");
            foreach (var g in guards) g.TakeHit(1e7, DamageKind.Physical, AttackKind.Weapon, false, p);
            await Frames(5);
            main.TendVesselGuardsForTest();
            Check(main.LyingVerbForTest == "make off with Mira's skyboat", $"with the guard down, she's there for the taking ({main.LyingVerbForTest})");
            main.LookOverForTest();
            hud.Choose("Make off with her");
            Check(link.Sent.OfType<TakeVessel>().LastOrDefault() is { Owner: "Mira", Kind: "skyboat", Killed: "Bram" }, "and the server's told who was killed for her");
            var bounty = main.Standing.Bounty;
            main.HandleForTest(new Vessels([own, theirs with { Holder = p.Company, Rev = 1, Guards = null, Slain = $"Bram|{p.Company}" }]));
            await Frames(3);
            Check(main.BorrowedForTest is { Owner: "Mira" } && main.Standing.Bounty == bounty + VesselGuards.Bounty, $"taken over her guard's body, there's a large price on the hero's head ({main.Standing.Bounty - bounty} crowns)");
            main.LeaveSkyboatForTest();
            main.TendSkyboatForTest();
            await Frames(3);
        }
        finally
        {
            main.ServerVesselsForTest = false;
            main.UseLinkForTest(null);
        }
    }

    /// <summary>
    /// Shrines (--shrines-only): any hero raises one on open land and names its faith; it stands there for everyone,
    /// with its keeper and the people who've come to it; another hero's shrine can be joined and prayed at once a day;
    /// offerings left are the founder's; and with its last shrine down, the faith's gone.
    /// </summary>
    async Task ShrineTest()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        main.BoardKeptForTest(true);
        Check(main.NoRoomForShrineForTest(new Vector3(0, 0, 10)) is { } town && town.Contains("town"), "no shrine in a town");
        // Open land somewhere out past the walls: the first spot of a few that nothing stands on.
        var spots = new[] { 260f, 420, 640, 900 }.SelectMany(r => new[] { 0.1f, 1.7f, 3.3f, 4.9f }.Select(a => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (City.OuterRadius + r))).ToList();
        var open = spots.FirstOrDefault(s => main.NoRoomForShrineForTest(s) is null);
        Check(open != default, $"there's open land for one out past the walls ({main.NoRoomForShrineForTest(spots[0])})");
        await Teleport(open);
        await Frames(10);
        p.Crowns = 5000;
        Check(main.ShrinePackForTest is [var line] && line.StartsWith("Raise a shrine here"), $"out on open land, the pack offers one ({string.Join(" / ", main.ShrinePackForTest)})");
        var at = p.GlobalPosition;
        var why = $"{main.NoRoomForShrineForTest(at)} / {city.WhyNoShrine(p.Company, "the Ashen Road", at.X, at.Z)}";
        var built = main.BuildShrine("the Ashen Road", "the Drowned King", cult: false);
        Check(built && city.Shrines is [{ Faith: "the Ashen Road", To: "the Drowned King", Cult: false } s] && s.Owner == p.Company && p.Crowns == 5000 - Faiths.Cost,
            $"a shrine goes up where the hero stands, to the faith they named, and it's paid for (built: {built}, why not: {why}, shrines: {city.Shrines.Count}, crowns: {p.Crowns}, at {at})");
        var shrine = city.Shrines[0];
        Check(city.Follows(p.Company, shrine) && main.ShownShrinesForTest == 1 && main.BelongingsForTest.Any(b => b.Kind == "shrine"), "its founder follows it, it's drawn, and it's on their map");
        await Teleport(at + new Vector3(0, 0, 4));
        await Frames(5);
        Check(main.ShrineVerbForTest == "the shrine of the Ashen Road", $"at its altar ({main.ShrineVerbForTest})");
        main.ShrineTalkForTest();
        Check(hud.TalkText.Contains("founded by") && hud.Options.Any(o => o == "Pray for its blessing") && hud.Options.Any(o => o.StartsWith("Pull this shrine down")), $"its founder can pray there, and pull it down ({string.Join(" / ", hud.Options)})");
        hud.Choose("Pray for its blessing");
        Check(shrine.Blessed.GetValueOrDefault(p.Company, -1) == city.Day, "the blessing's given, once a day");
        main.ShrineTalkForTest();
        Check(!hud.Options.Any(o => o == "Pray for its blessing"), "and not twice");
        // The country people come to it, and leave what they can.
        var flock = shrine.Flock;
        for (var i = 0; i < 12; i++) city.Apply(CityAction.FaithOffer(shrine.Id, "Mira", 100));
        city.Apply(CityAction.FaithJoin(shrine.Id, "Mira"));
        Check(shrine.Flock >= flock + 12 && shrine.Offerings == 1200 && city.FollowersOf(shrine).Contains("Mira"), $"gold on the altar brings people, and another hero can join ({shrine.Flock} of the country people)");
        main.ShrineTalkForTest();
        var crowns = p.Crowns;
        hud.Choose("Take what's been left on the altar");
        Check(p.Crowns == crowns + 1200 && shrine.Offerings == 0, "what's left on the altar is its founder's");
        hud.EndTalk();
        Check(city.WhyNoShrine(p.Company, "Something Else", at.X + 200, at.Z) is { } other && other.Contains("the Ashen Road"), "a founder's next shrine is to the same faith");
        Check(city.WhyNoShrine("Mira", "the Ashen Road", at.X + 200, at.Z) is not null, "and nobody else founds a faith of that name");

        // Another hero's cult: joined, prayed at, left.
        city.Apply(CityAction.FaithFound("Dax", "Dax", "the Ninth Bell", "", true, at.X + 120, at.Z));
        var cult = city.Shrines.Last();
        Check(cult is { Cult: true, Faith: "the Ninth Bell" } && !city.News.Any(n => n.Contains("Ninth Bell")), "a cult's kept quiet: it isn't in the news");
        await Teleport(new Vector3((float)cult.X, 0, (float)cult.Z + 4));
        await Frames(5);
        main.ShrineTalkForTest();
        Check(hud.TalkText.Contains("cult") && !hud.Options.Any(o => o.StartsWith("Join")), $"a founder keeps to their own faith ({string.Join(" / ", hud.Options)})");
        hud.EndTalk();

        // Pulled down: the faith goes with its last shrine.
        await Teleport(at + new Vector3(0, 0, 4));
        await Frames(5);
        main.ShrineTalkForTest();
        hud.Choose("Pull this shrine down");
        hud.Choose("Pull it down");
        await Frames(3);
        Check(city.Shrines.All(o => o.Owner != p.Company) && !city.Faithful.ContainsKey(p.Company) && !city.Faithful.ContainsKey("Mira") && main.ShownShrinesForTest <= 1, "pulled down, it's gone, and so is the faith");
        // Now the hero's free to join another's.
        await Teleport(new Vector3((float)cult.X, 0, (float)cult.Z + 4));
        await Frames(5);
        main.ShrineTalkForTest();
        Check(hud.Options.Any(o => o == "Join the Ninth Bell"), $"with no faith of their own, a hero can join another's ({string.Join(" / ", hud.Options)})");
        while (p.Hero.Level < Faiths.JoinLevel) main.GainXp(Hero.XpToNext(p.Hero.Level)); // a faith takes in nobody who hasn't made a name
        hud.Choose("Join the Ninth Bell");
        Check(city.Follows(p.Company, cult), "and is one of its faithful");
        hud.Choose("Pray for its blessing");
        Check(cult.Blessed.ContainsKey(p.Company), "blessed at its altar like any of them");
        city.Apply(CityAction.FaithDown(cult.Id));
        main.BoardKeptForTest(null);
        hud.EndTalk();
    }
}
