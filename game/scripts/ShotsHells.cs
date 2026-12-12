using Godot;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Pictures of how the Hells take a living soul (--hells-standing): the gate with nobody going for the hero, a warden
/// letting them stand beside it, the muster-captain and what he says, the Unbowed's camp and the legion going in, a
/// hold of the hero's own, the level's map, and the posters once there's a price.
/// </summary>
public partial class Shots
{
    async Task HellsStandingTour()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        main.RoversRoam = false;
        await Frames(60);
        var book = main.HellsBookForTest;
        city.SinsReleased = Hells.SinsToOpen;
        main.GoHellsForTest(1);
        await Frames(120);
        var own = GetViewport().GetCamera3D();
        var cam = new Camera3D { Far = 700, Fov = 60 };
        main.AddChild(cam);
        async Task Look(string name, Vector3 eye, Vector3 at, bool withHud = false)
        {
            hud.Visible = withHud;
            cam.GlobalPosition = eye;
            cam.LookAt(at, Vector3.Up);
            cam.MakeCurrent();
            await Frames(12);
            await Shot(name);
        }
        async Task Mine(string name)
        {
            hud.Visible = true;
            own?.MakeCurrent();
            await Frames(12);
            await Shot(name);
        }
        async Task Stand(Vector3 at, int frames = 30)
        {
            p.GlobalPosition = at + Vector3.Up * 0.6f;
            p.Velocity = Vector3.Zero;
            await Frames(frames);
        }

        // Arriving: the words on the screen, and nothing coming.
        await Mine("hells-1-arriving");
        var warden = main.HellFoesForTest.Where(e => e.Kind.Id == "hell_warden").OrderBy(e => e.GlobalPosition.DistanceTo(p.GlobalPosition)).First();
        await Stand(warden.GlobalPosition + new Vector3(4, 0, 3), 90);
        main.TendHellsForTest();
        await Frames(60);
        await Look("hells-2-beside-a-warden", warden.GlobalPosition + new Vector3(11, 4.5f, 12), warden.GlobalPosition + new Vector3(1, 2.2f, 0));
        GD.Print($"HELLS warden {warden.State} peaceable {warden.Peaceable}; fighting on level: {main.HellFoesForTest.Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting)}");

        // The muster-captain.
        var captain = Main.CaptainSiteForTest;
        await Stand(captain + new Vector3(2, 0, 3));
        await Look("hells-3-the-muster-captain", captain + new Vector3(9, 4, 9), captain + new Vector3(0, 2.6f, -2.6f));
        main.HellsActionForTest(captain)?.Act();
        await Mine("hells-4-what-he-says");
        hud.Choose("Take the brand");
        await Frames(20);
        await Mine("hells-5-the-brand");
        main.HellsActionForTest(captain)?.Act();
        hud.Choose("Send me");
        await Frames(30);

        // The Unbowed, and the legion going in.
        var camp = Main.RebelSiteForTest;
        await Look("hells-6-the-unbowed-camp", camp + new Vector3(-26, 12, 24), camp + new Vector3(0, 2, 0));
        await Stand(camp + new Vector3(-52, 0, -4), 10);
        main.TendHellStandingForTest();
        for (var i = 0; i < 150; i++) { p.Stats.Heal(1e9); await Frames(1); }
        GD.Print($"HELLS muster: squad fighting {main.HellSquadForTest.Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting)} of {main.HellSquadForTest.Count}; rebels fighting {main.HellRebelsForTest.Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting)} of {main.HellRebelsForTest.Count}; rebels dead {main.HellRebelsForTest.Count(e => IsInstanceValid(e) && e.State == EnemyState.Dead)}");
        var fight = main.HellSquadForTest.Where(IsInstanceValid).Select(e => e.GlobalPosition).DefaultIfEmpty(camp).Aggregate((a, b) => a + b) / Math.Max(1, main.HellSquadForTest.Count(IsInstanceValid));
        await Look("hells-7-the-legion-goes-in", fight + new Vector3(-12, 7, 14), fight + new Vector3(4, 1.5f, 0));
        await Mine("hells-8-on-a-muster");

        // A hold of the hero's own.
        var site = Main.HoldSiteForTest;
        await Look("hells-9-the-bare-rise", site + new Vector3(14, 6, 16), site + new Vector3(0, 2, 0));
        book.Demi = Hells.HoldCost(1, book.Regard) + 4_000;
        await Stand(site + new Vector3(0, 0, 4));
        main.HellsActionForTest(site + new Vector3(0, 0, 4))?.Act();
        await Mine("hells-10-buying-the-ground");
        hud.Choose("Raise a hold here");
        await Frames(40);
        await Look("hells-11-a-hold-of-your-own", site + new Vector3(24, 13, 30), site + new Vector3(0, 4, 0));
        if (Hells.HoldOn(book, 1) is { } hold) hold.Collected = city.Day - 4;
        main.HellsActionForTest(site + new Vector3(0, 0, 4))?.Act();
        await Mine("hells-12-its-strongbox");
        hud.EndTalk();

        // The level's map.
        hud.ToggleMap();
        await Frames(20);
        await Mine("hells-13-the-map");
        hud.ToggleMap();

        // Blood: an imp down, and the Hells turn.
        await Stand(Indoors.StageAt + new Vector3(0, 0, 212));
        var imp = main.HellFoesForTest.First(e => e.Kind.Id == "imp" && e.State != EnemyState.Dead);
        imp.TakeHitFrom(warden, 1e8, false);
        main.HellSlainForTest(imp);
        await Frames(30);
        await Mine("hells-14-a-price-on-your-head");
        main.SendHuntersForTest();
        for (var i = 0; i < 100; i++) { p.Stats.Heal(1e9); await Frames(1); }
        GD.Print($"HELLS hunters: {string.Join(", ", main.HellHuntersForTest.Select(h => $"{h.State} {h.GlobalPosition.DistanceTo(p.GlobalPosition):0} m"))}");
        await Look("hells-15-the-posters-and-the-hunters", Indoors.StageAt + new Vector3(-2, 5, 204), Indoors.StageAt + new Vector3(-10, 3, 236));
        GD.Print($"HELLS hunted: fighting {main.HellFoesForTest.Count(e => IsInstanceValid(e) && e.State == EnemyState.Fighting)}; hunters {main.HellHuntersForTest.Count}");
        GetTree().Quit();
    }

    /// <summary>The legion's top, the councils and a captain's raid (--hells-legion): a seat at a colony's fire, the platoon, and the raid at the mine mouth.</summary>
    async Task HellsLegionTour()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        main.RoversRoam = false;
        await Frames(60);
        var book = main.HellsBookForTest;
        city.SinsReleased = Hells.SinsToOpen;
        (book.Met, book.Regard, book.Wanted, book.Rank, book.Musters, book.Demi, book.PlatoonOut, book.Raid) = (true, 2, 0, LegionRank.Captain, Hells.ToCaptain, 40_000, true, "");
        var id = Hells.ColonyId(1, 1);
        (book.Tribute[id], book.Seats[id]) = (city.Day - 1, city.Day - 4);
        main.GoHellsForTest(1);
        await Frames(120);
        var own = GetViewport().GetCamera3D();
        var cam = new Camera3D { Far = 700, Fov = 60 };
        main.AddChild(cam);
        async Task Look(string name, Vector3 eye, Vector3 at, bool withHud = false)
        {
            hud.Visible = withHud;
            cam.GlobalPosition = eye;
            cam.LookAt(at, Vector3.Up);
            cam.MakeCurrent();
            await Frames(12);
            await Shot(name);
        }
        async Task Mine(string name)
        {
            hud.Visible = true;
            own?.MakeCurrent();
            await Frames(12);
            await Shot(name);
        }
        async Task Hold(int frames) { for (var i = 0; i < frames; i++) { if (!p.Downed) p.Stats.Heal(1e9); await Frames(1); } }

        // The platoon at the gate.
        main.TendHellStandingForTest();
        await Hold(90);
        await Mine("legion-1-the-platoon-at-your-back");
        await Look("legion-2-the-platoon", p.GlobalPosition + new Vector3(8, 4, 9), p.GlobalPosition + new Vector3(0, 1.4f, 0));

        // What Vhorr has for a captain.
        main.CaptainTalkForTest();
        await Mine("legion-3-what-vhorr-has-for-a-captain");
        hud.EndTalk();

        // The council fire.
        var colony = main.HellColoniesForTest[1];
        var fire = colony.Coffer + new Vector3(0, 0, 3.5f);
        p.GlobalPosition = fire + new Vector3(0, 0.6f, 2);
        await Hold(60);
        await Look("legion-4-your-colony", fire + new Vector3(16, 9, 22), fire + new Vector3(0, 5, 0));
        main.HellsActionForTest(fire + new Vector3(0, 0, 2))?.Act();
        await Mine("legion-5-the-council-fire");
        hud.EndTalk();

        // A raid, and it's the captain's.
        main.GoOutsideForTest();
        await Hold(30);
        city.Demons = null;
        city.NextRaid = city.Day;
        main.BeginRaidForTest();
        if (city.Demons is not { } r) { GD.Print("LEGION no raid"); GetTree().Quit(); return; }
        Hells.JoinRaid(book, r.Id, RaidEnd.Burned);
        r.Started = city.Day - 1;
        city.TendRaid();
        var mouth = new Vector3((float)r.X, 0, (float)r.Z);
        await Go(mouth + new Vector3(12, 0, 0), 60);
        p.Velocity = Vector3.Zero;
        await Hold(60);
        main.TendDeepsForTest();
        await Hold(40);
        await Mine("legion-6-your-raid");
        GD.Print($"LEGION raid on {r.TownName}: band {main.RaidBandForTest.Count}, militia {main.RaidMilitiaForTest.Count}, platoon {main.HellPlatoonForTest.Count}");
        for (var t = 0; t < 20 && city.Demons is not null; t++)
        {
            await Hold(60);
            var ms = main.RaidMilitiaForTest;
            if (ms.Count == 0) break;
            GD.Print($"LEGION t{t}: militia dead {ms.Count(e => e.State == EnemyState.Dead)}/{ms.Count}; band dead {main.RaidBandForTest.Count(e => !IsInstanceValid(e) || e.State == EnemyState.Dead)}/{main.RaidBandForTest.Count}; platoon dead {main.HellPlatoonForTest.Count(e => !IsInstanceValid(e) || e.State == EnemyState.Dead)}/{main.HellPlatoonForTest.Count}; on the hero {ms.Count(e => e.FightingCompany)}");
            if (t is 0 or 3)
            {
                var m0 = ms.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).Select(e => e.GlobalPosition).FirstOrDefault(p.GlobalPosition);
                await Look(t == 0 ? "legion-7-the-militia-comes-out" : "legion-8-the-fight", m0 + new Vector3(12, 7, 14), m0 + Vector3.Up);
            }
        }
        if (city.Demons is not null)
        {
            var by = main.RaidBandForTest.Concat(main.HellPlatoonForTest).First(e => IsInstanceValid(e) && e.State != EnemyState.Dead);
            foreach (var e in main.RaidMilitiaForTest.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead).ToList()) e.TakeHitFrom(by, 1e8, false);
            await Hold(10);
            main.TendDeepsForTest();
        }
        await Hold(20);
        await Mine("legion-9-the-town-burns");
        GD.Print($"LEGION done: {hud.BannerShowing}; {city.News.LastOrDefault()}");
        GetTree().Quit();
    }
}
