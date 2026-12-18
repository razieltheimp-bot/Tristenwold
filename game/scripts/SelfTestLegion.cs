using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The top of the legion, the colonies' councils, and the raids on the land above (--legion-only). A colony's council
/// won't seat a stranger, nor one whose coin it hasn't seen; thought well of, with tribute left there, it does, and
/// the seat pays a share of the tithe and speaks for its own. The fourteenth muster makes a captain; the captain's
/// platoon forms up on their word, is there again on the next level, and goes into a muster in place of the legion's
/// blades. Blood spilled takes the platoon, the rank and the seats together. A captain given a raid finds its demons
/// following them at the mine mouth with the town's militia out against them, and the town's fate is as they ordered;
/// fodder marches and the town burns; and a captain can march a raid home.
/// </summary>
public partial class SelfTest
{
    async Task LegionTest()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        await Frames(10);
        var book = main.HellsBookForTest;
        var was = (city.SinsReleased, city.Demons, city.NextRaid, book.Demi, book.Deepest, book.Regard, book.Wanted, book.Rank, book.Musters, book.Dismissals, book.Muster, book.Met,
            book.PlatoonOut, book.Raid, book.RaidOrder, book.Raids, book.RaidsLed, p.Crowns);
        var (wasSeats, wasTribute, wasSacked, wasSure) = (book.Seats.ToDictionary(), book.Tribute.ToDictionary(), book.Sacked.ToList(), main.CaughtSure);
        (book.Demi, book.Regard, book.Wanted, book.Rank, book.Musters, book.Muster, book.Met, book.PlatoonOut, book.Raid, book.Raids, book.RaidsLed) =
            (50_000, 0.5, 0, LegionRank.Warden, Hells.ToCaptain - 1, null, true, false, "", 0, 0);
        book.Seats.Clear();
        book.Tribute.Clear();
        book.Sacked.Clear();
        (city.SinsReleased, city.Demons, main.CaughtSure) = (Math.Max(2, city.SinsReleased), null, true);
        async Task Hold(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                if (!p.Downed) p.Stats.Heal(1e9);
                await Frames(1);
            }
        }
        void Kill(Enemy e, Enemy by) => e.TakeHitFrom(by, 1e8, false);
        bool Has(string start) => hud.Options.Any(o => o.StartsWith(start));

        main.GoHellsForTest(1);
        await Hold(15);
        Check(main.IndoorsNode?.Kind == "hells" && main.HellLevelForTest == 1, $"at the gate of the Hells ({main.IndoorsNode?.Kind})");

        // ---- a seat on a colony's council ----
        var colonies = main.HellColoniesForTest;
        var fire = colonies[1].Coffer + new Vector3(0, 0, 3.5f);
        var id = Hells.ColonyId(1, 1);
        await Teleport(fire + new Vector3(0, 0.6f, 2));
        main.HellsActionForTest(fire + new Vector3(0, 0, 2))?.Act();
        Check(Has("Ask for a seat"), $"a colony's council sits round its fire, and can be asked for a seat ({string.Join(" | ", hud.Options)})");
        hud.Choose("Ask for a seat");
        Check(!Hells.Seated(book, id) && Has("Step back"), "not thought well of, they won't have you at it");
        hud.EndTalk();
        book.Regard = Hells.SeatRegard;
        main.HellsActionForTest(fire + new Vector3(0, 0, 2))?.Act();
        foreach (var b in main.Bonds.Where(PartyRules.Living).ToList()) b.Following = false; // nobody of theirs with them
        hud.Choose("Ask for a seat");
        Check(!Hells.Seated(book, id) && hud.TalkText.Contains("paid for in the living"), $"nor without one of their own to give to the fire ({hud.TalkText})");
        hud.EndTalk();
        var pupil = new Bond { Id = "test/wyn", KindId = "apprentice", Role = BondRole.Apprentice, Name = "Wyn", Race = "human", JoinAge = 16, Trains = p.Class.Id };
        main.JoinForTest(pupil);
        var pets = main.Bonds.Count(b => b.Role == BondRole.Pet);
        main.HellsActionForTest(fire + new Vector3(0, 0, 2))?.Act();
        hud.Choose("Ask for a seat");
        Check(Has("Give Wyn to the fire"), $"thought well of, the council names its price: an apprentice ({string.Join(" | ", hud.Options)})");
        hud.Choose("Give Wyn to the fire");
        await Hold(3);
        var seat = main.HellsActionForTest(fire + new Vector3(0, 0, 2));
        Check(Hells.Seated(book, id) && hud.BannerShowing == "A SEAT AT THE FIRE" && seat?.Verb == $"sit at the council fire of {colonies[1].Name}", $"one of their own given to it: a seat at the fire ({hud.BannerShowing}; {seat?.Verb})");
        Check(pupil is { Role: BondRole.Pet, KindId: Hells.FireBorn, Level: 1, Name: "Wyn" } && main.Bonds.Contains(pupil) && main.Bonds.Count(b => b.Role == BondRole.Pet) == pets + 1 && !PartyRules.IsApprentice(pupil),
            $"and who was given is a demon of the first level now, and still theirs ({pupil.Role} {pupil.KindId} level {pupil.Level})");
        main.ForgetForTest(pupil);
        (book.Seats[id], book.Tribute[id]) = (city.Day - 3, city.Day - 1);
        var had = book.Demi;
        seat?.Act();
        Check(Has("Draw your share") && Has("Have the council speak for you"), $"the seat has a share of the tithe waiting, and the council's voice ({string.Join(" | ", hud.Options)})");
        hud.Choose("Draw your share");
        Check(book.Demi == had + 3L * Hells.SeatShare(1, 1), $"three days of it: {book.Demi - had:N0} Demi-crowns");
        var regard = book.Regard;
        had = book.Demi;
        main.HellsActionForTest(fire + new Vector3(0, 0, 2))?.Act();
        hud.Choose("Have the council speak");
        Check(book.Demi == had && Math.Abs(book.Regard - (regard + Hells.TributeRegard)) < 1e-6, $"and the council speaks for its own, for nothing ({Hells.Standing(book)})");

        // ---- captain, and the platoon ----
        await Teleport(Main.CaptainSiteForTest + new Vector3(0, 0.6f, 2));
        main.CaptainTalkForTest();
        hud.Choose("Send me");
        if (book.Muster is { } owed) owed.Done = true;
        main.CaptainTalkForTest();
        hud.Choose("It's done");
        await Hold(3);
        Check(book.Rank == LegionRank.Captain && hud.BannerShowing == "A CAPTAIN OF THE LEGIONS", $"the fourteenth muster makes a captain ({book.Rank}; {hud.BannerShowing})");
        main.CaptainTalkForTest();
        Check(Has("Form up my platoon") && Has("What of the land above"), $"a captain has a platoon to call for ({string.Join(" | ", hud.Options)})");
        hud.Choose("Form up my platoon");
        main.TendHellStandingForTest();
        await Hold(5);
        var platoon = main.HellPlatoonForTest;
        Check(platoon.Count == Hells.PlatoonSize && platoon.All(e => e.Leader == p && e.Friendly), $"six of the legion fall in behind you ({platoon.Count})");
        main.CaptainTalkForTest();
        hud.Choose("Send me");
        var at = book.Muster?.Level ?? 0;
        main.GoHellsForTest(at);
        await Hold(15);
        main.TendHellStandingForTest();
        await Hold(5);
        Check(main.HellPlatoonForTest.Count == Hells.PlatoonSize && main.HellRebelsForTest.Count > 0 && main.HellSquadForTest.Count == 0,
            $"on the {at}th they're at your back again, and the muster is theirs: no legion blades waiting ({main.HellPlatoonForTest.Count}, {main.HellRebelsForTest.Count} Unbowed, {main.HellSquadForTest.Count} blades)");
        await Teleport(Main.RebelSiteForTest + new Vector3(-30, 0.6f, 0));
        main.TendHellStandingForTest();
        await Hold(240);
        var fighting = main.HellPlatoonForTest.Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting);
        Check(main.HellRebelsForTest.Any(e => e.State == EnemyState.Fighting || e.State == EnemyState.Dead) && fighting > 0, $"the Unbowed come out at a captain, and the platoon goes into them ({fighting} of the platoon fighting)");
        foreach (var e in main.HellRebelsForTest.Where(e => e.State != EnemyState.Dead).ToList()) Kill(e, main.HellPlatoonForTest.First(x => IsInstanceValid(x) && x.State != EnemyState.Dead));
        await Hold(5);
        main.TendHellStandingForTest();
        Check(book.Muster is { Done: true }, "and the camp is put down");

        // Blood: the platoon, the rank and the seats go together.
        var imp = main.HellFoesForTest.First(e => IsInstanceValid(e) && e.State != EnemyState.Dead && e.Kind.Id != "hell_warden");
        var turned = main.HellPlatoonForTest.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).ToList();
        Kill(imp, main.HellFoesForTest.First(e => e != imp && IsInstanceValid(e) && e.State != EnemyState.Dead));
        main.HellSlainForTest(imp);
        await Hold(3);
        Check(book.Rank == LegionRank.None && book.Seats.Count == 0 && !book.PlatoonOut && main.HellPlatoonForTest.Count == 0 && turned.Count > 0 && turned.All(e => e.Leader is null && !e.Friendly),
            $"spill their blood and it all goes: struck off, every council's seat lost, and the platoon turns on you ({book.Rank}, {book.Seats.Count} seats, {turned.Count} turned)");
        (book.Wanted, book.Rank, book.PlatoonOut, book.Regard, book.Muster) = (0, LegionRank.Captain, true, 2, null);

        // ---- a captain's raid on the land above ----
        main.GoOutsideForTest();
        await Hold(10);
        city.NextRaid = city.Day;
        main.BeginRaidForTest();
        var r = city.Demons;
        if (r is null) { Check(false, "a raid goes up"); return; }
        main.GoHellsForTest(1);
        await Hold(15);
        main.CaptainTalkForTest();
        Check(Has($"Give me the raid on {r.TownName}"), $"with a raid up, the muster-captain gives it to a captain ({string.Join(" | ", hud.Options)})");
        hud.Choose("Give me the raid");
        Check(Has("Burn it") && Has("Take a tithe"), "and what's done with the town is the captain's to say");
        hud.Choose("Take a tithe");
        hud.EndTalk();
        Check(Hells.OnRaid(book, r.Id) && book.RaidOrder == RaidEnd.Tithed, $"sent up with it, orders given ({book.Raid}, {book.RaidOrder})");
        main.GoOutsideForTest();
        await Hold(10);
        var horde = main.MineHorde([p.GlobalPosition + new Vector3(6, 0.5f, 0), p.GlobalPosition + new Vector3(8, 0.5f, 0)]);
        Check(horde.All(e => e.Peaceable), "under the ground, the raid's demons let one of their own by");
        foreach (var e in horde) e.QueueFree();
        r.Started = city.Day - 1;
        city.TendRaid();
        await Teleport(new Vector3((float)r.X + 12, 0, (float)r.Z));
        await Hold(30);
        main.TendDeepsForTest();
        await Hold(10);
        var band = main.RaidBandForTest.Where(e => e.Faction == "hell").ToList();
        var militia = main.RaidMilitiaForTest;
        Check(main.LegionRaidForTest && band.Count == 8 && band.All(e => e.Kin && e.Leader == p) && hud.BannerShowing == "YOUR RAID",
            $"where it breaks the surface, its demons fall in behind their captain ({band.Count}, {band.Count(e => e.Leader == p)} following; {hud.BannerShowing})");
        Check(militia.Count == 12 && militia.All(e => e.Foe == "hell") && main.HellPlatoonForTest.Count == Hells.PlatoonSize,
            $"the town's militia is out to hold the mine, and the platoon is up with you ({militia.Count} militia, {main.HellPlatoonForTest.Count} platoon)");
        await Hold(300);
        Check(militia.Any(e => IsInstanceValid(e) && e.State is EnemyState.Fighting or EnemyState.Dead) && band.Concat(main.HellPlatoonForTest).Any(e => IsInstanceValid(e) && e.State == EnemyState.Fighting),
            $"and it's a fight ({militia.Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting)} militia and {band.Concat(main.HellPlatoonForTest).Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting)} of yours at it)");
        var (crowns, demi, musters, news) = (p.Crowns, book.Demi, book.Musters, city.News.Count);
        var bounty = main.Standing.Bounty;
        foreach (var e in militia.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).ToList()) Kill(e, band.First(x => IsInstanceValid(x)));
        await Hold(5);
        main.TendDeepsForTest();
        await Hold(3);
        Check(city.Demons is null && hud.BannerShowing == "THE TITHE IS TAKEN" && p.Crowns > crowns && book.Demi > demi && (book.Raids, book.RaidsLed, book.Musters) == (1, 1, musters + 1),
            $"the militia down, the town pays to be left standing: {p.Crowns - crowns:N0} crowns, {book.Demi - demi:N0} Demi-crowns ({hud.BannerShowing}; {city.News.Skip(news).LastOrDefault()})");
        Check(main.Standing.Bounty > bounty && main.RaidBandForTest.Count == 0 && main.HellPlatoonForTest.Count == 0 && !main.LegionRaidForTest,
            $"Tristinwold hears who led it ({main.Standing.Bounty - bounty} crowns more on your head), and the raid goes back down");

        // Fodder marches, on standing orders, and the town burns.
        (book.Rank, book.PlatoonOut) = (LegionRank.Legionary, false);
        Hells.JoinRaid(book, Hells.EveryRaid, RaidEnd.Tithed);
        await Teleport(p.GlobalPosition + new Vector3(600, 0, 0));
        await Hold(20);
        main.TendDeepsForTest();
        city.NextRaid = city.Day;
        main.BeginRaidForTest();
        r = city.Demons;
        if (r is null) { Check(false, "a second raid goes up"); return; }
        r.Started = city.Day - 1;
        city.TendRaid();
        await Teleport(new Vector3((float)r.X + 12, 0, (float)r.Z));
        await Hold(30);
        main.TendDeepsForTest();
        await Hold(10);
        band = main.RaidBandForTest.Where(e => e.Faction == "hell").ToList();
        militia = main.RaidMilitiaForTest;
        Check(main.LegionRaidForTest && band.Count == 8 && band.All(e => e.Kin && e.Leader is null && e.Foe == "militia") && militia.Count == 8 && hud.BannerShowing == "THE LEGION'S RAID",
            $"on standing orders a legionary is let into the line of the next raid, and it isn't theirs to lead ({band.Count} demons, {militia.Count} militia; {hud.BannerShowing})");
        (demi, news) = (book.Demi, city.News.Count);
        foreach (var e in militia.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).ToList()) Kill(e, band.First(x => IsInstanceValid(x)));
        await Hold(5);
        main.TendDeepsForTest();
        await Hold(3);
        var told = string.Join(" ", city.News.Skip(news));
        Check(city.Demons is null && book.Demi > demi && book.Raids == 2 && book.RaidsLed == 1 && (told.Contains("ravaged") || told.Contains("heaven")) && Hells.OnRaid(book, "the-next-one"),
            $"the militia down, the town burns, and the orders stand for the next ({hud.BannerShowing}; {book.Demi - demi:N0} Demi-crowns; {told})");

        // A captain can march one home.
        (book.Rank, book.Raid) = (LegionRank.Captain, "");
        await Teleport(p.GlobalPosition + new Vector3(600, 0, 0));
        await Hold(20);
        main.TendDeepsForTest();
        city.NextRaid = city.Day;
        main.BeginRaidForTest();
        r = city.Demons;
        if (r is null) { Check(false, "a third raid goes up"); return; }
        main.GoHellsForTest(1);
        await Hold(15);
        main.CaptainTalkForTest();
        hud.Choose("Give me the raid");
        hud.Choose("Burn it");
        hud.EndTalk();
        main.CaptainTalkForTest();
        Check(Has("Call the raid off") && Has("Change my orders") && Has("Where's my raid"), $"a captain's raid is theirs to turn round ({string.Join(" | ", hud.Options)})");
        regard = book.Regard;
        hud.Choose("Call the raid off");
        hud.Choose("March them home");
        await Hold(3);
        Check(city.Demons is null && hud.BannerShowing == "THE RAID IS CALLED OFF" && Math.Abs(book.Regard - (regard + Hells.CalledOffRegard)) < 1e-6 && book.Raids == 2 && book.Raid == "",
            $"marched home: the town stands, and the legions think the worse of them ({hud.BannerShowing}; {Hells.Standing(book)})");

        main.GoOutsideForTest();
        await Frames(5);
        (city.SinsReleased, city.Demons, city.NextRaid, book.Demi, book.Deepest, book.Regard, book.Wanted, book.Rank, book.Musters, book.Dismissals, book.Muster, book.Met,
            book.PlatoonOut, book.Raid, book.RaidOrder, book.Raids, book.RaidsLed, p.Crowns) = was;
        (book.Seats, book.Tribute, book.Sacked, main.CaughtSure) = (wasSeats, wasTribute, wasSacked, wasSure);
    }
}
