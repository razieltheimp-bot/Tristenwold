using System.Net;
using System.Net.Sockets;
using Tristinwold.Gameplay;

namespace Tristinwold.Shared.Tests;

/// <summary>
/// The chat: the world's lines to everyone and kept for those who join later, whispers to one player, a guild's lines to
/// its heroes only, the flood limit, muting from the console, and games too old for any of it still hearing the world.
/// Then two heroes on a real server over HTTP: talking, whispering, joining a guild, and seeing each other's pets.
/// </summary>
public class ChatTests
{
    DateTime _now = new(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);

    ServerCore Server() => new(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 9, clock: () => _now);

    static Hello Hi(string who, bool knows = true) => new(who, "", Wire.ProtocolVersion, [who], Knows: knows ? [Wire.ChatFeature] : null);

    static IEnumerable<Message> For(IEnumerable<Outgoing> outgoing, string player) =>
        outgoing.Where(o => o.To is null ? !player.Equals(o.Except, StringComparison.OrdinalIgnoreCase) : o.To.Equals(player, StringComparison.OrdinalIgnoreCase)).Select(o => o.Message);

    static Hall Monastery(string owner) => new() { Owner = owner, Hero = owner, Kind = HallKind.Monastery, Name = $"{owner}'s Monastery", X = 600, Z = 600 };

    [Fact]
    public void A_world_line_goes_to_everyone_and_is_there_for_whoever_joins_later()
    {
        var core = Server();
        Assert.Contains(Wire.ChatFeature, For(core.Connect(Hi("Mira")), "Mira").OfType<Welcome>().Single().Flags);
        core.Connect(Hi("Dax"));
        var said = core.Handle("Mira", new Say("  Anyone   for the\nNorthwood? "));
        var line = Assert.Single(For(said, "Dax").OfType<Chat>()).Line;
        Assert.Equal((ChatChannel.World, "Mira", "Anyone for the Northwood?"), (line.Channel, line.From, line.Text));
        Assert.Single(For(said, "Mira").OfType<Chat>()); // back to who said it, too

        var later = core.Connect(Hi("Bram"));
        var history = Assert.Single(For(later, "Bram").OfType<ChatHistory>());
        Assert.Equal("Anyone for the Northwood?", Assert.Single(history.Lines).Text);
    }

    [Fact]
    public void A_game_too_old_for_the_chat_still_hears_the_world_as_it_always_did_and_never_gets_what_it_cant_read()
    {
        var core = Server();
        core.Connect(Hi("Mira"));
        var old = core.Connect(Hi("Oldie", knows: false));
        Assert.Empty(For(old, "Oldie").OfType<ChatHistory>());
        var said = core.Handle("Mira", new Say("hello"));
        Assert.Empty(For(said, "Oldie").OfType<Chat>());
        var notice = Assert.Single(For(said, "Oldie").OfType<Notice>());
        Assert.Equal((NoticeKind.Chat, "hello", "Mira"), (notice.Kind, notice.Text, notice.From));
        // A whisper to them still reaches them, as a notice.
        Assert.Contains(For(core.Handle("Mira", new Whisper("oldie", "psst")), "Oldie").OfType<Notice>(), n => n.Text == "(whispers) psst");
    }

    [Fact]
    public void A_whisper_goes_to_one_player_and_back_to_who_sent_it_and_nobody_else()
    {
        var core = Server();
        foreach (var p in new[] { "Mira", "Dax", "Bram" }) core.Connect(Hi(p));
        var said = core.Handle("Mira", new Whisper("dax", "meet me at the docks"));
        var to = Assert.Single(For(said, "Dax").OfType<Chat>()).Line;
        Assert.Equal((ChatChannel.Whisper, "Mira", "Dax"), (to.Channel, to.From, to.To));
        Assert.Single(For(said, "Mira").OfType<Chat>());
        Assert.Empty(For(said, "Bram"));
        Assert.Empty(core.State.Chat); // whispers aren't kept

        Assert.Contains("Nobody called Ghost", Assert.Single(For(core.Handle("Mira", new Whisper("Ghost", "hi")), "Mira").OfType<Notice>()).Text, StringComparison.Ordinal);
        core.Disconnect("Bram");
        Assert.Contains("isn't on just now", Assert.Single(For(core.Handle("Mira", new Whisper("Bram", "hi")), "Mira").OfType<Notice>()).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_founders_second_hall_is_kept_apart_and_its_guild_talks_with_the_first()
    {
        var core = Server();
        foreach (var p in new[] { "Mira", "Dax", "Bram" }) core.Connect(Hi(p));
        var first = Monastery("Mira");
        core.Handle("Mira", new CityTrade(CityAction.HallFound(first)));
        var second = new Hall { Owner = "Mira", Hero = "Mira", Kind = HallKind.Monastery, Name = Halls.HallName("Mira", Halls.PlanOf(HallKind.Monastery), 2), X = 900, Z = 600, Number = 2 };
        core.Handle("Mira", new CityTrade(CityAction.HallFound(second)));
        Assert.Equal(2, core.City.HallsOf("Mira", HallKind.Monastery).Count());
        Assert.Equal(2, core.City.Halls[second.Key].Number);

        core.Handle("Dax", new CityTrade(CityAction.GuildJoin(second.Key, "Dax")));
        var said = core.Handle("Dax", new GuildSay("which hall tonight?"));
        Assert.Single(For(said, "Mira").OfType<Chat>()); // their guildmaster hears, though her own guild's her first hall
        Assert.Single(For(said, "Dax").OfType<Chat>());
        Assert.Empty(For(said, "Bram"));
        var answer = core.Handle("Mira", new GuildSay("the new one"));
        Assert.Single(For(answer, "Dax").OfType<Chat>());

        // Who stands watch at a hall is its founder's to say, and the server keeps it for everyone.
        Assert.Contains(Wire.ManyHallsFeature, For(core.Connect(Hi("Zed")), "Zed").OfType<Welcome>().Single().Flags);
        core.Handle("Dax", new CityTrade(CityAction.HallWatch(second.Key, ["Sneak|9"])));
        Assert.Empty(core.City.Halls[second.Key].Watch);
        core.Handle("Mira", new CityTrade(CityAction.HallWatch(second.Key, ["Brin|6"])));
        Assert.Equal(["Brin|6"], core.City.Halls[second.Key].Watch);
    }

    [Fact]
    public void A_guilds_lines_go_to_its_heroes_only_and_are_kept_for_them()
    {
        var core = Server();
        foreach (var p in new[] { "Mira", "Dax", "Bram" }) core.Connect(Hi(p));
        var hall = Monastery("Mira");
        core.City.Apply(CityAction.HallFound(hall));
        Assert.Contains("not in a guild", Assert.Single(For(core.Handle("Dax", new GuildSay("hi")), "Dax").OfType<Notice>()).Text, StringComparison.Ordinal);

        core.Handle("Dax", new CityTrade(CityAction.GuildJoin(hall.Key, "Dax")));
        Assert.Contains("Dax", core.City.Halls[hall.Key].Guild);
        var said = core.Handle("Dax", new GuildSay("training at dawn"));
        Assert.Equal("Mira's Monastery", Assert.Single(For(said, "Mira").OfType<Chat>()).Line.Guild);
        Assert.Single(For(said, "Dax").OfType<Chat>());
        Assert.Empty(For(said, "Bram"));

        core.Disconnect("Mira");
        Assert.Contains(Assert.Single(For(core.Connect(Hi("Mira")), "Mira").OfType<ChatHistory>()).Lines, l => l.Text == "training at dawn");
        core.Disconnect("Bram");
        Assert.DoesNotContain(Assert.Single(For(core.Connect(Hi("Bram")), "Bram").OfType<ChatHistory>()).Lines, l => l.Text == "training at dawn");
    }

    [Fact]
    public void Only_a_halls_founder_keeps_its_rolls_whatever_a_game_sends()
    {
        var core = Server();
        foreach (var p in new[] { "Mira", "Dax", "Bram" }) core.Connect(Hi(p));
        var hall = Monastery("Mira");
        core.City.Apply(CityAction.HallFound(hall));
        core.Handle("Mira", new CityTrade(CityAction.GuildDoors(hall.Key, false)));
        Assert.False(core.City.Halls[hall.Key].Open);

        core.Handle("Bram", new CityTrade(CityAction.GuildJoin(hall.Key, "Dax"))); // joining for someone else: no
        Assert.Empty(core.City.Halls[hall.Key].Asking);
        var asked = core.Handle("Dax", new CityTrade(CityAction.GuildJoin(hall.Key, "Dax")));
        Assert.Contains("Dax", core.City.Halls[hall.Key].Asking);
        Assert.Contains(For(asked, "Mira").OfType<Notice>(), n => n.Text.Contains("Dax asks to join", StringComparison.Ordinal));

        core.Handle("Dax", new CityTrade(CityAction.GuildAdmit(hall.Key, "Dax"))); // letting yourself in: no
        Assert.Empty(core.City.Halls[hall.Key].Guild);
        var admitted = core.Handle("Mira", new CityTrade(CityAction.GuildAdmit(hall.Key, "Dax")));
        Assert.Contains("Dax", core.City.Halls[hall.Key].Guild);
        Assert.Contains(For(admitted, "Dax").OfType<Notice>(), n => n.Text.Contains("let you into", StringComparison.Ordinal));

        core.Handle("Bram", new CityTrade(CityAction.GuildOut(hall.Key, "Dax"))); // turning out someone else's member: no
        Assert.Contains("Dax", core.City.Halls[hall.Key].Guild);
        core.Handle("Dax", new CityTrade(CityAction.GuildOut(hall.Key, "Dax"))); // leaving: yes
        Assert.Empty(core.City.Halls[hall.Key].Guild);
    }

    [Fact]
    public void Nobody_can_flood_the_chat_and_a_long_line_is_cut_short()
    {
        var core = Server();
        core.Connect(Hi("Mira"));
        core.Connect(Hi("Dax"));
        for (var i = 0; i < ServerCore.LinesPerSpell; i++) Assert.Single(For(core.Handle("Mira", new Say($"line {i}")), "Dax").OfType<Chat>());
        var flood = core.Handle("Mira", new Say("one too many"));
        Assert.Empty(For(flood, "Dax"));
        Assert.Contains("Slow down", Assert.Single(For(flood, "Mira").OfType<Notice>()).Text, StringComparison.Ordinal);
        _now += ServerCore.ChatSpell + TimeSpan.FromSeconds(1);
        var said = Assert.Single(For(core.Handle("Mira", new Say(new string('a', 1000))), "Dax").OfType<Chat>());
        Assert.Equal(ServerCore.LongestLine, said.Line.Text.Length);
    }

    [Fact]
    public void Whoever_runs_the_server_reads_the_chat_mutes_a_player_and_speaks_on_it()
    {
        var core = Server();
        core.Connect(Hi("Mira"));
        core.Connect(Hi("Dax"));
        core.Handle("Mira", new Say("first"));
        Assert.Contains("Mira: first", core.Dm("chat").Reply, StringComparison.Ordinal);

        var (reply, told) = core.Dm("mute Mira 10");
        Assert.Contains("muted for 10 minutes", reply, StringComparison.Ordinal);
        Assert.Contains(For(told, "Mira").OfType<Notice>(), n => n.Text.Contains("muted you", StringComparison.Ordinal));
        var muted = core.Handle("Mira", new Say("can you hear me"));
        Assert.Empty(For(muted, "Dax"));
        Assert.Contains("muted", Assert.Single(For(muted, "Mira").OfType<Notice>()).Text, StringComparison.Ordinal);
        _now += TimeSpan.FromMinutes(11); // it wears off by itself
        Assert.Single(For(core.Handle("Mira", new Say("and now?")), "Dax").OfType<Chat>());
        core.Dm("mute Mira");
        core.Dm("unmute Mira");
        _now += TimeSpan.FromSeconds(20);
        Assert.Single(For(core.Handle("Mira", new Say("back")), "Dax").OfType<Chat>());

        var announced = core.Dm("say The server restarts at midnight.").Outgoing;
        Assert.Equal(ChatChannel.Server, Assert.Single(For(announced, "Dax").OfType<Chat>()).Line.Channel);
    }

    [Fact]
    public void The_chat_kept_stays_short_however_much_is_said()
    {
        var core = Server();
        core.Connect(Hi("Mira"));
        for (var i = 0; i < ServerCore.ChatKept + 20; i++) { core.Handle("Mira", new Say($"line {i}")); _now += TimeSpan.FromSeconds(3); }
        Assert.Equal(ServerCore.ChatKept, core.State.Chat.Count);
        Assert.Equal($"line {ServerCore.ChatKept + 19}", core.State.Chat[^1].Text);
        // And it lasts the server being saved and started again.
        var file = Path.Combine(Path.GetTempPath(), $"chat-test-{Guid.NewGuid():N}.json");
        try
        {
            core.State.Save(file);
            Assert.Equal(ServerCore.ChatKept, CampaignState.Load(file).Chat.Count);
        }
        finally { File.Delete(file); }
    }

    [Fact]
    public void A_heros_company_goes_out_with_where_they_are_trimmed_to_size()
    {
        var core = Server();
        core.Connect(Hi("Mira"));
        core.Connect(Hi("Dax"));
        var wolves = Enumerable.Range(0, 30).Select(i => new Follower(new string('W', 90), "wolf", 1, i, 0, 0, 0, 0)).ToList();
        var seen = Assert.Single(For(core.Handle("Mira", new Moved("Ranger", null, "Mira", 0, 0, 0, 0, 0, null, 0, Followers: wolves)), "Dax").OfType<Seen>());
        Assert.Equal(ServerCore.MostFollowers, seen.Where.Followers!.Count);
        Assert.All(seen.Where.Followers, f => Assert.Equal(40, f.Name.Length));
    }

    static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }

    [Fact]
    public async Task Two_heroes_on_a_real_server_talk_whisper_join_a_guild_and_see_each_others_pets()
    {
        var core = new ServerCore(CampaignState.SavedMan(), new ServerOptions { VannEnabled = false, RewindChance = 0, KeystoneMeetChance = 0 }, seed: 4);
        var hall = Monastery("Mira");
        core.City.Apply(CityAction.HallFound(hall));
        var host = new SharedWorldHost(core, () => { });
        var port = FreePort();
        using var gateway = new HttpGateway(host, $"http://127.0.0.1:{port}/");
        gateway.Start();
        HttpGameClient Game(string who) => new($"http://127.0.0.1:{port}/", () => Hi(who))
            { Interval = TimeSpan.FromMilliseconds(30), IdleInterval = TimeSpan.FromMilliseconds(30) };
        using var mira = Game("Mira");
        using var dax = Game("Dax");
        mira.Start();
        dax.Start();
        for (var i = 0; i < 200 && (mira.Status != ClientStatus.Connected || dax.Status != ClientStatus.Connected); i++) await Task.Delay(25);
        Assert.Equal(ClientStatus.Connected, dax.Status);

        var heard = new Dictionary<string, List<Message>> { ["Mira"] = [], ["Dax"] = [] };
        using var stop = new CancellationTokenSource();
        var ticking = Task.Run(async () => { while (!stop.IsCancellationRequested) { host.Tick(); await Task.Delay(5); } });
        async Task Settle(int ms = 500)
        {
            for (var waited = 0; waited < ms; waited += 20)
            {
                await Task.Delay(20);
                while (mira.TryReceive(out var m)) heard["Mira"].Add(m);
                while (dax.TryReceive(out var m)) heard["Dax"].Add(m);
            }
        }
        await Settle();
        Assert.Contains(heard["Dax"].OfType<Welcome>(), w => w.Flags.Contains(Wire.ChatFeature));

        mira.Send(new Say("Anyone about?"));
        dax.Send(new Whisper("Mira", "Me. Can I join your monastery?"));
        dax.Send(new CityTrade(CityAction.GuildJoin(hall.Key, "Dax")));
        await Settle();
        dax.Send(new GuildSay("Thanks, master."));
        mira.Send(new Moved("MartialArtist", null, "Mira", 10, 0, 10, 0, 0, null, 0,
            Followers: [new Follower("Bubbles", "wolf", 0.8f, 12, 0, 10, 0, 0), new Follower("Pip", "apprentice", 1, 8, 0, 10, 0, 0, "Weapon:iron_sword")]));
        await Settle();
        stop.Cancel();
        await ticking;

        Assert.Contains(heard["Dax"].OfType<Chat>(), c => c.Line is { Channel: ChatChannel.World, From: "Mira", Text: "Anyone about?" });
        Assert.Contains(heard["Mira"].OfType<Chat>(), c => c.Line is { Channel: ChatChannel.Whisper, From: "Dax", Text: "Me. Can I join your monastery?" });
        Assert.Contains("Dax", core.City.Halls[hall.Key].Guild);
        Assert.Contains(heard["Mira"].OfType<Chat>(), c => c.Line is { Channel: ChatChannel.Guild, From: "Dax", Guild: "Mira's Monastery" });
        var pets = heard["Dax"].OfType<Seen>().Last(s => s.Player == "Mira").Where.Followers;
        Assert.NotNull(pets);
        Assert.Equal(["Bubbles", "Pip"], pets!.Select(f => f.Name));
        Assert.Equal("Weapon:iron_sword", pets[1].Gear);
    }
}
