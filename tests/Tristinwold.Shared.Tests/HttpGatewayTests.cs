using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>The HTTP path browser clients use: join once, then sync every second.</summary>
public class HttpGatewayTests
{
    static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    static async Task<(HttpStatusCode Status, SyncResponse Body)> Post(HttpClient http, string path, string json)
    {
        var res = await http.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));
        var body = JsonSerializer.Deserialize<SyncResponse>(await res.Content.ReadAsStringAsync(), Wire.Options)!;
        return (res.StatusCode, body);
    }

    static string Join(string player, string password = "") =>
        Wire.Encode(new Hello(player, password, Wire.ProtocolVersion, [$"{player}-A", $"{player}-B", $"{player}-C"]));

    static string Sync(string session, params Message[] messages) =>
        JsonSerializer.Serialize(new SyncRequest(session, [.. messages]), Wire.Options);

    [Fact]
    public async Task Two_companies_join_talk_and_take_contracts_over_http()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 1);
        var host = new SharedWorldHost(core, () => { });
        var port = FreePort();
        using var gateway = new HttpGateway(host, $"http://127.0.0.1:{port}/");
        gateway.Start();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };

        var (s1, joe) = await Post(http, "/v1/join", Join("Joe"));
        var (_, mira) = await Post(http, "/v1/join", Join("Mira"));
        Assert.Equal(HttpStatusCode.OK, s1);
        Assert.NotNull(joe.Session);
        Assert.Contains(joe.Messages, m => m is Welcome);
        Assert.Contains(joe.Messages, m => m is Board);

        await Post(http, "/v1/sync", Sync(joe.Session!, new Say("Meet at the Bannered Mare."), new ClaimContract("brother")));
        var (_, miraSync) = await Post(http, "/v1/sync", Sync(mira.Session!));
        Assert.Contains(miraSync.Messages, m => m is Notice { Kind: NoticeKind.Chat, From: "Joe" } n && n.Text.Contains("Bannered Mare"));
        Assert.Contains(miraSync.Messages, m => m is Board b && b.Contracts.Any(c => c.Id == "brother" && c.ClaimedBy == "Joe"));

        // A phone's hero walking by reaches the PC's game on its next sync.
        await Post(http, "/v1/sync", Sync(mira.Session!, new Moved("Wizard", null, "Mira", 4, 0, 2, 0.3f, 3.8f, null, 0)));
        var (_, joeSync) = await Post(http, "/v1/sync", Sync(joe.Session!));
        Assert.Contains(joeSync.Messages, m => m is Seen { Player: "Mira", Where.Look: "Wizard" });

        var (expired, _) = await Post(http, "/v1/sync", Sync("not-a-session"));
        Assert.Equal(HttpStatusCode.Unauthorized, expired);

        // A game that stops syncing is logged out.
        gateway.ExpireIdle(DateTime.UtcNow + HttpGateway.SessionTimeout + TimeSpan.FromSeconds(1));
        Assert.Empty(core.Online);
        var (afterExpiry, _) = await Post(http, "/v1/sync", Sync(joe.Session!));
        Assert.Equal(HttpStatusCode.Unauthorized, afterExpiry);
    }

    /// <summary>Counts the syncs a client makes.</summary>
    sealed class Counting() : DelegatingHandler(new HttpClientHandler())
    {
        public int Syncs;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/v1/sync") == true) Interlocked.Increment(ref Syncs);
            return base.SendAsync(request, ct);
        }
    }

    [Fact]
    public async Task An_idle_game_syncs_slowly_but_says_things_at_once()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 1);
        var port = FreePort();
        using var gateway = new HttpGateway(new SharedWorldHost(core, () => { }), $"http://127.0.0.1:{port}/");
        gateway.Start();
        var counting = new Counting();
        using var game = new HttpGameClient($"http://127.0.0.1:{port}/", () => new Hello("Joe", "", Wire.ProtocolVersion, ["Joe"]), counting)
        { Interval = TimeSpan.FromMilliseconds(50), IdleInterval = TimeSpan.FromSeconds(3) };
        IGameLink link = game;
        link.Pace(false);
        game.Start();
        for (var i = 0; i < 100 && game.Status != ClientStatus.Connected; i++) await Task.Delay(50);
        Assert.Equal(ClientStatus.Connected, game.Status);

        // Idle, with only positions to tell: a sync or two in a second and a half, not thirty.
        await Task.Delay(200);
        var idleFrom = counting.Syncs;
        for (var i = 0; i < 15; i++) { game.Send(new Moved("Knight", null, "Joe", i, 0, 0, 0, 1, null, 0)); await Task.Delay(100); }
        Assert.InRange(counting.Syncs - idleFrom, 0, 2);

        // A word to the others goes out at once, idle or not.
        var before = counting.Syncs;
        game.Send(new Say("Anyone about?"));
        for (var i = 0; i < 20 && counting.Syncs == before; i++) await Task.Delay(25);
        Assert.True(counting.Syncs > before, "the word went out within half a second");

        // Busy (another hero about, a fight on): quick syncs again, at once.
        await Task.Delay(150);
        var busyFrom = counting.Syncs;
        link.Pace(true);
        await Task.Delay(1000);
        Assert.True(counting.Syncs - busyFrom >= 8, $"busy, it syncs quickly ({counting.Syncs - busyFrom} in a second)");
    }

    [Fact]
    public async Task A_rejected_join_says_why()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { Password = "ring" }, seed: 2);
        var port = FreePort();
        using var gateway = new HttpGateway(new SharedWorldHost(core, () => { }), $"http://127.0.0.1:{port}/");
        gateway.Start();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };

        var (status, body) = await Post(http, "/v1/join", Join("Joe", "wrong"));
        Assert.Equal(HttpStatusCode.Forbidden, status);
        Assert.Null(body.Session);
        Assert.Contains("password", Assert.IsType<Rejected>(Assert.Single(body.Messages)).Reason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_phone_over_https_and_a_pc_over_tcp_share_the_world()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 1);
        var host = new SharedWorldHost(core, () => { });
        var httpPort = FreePort();
        using var gateway = new HttpGateway(host, $"http://127.0.0.1:{httpPort}/");
        gateway.Start();
        var tcpPort = FreePort();
        using var server = new TcpListener(IPAddress.Loopback, tcpPort);
        server.Start();
        _ = Task.Run(async () =>
        {
            while (true)
            {
                var tcp = await server.AcceptTcpClientAsync();
                _ = Task.Run(async () =>
                {
                    var conn = new LineConnection(tcp.GetStream());
                    var hello = (Hello)(await conn.ReadAsync(CancellationToken.None))!;
                    var player = host.Join(hello, new Sink(conn));
                    while (player is not null && await conn.ReadAsync(CancellationToken.None) is { } m) host.Receive(player, m);
                });
            }
        });

        Hello Hi(string who, string password = "") => new(who, password, Wire.ProtocolVersion, [who]);
        using var phone = IGameLink.Open($"http://127.0.0.1:{httpPort}", () => Hi("Mira"));
        using var pc = IGameLink.Open($"127.0.0.1:{tcpPort}", () => Hi("Joe"));
        Assert.IsType<HttpGameClient>(phone);
        Assert.IsType<GameClient>(pc);
        phone.Start();
        pc.Start();

        async Task<T> Next<T>(IGameLink link, Func<T, bool>? match = null) where T : Message
        {
            for (var i = 0; i < 200; i++)
            {
                while (link.TryReceive(out var m)) if (m is T t && (match?.Invoke(t) ?? true)) return t;
                await Task.Delay(25);
            }
            throw new TimeoutException($"no {typeof(T).Name}");
        }

        await Next<Welcome>(phone);
        await Next<Welcome>(pc);
        Assert.Equal(ClientStatus.Connected, phone.Status);
        phone.Send(new Say("Typed on a phone."));
        var heard = await Next<Notice>(pc, n => n.Kind == NoticeKind.Chat);
        Assert.Equal("Mira", heard.From);
        pc.Send(new Say("Heard you."));
        Assert.Equal("Joe", (await Next<Notice>(phone, n => n.Kind == NoticeKind.Chat && n.From == "Joe")).From);
    }

    /// <summary>Lets every request through to the server, but loses the answer to the first sync that says anything: the game sees a link that hung.</summary>
    sealed class LosesAnAnswer() : DelegatingHandler(new HttpClientHandler())
    {
        public int Lost;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var saying = request.RequestUri?.AbsolutePath.EndsWith("/v1/sync") == true && (await request.Content!.ReadAsStringAsync(ct)).Contains("Is anyone there");
            var answer = await base.SendAsync(request, ct);
            if (!saying || Interlocked.Exchange(ref Lost, 1) != 0) return answer;
            answer.Dispose();
            throw new HttpRequestException("the answer never came");
        }
    }

    [Fact]
    public async Task What_a_game_sends_again_after_giving_up_on_an_answer_is_taken_once()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 1);
        var host = new SharedWorldHost(core, () => { });
        var port = FreePort();
        using var gateway = new HttpGateway(host, $"http://127.0.0.1:{port}/");
        gateway.Start();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
        var (_, mira) = await Post(http, "/v1/join", Join("Mira"));

        // By hand: the same numbered messages sent twice, with one more behind them the second time.
        var (_, joe) = await Post(http, "/v1/join", Join("Joe"));
        string Numbered(string session, string run, params (long N, Message M)[] said) =>
            JsonSerializer.Serialize(new SyncRequest(session, [.. said.Select(x => x.M)], run, [.. said.Select(x => x.N)]), Wire.Options);
        await Post(http, "/v1/sync", Numbered(joe.Session!, "run-a", (1, new Say("One.")), (2, new Say("Two."))));
        var (_, joeAgain) = await Post(http, "/v1/join", Join("Joe")); // it gave up waiting, and joined again
        await Post(http, "/v1/sync", Numbered(joeAgain.Session!, "run-a", (1, new Say("One.")), (2, new Say("Two.")), (3, new Say("Three."))));
        var (_, heard) = await Post(http, "/v1/sync", Sync(mira.Session!));
        var lines = heard.Messages.OfType<Notice>().Where(n => n is { Kind: NoticeKind.Chat, From: "Joe" }).Select(n => n.Text).ToList();
        Assert.Equal(["One.", "Two.", "Three."], lines);

        // The game started again counts from one again, and is heard.
        await Post(http, "/v1/sync", Numbered(joeAgain.Session!, "run-b", (1, new Say("A new day."))));
        // An older game sends no numbers: everything it says is taken, as before. (Another hero's: five lines in ten seconds is all one may say.)
        var (_, odo) = await Post(http, "/v1/join", Join("Odo"));
        await Post(http, "/v1/sync", Sync(odo.Session!, new Say("Plain."), new Say("Plain.")));
        (_, heard) = await Post(http, "/v1/sync", Sync(mira.Session!));
        lines = [.. heard.Messages.OfType<Notice>().Where(n => n is { Kind: NoticeKind.Chat, From: "Joe" or "Odo" }).Select(n => n.Text)];
        Assert.Equal(["A new day.", "Plain.", "Plain."], lines);

        // The game itself: the server takes what it said, the answer is lost, it joins again and says it again. Heard once.
        var losing = new LosesAnAnswer();
        using var game = new HttpGameClient($"http://127.0.0.1:{port}/", () => new Hello("Bram", "", Wire.ProtocolVersion, ["Bram"]), losing)
        { Interval = TimeSpan.FromMilliseconds(50) };
        game.Start();
        for (var i = 0; i < 100 && game.Status != ClientStatus.Connected; i++) await Task.Delay(50);
        Assert.Equal(ClientStatus.Connected, game.Status);
        game.Send(new Say("Is anyone there?"));
        for (var i = 0; i < 200 && (losing.Lost == 0 || game.Unsent.Count > 0 || game.Status != ClientStatus.Connected); i++) await Task.Delay(50);
        Assert.Equal(1, losing.Lost);
        Assert.Empty(game.Unsent);
        (_, heard) = await Post(http, "/v1/sync", Sync(mira.Session!));
        Assert.Single(heard.Messages.OfType<Notice>(), n => n is { Kind: NoticeKind.Chat, From: "Bram" });
    }

    [Fact]
    public void The_world_is_written_every_few_seconds_not_at_every_change()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false }, seed: 1);
        var saves = 0;
        var host = new SharedWorldHost(core, () => saves++);
        core.Dirty = true;
        host.Tick();
        Assert.Equal(1, saves); // the first change is written at once
        for (var i = 0; i < 20; i++) { core.Dirty = true; host.Tick(); }
        Assert.Equal(1, saves); // the next ones wait their turn
        Assert.True(core.Dirty);
        host.SaveNow(); // stopping the server writes whatever's waiting
        Assert.Equal(2, saves);
        Assert.False(core.Dirty);

        var eager = new SharedWorldHost(core, () => saves++) { SaveEvery = TimeSpan.Zero };
        for (var i = 0; i < 3; i++) { core.Dirty = true; eager.Tick(); }
        Assert.Equal(5, saves);
    }

    [Fact]
    public async Task A_wrong_password_over_https_is_turned_away()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, Password = "secret" }, seed: 1);
        var host = new SharedWorldHost(core, () => { });
        var port = FreePort();
        using var gateway = new HttpGateway(host, $"http://127.0.0.1:{port}/");
        gateway.Start();
        using var phone = new HttpGameClient($"http://127.0.0.1:{port}/", () => new Hello("Mira", "guess", Wire.ProtocolVersion, ["Mira"]));
        phone.Start();
        for (var i = 0; i < 200 && phone.Status != ClientStatus.Rejected; i++) await Task.Delay(25);
        Assert.Equal(ClientStatus.Rejected, phone.Status);
        Assert.True(phone.TryReceive(out var m) && m is Rejected);
    }

    sealed class Sink(LineConnection conn) : IClientSink
    {
        public void Send(Message message) => _ = conn.WriteAsync(message, CancellationToken.None);
    }
}
