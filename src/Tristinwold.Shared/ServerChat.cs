using System.Text;
using Tristinwold.Gameplay;

namespace Tristinwold.Shared;

/// <summary>
/// The chat: the world's, every company on the server; whispers, one player to another; and each guild's, for the heroes
/// of a hall (see <see cref="PlayerGuilds"/>). The server keeps the world's last lines and each guild's, and a game that
/// joins is sent what it missed. Nobody can flood it (a few lines every few seconds, each line kept short), and whoever
/// runs the server can mute a player for a while from its console. A game too old to know the chat still hears the
/// world's lines, as it always did, as notices.
/// </summary>
public sealed partial class ServerCore
{
    /// <summary>How many of the world's lines the server keeps, and how many of each guild's.</summary>
    public const int ChatKept = 60, GuildChatKept = 30;
    /// <summary>The longest a line may be; how many lines a player may send in <see cref="ChatSpell"/>.</summary>
    public const int LongestLine = 300, LinesPerSpell = 5;
    public static readonly TimeSpan ChatSpell = TimeSpan.FromSeconds(10);

    /// <summary>The players whose games know the chat (said so in their <see cref="Hello"/>).</summary>
    readonly HashSet<string> _chatters = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>When each player's last few lines went out, for the flood limit.</summary>
    readonly Dictionary<string, Queue<DateTime>> _lately = new(StringComparer.OrdinalIgnoreCase);

    void KnowsChat(string player, Hello hello)
    {
        if (hello.Knows?.Contains(Wire.ChatFeature) == true) _chatters.Add(player);
        else _chatters.Remove(player);
    }

    /// <summary>What a game joining is sent of the chat: the world's lines, and its own guild's.</summary>
    Outgoing? ChatFor(string player)
    {
        if (!_chatters.Contains(player)) return null;
        var guild = City.GuildOf(player)?.Key;
        var lines = State.Chat.Where(l => l.Channel is ChatChannel.World or ChatChannel.Server || l.Channel == ChatChannel.Guild && l.To == guild).TakeLast(ChatKept + GuildChatKept).ToList();
        return new Outgoing(player, new ChatHistory(lines));
    }

    /// <summary>A line as it may go out: one line, no control characters, and not too long.</summary>
    static string CleanLine(string? text)
    {
        var sb = new StringBuilder();
        foreach (var c in text ?? "") sb.Append(char.IsControl(c) ? ' ' : c);
        var line = string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return line.Length > LongestLine ? line[..LongestLine] : line;
    }

    /// <summary>Why a player can't say anything just now, if they can't: muted, or saying too much too fast.</summary>
    string? Hushed(string player)
    {
        var now = _clock();
        if (State.Muted.TryGetValue(player, out var until))
        {
            if (until > now) return $"You're muted on this server for {Math.Max(1, (int)Math.Ceiling((until - now).TotalMinutes))} more minute{((until - now).TotalMinutes > 1 ? "s" : "")}.";
            State.Muted.Remove(player);
            Dirty = true;
        }
        if (!_lately.TryGetValue(player, out var said)) _lately[player] = said = new();
        while (said.Count > 0 && now - said.Peek() > ChatSpell) said.Dequeue();
        if (said.Count >= LinesPerSpell) return "Slow down: that's a lot of lines all at once. Give it a few seconds.";
        said.Enqueue(now);
        return null;
    }

    /// <summary>A line kept for those who join later: the world's last <see cref="ChatKept"/>, and each guild's last <see cref="GuildChatKept"/>.</summary>
    void Keep(ChatLine line)
    {
        State.Chat.Add(line);
        if (line.Channel == ChatChannel.Guild)
        {
            var theirs = State.Chat.Where(l => l.Channel == ChatChannel.Guild && l.To == line.To).ToList();
            foreach (var old in theirs.Take(Math.Max(0, theirs.Count - GuildChatKept))) State.Chat.Remove(old);
        }
        else
        {
            var world = State.Chat.Where(l => l.Channel is ChatChannel.World or ChatChannel.Server).ToList();
            foreach (var old in world.Take(Math.Max(0, world.Count - ChatKept))) State.Chat.Remove(old);
        }
        Dirty = true;
    }

    /// <summary>A line to these players, as a chat line to games that know the chat and as <paramref name="older"/> (if any) to those that don't.</summary>
    List<Outgoing> ToChat(IEnumerable<string> to, ChatLine line, Func<Notice>? older)
    {
        var outgoing = new List<Outgoing>();
        foreach (var p in to.Distinct(StringComparer.OrdinalIgnoreCase).Where(_online.Contains))
            if (_chatters.Contains(p)) outgoing.Add(new(p, new Chat(line)));
            else if (older is not null) outgoing.Add(new(p, older()));
        return outgoing;
    }

    static Outgoing Refused(string player, string why) => new(player, new Notice(NoticeKind.Error, why));

    IReadOnlyList<Outgoing> OnSay(string player, Say s)
    {
        var text = CleanLine(s.Text);
        if (text.Length == 0) return [];
        if (Hushed(player) is { } why) return [Refused(player, why)];
        var line = new ChatLine(ChatChannel.World, player, text, _clock(), Bot: s.Bot);
        Keep(line);
        return ToChat(_online.ToList(), line, () => new Notice(NoticeKind.Chat, text, player));
    }

    IReadOnlyList<Outgoing> OnWhisper(string player, Whisper w)
    {
        var text = CleanLine(w.Text);
        if (text.Length == 0) return [];
        var to = _online.FirstOrDefault(p => p.Equals(w.To.Trim(), StringComparison.OrdinalIgnoreCase));
        if (to is null)
            return [Refused(player, State.Groups.ContainsKey(w.To.Trim()) ? $"{w.To.Trim()} isn't on just now." : $"Nobody called {Clip(w.To.Trim(), 40)} plays on this server.")];
        if (to.Equals(player, StringComparison.OrdinalIgnoreCase)) return [Refused(player, "Whispering to yourself? Nobody else hears it either way.")];
        if (Hushed(player) is { } why) return [Refused(player, why)];
        var line = new ChatLine(ChatChannel.Whisper, player, text, _clock(), To: to);
        var outgoing = ToChat([to], line, () => new Notice(NoticeKind.Chat, $"(whispers) {text}", player));
        outgoing.AddRange(ToChat([player], line, null)); // what you whispered, back to you
        return outgoing;
    }

    IReadOnlyList<Outgoing> OnGuildSay(string player, GuildSay g)
    {
        var text = CleanLine(g.Text);
        if (text.Length == 0) return [];
        if (City.GuildOf(player) is not { } hall)
            return [Refused(player, "You're not in a guild. Join a hero's hall (ask whoever keeps it), or found one of your own.")];
        if (Hushed(player) is { } why) return [Refused(player, why)];
        var line = new ChatLine(ChatChannel.Guild, player, text, _clock(), To: hall.Key, Guild: hall.Name);
        Keep(line);
        return ToChat(PlayerGuilds.Everyone(hall), line, () => new Notice(NoticeKind.Chat, $"[{hall.Name}] {text}", player));
    }

    /// <summary>Whoever runs the server, to everyone: a chat line from the server, and the DM's notice to games that don't know the chat.</summary>
    List<Outgoing> ServerSays(string text)
    {
        var line = new ChatLine(ChatChannel.Server, "Server", CleanLine(text), _clock());
        Keep(line);
        return ToChat(_online.ToList(), line, () => new Notice(NoticeKind.Dm, line.Text, "DM"));
    }

    /// <summary>The console's chat commands: what's been said, and muting a player.</summary>
    (string Reply, IReadOnlyList<Outgoing> Outgoing)? ChatCommand(string command, string rest)
    {
        var args = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        switch (command)
        {
            case "chat":
            {
                var n = args.Length > 0 && int.TryParse(args[0], out var k) ? Math.Clamp(k, 1, 200) : 20;
                var lines = State.Chat.TakeLast(n).Select(l => $"{l.At:HH:mm} {(l.Channel == ChatChannel.Guild ? $"[{l.Guild}] " : l.Channel == ChatChannel.Server ? "[server] " : "")}{l.From}{(l.Bot ? " (bot)" : "")}: {l.Text}");
                var muted = State.Muted.Where(m => m.Value > _clock()).Select(m => $"{m.Key} until {m.Value:HH:mm} UTC").ToList();
                return (string.Join('\n', lines.DefaultIfEmpty("Nobody's said anything yet.")) + (muted.Count > 0 ? $"\nMuted: {string.Join(", ", muted)}" : ""), []);
            }
            case "mute":
            {
                if (args.Length == 0) return ("usage: mute <player> [minutes]", []);
                if (!State.Groups.ContainsKey(args[0])) return ("No such player.", []);
                var minutes = args.Length > 1 && int.TryParse(args[1], out var m) ? Math.Clamp(m, 1, 60 * 24 * 30) : 30;
                State.Muted[args[0]] = _clock().AddMinutes(minutes);
                Dirty = true;
                return ($"{args[0]} is muted for {minutes} minutes.", [new(args[0], new Notice(NoticeKind.Error, $"Whoever runs this server has muted you for {minutes} minutes: nothing you say on chat goes out till then."))]);
            }
            case "unmute":
            {
                if (args.Length == 0) return ("usage: unmute <player>", []);
                if (!State.Muted.Remove(args[0])) return ($"{args[0]} wasn't muted.", []);
                Dirty = true;
                return ($"{args[0]} can talk again.", [new(args[0], new Notice(NoticeKind.World, "You can talk on chat again."))]);
            }
        }
        return null;
    }

    /// <summary>A guild action's word to whoever it touches: the founder that someone's asking, the hero that they're in.</summary>
    IEnumerable<Outgoing> GuildWord(string player, CityAction a)
    {
        if (a.Contract is not { } key || !City.Halls.TryGetValue(key, out var hall) || a.Item is not { } who) yield break;
        if (a.Kind == "guild_join" && hall.Asking.Contains(who, StringComparer.OrdinalIgnoreCase))
            yield return new(hall.Owner, new Notice(NoticeKind.World, $"{who} asks to join {hall.Name}. Let them in from the Guild page of your journal (J), or at the hall."));
        if (a.Kind == "guild_admit" && PlayerGuilds.OnRolls(hall, who))
            yield return new(who, new Notice(NoticeKind.World, $"{hall.Hero} has let you into {hall.Name}. Its guild chat is yours: start a line with /g."));
        if (a.Kind == "guild_out" && !who.Equals(player, StringComparison.OrdinalIgnoreCase))
            yield return new(who, new Notice(NoticeKind.World, $"You're off the rolls of {hall.Name}."));
    }
}
