using Godot;
using Tristinwold.Shared;

namespace Tristinwold.Game;

/// <summary>
/// The chat on the HUD: the last few lines down at the bottom left, shown when the player opens it (Enter, or Chat on a
/// phone) with a line to type in, and otherwise put away, with only a small word that there's something new to read; a
/// whisper to the player, or the game's answer to what they typed, shows a moment by itself. The whole of it is on the
/// journal's Chat page; and the Guild page has the guild's own lines. What's typed goes to <see cref="Said"/>, which
/// knows /w, /r and /g.
/// </summary>
public partial class Hud
{
    /// <summary>How many lines the HUD keeps, how many it shows at the bottom left, and how long a whisper keeps it up before it fades.</summary>
    const int ChatKept = 150, ChatShown = 8;
    const double ChatStays = 6, ChatFades = 1;

    readonly List<ChatLine> _chat = [];
    PanelContainer _chatPanel = new();
    RichTextLabel _chatShort = new(), _chatLong = new(), _guildChat = new();
    LineEdit _chatLine = new(), _chatPageLine = new(), _guildLine = new();
    VBoxContainer _guildPage = new();
    double _chatHeardAt = -1e9; // when it last showed by itself (a whisper, or an answer)
    int _chatUnread;
    Label _chatMark = new();
    string _guildShown = "";
    readonly List<(string Label, Action Act)> _guildButtons = [];

    /// <summary>A line typed into any chat box, as typed: the game works out who it's for.</summary>
    public Action<string>? Said { get; set; }

    /// <summary>The chat line at the bottom left is open for typing.</summary>
    public bool ChatOpen => _chatLine.Visible;

    void BuildChat(TabContainer tabs)
    {
        // The bottom left: a few lines, and a line to type in when it's opened.
        _chatPanel = new PanelContainer
        {
            AnchorTop = 1, AnchorBottom = 1, OffsetLeft = 24, OffsetRight = 24 + 460, OffsetTop = -262, OffsetBottom = -40,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _chatPanel.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.35f), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4 });
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _chatPanel.AddChild(box);
        box.AddChild(_chatShort = ChatText(13));
        _chatShort.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        _chatShort.MouseFilter = Control.MouseFilterEnum.Ignore;
        box.AddChild(_chatLine = new LineEdit { Visible = false, PlaceholderText = "Say to everyone (Enter). /w name: whisper   /r: reply   /g: guild   Esc: close", MaxLength = ServerCore.LongestLine });
        _chatLine.TextSubmitted += text => { Keys.Hush(); var t = text.Trim(); _chatLine.Clear(); CloseChat(); if (t.Length > 0) Said?.Invoke(t); };
        _chatLine.GuiInput += e =>
        {
            if (e is InputEventKey { Pressed: true, Keycode: Key.Escape }) { Keys.Hush(); _chatLine.Clear(); CloseChat(); _chatLine.AcceptEvent(); }
        };
        _root.AddChild(_chatPanel);
        // Put away, it says only that there's something new: small, at the corner, where the chat would be.
        _root.AddChild(_chatMark = new Label
        {
            AnchorTop = 1, AnchorBottom = 1, OffsetLeft = 24, OffsetRight = 24 + 300, OffsetTop = -60, OffsetBottom = -40, Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Bottom, Modulate = new Color(1, 1, 1, 0.8f),
            LabelSettings = new LabelSettings { FontSize = 12, FontColor = new Color("#bfe6ff"), OutlineSize = 4, OutlineColor = new Color(0, 0, 0, 0.85f) },
        });

        // The journal's Chat page: all of it, and a line to type in.
        var chat = new VBoxContainer { Name = "Chat" };
        chat.AddChild(_chatLong = ChatText(14));
        _chatLong.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        chat.AddChild(_chatPageLine = new LineEdit { PlaceholderText = "Say something to everyone (Enter). /w name to whisper, /r to reply, /g to your guild", MaxLength = ServerCore.LongestLine });
        _chatPageLine.TextSubmitted += text => { Keys.Hush(); var t = text.Trim(); _chatPageLine.Clear(); if (t.Length > 0) Said?.Invoke(t); };
        tabs.AddChild(chat);

        // The Guild page: who's in it, who's asking, what you can do; its own chat underneath.
        var guild = new VBoxContainer { Name = "Guild" };
        var top = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.2f };
        _guildPage.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        top.AddChild(_guildPage);
        guild.AddChild(top);
        guild.AddChild(_guildChat = ChatText(14));
        _guildChat.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        guild.AddChild(_guildLine = new LineEdit { PlaceholderText = "Say something to your guild (Enter)", MaxLength = ServerCore.LongestLine });
        _guildLine.TextSubmitted += text => { Keys.Hush(); var t = text.Trim(); _guildLine.Clear(); if (t.Length > 0) Said?.Invoke($"/g {t}"); };
        tabs.AddChild(guild);
    }

    static RichTextLabel ChatText(int size)
    {
        var t = new RichTextLabel { BbcodeEnabled = true, ScrollFollowing = true, FitContent = false, SelectionEnabled = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        t.AddThemeFontSizeOverride("normal_font_size", size);
        t.AddThemeConstantOverride("outline_size", 4);
        t.AddThemeColorOverride("font_outline_color", Colors.Black);
        return t;
    }

    /// <summary>Opens the chat line at the bottom left, with something already typed (a /w to someone, say).</summary>
    public void OpenChat(string start = "")
    {
        _chatLine.Visible = true;
        _chatLine.Text = start;
        _chatLine.CaretColumn = start.Length;
        _chatLine.GrabFocus();
        if (DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard)) DisplayServer.VirtualKeyboardShow(start);
        _chatUnread = 0;
    }

    public void CloseChat()
    {
        _chatLine.ReleaseFocus();
        _chatLine.Visible = false;
        if (DisplayServer.HasFeature(DisplayServer.Feature.VirtualKeyboard)) DisplayServer.VirtualKeyboardHide();
    }

    /// <summary>
    /// A line said: on the chat at the bottom left, the Chat page, and the Guild page if it's the guild's. A whisper to
    /// the player shows a moment by itself; anything else someone says is only counted, till the chat's opened.
    /// </summary>
    public void ChatHeard(ChatLine line)
    {
        _chat.Add(line);
        if (_chat.Count > ChatKept) _chat.RemoveAt(0);
        var mine = line.From.Equals(Company, StringComparison.OrdinalIgnoreCase);
        if (line.Channel == ChatChannel.Whisper && !mine) PopChat();
        else if (!mine && line.From.Length > 0 && !ChatOpen) _chatUnread++;
        DrawChat();
    }

    /// <summary>The chat at the bottom left shows by itself a moment, then puts itself away again.</summary>
    void PopChat() => _chatHeardAt = Time.GetTicksMsec() / 1000.0;

    /// <summary>What's been said lately, from the server as this game joins: in place of whatever it had (none of it twice).</summary>
    public void ChatSaidBefore(IEnumerable<ChatLine> lines)
    {
        var mine = _chat.Where(l => l.Channel == ChatChannel.Whisper || l.From == "") .ToList(); // whispers and this game's own notes aren't kept by the server
        _chat.Clear();
        _chat.AddRange(lines.Concat(mine).OrderBy(l => l.At).TakeLast(ChatKept));
        DrawChat();
    }

    /// <summary>
    /// A note from this game itself, on the chat (how the commands work, why a line didn't go): an answer to what the
    /// player typed, so it shows a moment; a quiet one only goes on the chat, to look back on.
    /// </summary>
    public void ChatNote(string text, bool quiet = false)
    {
        ChatHeard(new ChatLine(ChatChannel.Server, "", text, DateTime.UtcNow));
        if (!quiet) PopChat();
    }

    void DrawChat()
    {
        _chatShort.Text = string.Join("\n", _chat.TakeLast(ChatShown).Select(ChatBb));
        _chatLong.Text = string.Join("\n", _chat.Select(l => $"[color=#8a8a8a]{l.At.ToLocalTime():HH:mm}[/color] {ChatBb(l)}"));
        _guildChat.Text = string.Join("\n", _chat.Where(l => l.Channel == ChatChannel.Guild).Select(l => $"[color=#8a8a8a]{l.At.ToLocalTime():HH:mm}[/color] {ChatBb(l)}"));
    }

    static string Bb(string s) => s.Replace("[", "[lb]");

    /// <summary>A line as the chat shows it: who said it, in their channel's colour.</summary>
    string ChatBb(ChatLine l)
    {
        var text = Bb(l.Text);
        var who = $"{Bb(l.From)}{(l.Bot ? " [color=#7fb8ff](bot)[/color]" : "")}";
        return l.Channel switch
        {
            ChatChannel.Whisper when l.From.Equals(Company, StringComparison.OrdinalIgnoreCase) => $"[color=#f0a0e0]To {Bb(l.To ?? "?")}: {text}[/color]",
            ChatChannel.Whisper => $"[color=#f0a0e0]{who} whispers: {text}[/color]",
            ChatChannel.Guild => $"[color=#8fe08a][{Bb(l.Guild ?? "Guild")}] {who}: {text}[/color]",
            ChatChannel.Server when l.From.Length == 0 => $"[color=#a8a8a8][i]{text}[/i][/color]",
            ChatChannel.Server => $"[color=#f0c860][Server] {text}[/color]",
            _ => $"[color=#{(l.From.Equals(Company, StringComparison.OrdinalIgnoreCase) ? "bfe6ff" : "ffffff")}]{who}:[/color] {text}",
        };
    }

    /// <summary>Where the chat sits at the bottom left: above the touch joystick's reach on a phone; down at the corner otherwise.</summary>
    (float Top, float Bottom) ChatPlace => TouchEnabled && !PhonePad ? (-470f, -250f) : (-262f, -40f);

    /// <summary>
    /// The chat at the bottom left shows while it's open, or a moment after a whisper; otherwise it's put away, and a
    /// small word at the corner says how many lines have come since it was last read.
    /// </summary>
    void TendChat()
    {
        var now = Time.GetTicksMsec() / 1000.0;
        var since = now - _chatHeardAt;
        var alpha = ChatOpen ? 1f : (float)Math.Clamp(1 - (since - ChatStays) / ChatFades, 0, 1);
        if (_window.Visible && _tabs.GetCurrentTabControl() is { } page && page.Name == "Chat") _chatUnread = 0; // read on the journal's Chat page
        _chatPanel.Modulate = new Color(1, 1, 1, alpha);
        _chatPanel.Visible = alpha > 0.01f && !_window.Visible && !MapOpen;
        _chatMark.Visible = _chatUnread > 0 && !_chatPanel.Visible && !_window.Visible && !MapOpen;
        _chatMark.Text = $"New messages ({(TouchEnabled ? "Chat" : "Enter")}): {_chatUnread}";
        var (top, bottom) = ChatPlace;
        if (_chatPanel.OffsetTop != top) (_chatPanel.OffsetTop, _chatPanel.OffsetBottom) = (top, bottom);
        if (_chatMark.OffsetBottom != bottom) (_chatMark.OffsetTop, _chatMark.OffsetBottom) = (bottom - 20, bottom);
    }

    /// <summary>The Guild page: what it says, and its buttons (let someone in, leave, open the doors).</summary>
    public void ShowGuild(string text, IReadOnlyList<(string Label, Action Act)> buttons)
    {
        var key = text + "|" + string.Join("|", buttons.Select(b => b.Label));
        if (key == _guildShown && _guildPage.GetChildCount() > 0) return;
        _guildShown = key;
        _guildButtons.Clear();
        Clear(_guildPage);
        _guildPage.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.Word });
        foreach (var (label, act) in buttons)
        {
            var button = new Button { Text = label, Alignment = HorizontalAlignment.Left, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(0, 34) };
            button.Pressed += act;
            _guildPage.AddChild(button);
            _guildButtons.Add((label, act));
        }
    }

    // ---- for the self-test ----------------------------------------------------------------------

    /// <summary>The chat at the bottom left, as plain text.</summary>
    public string ChatShortText => _chatShort.GetParsedText();
    public string ChatPageText => _chatLong.GetParsedText();
    public string GuildPageText => string.Join("\n", _guildPage.GetChildren().OfType<Label>().Where(l => !l.IsQueuedForDeletion()).Select(l => l.Text)) + "\n" + _guildChat.GetParsedText();
    public IEnumerable<string> GuildButtons => _guildButtons.Select(b => b.Label);
    public bool ChatShowing => _chatPanel.Visible;
    /// <summary>The small word that there's something new on the chat, and how many lines.</summary>
    public bool ChatMarkShowing => _chatMark.Visible;
    public int ChatUnread => _chatUnread;
    /// <summary>The chat has just shown itself (a whisper, an answer), and is up for a moment yet.</summary>
    public bool ChatPoppedUp => Time.GetTicksMsec() / 1000.0 - _chatHeardAt < ChatStays;
    public string ChatStateForTest => $"alpha {_chatPanel.Modulate.A:0.00}, showed {Time.GetTicksMsec() / 1000.0 - _chatHeardAt:0.0}s ago, unread {_chatUnread}, in tree {_chatPanel.IsInsideTree()}";

    public bool PressGuildButton(string startsWith)
    {
        var (_, act) = _guildButtons.FirstOrDefault(b => b.Label.StartsWith(startsWith, StringComparison.OrdinalIgnoreCase));
        if (act is null) return false;
        act();
        return true;
    }

    /// <summary>Types a line into the chat at the bottom left and sends it, as a player would.</summary>
    public void TypeChatForTest(string text)
    {
        OpenChat();
        _chatLine.Text = text;
        _chatLine.EmitSignal(LineEdit.SignalName.TextSubmitted, text);
    }
}
