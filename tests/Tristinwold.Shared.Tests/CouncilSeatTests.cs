using System.Net;
using System.Net.Sockets;
using Tristinwold.Gameplay;

namespace Tristinwold.Shared.Tests;

/// <summary>
/// Two heroes on a real server, over HTTP the way the games talk to it: one takes a seat on a council the other rules,
/// sends raiders out from it, and is still at the table after, in the server's city and in what both games are sent.
/// </summary>
public class CouncilSeatTests
{
    const string Stag = "s:4:-5", Grey = "s:2:-5";

    static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    [Fact]
    public async Task A_seat_taken_beside_another_hero_stays_through_a_raid_and_every_snapshot_after()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 4);
        var city = core.City;
        foreach (var (id, name, x) in new[] { (Stag, "Stagrest", 1600.0), (Grey, "Greydeep", 1100.0) })
        {
            var m = new TownMarket { Id = id, Name = name, X = x, Z = -2000, Size = 0.3, Makes = [Good.Timber], Wants = [Good.Iron] };
            foreach (var g in Enum.GetValues<Good>()) m.Stock[g] = m.Usual(g);
            city.Roads.Know(m);
            city.Apply(CityAction.CouncilMet(id, name, [$"{id}/council0|Solveig", $"{id}/council1|Hesk", $"{id}/council2|Cael"]));
        }
        foreach (var id in city.CouncilOf(Stag).Members.Keys.ToList()) city.Apply(CityAction.CouncilFall(Stag, id));
        city.Apply(CityAction.CouncilSeat(Stag, "Vann-Tres"));
        Assert.Equal("Vann-Tres", city.CouncilOf(Stag).Ruler);

        var host = new SharedWorldHost(core, () => { });
        var port = FreePort();
        using var gateway = new HttpGateway(host, $"http://127.0.0.1:{port}/");
        gateway.Start();
        HttpGameClient Game(string who) => new($"http://127.0.0.1:{port}/", () => new Hello(who, "", Wire.ProtocolVersion, [who]))
            { Interval = TimeSpan.FromMilliseconds(30), IdleInterval = TimeSpan.FromMilliseconds(30) };
        using var rats = Game("Ratsbane");
        using var vann = Game("Vann-Tres");
        rats.Start();
        vann.Start();
        for (var i = 0; i < 200 && (rats.Status != ClientStatus.Connected || vann.Status != ClientStatus.Connected); i++) await Task.Delay(25);
        Assert.Equal(ClientStatus.Connected, rats.Status);

        var seen = new Dictionary<string, CitySnapshot?> { ["Ratsbane"] = null, ["Vann-Tres"] = null };
        // The server's clock runs hard the whole time, the way a busy server's does, while the games sync.
        using var stop = new CancellationTokenSource();
        var ticking = Task.Run(async () => { while (!stop.IsCancellationRequested) { host.Tick(); await Task.Delay(5); } });
        async Task Settle(int ms = 600)
        {
            for (var waited = 0; waited < ms; waited += 20)
            {
                await Task.Delay(20);
                while (rats.TryReceive(out var m)) if (m is CitySnapshot s) seen["Ratsbane"] = s;
                while (vann.TryReceive(out var m)) if (m is CitySnapshot s) seen["Vann-Tres"] = s;
            }
        }

        rats.Send(new CityTrade(CityAction.CouncilSeat(Stag, "Ratsbane")));
        await Settle();
        rats.Send(new CityTrade(CityAction.TownRaid(Stag, Grey, RaidAim.Supplies, "Ratsbane")));
        await Settle();
        // A day or two on, more snapshots: the seat's still there in every one.
        for (var i = 0; i < 3; i++) { rats.Send(new CityTrade(CityAction.Cargo(Good.Fish, 1))); await Settle(300); }
        stop.Cancel();
        await ticking;

        Assert.Contains("Ratsbane", core.City.CouncilOf(Stag).Heroes);
        Assert.Contains("Vann-Tres", core.City.CouncilOf(Stag).Heroes);
        Assert.Single(core.City.CouncilOf(Stag).Raids);
        foreach (var (who, snapshot) in seen)
        {
            Assert.NotNull(snapshot);
            Assert.Contains("Ratsbane", snapshot!.City.CouncilOf(Stag).Heroes);
            Assert.Single(snapshot.City.CouncilOf(Stag).Raids);
        }
    }

    [Fact]
    public void A_snapshot_sent_is_the_city_as_it_was_then_not_whatever_it_became()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false }, seed: 4);
        var frozen = SharedWorldHost.Frozen(new CitySnapshot(core.City, 0));
        core.City.CouncilOf(Stag).Heroes.Add("Later");
        Assert.DoesNotContain("Later", frozen.City.CouncilOf(Stag).Heroes);
    }
}

/// <summary>What a game's given its link while the server can't be reached is still the link's to report, and goes when the server's back.</summary>
public class UnsentLinkTests
{
    [Fact]
    public async Task What_the_link_could_not_send_is_reported_and_goes_when_the_server_is_back()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        using var game = new HttpGameClient($"http://127.0.0.1:{port}/", () => new Hello("Ratsbane", "", Wire.ProtocolVersion, ["Ratsbane"]))
            { Interval = TimeSpan.FromMilliseconds(30), IdleInterval = TimeSpan.FromMilliseconds(30) };
        game.Start();
        var seat = new CityTrade(CityAction.CouncilSeat("s:4:-5", "Ratsbane"));
        game.Send(seat);
        await Task.Delay(300); // nobody's listening: it can't have gone
        Assert.Contains(seat, game.Unsent);
        Assert.NotEqual(ClientStatus.Connected, game.Status);

        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 4);
        var host = new SharedWorldHost(core, () => { });
        using var gateway = new HttpGateway(host, $"http://127.0.0.1:{port}/");
        gateway.Start();
        for (var i = 0; i < 400 && (game.Status != ClientStatus.Connected || game.Unsent.Any(m => m is CityTrade)); i++) { host.Tick(); await Task.Delay(25); }
        Assert.Equal(ClientStatus.Connected, game.Status);
        Assert.DoesNotContain(seat, game.Unsent);
        Assert.Contains("Ratsbane", core.City.CouncilOf("s:4:-5").Heroes);
    }
}
