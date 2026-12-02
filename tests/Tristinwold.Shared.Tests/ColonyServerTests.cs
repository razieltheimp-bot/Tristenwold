using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>A colony founded on the shared world goes up on the server, and stays.</summary>
public class ColonyServerTests
{
    static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    static async Task<SyncResponse> Post(HttpClient http, string path, string json)
    {
        var res = await http.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        return JsonSerializer.Deserialize<SyncResponse>(await res.Content.ReadAsStringAsync(), Wire.Options)!;
    }

    /// <summary>The hall a game founds, made just as FoundHall makes it, from the game's own copy of the city.</summary>
    static Hall AsTheGameFounds(CityEconomy seen, string company, float x, float z)
    {
        var number = seen.NextColony(company);
        return new Hall { Owner = company, Hero = company, Kind = HallKind.Colony, Name = Halls.ColonyName(company, number), X = x, Z = z, Number = number };
    }

    [Fact]
    public async Task A_colony_founded_over_https_is_in_every_city_the_server_sends_after()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 7);
        var host = new SharedWorldHost(core, () => { });
        var port = FreePort();
        using var gateway = new HttpGateway(host, $"http://127.0.0.1:{port}/");
        gateway.Start();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };

        var joined = await Post(http, "/v1/join", Wire.Encode(new Hello("Hiese", "", Wire.ProtocolVersion, ["Hiese"], Knows: [Wire.ChatFeature])));
        var seen = joined.Messages.OfType<CitySnapshot>().Single().City;
        // Something else changed the city a moment before: a snapshot without the colony waits in Hiese's mailbox.
        core.City.Apply(CityAction.Sold("herring", 3));
        core.Handle("Hiese", new CityTrade(CityAction.Sold("herring", 3)));
        host.Tick();

        var hall = AsTheGameFounds(seen, "Hiese", 2400.5f, -1800.25f);
        seen.Apply(CityAction.HallFound(hall)); // the game has it at once
        var first = await Post(http, "/v1/sync", JsonSerializer.Serialize(new SyncRequest(joined.Session!, [new CityTrade(CityAction.HallFound(hall))]), Wire.Options));
        Assert.True(core.City.Halls.ContainsKey(hall.Key), "the server took the colony");
        host.Tick();
        var second = await Post(http, "/v1/sync", JsonSerializer.Serialize(new SyncRequest(joined.Session!, []), Wire.Options));
        // What a game saw on the live server: the very sync that carried the founding brought back a city made before it.
        Assert.Contains(first.Messages.OfType<CitySnapshot>(), c => !c.City.Halls.ContainsKey(hall.Key));
        var latest = first.Messages.Concat(second.Messages).OfType<CitySnapshot>().Last().City;
        Assert.True(latest.Halls.ContainsKey(hall.Key), "the city the server sends after has it");
        Assert.Equal("Hiese's Colony", latest.Halls[hall.Key].Name);
        Assert.Contains(joined.Messages.OfType<Welcome>().Single().Flags, f => f == Wire.HallFeature);

        // Kept by the game whatever comes in: the stale city leaves it standing, the fresh one has it.
        var book = new HallBook();
        book.Founded(hall, 800);
        var stale = first.Messages.OfType<CitySnapshot>().First(c => !c.City.Halls.ContainsKey(hall.Key)).City;
        Assert.Equal(HallFate.Waiting, Assert.Single(book.Check(stale, "Hiese", _ => true)).Fate);
        Assert.Equal(HallFate.Standing, Assert.Single(book.Check(latest, "Hiese", _ => false)).Fate);
    }

    [Fact]
    public void A_colony_the_server_will_not_take_is_refused_out_loud_and_only_a_founder_puts_one_back()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 8);
        core.Connect(new Hello("Hiese", "", Wire.ProtocolVersion, ["Hiese"]));
        core.Connect(new Hello("Mira", "", Wire.ProtocolVersion, ["Mira"]));
        core.Handle("Mira", new CityTrade(CityAction.HallFound(new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Chapel, Name = "Mira's Chapel", X = 600, Z = 600 })));
        var crowded = AsTheGameFounds(core.City, "Hiese", 620, 600);
        var said = core.Handle("Hiese", new CityTrade(CityAction.HallFound(crowded)));
        Assert.False(core.City.Halls.ContainsKey(crowded.Key));
        Assert.Contains(said, o => o.To == "Hiese" && o.Message is Notice { Kind: NoticeKind.Error } n && n.Text.Contains("Mira's Chapel is too near"));

        var lost = AsTheGameFounds(core.City, "Hiese", 3000, 3000);
        lost.Members = 5;
        Assert.Contains(core.Handle("Mira", new CityTrade(CityAction.HallRestore(lost))), o => o.Message is Notice { Kind: NoticeKind.Error });
        Assert.False(core.City.Halls.ContainsKey(lost.Key));
        core.Handle("Hiese", new CityTrade(CityAction.HallRestore(lost)));
        Assert.Equal(5, core.City.Halls[lost.Key].Members);
        Assert.Empty(core.Handle("Hiese", new CityTrade(CityAction.HallFound(lost)))); // sent twice (a sync tried again): no fuss
    }
}
