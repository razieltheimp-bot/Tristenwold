using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The Nine Hells (--hells-only). The Rift in the Dark Depths is shut until two Sins are out; then it lets you
/// through, onto the gate with its demon colonies crowded round the way in. Nobody there likes you (-5), and nobody
/// goes for you: no posters, the wardens let you walk up to them. The muster-captain takes you into the legions; a
/// muster against the Unbowed, beside the legion's own, pays and raises you with them; a colony's fire takes tribute;
/// Skrell sells Demi-crowns; a bare rise becomes a hold of your own with a strongbox. Then blood: an imp down puts a
/// price on you, the legion strikes you off, the posters go up, the wardens come on sight and hunters with them, a
/// cleared colony's coffers are yours once, your purse pays toward the price when you're brought down, and Skrell
/// makes the rest go away. The pools burn; the stairs go down a level at a time and run on to every level you've been
/// to; the ninth is the Regent's, and when he falls his throne stands empty.
/// </summary>
public partial class SelfTest
{
    async Task HellsTest()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        await Frames(10);
        var book = main.HellsBookForTest;
        var (wasSins, wasDemi, wasDeepest) = (city.SinsReleased, book.Demi, book.Deepest);
        var (wasRegard, wasWanted, wasRank, wasMusters, wasDismissals, wasMuster, wasHolds, wasTribute, wasCrowns) =
            (book.Regard, book.Wanted, book.Rank, book.Musters, book.Dismissals, book.Muster, book.Holds.ToList(), book.Tribute.ToDictionary(), p.Crowns);
        (book.Demi, book.Deepest, book.Kills, book.WardensKilled, book.RegentFallen, book.RegentBack) = (0, 0, 0, 0, 0, 0);
        (book.Regard, book.Wanted, book.Rank, book.Musters, book.Muster, book.Met) = (Hells.StrangerRegard, 0, LegionRank.None, 0, null, false);
        book.Sacked.Clear();
        book.Holds.Clear();
        book.Tribute.Clear();
        async Task Hold(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                if (!p.Downed) p.Stats.Heal(1e9);
                await Frames(1);
            }
        }
        Enemy Striker() => main.HellFoesForTest.First(e => IsInstanceValid(e) && e.State != EnemyState.Dead);
        void Kill(Enemy e, Enemy by) => e.TakeHitFrom(by, 1e8, false);
        string Line() => hud.HellsLineShowing?.Replace('\n', ' ') ?? "";

        // The Rift, shut.
        city.SinsReleased = 0;
        main.GoDeepForTest("depths", null);
        await Hold(10);
        var rift = Indoors.StageAt + new Vector3(4, 0.6f, -57);
        var shut = main.HellsActionForTest(rift);
        Check(shut?.Verb == "look into the Rift", $"with no Sins out, the Rift's only to look into ({shut?.Verb})");

        // Two Sins out: it opens.
        city.SinsReleased = Hells.SinsToOpen;
        var open = main.HellsActionForTest(rift);
        Check(open?.Verb == "step through the Rift into the Nine Hells", $"with two Sins out, it lets you through ({open?.Verb})");
        open?.Act();
        await Hold(15);
        var room = main.IndoorsNode;
        Check(room?.Kind == Main.HellsKind && main.HellLevelForTest == 1 && book.Deepest == 1 && hud.BannerShowing == "THE NINE HELLS",
            $"through the Rift and onto the gate of the Nine Hells ({room?.Kind}, level {main.HellLevelForTest}; {hud.BannerShowing})");
        Check(book.Met && hud.Heard("nobody's reaching for a blade") && hud.Heard("muster-captain"), "and you're told how they take you: disliked, and left alone");
        var colonies = main.HellColoniesForTest;
        var wayIn = room!.WayIn;
        Check(colonies.Count == 6 && colonies.All(c => c.Coffer.DistanceTo(wayIn) < 140), $"demon colonies crowded right up against the way in ({colonies.Count}: {string.Join(", ", colonies.Select(c => $"{c.Name} {c.Coffer.DistanceTo(wayIn):0} m"))})");
        var wardens = main.HellFoesForTest.Where(e => e.Kind.Id == "hell_warden").ToList();
        Check(wardens.Count == Hells.Level(1).Wardens && wardens.All(w => w.Stats.MaxHealth > 2000), $"wardens on the road, at the stairs and in the colonies, and strong ({wardens.Count}, {wardens.FirstOrDefault()?.Stats.MaxHealth:0} health)");

        // Nobody likes you, and nobody goes for you.
        main.TendHellsForTest();
        Check(book.Regard == -5 && Line().Contains("hated here (-5)") && !Line().Contains("wanted"), $"you arrive hated, and with no price on you ({Line()})");
        Check(main.HellPostersForTest.Count == 5 && main.HellPostersForTest.All(s => !s.Visible), "and there are no posters up");
        var warden = wardens.First();
        await Teleport(warden.GlobalPosition + new Vector3(0, 0, 6));
        for (var i = 0; i < 4; i++) { main.TendHellsForTest(); await Hold(10); }
        var stirred = main.HellFoesForTest.Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting);
        Check(warden.State != EnemyState.Fighting && stirred == 0 && warden.Peaceable, $"stand six metres from a warden and it lets you be; nothing on the level comes for you ({warden.State}; {stirred} fighting)");

        // The muster-captain takes anything that will fight.
        await Teleport(Main.CaptainSiteForTest + new Vector3(0, 0.6f, 2));
        var captain = main.HellsActionForTest(Main.CaptainSiteForTest);
        Check(captain?.Verb == "speak to Muster-Captain Vhorr", $"the muster-captain's by the gate ({captain?.Verb})");
        captain?.Act();
        Check(hud.Choose("Take the brand") && book.Rank == LegionRank.Fodder && hud.BannerShowing == "THE BRAND", $"hated as you are, the legions take you: {Hells.RankTitle(book.Rank)} ({hud.BannerShowing})");

        // A muster: the Unbowed, and the legion's own beside you.
        main.HellsActionForTest(Main.CaptainSiteForTest)?.Act();
        Check(hud.Choose("Send me") && book.Muster is { Level: 1, Done: false }, $"he sends you on a muster at the gate ({string.Join(" | ", hud.Options.Take(2))})");
        await Hold(5);
        var (rebels, squad) = (main.HellRebelsForTest.ToList(), main.HellSquadForTest.ToList());
        Check(rebels.Count == 5 && rebels.All(e => e.Stats.Name.Contains("Unbowed")) && squad.Count == 3 && squad.All(e => e.Kin),
            $"the Unbowed are camped off the road, and three of the legion wait short of them ({rebels.Count} rebels; {squad.Count} legion, kin: {squad.All(e => e.Kin)})");
        await Teleport(Main.RebelSiteForTest + new Vector3(-40, 0.6f, 0));
        main.TendHellStandingForTest();
        Check(squad.All(e => e.Foe == "rebel") && rebels.All(e => e.Foe == "legion"), "come up to the camp and the legion's blades go in");
        await Hold(150);
        var (atIt, met) = (squad.Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting), rebels.Count(e => IsInstanceValid(e) && e.State is EnemyState.Fighting or EnemyState.Dead));
        Check(atIt > 0 && met > 0 && Hells.Bounty(book) == 0, $"and they fight it out, the legion and the Unbowed ({atIt} of the legion at it, {met} of the Unbowed met)");
        Enemy By() => squad.FirstOrDefault(e => IsInstanceValid(e) && e.State != EnemyState.Dead) ?? Striker();
        var demiWas = book.Demi;
        Kill(rebels[0], By());
        main.HellSlainForTest(rebels[0]);
        Check(book.Demi > demiWas && Hells.Bounty(book) == 0, $"one of the Unbowed down pays in Demi-crowns, and puts no price on you ({book.Demi - demiWas}; price {Hells.Bounty(book)})");
        foreach (var e in rebels.Skip(1).Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) Kill(e, By());
        await Hold(3);
        main.TendHellStandingForTest();
        Check(book.Muster is { Done: true } && hud.BannerShowing == "THE UNBOWED ARE BROKEN", $"the camp put down, the muster's done ({hud.BannerShowing})");
        await Teleport(Main.CaptainSiteForTest + new Vector3(0, 0.6f, 2));
        main.HellsActionForTest(Main.CaptainSiteForTest)?.Act();
        demiWas = book.Demi;
        Check(hud.Choose("It's done") && book.Musters == 1 && book.Muster is null && book.Demi == demiWas + Hells.MusterPay(book, 1) && Math.Abs(book.Regard - -4.5) < 1e-6,
            $"reported: {book.Demi - demiWas:N0} Demi-crowns, and they think a little better of you ({Hells.Standing(book)})");

        // Tribute at a colony's fire.
        book.Demi = Math.Max(book.Demi, 5_000);
        demiWas = book.Demi;
        var fire = colonies[1].Coffer + new Vector3(0, 0, 3.5f);
        await Teleport(fire + new Vector3(0, 0.6f, 2));
        var tribute = main.HellsActionForTest(fire + new Vector3(0, 0, 2));
        Check(tribute?.Verb == $"leave tribute at {colonies[1].Name}'s fire", $"a colony's fire takes tribute ({tribute?.Verb})");
        tribute?.Act();
        Check(hud.Choose("Put") && book.Demi == demiWas - Hells.TributeCost && Math.Abs(book.Regard - -4.25) < 1e-6, $"{Hells.TributeCost:N0} Demi-crowns in the fire, and you're {Hells.Standing(book)}");
        main.HellsActionForTest(fire + new Vector3(0, 0, 2))?.Act();
        Check(!hud.Options.Any(o => o.StartsWith("Put")), "and only once a day at each");
        hud.EndTalk();

        // A hold of your own.
        var cost = Hells.HoldCost(1, book.Regard);
        book.Demi = cost + 11;
        await Teleport(Main.HoldSiteForTest + new Vector3(0, 0.6f, 4));
        var rise = main.HellsActionForTest(Main.HoldSiteForTest + new Vector3(0, 0, 4));
        Check(rise?.Verb == "look over the bare rise", $"a bare rise off the road, with nobody's mark on it ({rise?.Verb})");
        rise?.Act();
        Check(hud.Choose("Raise a hold here") && Hells.HoldOn(book, 1) is not null && book.Demi == 11 && hud.BannerShowing == "A HOLD IN THE HELLS",
            $"{cost:N0} Demi-crowns, and it's a hold of your own: {Hells.HoldOn(book, 1)?.Name} ({hud.BannerShowing})");
        await Hold(3);
        if (Hells.HoldOn(book, 1) is { } hold)
        {
            hold.Collected = city.Day - 3;
            var waiting = Hells.HoldTakings(hold, book.Regard, city.Day);
            var mine = main.HellsActionForTest(Main.HoldSiteForTest + new Vector3(0, 0, 4));
            mine?.Act();
            Check(mine?.Verb == $"see to your hold, {hold.Name}" && waiting > 0 && hud.Choose("Empty the strongbox") && book.Demi == 11 + waiting, $"three days on, its strongbox holds {waiting:N0} Demi-crowns for you ({mine?.Verb})");
        }

        // Skrell sells Demi-crowns as well as buying them.
        await Teleport(main.TurncoatForTest);
        var deal = main.HellsActionForTest(main.TurncoatForTest);
        Check(deal?.Verb == "deal with Skrell the Turncoat", $"Skrell's hiding at the gate's edge ({deal?.Verb})");
        p.Crowns += 100;
        demiWas = book.Demi;
        deal?.Act();
        Check(hud.Choose("Buy 2,000 Demi-crowns") && book.Demi == demiWas + 100 * Hells.DemiForCrown, $"and sells Demi-crowns: 100 crowns for {book.Demi - demiWas:N0}");

        // Blood. An imp down: a price, struck off the rolls, the posters up.
        var imp = main.HellFoesForTest.First(e => e.Kind.Id == "imp" && e.State != EnemyState.Dead);
        demiWas = book.Demi;
        Kill(imp, warden);
        main.HellSlainForTest(imp);
        Check(book.Demi == demiWas + Hells.DemiFrom("imp", 1) && Hells.Bounty(book) == Hells.PriceFor("imp", 1) && hud.BannerShowing == "A PRICE ON YOUR HEAD",
            $"put an imp down: its Demi-crowns, and a price on you of {Hells.Bounty(book):N0} ({hud.BannerShowing})");
        Check(book.Rank == LegionRank.None && book.Dismissals == wasDismissals + 1, $"and the legion strikes you off ({book.Rank})");
        main.TendHellsForTest();
        Check(main.HellPostersForTest.All(s => s.Visible && s.Text.Contains($"{Hells.Bounty(book):N0}")) && Line().Contains($"wanted for {Hells.Bounty(book):N0}"), $"the posters go up with the price on them ({Line()})");

        // Now they come on sight, and hunters with them.
        await Teleport(warden.GlobalPosition + new Vector3(0, 0, 40));
        main.TendHellsForTest();
        Check(warden.State == EnemyState.Fighting && !warden.Peaceable, $"a warden sees you from forty metres off and comes for you ({warden.State})");
        main.SendHuntersForTest();
        var hunters = main.HellHuntersForTest.ToList();
        Check(hunters.Count == 2 && hunters.All(h => h.State == EnemyState.Fighting && h.Stats.Name.Contains("hunting you")), $"and hunters come down the stairs after the price ({hunters.Count}: {string.Join(", ", hunters.Select(h => h.Stats.Name))})");
        foreach (var h in hunters) Kill(h, warden);

        var bounty = Hells.Bounty(book);
        Kill(warden, Striker());
        main.HellSlainForTest(warden);
        Check(book.WardensKilled == 1 && Hells.Bounty(book) == bounty + Hells.PriceFor("hell_warden", 1), $"a warden down: {Hells.PriceFor("hell_warden", 1):N0} more on your head ({Hells.Bounty(book):N0})");

        // A colony cleared, and its coffers.
        var colony = colonies[0];
        await Teleport(colony.Coffer + new Vector3(0, 0, -2));
        var guarded = main.HellsActionForTest(colony.Coffer + new Vector3(0, 0, -1));
        Check(guarded?.Verb.StartsWith("try the coffers") == true, $"its coffers can't be had while its demons stand ({guarded?.Verb})");
        var folk = main.HellFoesForTest.Where(e => e.GlobalPosition.DistanceTo(colony.Coffer) < 30 && e.State != EnemyState.Dead).ToList();
        var other = main.HellFoesForTest.First(e => IsInstanceValid(e) && e.State != EnemyState.Dead && e.GlobalPosition.DistanceTo(colony.Coffer) > 60);
        for (var round = 0; round < 3 && main.HellColoniesForTest[0].Standing > 0; round++)
        {
            foreach (var e in main.HellFoesForTest.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead && e.GlobalPosition.DistanceTo(colony.Coffer) < 40).ToList()) Kill(e, other);
            await Frames(2);
        }
        var before = book.Demi;
        bounty = Hells.Bounty(book);
        var sack = main.HellsActionForTest(colony.Coffer + new Vector3(0, 0, -1));
        Check(main.HellColoniesForTest[0].Standing == 0 && sack?.Verb == $"empty the coffers of {colony.Name}", $"cleared out, its coffers are yours ({folk.Count} put down; {sack?.Verb})");
        sack?.Act();
        Check(book.Demi == before + Hells.Coffers(1, 0) && book.Sacked.Count == 1 && Hells.Bounty(book) == bounty + (long)Hells.Coffers(1, 0) * Hells.SackTimes,
            $"{book.Demi - before:N0} Demi-crowns out of {colony.Name}'s coffers, and the price goes up to {Hells.Bounty(book):N0}");
        before = book.Demi;
        main.HellsActionForTest(colony.Coffer + new Vector3(0, 0, -1))?.Act();
        Check(book.Demi == before, "and only once");

        // Brought down with a price on you: your purse pays toward it. Skrell makes the rest go away.
        bounty = Hells.Bounty(book);
        book.Demi = 1_000;
        main.HellsCollectsForTest();
        Check(book.Demi == 0 && Hells.Bounty(book) == bounty - 1_000, $"brought down, they take your Demi-crowns toward the price ({Hells.Bounty(book):N0} still on you)");
        await Teleport(main.TurncoatForTest);
        book.Demi = Hells.BloodPrice(book) + 80;
        main.HellsActionForTest(main.TurncoatForTest)?.Act();
        Check(hud.Choose("Make the price on me go away") && !Hells.Hunted(book) && book.Demi == 80, $"Skrell makes the rest of it go away, for the price and his fifth ({book.Demi} left)");
        main.TendHellsForTest();
        var calm = main.HellFoesForTest.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).ToList();
        Check(calm.Count > 0 && calm.All(e => e.Peaceable && e.State != EnemyState.Fighting) && main.HellPostersForTest.All(s => !s.Visible) && !Line().Contains("wanted"),
            $"and the demons leave you be again, the posters down ({calm.Count(e => e.State == EnemyState.Fighting)} still fighting; {Line()})");

        // The pools burn.
        if (main.HellPoolsForTest.Count > 0)
        {
            var pool = main.HellPoolsForTest[0];
            await Teleport(pool.At);
            p.Stats.Heal(1e9);
            var health = p.Stats.Health;
            for (var i = 0; i < 10; i++) { main.TendHellsForTest(); await Frames(1); }
            Check(p.Stats.Health < health, $"wade into a fire pool and it burns ({health:0} to {p.Stats.Health:0})");
            p.Stats.Heal(1e9);
        }
        else Check(false, "the gate has its fire pools");

        // Skrell the Turncoat changes the coin.
        await Teleport(main.TurncoatForTest);
        book.Demi = 12_345;
        main.HellsActionForTest(main.TurncoatForTest)?.Act();
        var crowns = p.Crowns;
        var demi = book.Demi;
        Check(hud.Choose("Change all of it") && p.Crowns == crowns + Hells.CrownsFor(demi) && book.Demi < Hells.DemiPerCrown,
            $"and changes your Demi-crowns: {demi:N0} for {p.Crowns - crowns:N0} crowns");

        // The stairs down.
        await Teleport(main.HellDownForTest + new Vector3(0, 0, 4));
        var down = main.HellsActionForTest(main.HellDownForTest);
        Check(down?.Verb == "go down to the Ash Barrens", $"the stairs down to the second ({down?.Verb})");
        down?.Act();
        await Hold(10);
        Check(main.HellLevelForTest == 2 && book.Deepest == 2 && hud.BannerShowing == "THE SECOND HELL", $"down to the Ash Barrens ({main.HellLevelForTest}; {hud.BannerShowing})");
        var rise2 = main.HellsActionForTest(Main.HoldSiteForTest + new Vector3(0, 0, 4));
        Check(rise2?.Verb == "look over the bare rise" && main.HellColoniesForTest.All(c => c.Coffer.DistanceTo(Main.HoldSiteForTest) > 30 && c.Coffer.DistanceTo(Main.RebelSiteForTest) > 30),
            $"every level has its own bare rise, clear of the colonies ({rise2?.Verb})");

        // The ninth, and the Regent.
        main.GoHellsForTest(9);
        await Hold(10);
        var regent = main.RegentForTest;
        Check(regent is not null && regent.Stats.MaxHealth > 10_000 && regent.Stats.Name.Contains("Regent") && regent.Peaceable, $"on the ninth, the Regent on his throne, and he lets you stand there ({regent?.Stats.Name}, {regent?.Stats.MaxHealth:0})");
        if (regent is not null)
        {
            before = book.Demi;
            Kill(regent, main.HellFoesForTest.First(e => e != regent && e.State != EnemyState.Dead));
            main.HellSlainForTest(regent);
            Check(book.RegentFallen == 1 && book.Demi >= before + 250_000 && hud.BannerShowing == "THE REGENT FALLS" && Hells.Bounty(book) == Hells.PriceFor("hell_regent", 9) && book.Regard == -5,
                $"strike him down and his treasury's yours, with {Hells.Bounty(book):N0} on your head for it ({book.Demi - before:N0}; {hud.BannerShowing})");
        }
        main.GoHellsForTest(9);
        await Hold(5);
        Check(main.RegentForTest is null, "and his throne stands empty a while");

        // The stairs up run on to every level you've walked, and back out through the Rift.
        await Teleport(main.IndoorsNode!.WayOut + new Vector3(0, 0, -2));
        main.HellsActionForTest(main.IndoorsNode.WayOut)?.Act();
        Check(hud.Options.Count() >= 9 && hud.Options.Any(o => o.StartsWith("Up to the Brimstone Gate")), $"the stairs up go to every level above ({string.Join(" | ", hud.Options.Take(3))}...)");
        hud.Choose("Back up through the Rift");
        await Hold(10);
        Check(main.IndoorsNode?.Kind == "depths" && hud.HellsLineShowing is null && main.HellFoesForTest.Count == 0, $"and back out of the Rift into the Depths ({main.IndoorsNode?.Kind})");
        main.GoOutsideForTest();
        await Frames(5);

        (city.SinsReleased, book.Demi, book.Deepest) = (wasSins, wasDemi, wasDeepest);
        (book.Regard, book.Wanted, book.Rank, book.Musters, book.Dismissals, book.Muster, p.Crowns) = (wasRegard, wasWanted, wasRank, wasMusters, wasDismissals, wasMuster, wasCrowns);
        book.Holds = wasHolds;
        book.Tribute = wasTribute;
    }
}
