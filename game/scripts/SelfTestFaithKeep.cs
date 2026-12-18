using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// Shrines kept on a shared world, and what a faith comes to (--faithkeep-only). A shrine raised a moment before the
/// server's next word stays up; one the server loses is put back as it stood; one the server never takes is paid back.
/// The faith a hero follows is said again when the server's lost it. Nobody's taken into a faith or a guild before
/// level 5. Another hero's faith and guild can be joined at any place of theirs: a shrine, a hall, a colony, a shop.
/// A faith has an influence of its own, and enough of the country people and of heroes make a god of its founder.
/// </summary>
public partial class SelfTest
{
    async Task FaithKeepTest()
    {
        var (p, hud) = (main.PlayerNode, main.HudNode);
        var me = p.Company;
        main.BoardKeptForTest(true);
        var spots = new[] { 260f, 420, 640, 900 }.SelectMany(r => new[] { 0.1f, 1.7f, 3.3f, 4.9f }.Select(a => new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (City.OuterRadius + r))).ToList();
        var open = spots.Where(s => main.NoRoomForShrineForTest(s) is null).ToList();
        if (open.Count < 2) { Check(false, $"open land for two shrines ({open.Count})"); return; }
        while (p.Hero.Level < 9) main.GainXp(Hero.XpToNext(p.Hero.Level));
        await Teleport(open[0]);
        await Frames(10);
        p.Crowns = 5000;
        foreach (var old in main.Economy.Shrines.ToList()) main.Economy.Shrines.Remove(old);
        main.Economy.Faithful.Clear();
        main.OwnShrinesForTest.Shrines.Clear();
        main.OwnShrinesForTest.Follows = null;

        // The server as the game would find it: everything sent to it done to its city, and its city sent back.
        var server = (CitySnapshot)Wire.Decode(Wire.Encode(new CitySnapshot(main.Economy, 0)));
        var link = new TestLink { Status = ClientStatus.Connected };
        var done = 0;
        CitySnapshot ServerWord(bool deaf = false)
        {
            if (!deaf) foreach (var t in link.Sent.Skip(done).OfType<CityTrade>()) server.City.Apply(t.Action);
            done = link.Sent.Count;
            return (CitySnapshot)Wire.Decode(Wire.Encode(server));
        }
        bool Sent(string kind) => link.Sent.OfType<CityTrade>().Any(t => t.Action.Kind == kind);
        bool Mine() => main.Economy.Shrines.Any(s => s.Owner == me);
        main.UseLinkForTest(link);
        main.ServerFaithKeepForTest(true);
        main.TakeCityForTest(ServerWord());

        // ---- a shrine raised, and the server's next word made before it had it ----
        var stale = (CitySnapshot)Wire.Decode(Wire.Encode(server));
        var built = main.BuildShrine("the Ashen Road", "the Drowned King", cult: false);
        var at = main.Economy.Shrines.LastOrDefault();
        Check(built && at is not null && main.OwnShrinesForTest.Shrines.Count == 1 && p.Crowns == 5000 - Faiths.Cost && Sent("faith_found"),
            $"a shrine raised on a shared world is in the hero's own book, and goes to the server (built {built}, own {main.OwnShrinesForTest.Shrines.Count})");
        main.TakeCityForTest(stale);
        Check(Mine() && main.Economy.Follows(me, main.Economy.Shrines.First(s => s.Owner == me)) && p.Crowns == 5000 - Faiths.Cost, "a word from the server made before it had the shrine doesn't take it away");
        Check(main.ShownShrinesForTest == 1, $"and it stays drawn ({main.ShownShrinesForTest})");
        await Teleport(open[0] + new Vector3(0, 0, 3)); // (raising it stood the hero back from the altar)
        await Frames(5);
        main.ShrineTalkForTest();
        Check(hud.TalkText.Contains("mortar"), $"nothing's done at it till the server has shown it ({hud.TalkText})");
        hud.EndTalk();
        main.TakeCityForTest(ServerWord());
        Check(server.City.Shrines.Count == 1 && Mine() && main.OwnShrinesForTest.Shrines[0].Seen && main.Economy.Shrines.All(s => s.Id < 1_000_000), "the server has it, and the game sees the server has it");

        // ---- the server loses it (back from an older save, say): put back as it stood ----
        server.City.Shrines[0].Flock = 33;
        main.TakeCityForTest(ServerWord());
        server.City.Shrines.Clear();
        server.City.Faithful.Clear();
        main.OverdueShrinesForTest();
        main.TakeCityForTest(ServerWord());
        Check(Mine() && Sent("faith_restore"), "a city that's lost it doesn't take it from the hero: it's sent to be put back as it stood");
        for (var i = 0; i < 2; i++) main.TakeCityForTest(ServerWord());
        Check(server.City.Shrines is [{ Flock: 33, Faith: "the Ashen Road" }] && server.City.Follows(me, server.City.Shrines[0]) && Mine(),
            $"and the server has it again, its flock and all ({server.City.Shrines.FirstOrDefault()?.Flock})");

        // ---- one the server never takes: paid back ----
        await Teleport(open[1]);
        await Frames(10);
        var had = p.Crowns;
        var second = main.BuildShrine("the Ashen Road", "the Drowned King", cult: false);
        Check(second && p.Crowns == had - Faiths.Cost && main.OwnShrinesForTest.Shrines.Count == 2, $"another shrine raised ({second})");
        for (var i = 0; i < 4; i++) { main.OverdueShrinesForTest(); main.TakeCityForTest(ServerWord(deaf: true)); }
        Check(p.Crowns == had && main.OwnShrinesForTest.Shrines.Count == 1 && main.Economy.Shrines.Count(s => s.Owner == me) == 1,
            $"the server never takes it, however often it's sent: it's gone, and the {Faiths.Cost} crowns are back ({p.Crowns} of {had}, own {main.OwnShrinesForTest.Shrines.Count})");

        // ---- the hero's own pulled down, to follow someone else's ----
        await Teleport(open[0] + new Vector3(0, 0, 3));
        await Frames(10);
        main.ShrineTalkForTest();
        hud.Choose("Pull this shrine down");
        hud.Choose("Pull it down");
        main.TakeCityForTest(ServerWord());
        Check(!Mine() && server.City.Shrines.Count == 0 && main.OwnShrinesForTest.Shrines.Count == 0, "pulled down, it's gone from the server and from the hero's own book, and isn't put back");

        // Mira's: a faith with a shrine, a monastery (her guild), a colony and a shop.
        var mira = new Shrine { Id = server.City.NextShrine++, Owner = "Mira", Hero = "Mira", Faith = "the Tide", To = "the sea", X = open[0].X, Z = open[0].Z, Flock = 30 };
        server.City.Shrines.Add(mira);
        server.City.Faithful["Mira"] = CityEconomy.FaithKey(mira);
        var hall = new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Monastery, Name = "Mira's Monastery", X = open[0].X + 4000, Z = open[0].Z + 4000, Open = true };
        server.City.Halls[hall.Key] = hall;
        main.TakeCityForTest(ServerWord());
        var theirs = main.TheirsToJoinForTest("Mira");
        Check(theirs.Count == 2 && theirs[0].StartsWith("Join the Tide") && theirs[1].StartsWith("Join Mira's Monastery"), $"at anything of Mira's, her faith and her guild can be joined ({string.Join(" | ", theirs)})");
        Check(main.TheirsToJoinForTest(me).Count == 0, "nothing of the hero's own to join");

        // Nobody below level 5.
        var level = p.Hero.Level;
        p.Hero.Level = Faiths.JoinLevel - 1;
        main.JoinTheirsForTest("Mira", "Join the Tide");
        main.JoinTheirsForTest("Mira", "Join Mira's Monastery");
        Check(!main.Economy.Faithful.ContainsKey(me) && main.Economy.GuildOf(me) is null, $"a faith and a guild take in nobody below level {Faiths.JoinLevel}");
        main.ShrineTalkForTest();
        Check(hud.TalkText.Contains($"nobody below level {Faiths.JoinLevel}"), $"and the shrine says so ({hud.TalkText})");
        hud.Choose("Join the Tide");
        Check(!main.Economy.Faithful.ContainsKey(me), "at the shrine itself as well");
        hud.EndTalk();
        p.Hero.Level = level;

        main.ShrineTalkForTest();
        Check(hud.Options.Any(o => o.StartsWith("Join Mira's Monastery")) && hud.Options.Any(o => o.StartsWith("The faiths of the land")), $"her shrine offers her guild too, and the faiths of the land ({string.Join(" | ", hud.Options)})");
        hud.Choose("The faiths of the land");
        Check(hud.TalkText.Contains("the Tide") && hud.TalkText.Contains("influence"), $"which lists each with its influence ({hud.TalkText})");
        hud.EndTalk();
        main.JoinTheirsForTest("Mira", "Join the Tide");
        main.JoinTheirsForTest("Mira", "Join Mira's Monastery");
        main.TakeCityForTest(ServerWord());
        Check(server.City.Faithful.GetValueOrDefault(me) == CityEconomy.FaithKey(mira) && PlayerGuilds.OnRolls(server.City.Halls[hall.Key], me), "joined from afar, the server has the hero in her faith and on her guild's rolls");
        Check(main.OwnShrinesForTest.Follows == CityEconomy.FaithKey(mira), "and the faith's in the hero's own book");

        // The server loses the hero's name from the faithful: said again.
        server.City.Faithful.Remove(me);
        main.OverdueShrinesForTest();
        var joins = link.Sent.OfType<CityTrade>().Count(t => t.Action.Kind == "faith_join");
        main.TakeCityForTest(ServerWord());
        Check(main.Economy.Faithful.GetValueOrDefault(me) == CityEconomy.FaithKey(mira) && link.Sent.OfType<CityTrade>().Count(t => t.Action.Kind == "faith_join") == joins + 1, "a server that's lost the hero from its faithful is told again");
        main.TakeCityForTest(ServerWord());
        Check(server.City.Faithful.GetValueOrDefault(me) == CityEconomy.FaithKey(mira), "and has them again");

        // ---- influence, and a god ----
        var key = CityEconomy.FaithKey(mira);
        var city = server.City;
        Check(city.InfluenceOf(key) == 30 + Faiths.HeroSway + Faiths.ShrineSway && !city.Deified(key), $"a faith's influence: its country people, its heroes, its shrines ({city.InfluenceOf(key)})");
        var weak = main.Economy.BlessingOf(main.Economy.Shrines.First(s => s.Owner == "Mira"));
        city.Shrines[0].Flock = 60;
        city.Shrines.Add(new Shrine { Id = city.NextShrine++, Owner = "Mira", Hero = "Mira", Faith = "the Tide", To = "the sea", X = open[1].X, Z = open[1].Z, Flock = 45 });
        foreach (var who in new[] { "Ada", "Bram", "Cole" }) city.Apply(CityAction.FaithJoin(mira.Id, who));
        Check(city.Deified(key) && city.Gods.Contains(key) && city.News.Any(n => n.Contains("prayed to as a god")), $"{Faiths.GodFlock} of the country people and {Faiths.GodHeroes} heroes make a god of its founder, and it's news ({city.FlockOf(key)}, {city.HeroesOf(key)})");
        main.TakeCityForTest(ServerWord());
        var strong = main.Economy.BlessingOf(main.Economy.Shrines.First(s => s.Owner == "Mira"));
        Check(weak < 1 && strong >= 1, $"a god's faith blesses at full strength ({weak:0.00} then {strong:0.00})");
        main.ShrineTalkForTest();
        Check(hud.TalkText.Contains("prayed to as a god"), $"the shrine says whose it is ({hud.TalkText})");
        hud.EndTalk();
        city.Apply(CityAction.FaithLeave("Cole"));
        Check(!city.Deified(key) && !city.Gods.Contains(key) && city.News.Any(n => n.Contains("a god no longer")), "a follower fewer, and they're a god no longer");

        // The hero's own faith, deified: the prayers find them wherever they are.
        city.Apply(CityAction.FaithLeave(me));
        city.Shrines.Clear();
        city.Faithful.Clear();
        city.Gods.Clear();
        var own = new Shrine { Id = city.NextShrine++, Owner = me, Hero = me, Faith = "the Ninth Bell", X = open[0].X, Z = open[0].Z, Flock = 60 };
        city.Shrines.Add(own);
        city.Shrines.Add(new Shrine { Id = city.NextShrine++, Owner = me, Hero = me, Faith = "the Ninth Bell", X = open[1].X, Z = open[1].Z, Flock = 45 });
        city.Faithful[me] = CityEconomy.FaithKey(own);
        foreach (var who in new[] { "Ada", "Bram", "Cole", "Dell" }) city.Apply(CityAction.FaithJoin(own.Id, who));
        main.OwnShrinesForTest.Follows = null;
        main.TakeCityForTest(ServerWord());
        await Teleport(open[0] + new Vector3(120, 0, 0));
        await Frames(10);
        Check(main.Economy.IsGod(me) && main.ShrinePackForTest.Any(o => o.StartsWith("Hear the prayers")), $"a god hears their faithful from anywhere, once a day ({string.Join(" | ", main.ShrinePackForTest)})");

        main.UseLinkForTest(null);
        main.ServerFaithKeepForTest(false);
        main.BoardKeptForTest(null);
    }
}
