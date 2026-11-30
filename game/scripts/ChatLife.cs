using Godot;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// Talking to other players: Enter (Chat on a phone) opens the line at the bottom left; a plain line goes to the whole
/// world; "/w Name ..." whispers to one player, "/r ..." answers whoever whispered last, "/g ..." goes to your guild. A
/// server too old for whispers and guilds still has the world chat, and the game says so rather than sending what it
/// can't read.
/// </summary>
public partial class Main
{
    /// <summary>The server has the chat (said so in its welcome): whispers and the guild's lines may go.</summary>
    bool _serverChats;
    /// <summary>Who whispered to this hero last, for /r.</summary>
    string? _lastWhisperer;
    /// <summary>Who's online, from the server's roster: for working out who a /w is for, and who's on in a guild.</summary>
    readonly HashSet<string> _onlineNow = new(StringComparer.OrdinalIgnoreCase);

    const string ChatHelp = "Chat: just type to talk to everyone on the server. /w Name ... whispers to one player; /r ... answers whoever whispered last; /g ... talks to your guild. Enter opens the chat; Esc closes it.";

    void TendChatKey()
    {
        if (Keys.Pressed("chat") && !_hud.Talking && !_hud.ChatOpen) _hud.OpenChat();
    }

    void Heard(Chat c)
    {
        _hud.ChatHeard(c.Line);
        if (c.Line.Channel == ChatChannel.Whisper && !c.Line.From.Equals(_player.Company, StringComparison.OrdinalIgnoreCase))
        {
            _lastWhisperer = c.Line.From;
            Sound.Ui("open", -10);
        }
    }

    /// <summary>A line typed into a chat box: who it's for, and off it goes (or why it can't).</summary>
    void SaidOnChat(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return;
        if (_client is null) { _hud.ChatNote("You're playing on your own: there's nobody about to hear you. Join a server to talk to other players."); return; }
        if (!text.StartsWith('/')) { _client.Send(new Say(text)); return; }
        var space = text.IndexOf(' ');
        var command = (space < 0 ? text : text[..space]).ToLowerInvariant();
        var rest = space < 0 ? "" : text[(space + 1)..].Trim();
        switch (command)
        {
            case "/w" or "/whisper" or "/tell" or "/msg":
                var (to, line) = SplitName(rest);
                if (to is null || line.Length == 0) { _hud.ChatNote("Whisper like this: /w Name what you want to say."); return; }
                WhisperTo(to, line);
                return;
            case "/r" or "/reply":
                if (_lastWhisperer is null) { _hud.ChatNote("Nobody's whispered to you yet: /r answers whoever did last."); return; }
                if (rest.Length > 0) WhisperTo(_lastWhisperer, rest);
                return;
            case "/g" or "/guild":
                if (rest.Length == 0) return;
                if (!NewChat()) return;
                if (_city.GuildOf(_player.Company) is null) { _hud.ChatNote("You're not in a guild. Join a hero's hall (ask whoever keeps it), or found one of your own."); return; }
                _client.Send(new GuildSay(rest));
                return;
            case "/s" or "/say" or "/all" or "/world":
                if (rest.Length > 0) _client.Send(new Say(rest));
                return;
            case "/help" or "/?" or "/h":
                _hud.ChatNote(ChatHelp);
                return;
            default:
                _hud.ChatNote($"There's no {command}. {ChatHelp}");
                return;
        }
    }

    void WhisperTo(string to, string line)
    {
        if (!NewChat()) return;
        _client?.Send(new Whisper(to, line));
    }

    /// <summary>Whether the server has whispers and guilds; if not, the hero's told.</summary>
    bool NewChat()
    {
        if (_serverChats) return true;
        _hud.ChatNote("This server is running an older Tristinwold: it only has the world chat. Whispers and guild chat come when whoever runs it updates it.");
        return false;
    }

    /// <summary>"Mira what I want to say" into who and what: the longest name of anyone online that it starts with, or its first word.</summary>
    (string? To, string Line) SplitName(string rest)
    {
        var known = _onlineNow.Where(n => !n.Equals(_player.Company, StringComparison.OrdinalIgnoreCase))
            .Where(n => rest.StartsWith(n + " ", StringComparison.OrdinalIgnoreCase) || rest.Equals(n, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(n => n.Length).FirstOrDefault();
        if (known is not null) return (known, rest[known.Length..].Trim());
        var space = rest.IndexOf(' ');
        return space <= 0 ? (rest.Length > 0 ? rest : null, "") : (rest[..space], rest[(space + 1)..].Trim());
    }

    /// <summary>For the self-test: what the chat did with a typed line.</summary>
    public void SayOnChatForTest(string text) => SaidOnChat(text);
    public bool ServerChatsForTest { get => _serverChats; set => _serverChats = value; }
}
