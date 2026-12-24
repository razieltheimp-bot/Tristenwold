using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// A council seat on the shared world stays the hero's: a city that comes in without it (made before the server had
    /// it, or after the server lost it) doesn't take it away, and it's claimed back; a seat the council voted away or a
    /// deviant took is left as the city has it. And what was done to the city while the server couldn't be reached is
    /// written beside the save, and taken away again once the server has it.
    /// </summary>
    async Task SeatNetTest()
    {
        var (p, hud) = (main.PlayerNode, main.HudNode);
        await Frames(5);
        var town = ReputationBook.Capital;
        var me = p.Company;

        // The server as the game would find it: everything sent to it done to its city, and its city sent back.
        var server = (CitySnapshot)Wire.Decode(Wire.Encode(new CitySnapshot(main.Economy, 0)));
        server.City.CouncilOf(town).Heroes.Remove(me);
        server.City.CouncilOf(town).Warlord = null;
        var link = new TestLink { Status = ClientStatus.Connected };
        var done = 0;
        CitySnapshot ServerWord()
        {
            foreach (var t in link.Sent.Skip(done).OfType<CityTrade>()) server.City.Apply(t.Action);
            done = link.Sent.Count;
            return (CitySnapshot)Wire.Decode(Wire.Encode(server));
        }
        int Asked() => link.Sent.OfType<CityTrade>().Count(t => t.Action.Kind == "council_seat" && t.Action.Town == town);
        bool Seated() => main.Economy.CouncilOf(town).Heroes.Contains(me);
        main.UseLinkForTest(link);
        main.TakeCityForTest(ServerWord());
        Check(!Seated() && !main.OwnSeatsForTest.Seats.Any(s => s.Town == town), "no seat to begin with");

        var stale = (CitySnapshot)Wire.Decode(Wire.Encode(server)); // a word made before the server has the seat
        main.TakeSeatForTest(town);
        Check(Seated() && Asked() == 1 && main.OwnSeatsForTest.Seats.Any(s => s.Town == town), "a seat taken goes to the server, and into the hero's own book");
        main.TakeCityForTest(stale);
        Check(Seated() && Asked() == 1, "a city made before the server had it leaves the hero seated, and isn't asked twice");
        main.TakeCityForTest(ServerWord());
        Check(Seated() && server.City.CouncilOf(town).Heroes.Contains(me), "the server has it, and the game sees the server has it");

        // The server loses it (back from an older save, say): it's claimed back.
        server.City.CouncilOf(town).Heroes.Remove(me);
        main.OverdueSeatsForTest();
        main.TakeCityForTest(ServerWord());
        Check(Seated() && Asked() == 2, $"a city that's lost the seat doesn't take it from the hero: it's claimed back (asked {Asked()})");
        Check(hud.Heard("being claimed back"), "and the hero's told");
        main.TakeCityForTest(ServerWord());
        Check(Seated() && server.City.CouncilOf(town).Heroes.Contains(me), "and the server has it again");

        // Voted off by the council: that's the council's word, and it stands.
        server.City.CouncilOf(town).Heroes.Remove(me);
        server.City.CouncilOf(town).VotedOff.Add(me);
        main.OverdueSeatsForTest();
        main.TakeCityForTest(ServerWord());
        Check(!Seated() && Asked() == 2 && !main.OwnSeatsForTest.Seats.Any(s => s.Town == town), $"a seat the council voted away isn't claimed back (asked {Asked()})");
        Check(hud.Heard("voted you off"), "and the hero's told that too");

        // Asked for again, and given; then a deviant throws them off: the seat waits for the deviant to fall.
        main.TakeSeatForTest(town);
        main.TakeCityForTest(ServerWord());
        Check(Seated() && !server.City.CouncilOf(town).VotedOff.Contains(me), "asked for again, it's theirs again");
        server.City.CouncilOf(town).Heroes.Remove(me);
        server.City.CouncilOf("s:0:0").Warlord = new Warlord { Id = "test-lord", Name = "Grash", Rules = true, Thrown = { [town] = [me] } };
        main.OverdueSeatsForTest();
        var asked = Asked();
        main.TakeCityForTest(ServerWord());
        Check(!Seated() && Asked() == asked && main.OwnSeatsForTest.Seats.Any(s => s.Town == town), "thrown off by a deviant, the seat isn't claimed back, but it's still in the book");
        server.City.CouncilOf("s:0:0").Warlord = null;
        server.City.CouncilOf(town).Heroes.Add(me);
        main.TakeCityForTest(ServerWord());
        Check(Seated(), "and it's theirs again when the deviant's gone");

        // Another world's seats are left alone on this one.
        main.OwnSeatsForTest.Taken("s:9:9", "Elsewhere", "another.server:7777");
        asked = link.Sent.Count;
        main.OverdueSeatsForTest();
        main.TakeCityForTest(ServerWord());
        Check(link.Sent.Count == asked && !main.Economy.CouncilOf("s:9:9").Heroes.Contains(me), "a seat held on another server isn't claimed on this one");
        main.OwnSeatsForTest.Seats.RemoveAll(s => s.Town == "s:9:9");

        // What's done to the city while the server can't be reached is written beside the save.
        main.Save();
        Check(main.UnsentKeptForTest is null, "with the server up to date, nothing's kept beside the save");
        main.UnsharedForTest(); // the link's up, the server's city not in yet
        main.DoCity(CityAction.CouncilSeat("s:1:1", me));
        var json = main.Save();
        var kept = main.UnsentKeptForTest;
        Check(main.HeldForServerForTest == 1 && kept is { Actions.Count: 1 } && kept.Actions[0] is { Kind: "council_seat", Town: "s:1:1" } && kept.Local == UnsentBook.Mark(json),
            $"something done before the server's word is kept beside the save ({kept?.Actions.Count})");
        Check(kept is not null && UnsentBook.Resume(kept, kept.Server, false, null, json).Actions.Count == 1 && UnsentBook.Resume(kept, "another.server:7777", false, null, json).Actions.Count == 0,
            "and would be taken up again on this server, with this save, and no other");
        main.TakeCityForTest(ServerWord()); // the server's first word: what was held goes with it
        main.TakeCityForTest(ServerWord());
        main.Save();
        Check(main.HeldForServerForTest == 0 && main.UnsentKeptForTest is null && server.City.CouncilOf("s:1:1").Heroes.Contains(me), "once the server has it, the note beside the save is gone");

        // The link drops with something on its way: kept at the next save, and let go when the link has got it away.
        var late = new CityTrade(CityAction.CouncilSeat("s:2:2", me));
        link.Waiting.Add(late);
        main.Save();
        Check(main.UnsentKeptForTest is null, "a message given to a link that's up is on its way, and isn't kept");
        link.Status = ClientStatus.Disconnected;
        main.Save();
        Check(main.UnsentKeptForTest is { Actions.Count: 1 } down && down.Actions[0].Town == "s:2:2", "with the link down, what it hasn't sent is kept beside the save");
        link.Status = ClientStatus.Connected;
        link.Waiting.Clear();
        main.TendUnsentForTest();
        Check(main.UnsentKeptForTest is null, "and let go once the link's back and has sent it");

        // Logged in: the server's given the save without the city (its own, and most of the save), and the game still
        // knows when the server has it, though that copy is never the text on the device.
        main.AccountForTest("selftest");
        link.Sent.Clear();
        main.Economy.Renown += 7;
        var whole = main.Save();
        var sentSave = link.Sent.OfType<SaveProgress>().LastOrDefault();
        Check(sentSave is not null && sentSave.Save.Length * 2 < whole.Length && !sentSave.Save.Contains('\n')
            && CompanySave.FromJson(sentSave.Save) is { City: null } slim && slim.CityRenown == main.Economy.Renown && CompanySave.FromJson(whole).City is not null,
            $"a logged-in character's save goes to the server without the city, and keeps what the Exchange thinks of them ({sentSave?.Save.Length} characters against {whole.Length} on the device)");
        Check(main.UnsentKeptForTest is { Sent.Length: > 0 } onWay && onWay.Sent != onWay.Local, "till the server's known to have it, that's noted beside the save");
        main.TendUnsentForTest(); // nothing waiting on the link: it's got away
        main.Save();
        Check(main.UnsentKeptForTest is null, "and once it has, nothing's kept beside the save");
        // A server that can't take a save that size: the game's told, once, and doesn't take the save for delivered.
        main.Economy.Renown += 1;
        main.Save();
        var tooBig = link.Sent.OfType<SaveProgress>().Last();
        link.Waiting.Add(tooBig); // given up on, and still counted as unsent till the game's told
        main.TendUnsentForTest();
        main.LinkRefusedForTest(tooBig);
        link.Waiting.Clear();
        main.TendUnsentForTest();
        Check(main.UnsentKeptForTest is not null && hud.Heard("can't keep a save"), "a save the server can't take isn't taken for delivered, and the hero's told");
        main.Economy.Renown -= 8;
        main.AccountForTest(null);
        main.Save();
        Check(main.UnsentKeptForTest is null, "with no account again, nothing's owed the server");

        main.Economy.CouncilOf(town).Heroes.Remove(me);
        main.OwnSeatsForTest.Seats.Clear();
        main.UseLinkForTest(null);
    }
}
