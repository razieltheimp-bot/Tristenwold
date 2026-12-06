using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The Nine Hells (--hells-only). The Rift in the Dark Depths is shut until two Sins are out; then it lets you
/// through, onto the gate with its demon colonies crowded round the way in and the posters with your face on them.
/// The wardens come at you on sight; every demon down pays in Demi-crowns and puts the price on you up; a cleared
/// colony's coffers are yours, once; Skrell changes the coin; the pools burn. The stairs go down a level at a time and
/// run on to every level you've been to; the ninth is the Regent's, and when he falls his throne stands empty.
/// </summary>
public partial class SelfTest
{
    async Task HellsTest()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        await Frames(10);
        var book = main.HellsBookForTest;
        var (wasSins, wasDemi, wasDeepest) = (city.SinsReleased, book.Demi, book.Deepest);
        (book.Demi, book.Deepest, book.Kills, book.WardensKilled, book.RegentFallen, book.RegentBack) = (0, 0, 0, 0, 0, 0);
        book.Sacked.Clear();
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
        var colonies = main.HellColoniesForTest;
        var wayIn = room!.WayIn;
        Check(colonies.Count == 6 && colonies.All(c => c.Coffer.DistanceTo(wayIn) < 140), $"demon colonies crowded right up against the way in ({colonies.Count}: {string.Join(", ", colonies.Select(c => $"{c.Name} {c.Coffer.DistanceTo(wayIn):0} m"))})");
        var wardens = main.HellFoesForTest.Where(e => e.Kind.Id == "hell_warden").ToList();
        Check(wardens.Count == Hells.Level(1).Wardens && wardens.All(w => w.Stats.MaxHealth > 2000), $"wardens on the road, at the stairs and in the colonies, and strong ({wardens.Count}, {wardens.FirstOrDefault()?.Stats.MaxHealth:0} health)");
        main.TendHellsForTest();
        Check(hud.HellsLineShowing?.Contains("7,000,000") == true && hud.HellsLineShowing.Contains("Demi-crowns"), $"what you're worth to them, in Demi-crowns ({hud.HellsLineShowing})");

        // The wardens come on sight.
        var warden = wardens.First();
        await Teleport(warden.GlobalPosition + new Vector3(0, 0, 40));
        main.TendHellsForTest();
        Check(warden.State == EnemyState.Fighting, $"a warden sees you from forty metres off and comes for you ({warden.State})");

        // Demons down pay in Demi-crowns, and the price goes up.
        var imp = main.HellFoesForTest.First(e => e.Kind.Id == "imp");
        var bounty = Hells.Bounty(book);
        Kill(imp, warden);
        main.HellSlainForTest(imp);
        Check(book.Demi == Hells.DemiFrom("imp", 1) && Hells.Bounty(book) > bounty, $"an imp down: {book.Demi} Demi-crowns, and the price on you goes up ({Hells.Bounty(book):N0})");
        Kill(warden, Striker());
        main.HellSlainForTest(warden);
        Check(book.WardensKilled == 1 && Hells.Bounty(book) >= Hells.BaseBounty + 250_000, $"a warden down: a quarter of a million more ({Hells.Bounty(book):N0})");

        // A colony cleared, and its coffers.
        var colony = colonies[0];
        await Teleport(colony.Coffer + new Vector3(0, 0, 2));
        var guarded = main.HellsActionForTest(colony.Coffer);
        Check(guarded?.Verb.StartsWith("try the coffers") == true, $"its coffers can't be had while its demons stand ({guarded?.Verb})");
        var folk = main.HellFoesForTest.Where(e => e.GlobalPosition.DistanceTo(colony.Coffer) < 30 && e.State != EnemyState.Dead).ToList();
        var other = main.HellFoesForTest.First(e => IsInstanceValid(e) && e.State != EnemyState.Dead && e.GlobalPosition.DistanceTo(colony.Coffer) > 60);
        for (var round = 0; round < 3 && main.HellColoniesForTest[0].Standing > 0; round++)
        {
            foreach (var e in main.HellFoesForTest.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead && e.GlobalPosition.DistanceTo(colony.Coffer) < 40).ToList()) Kill(e, other);
            await Frames(2);
        }
        var before = book.Demi;
        var sack = main.HellsActionForTest(colony.Coffer);
        Check(main.HellColoniesForTest[0].Standing == 0 && sack?.Verb == $"empty the coffers of {colony.Name}", $"cleared out, its coffers are yours ({folk.Count} put down; {sack?.Verb})");
        sack?.Act();
        Check(book.Demi == before + Hells.Coffers(1, 0) && book.Sacked.Count == 1, $"{book.Demi - before:N0} Demi-crowns out of {colony.Name}'s coffers");
        before = book.Demi;
        main.HellsActionForTest(colony.Coffer)?.Act();
        Check(book.Demi == before, "and only once");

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
        var deal = main.HellsActionForTest(main.TurncoatForTest);
        Check(deal?.Verb == "deal with Skrell the Turncoat", $"Skrell's hiding at the gate's edge ({deal?.Verb})");
        deal?.Act();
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

        // The ninth, and the Regent.
        main.GoHellsForTest(9);
        await Hold(10);
        var regent = main.RegentForTest;
        Check(regent is not null && regent.Stats.MaxHealth > 10_000 && regent.Stats.Name.Contains("Regent"), $"on the ninth, the Regent on his throne ({regent?.Stats.Name}, {regent?.Stats.MaxHealth:0})");
        if (regent is not null)
        {
            before = book.Demi;
            Kill(regent, main.HellFoesForTest.First(e => e != regent && e.State != EnemyState.Dead));
            main.HellSlainForTest(regent);
            Check(book.RegentFallen == 1 && book.Demi >= before + 250_000 && hud.BannerShowing == "THE REGENT FALLS", $"strike him down and his treasury's yours ({book.Demi - before:N0}; {hud.BannerShowing})");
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
    }
}
