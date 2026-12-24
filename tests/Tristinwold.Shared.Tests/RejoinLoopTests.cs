using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Tristinwold.Shared;

namespace Tristinwold.Shared.Tests;

/// <summary>
/// A game whose save had outgrown what the server took joined, was dropped without a word, and joined again, once a
/// second, for days (Vann-Magus, December 2026): each login over its own last session, and a line in the server's log
/// each time. These hold the three things that made it: what the server takes and says, what the game's link does when
/// it's turned away, and what the log says of a game that keeps coming back.
/// </summary>
public class RejoinLoopTests
{
    static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    static ServerCore Core() => new(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 1);

    static Hello Hello(string player) => new(player, "", Wire.ProtocolVersion, [player]);

    static async Task<bool> Until(Func<bool> done, double seconds = 8)
    {
        for (var t = 0.0; t < seconds; t += 0.05)
        {
            if (done()) return true;
            await Task.Delay(50);
        }
        return done();
    }

    /// <summary>A server of the test's own making: every request goes to <see cref="Answer"/>, and joins and syncs are counted.</summary>
    sealed class FakeServer(IReadOnlyList<string> flags) : HttpMessageHandler
    {
        public int Joins, Syncs, LargestBody;
        public readonly List<Message> Taken = [];
        /// <summary>What to say to a sync, given its body and its messages: null takes it.</summary>
        public Func<string, List<Message>, HttpStatusCode?> Answer = (_, _) => null;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = await request.Content!.ReadAsStringAsync(ct);
            lock (Taken) LargestBody = Math.Max(LargestBody, Encoding.UTF8.GetByteCount(body));
            if (request.RequestUri!.AbsolutePath.EndsWith("/v1/join"))
            {
                Interlocked.Increment(ref Joins);
                return Reply(HttpStatusCode.OK, new SyncResponse("s" + Joins, [new Welcome("Magus", "test", flags)]));
            }
            Interlocked.Increment(ref Syncs);
            var sync = JsonSerializer.Deserialize<SyncRequest>(body, Wire.Options)!;
            var messages = sync.Messages ?? [];
            if (Answer(body, messages) is { } no) return Reply(no, new SyncResponse(null, [], no == HttpStatusCode.BadRequest ? "bad json: the test's own" : "no"));
            lock (Taken) Taken.AddRange(messages);
            return Reply(HttpStatusCode.OK, new SyncResponse(sync.Session, []));
        }

        static HttpResponseMessage Reply(HttpStatusCode code, SyncResponse body) =>
            new(code) { Content = new StringContent(JsonSerializer.Serialize(body, Wire.Options), Encoding.UTF8, "application/json") };

        public List<Message> Got { get { lock (Taken) return [.. Taken]; } }
    }

    static HttpGameClient Game(FakeServer server) =>
        new("http://test.invalid/", () => Hello("Magus"), server) { Interval = TimeSpan.FromMilliseconds(30), IdleInterval = TimeSpan.FromMilliseconds(30) };

    static SaveProgress Save(int bytes, char fill = 'x') => new(new string(fill, bytes), 0, "");

    [Fact]
    public async Task A_save_over_the_old_limit_goes_through_to_a_server_that_says_it_takes_it()
    {
        var log = new List<string>();
        var port = FreePort();
        using var gateway = new HttpGateway(new SharedWorldHost(Core(), () => { }, log: l => { lock (log) log.Add(l); }), $"http://127.0.0.1:{port}/");
        gateway.Start();
        using var game = new HttpGameClient($"http://127.0.0.1:{port}/", () => Hello("Magus")) { Interval = TimeSpan.FromMilliseconds(50), IdleInterval = TimeSpan.FromMilliseconds(50) };
        game.Start();
        Assert.True(await Until(() => game.Status == ClientStatus.Connected), "joined");

        game.Send(Save(5 * 1024 * 1024)); // more than a server took before, and what set Vann-Magus's game joining over and over
        Assert.True(await Until(() => game.Unsent.Count == 0), "the server took it");
        await Task.Delay(1500); // long enough for the old loop to have joined again
        Assert.False(game.TryTakeRefused(out _));
        lock (log)
        {
            Assert.Single(log, l => l == "Magus joined.");
            Assert.DoesNotContain(log, l => l.Contains("joined again"));
        }
    }

    [Fact]
    public async Task A_request_too_large_for_the_server_is_answered_and_said_in_its_log_once()
    {
        var log = new List<string>();
        var port = FreePort();
        using var gateway = new HttpGateway(new SharedWorldHost(Core(), () => { }), $"http://127.0.0.1:{port}/", l => { lock (log) log.Add(l); });
        gateway.Start();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}/") };
        var huge = new string('x', Wire.MaxBodyBytes + 1024);

        for (var i = 0; i < 3; i++)
        {
            var res = await http.PostAsync("v1/sync", new StringContent(huge, Encoding.UTF8, "application/json"));
            Assert.Equal(HttpStatusCode.RequestEntityTooLarge, res.StatusCode); // told, not dropped without a word
        }
        lock (log) Assert.Single(log, l => l.StartsWith("Refused a request to /v1/sync"));
    }

    [Fact]
    public async Task A_message_too_large_for_the_server_is_never_sent_and_the_game_is_told()
    {
        var old = new FakeServer([]); // no flag: a server that stops at the old limit, and drops anything bigger unanswered
        using var game = Game(old);
        game.Start();
        Assert.True(await Until(() => game.Status == ClientStatus.Connected), "joined");

        var save = Save(Wire.OldMaxLineBytes + 1024);
        game.Send(new Say("before"));
        game.Send(save);
        game.Send(new Say("after"));
        Assert.Contains(save, game.Unsent); // not taken for delivered while the game hasn't been told

        Assert.True(await Until(() => old.Got.OfType<Say>().Count() == 2), "what the server can take still goes");
        Assert.True(game.TryTakeRefused(out var refused) && ReferenceEquals(refused, save), "the game's told which message was given up");
        Assert.Empty(game.Unsent);
        Assert.True(old.LargestBody < Wire.OldMaxLineBytes, $"nothing over the limit was ever sent (largest {old.LargestBody})");
        Assert.Equal(1, old.Joins);

        var big = new FakeServer([Wire.BigMessagesFeature]); // a server that says it takes more gets the same save
        using var second = Game(big);
        second.Start();
        second.Send(save);
        Assert.True(await Until(() => big.Got.Contains(save) || big.Got.OfType<SaveProgress>().Any()), "sent to a server that takes it");
        Assert.False(second.TryTakeRefused(out _));
    }

    [Fact]
    public async Task What_the_server_says_it_cannot_take_is_given_up_not_sent_for_ever()
    {
        var server = new FakeServer([Wire.BigMessagesFeature])
        {
            // Turns away any sync with the bad one in it, as a server does one it can't read.
            Answer = (_, messages) => messages.OfType<Say>().Any(s => s.Text == "poison") ? HttpStatusCode.BadRequest : null,
        };
        using var game = Game(server);
        game.Start();
        game.Send(new Say("one"));
        game.Send(new Say("poison"));
        game.Send(new Say("two"));

        Assert.True(await Until(() => server.Got.OfType<Say>().Select(s => s.Text).SequenceEqual(["one", "two"])), "the rest got through, in order");
        Assert.True(game.TryTakeRefused(out var refused) && refused is Say { Text: "poison" });
        Assert.Empty(game.Unsent);
        var syncs = server.Syncs;
        await Task.Delay(400);
        Assert.Equal(1, server.Joins); // and it never had to join again over it
        Assert.DoesNotContain(server.Got, m => m is Say { Text: "poison" });
        Assert.True(server.Syncs - syncs < 40, "it isn't hammering the server either");
    }

    [Fact]
    public async Task A_link_turned_away_after_every_join_waits_longer_each_time()
    {
        var server = new FakeServer([Wire.BigMessagesFeature]) { Answer = (_, _) => HttpStatusCode.InternalServerError };
        using var game = Game(server);
        game.Start();
        await Task.Delay(2600);
        // Joins at once, a second later, then two seconds after that: the wait used to start over at every join, and
        // this would have been a third by now, and a new one every second after.
        Assert.InRange(server.Joins, 1, 2);
    }

    [Fact]
    public async Task Only_the_newest_save_waiting_is_sent()
    {
        var down = true;
        var server = new FakeServer([Wire.BigMessagesFeature]) { Answer = (_, messages) => down && messages.Count > 0 ? HttpStatusCode.InternalServerError : null };
        using var game = Game(server);
        game.Start();
        Assert.True(await Until(() => game.Status == ClientStatus.Connected), "joined");
        foreach (var fill in "abc") game.Send(Save(1000, fill)); // three saves while nothing's getting through
        game.Send(new Say("kept"));
        await Task.Delay(300);
        down = false;

        Assert.True(await Until(() => game.Unsent.Count == 0, 12), "sent once the server takes things again");
        var saves = server.Got.OfType<SaveProgress>().ToList();
        Assert.Single(saves);
        Assert.StartsWith("c", saves[0].Save);
        Assert.Contains(server.Got, m => m is Say { Text: "kept" });
    }

    [Fact]
    public async Task A_long_backlog_goes_in_several_syncs_not_one_too_large_to_take()
    {
        var server = new FakeServer([]);
        using var game = new HttpGameClient("http://test.invalid/", () => Hello("Magus"), server)
            { Interval = TimeSpan.FromMilliseconds(30), IdleInterval = TimeSpan.FromMilliseconds(30), SyncBudget = 200_000 };
        game.Start();
        var texts = Enumerable.Range(0, 20).Select(i => new string((char)('a' + i), 50_000)).ToList(); // a megabyte, all told
        foreach (var t in texts) game.Send(new Say(t));

        Assert.True(await Until(() => server.Got.OfType<Say>().Count() == 20), "all of it arrives");
        Assert.Equal(texts, server.Got.OfType<Say>().Select(s => s.Text));
        Assert.True(server.LargestBody < 300_000, $"no one sync carried much over the budget (largest {server.LargestBody})");
    }

    [Fact]
    public void A_game_that_keeps_joining_over_its_own_session_gets_a_line_a_minute_not_one_a_second()
    {
        var log = new List<string>();
        var now = new DateTime(2026, 12, 23, 12, 39, 0, DateTimeKind.Utc);
        var host = new SharedWorldHost(Core(), () => { }, log: log.Add) { Now = () => now };
        var sinks = new List<Sink>();
        for (var second = 0; second < 300; second++, now = now.AddSeconds(1))
        {
            sinks.Add(new Sink());
            Assert.Equal("Vann-Magus", host.Join(Hello("Vann-Magus"), sinks[^1]));
        }
        Assert.True(sinks.Take(299).All(s => s.Closed), "each login still takes the last one's place");
        var lines = log.Where(l => l.StartsWith("Vann-Magus")).ToList();
        Assert.InRange(lines.Count, 5, 10); // five minutes of it: a joined, three joined-agains, and a count each minute (it was 600 lines)
        Assert.Contains(lines, l => l.Contains("more times in the last minute"));

        // Left alone for a while, a login over an open session is an ordinary event again, and gets its line.
        now = now.AddMinutes(10);
        log.Clear();
        host.Join(Hello("Vann-Magus"), new Sink());
        Assert.Single(log, l => l.Contains("joined again") && l.Contains("older session was still open"));
    }

    sealed class Sink : IClientSink
    {
        public bool Closed;
        public void Send(Message message) { }
        public void Close() => Closed = true;
    }
}
