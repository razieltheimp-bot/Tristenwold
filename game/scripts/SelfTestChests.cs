using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The chests a hero comes by with a place of their own (--chests-only). With no house, hall, guild or hold a hero has
/// no chest to leave anything in. A finished house has one in it unbuilt, and it takes crowns. The town guild keeps one
/// in its yard for a Member, not for an Initiate. A hall of the hero's own has one, and so has the hall of a guild
/// they've joined; off its rolls the chest is gone, and what was in it keeps. A hold in the Hells has one. Against a
/// server from before it knew these places, they're kept in the save and never sent up.
/// </summary>
public partial class SelfTest
{
    async Task MoreChestsTest()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        var (me, book, hells) = (p.Company, main.Pursuits, main.HellsBookForTest);
        await Frames(10);
        var g = Guilds.Of(p.Class.Calling);
        var record = main.GuildBook.For(g.Calling);
        var was = (book.House, record.Standing, p.Crowns, Holds: hells.Holds.ToList(), Halls: city.Halls.ToDictionary());
        main.UseLinkForTest(null);
        foreach (var h in city.Halls.Values.Where(h => h.Kind != HallKind.Colony && (h.Owner == me || PlayerGuilds.OnRolls(h, me))).ToList()) city.Halls.Remove(h.Key);
        hells.Holds.Clear();
        record.Standing = 0;
        book.House = new House();
        foreach (var id in new[] { "pearl" }) if (p.Pack.Count(id) > 0) p.Pack.Take(id, p.Pack.Count(id));
        IEnumerable<string> Later() => main.MyChestPlacesForTest.Where(HeroChests.Later);
        Check(!Later().Any() && main.ChestCrownsAt(HeroChests.Home) == 0 && !main.MyChestSpotsForTest.Any(s => s == HeroChests.Home || HeroChests.Later(s)),
            $"no house, hall, guild or hold: no chest to leave anything in ({string.Join(", ", Later())})");

        // A house, finished: the chest comes with it, and takes crowns.
        book.House = new House { Owned = true, Built = Housing.Stages.Count };
        await Frames(90);
        Check(book.House.Furniture.Contains("chest") && main.MyChestSpotsForTest.Contains(HeroChests.Home), "a finished house has a chest in it, with nobody having built one");
        p.Crowns = 2400;
        main.OpenChestForTest(HeroChests.Home);
        Check(hud.Choose("Put in 1900 crowns, and keep 500.") && p.Crowns == 500 && main.ChestCrownsAt(HeroChests.Home) == 1900, $"crowns into the chest at home ({hud.TalkText})");
        Check(HeroChests.Copy(book.House.Chest).Items.Count == 0 && HeroChests.Copy(book.House.Chest).GearCrowns == 0, "a break-in copies none of them");
        Check(hud.Choose("Take out 1,900 crowns") && p.Crowns == 2400 && main.ChestCrownsAt(HeroChests.Home) == 0 && !book.House.Chest.ContainsKey(HeroChests.Crowns), $"and out again ({hud.TalkText})");
        hud.EndTalk();

        // The town guild: a chest in its yard for a Member, none for an Initiate.
        var gp = HeroChests.GuildPlace(g.Id);
        record.Standing = HeroChests.GuildChestStanding - 1;
        Check(!Later().Any(), $"an Initiate of {g.Name} has no chest there");
        record.Standing = HeroChests.GuildChestStanding;
        Check(Later().SequenceEqual([gp]) && main.GuildBook.Rank(g.Calling) == GuildRank.Member, $"a Member has ({string.Join(", ", Later())})");
        var yard = new Vector3((float)g.X, 0, (float)g.Z);
        await Teleport(yard + new Vector3(6, 0, 6));
        await Frames(5);
        main.TendLandForTest();
        var prop = main.ChestPropsForTest.FirstOrDefault(c => c.Owner == me && c.Place == gp);
        Check(prop.Place == gp && new Vector2(prop.At.X - yard.X, prop.At.Z - yard.Z).Length() < 6, $"it stands in the yard ({string.Join(", ", main.ChestPropsForTest.Select(c => $"{c.Owner}:{c.Place}"))})");
        if (prop.Place == gp)
        {
            p.GlobalPosition = prop.At + new Vector3(0.9f, 0.3f, 0);
            Check(main.LandVerbForTest == "open your chest", $"and opens for its owner ({main.LandVerbForTest})");
        }
        // Against a server from before it knew such a place: the save keeps it, and nothing's sent.
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        main.ServerMoreChestsForTest(false);
        bool Sent(string kind, string place) => link.Sent.OfType<CityTrade>().Any(t => t.Action.Kind == kind && t.Action.Town == place);
        bool AnySent(string place) => link.Sent.OfType<CityTrade>().Any(t => t.Action.Town == place);
        p.Crowns = 2400;
        main.OpenChestForTest(gp);
        Check(hud.TalkTitle.Contains(g.Hall, StringComparison.OrdinalIgnoreCase), $"it's named for where it is ({hud.TalkTitle})");
        Check(hud.Choose("Put in 1900 crowns, and keep 500.") && p.Crowns == 500 && city.ChestOf(me, gp)?.GetValueOrDefault(HeroChests.Crowns) == 1900
            && book.Chests.GetValueOrDefault(gp)?.GetValueOrDefault(HeroChests.Crowns) == 1900 && !AnySent(gp), $"an older server: crowns in, kept in the save, nothing sent up ({hud.TalkText})");
        hud.EndTalk();
        city.Chests.Remove(HeroChests.Key(me, gp)); // the server's next word has no such chest in it
        main.TendLandForTest();
        Check(city.ChestOf(me, gp)?.GetValueOrDefault(HeroChests.Crowns) == 1900 && !AnySent(gp), "and after the server's next word it's back from the save, still unsent");
        // A server that knows them: given the chest whole, then told of every change.
        main.ServerMoreChestsForTest(true);
        city.Chests.Remove(HeroChests.Key(me, gp));
        main.TendLandForTest();
        Check(Sent("chest_set", gp) && city.ChestOf(me, gp)?.GetValueOrDefault(HeroChests.Crowns) == 1900, "a server that knows such places is given it whole");
        main.OpenChestForTest(gp);
        Check(hud.Choose("Take out 1,900 crowns") && p.Crowns == 2400 && Sent("chest_take", gp) && main.ChestCrownsAt(gp) == 0, $"and told when the crowns come out ({hud.TalkText})");
        hud.EndTalk();
        main.UseLinkForTest(null);
        record.Standing = 0;

        // A hall of the hero's own, and the hall of a guild they've joined.
        var at = new Vector3(-150, 0, -120);
        var mine = new Hall { Owner = me, Hero = me, Kind = HallKind.FightClub, Name = "The Test Ring", X = at.X, Z = at.Z, Members = 1 };
        var theirs = new Hall { Owner = "Dax", Hero = "Dax", Kind = HallKind.Monastery, Name = "Dax's Cloister", X = at.X - 90, Z = at.Z, Members = 1, Guild = [me] };
        (city.Halls[mine.Key], city.Halls[theirs.Key]) = (mine, theirs);
        var (mp, tp) = (HeroChests.HallPlace(mine), HeroChests.HallPlace(theirs));
        Check(Later().Order().SequenceEqual(new[] { mp, tp }.Order()), $"a chest at your own hall, and at the hall of the guild you joined ({string.Join(", ", Later())})");
        await Teleport(at + new Vector3(3, 0, 3));
        await Frames(10);
        main.TendLandForTest();
        var own = main.ChestPropsForTest.FirstOrDefault(c => c.Owner == me && c.Place == mp);
        Check(own.Place == mp && new Vector2(own.At.X - at.X, own.At.Z - at.Z).Length() < 8, $"yours stands in its yard ({string.Join(", ", main.ChestPropsForTest.Select(c => $"{c.Owner}:{c.Place}"))})");
        if (own.Place == mp)
        {
            p.GlobalPosition = own.At + new Vector3(0.9f, 0.3f, 0);
            Check(main.LandVerbForTest == "open your chest", $"and opens ({main.LandVerbForTest})");
        }
        p.Pack.Add("pearl", 2);
        main.OpenChestForTest(tp);
        Check(hud.TalkTitle.Contains("Dax's Cloister") && hud.Choose("Put in 2 Pearl") && city.ChestOf(me, tp)?.GetValueOrDefault("pearl") == 2 && p.Pack.Count("pearl") == 0, $"pearls into your chest at the guild's hall ({hud.TalkTitle}: {hud.TalkText})");
        hud.EndTalk();
        Check(city.ChestOf("Dax", tp) is null, "it's yours, not the guildmaster's");
        // Off the rolls: no chest there, but what was in it keeps, and is there again on coming back.
        theirs.Guild.Clear();
        main.TendLandForTest();
        Check(Later().SequenceEqual([mp]) && city.ChestOf(me, tp)?.GetValueOrDefault("pearl") == 2, "off its rolls there's no chest for you there, and what was in it keeps");
        theirs.Guild.Add(me);
        main.OpenChestForTest(tp);
        Check(hud.Choose("Take out 2 Pearl") && p.Pack.Count("pearl") == 2, "back on the rolls, it's all there");
        hud.EndTalk();
        p.Pack.Take("pearl", 2);

        // A hold in the Hells.
        hells.Holds.Add(new HellHold { Level = 2, Name = "The Test Hold" });
        Check(Later().Contains(HeroChests.HoldPlace(2)) && main.ChestWhere(HeroChests.HoldPlace(2)).Contains("The Test Hold"), $"a hold in the Hells has one too ({main.ChestWhere(HeroChests.HoldPlace(2))})");

        // As it was.
        foreach (var place in new[] { gp, mp, tp, HeroChests.HoldPlace(2) })
        {
            city.Chests.Remove(HeroChests.Key(me, place));
            book.Chests.Remove(place);
        }
        city.Halls.Clear();
        foreach (var (key, h) in was.Halls) city.Halls[key] = h;
        hells.Holds.Clear();
        hells.Holds.AddRange(was.Holds);
        (book.House, record.Standing, p.Crowns) = (was.House, was.Item2, was.Item3);
        main.TendLandForTest();
    }
}
