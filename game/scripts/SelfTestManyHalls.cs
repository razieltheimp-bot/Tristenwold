using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// As many halls as a hero finds room for (--manyhalls-only): a martial artist founds a monastery, then a second and
/// a third, each on its own ground with its own steward and its own people; an older server that keeps one to a
/// founder isn't sent a second. And the company on watch at a hall: an apprentice posted there stands at its gate
/// under their own name and goes at what comes onto its grounds, four at most, and comes back at a word. The hall
/// keeps who's on its watch, so another player's game draws them too; and they turn on a hero who comes onto another
/// hero's grounds ready to fight, and leave be one who doesn't.
/// </summary>
public partial class SelfTest
{
    async Task ManyHallsTest()
    {
        var (p, city, hud) = (main.PlayerNode, main.Economy, main.HudNode);
        await Frames(10);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        while (p.Hero.Level < 8) main.GainXp(Hero.XpToNext(p.Hero.Level));
        p.Join("MartialArtist");
        foreach (var stale in city.HallsOf(p.Company, HallKind.Monastery).ToList()) main.DoCity(CityAction.HallClose(stale.Key));
        var plan = Halls.PlanOf(HallKind.Monastery);
        List<Hall> Mine() => [.. city.HallsOf(p.Company, HallKind.Monastery)];
        main.ManyHallsForTest(true); // as on a world that keeps each one's number (the self-test's own link doesn't say)

        // The first, as ever.
        p.Crowns = 5000;
        var home = new Vector3(-150, 0, -120);
        await Teleport(home);
        await Frames(10);
        Check(main.HallPackForTest().Any(o => o.StartsWith("Found your own Monastery here")), $"with none yet, the pack offers a monastery of your own ({string.Join(" / ", main.HallPackForTest())})");
        main.FoundHallForTest();
        if (Mine() is not [var first]) { Check(false, $"a martial artist founds a monastery out in the wilds ({hud.LastLine})"); return; }
        Check(first.Number == 0 && first.Name == $"{p.Company}'s Monastery" && p.Crowns == 5000 - plan.FoundCost, $"the first is {first.Name}, for {plan.FoundCost} crowns");

        // With one standing, the pack offers another; on an older server it says why not, and nothing's sent or paid for.
        Check(main.HallPackForTest().Any(o => o.StartsWith("Found another Monastery here") && o.Contains("you have 1")), $"with one standing, the pack offers another ({string.Join(" / ", main.HallPackForTest())})");
        Vector3? Room(int from)
        {
            for (var k = from; k < from + 8; k++)
                if (main.NoRoomForHallForTest(home + new Vector3(-90 * k, 0, 0)) is null) return home + new Vector3(-90 * k, 0, 0);
            return null;
        }
        if (Room(1) is not { } west) { Check(false, "open ground west of the first for a second"); return; }
        await Teleport(west);
        await Frames(10);
        main.ManyHallsForTest(false);
        var purse = p.Crowns;
        Check(main.HallPackForTest().Any(o => o.Contains("not on this server yet")) && !main.HallPackForTest().Any(o => o.StartsWith("Found another Monastery here (4")),
            $"on a server that keeps one to a founder, the pack says so instead ({string.Join(" / ", main.HallPackForTest().Where(o => o.Contains("Monastery")))})");
        main.FoundHallForTest();
        Check(Mine().Count == 1 && p.Crowns == purse, $"and a second isn't founded or paid for there ({Mine().Count} standing, {p.Crowns} crowns)");
        main.ManyHallsForTest(true);

        // Too near the first: no. On ground of its own: the second, under its own name and key.
        await Teleport(home + new Vector3(-20, 0, 6));
        await Frames(5);
        main.FoundHallForTest();
        Check(Mine().Count == 1 && p.Crowns == purse, $"a second won't stand in the first one's yard ({hud.LastLine})");
        await Teleport(west);
        await Frames(10);
        main.FoundHallForTest();
        if (Mine() is not [_, var second]) { Check(false, $"a second monastery on its own ground ({hud.LastLine})"); return; }
        Check(second.Number == 2 && second.Name == $"{p.Company}'s Second Monastery" && second.Key != first.Key && city.Halls.ContainsKey(second.Key) && city.Halls.ContainsKey(first.Key) && p.Crowns == purse - plan.FoundCost,
            $"the second is {second.Name}, kept apart from the first ({first.Key} / {second.Key})");

        // A third, further on: as many as there's room for.
        if (Room((int)Math.Round((home.X - west.X) / 90) + 1) is { } further)
        {
            await Teleport(further);
            await Frames(10);
            main.FoundHallForTest();
            Check(Mine() is [_, _, { Number: 3 } third] && third.Name.Contains("Third"), $"and a third beyond it ({string.Join(", ", Mine().Select(h => h.Name))})");
        }
        else Check(false, "open ground for a third");

        // Each is drawn, with its own steward, and is run on its own.
        await Teleport(west + new Vector3(24, 0, 0));
        main.RedrawHallsForTest();
        await Frames(10);
        var firstNear = Flat(p.GlobalPosition, new Vector3((float)first.X, 0, (float)first.Z)) < 250; // near enough to be drawn too
        Check(main.HallDrawnForTest(second) && main.HallStewardForTest(second)?.Npc.Id == $"hall:{second.Key}"
              && (!firstNear || main.HallDrawnForTest(first) && main.HallStewardForTest(first) != main.HallStewardForTest(second)),
            $"both stand, each with its own elder brother (first {main.HallDrawnForTest(first)}{(firstNear ? "" : ", out of sight")}, second {main.HallDrawnForTest(second)})");
        if (main.HallStewardForTest(second) is { } asked) main.Talk(asked);
        Check(hud.Choose("Take on another disciple") && second.Members == 2 && first.Members == 1, $"a disciple taken on at the second is the second's (first {first.Members}, second {second.Members})");
        Check(hud.TalkText.Contains("Found one"), $"and the elder brother says so, though the yard's been drawn again around him ({hud.TalkText})");
        hud.EndTalk();
        await Frames(5); // (the yard's drawn again with one more in it, and its steward with it)
        var elder = main.HallStewardForTest(second);
        if (elder is null) { Check(false, "the second monastery's elder brother"); return; }

        // The company on watch there: posted by a word to its steward, and standing at its gate under their own name.
        Bond Hand(string name, int level) => new() { Id = $"test/{name.ToLowerInvariant()}", KindId = "apprentice", Role = BondRole.Apprentice, Name = name, Race = "human", JoinAge = 15, Following = true, Level = level };
        var brin = Hand("Brin", 6);
        main.AddBondForTest(brin);
        var place = Watch.HallPlace(second);
        Check(main.WatchPlacesForTest().Contains(place) && main.WatchPlacesForTest().Contains(Watch.HallPlace(first)), $"each monastery is a place to post your people on watch ({string.Join(", ", main.WatchPlacesForTest())})");
        main.Talk(elder);
        Check(hud.Choose("Post Brin on watch here") && brin.Posted == place && !brin.Following, $"a word to its elder brother, and Brin goes on watch there ({string.Join(" / ", hud.Options)})");
        hud.EndTalk();
        main.KeepHallsForTest();
        await Frames(5);
        var heart = new Vector3((float)second.X, 0, (float)second.Z);
        heart.Y = City.FloorAt(heart);
        var sentry = main.HallSentryForTest(second, brin);
        Check(sentry is not null && sentry.Allied && sentry.Stats.Name.StartsWith("Brin") && Flat(sentry.GlobalPosition, heart) < 30 && main.HallSentryForTest(first, brin) is null && main.WatcherForTest(brin) is null,
            $"and stands at its gate, armed, under their own name ({sentry?.Stats.Name}, {(sentry is null ? 0 : Flat(sentry.GlobalPosition, heart)):0} m from its heart)");
        Check(main.HallFightersForTest(second).Count == HallDefence.Fighters(second), $"beside its own disciples, not in place of them ({main.HallFightersForTest(second).Count})");
        Hall Now(Hall h) => main.Economy.Halls.GetValueOrDefault(h.Key) ?? h; // as the city has it now: the server's word makes every hall anew
        Check(Now(second).Watch.SequenceEqual([Halls.Watcher("Brin", 6)]) && Now(first).Watch.Count == 0,
            $"and the hall itself keeps who's on its watch, for other players' games to draw ({string.Join(", ", Now(second).Watch)}; same city {ReferenceEquals(city, main.Economy)}, same hall {ReferenceEquals(second, Now(second))})");

        // Something comes onto its grounds: Brin goes at it with them.
        if (sentry is not null)
        {
            var spot = heart + new Vector3(-4, 0, 3);
            var bandit = Enemy.Create(Bestiary.Get("bandit"), spot with { Y = City.FloorAt(spot) + 0.5f }, Northwood.DangerFor(5));
            main.AddEnemy(bandit);
            bandit.Tune(bandit.Stats.MaxHealth * 10, 1);
            await Frames(3);
            for (var i = 0; i < 80 && !(IsInstanceValid(sentry) && sentry.Rival == bandit); i++) { main.KeepHallsForTest(); await Frames(5); }
            Check(IsInstanceValid(sentry) && sentry.Rival == bandit, $"a bandit comes onto its grounds, and Brin goes for it ({(IsInstanceValid(sentry) ? sentry.State.ToString() : "gone")})");
            bandit.TakeHit(1e9, DamageKind.Sun, AttackKind.Spell, false, p);
            await Frames(5);
        }

        // Four of yours at one hall, and no more; the next goes to another of your halls.
        var more = new[] { Hand("Wyn", 3), Hand("Odo", 3), Hand("Tam", 3), Hand("Ysa", 3) };
        foreach (var b in more) main.AddBondForTest(b);
        Check(more.Take(3).All(b => main.PostOnWatch(b, place)) && !main.PostOnWatch(more[3], place) && more[3].Posted is null,
            $"four of yours can stand watch at one hall, and a fifth is turned back ({hud.LastLine})");
        Check(main.PostOnWatch(more[3], Watch.HallPlace(first)) && more[3].Posted == Watch.HallPlace(first), "but can go to another of your halls");
        main.KeepHallsForTest();
        await Frames(5);
        Check(more.Take(3).All(b => main.HallSentryForTest(second, b) is not null) && (!firstNear || main.HallSentryForTest(first, more[3]) is not null),
            "and each stands at the hall they were posted to");

        // Back at a word to the steward.
        main.Talk(elder);
        Check(hud.Choose("Send Brin back to my side") && brin.Posted is null, $"a word, and Brin comes off the watch ({string.Join(" / ", hud.Options)})");
        hud.EndTalk();
        main.KeepHallsForTest();
        await Frames(3);
        Check(main.HallSentryForTest(second, brin) is null, "and is gone from its gate");

        Check(Now(second).Watch.Count == 3 && !Now(second).Watch.Any(w => w.StartsWith("Brin")), $"and off what the hall keeps ({string.Join(", ", Now(second).Watch)})");

        // Another hero's hall, with one of theirs on watch: this game draws them from what the hall keeps. Walked up to
        // peaceably, they're left be; come at ready for a fight, they go for you; put it away, and they stand down.
        Vector3? theirs = null;
        for (var k = 1; k < 8 && theirs is null; k++)
            if (main.NoRoomForHallForTest(west + new Vector3(0, 0, -90 * k)) is null) theirs = west + new Vector3(0, 0, -90 * k);
        if (theirs is { } north)
        {
            main.DoCity(CityAction.HallFound(new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Spire, Name = "Mira's Spire", X = north.X, Z = north.Z }));
            var spire = city.HallOf("Mira", HallKind.Spire);
            if (spire is null) Check(false, "Mira's spire, a way off");
            else
            {
                main.DoCity(CityAction.HallWatch(spire.Key, [Halls.Watcher("Kesh", 7)]));
                await Teleport(north + new Vector3(40, 0, 0));
                main.RedrawHallsForTest();
                await Frames(10);
                main.KeepHallsForTest();
                await Frames(5);
                var kesh = main.HallWatchForTest(spire);
                Check(kesh.Count == 1 && kesh[0].Allied && kesh[0].Stats.Name == "Kesh, on watch for Mira", $"another hero's watch stands at their hall in your game too ({string.Join(", ", kesh.Select(e => e.Stats.Name))})");
                p.GlobalPosition = new Vector3(north.X + 10, City.FloorAt(north + new Vector3(10, 0, 0)) + 0.3f, north.Z);
                main.KeepHallsForTest();
                await Frames(3);
                Check(kesh.Count == 1 && kesh[0].Allied && !main.WatchRousedForTest(spire), "walk onto its grounds peaceably, and they leave you be");
                main.DrawOnHeroesForTest(true);
                main.KeepHallsForTest();
                await Frames(3);
                Check(kesh.Count == 1 && IsInstanceValid(kesh[0]) && !kesh[0].Allied && kesh[0].Foe3D == p && main.WatchRousedForTest(spire) && hud.Heard("watch turned on you"),
                    $"come onto it ready to fight other players, and they go for you ({hud.LastLine})");
                var mages = main.HallFightersForTest(spire);
                main.KeepHallsForTest();
                await Frames(3);
                Check(kesh.Count == 1 && IsInstanceValid(kesh[0]) && !mages.Any(m => IsInstanceValid(m) && m.Rival == kesh[0]), "and the spire's own people don't take their watch for an intruder");
                main.DrawOnHeroesForTest(false);
                main.KeepHallsForTest();
                await Frames(3);
                Check(kesh.Count == 1 && IsInstanceValid(kesh[0]) && kesh[0].Allied && kesh[0].Foe3D != p && !main.WatchRousedForTest(spire), "put the fight away, and they stand down");
                p.Stats.Heal(1e9);
                main.DoCity(CityAction.HallClose(spire.Key));
            }
        }
        else Check(false, "open ground for another hero's hall");

        // A hall shut for good sends its watch home.
        main.DoCity(CityAction.HallClose(second.Key));
        main.WatcherForTest(more[0]);
        Check(more.Take(3).All(b => b.Posted is null) && more[3].Posted == Watch.HallPlace(first), "a hall shut for good sends its watch home, and leaves the other hall's where they are");

        // Clear up.
        foreach (var b in more.Append(brin)) main.RemoveBondForTest(b);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        foreach (var h in Mine()) main.DoCity(CityAction.HallClose(h.Key));
        main.RedrawHallsForTest();
        main.ManyHallsForTest(null);
        await Frames(5);
    }
}
