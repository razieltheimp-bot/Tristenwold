using Godot;

namespace Tristinwold.Game;

/// <summary>
/// Keeping the left of the screen clear. A short reply to what the player just did shows there a moment, a line or two;
/// anything longer, and all the news from the shared world, goes to the journal's Chronicle, and the screen only says
/// how much is waiting there ("New in your journal (J): 3") until the journal's opened. A thing gone wrong may still
/// show a moment, whatever its length. And a limit break is a small line over the chat, not a shout across the screen.
/// </summary>
public partial class Hud
{
    /// <summary>The longest word that shows on the screen; and how long a word stays there, and how many at once.</summary>
    const int ShortToast = 70, ToastsShown = 2;
    const double ToastStays = 3, WarningStays = 4;

    readonly List<(string Text, double Until)> _onScreen = [];
    Label _newsMark = new();
    int _unread;
    Control? _limitLine;

    /// <summary>How many lines have gone to the journal unseen since it was last opened.</summary>
    public int Unread
    {
        get => _unread;
        private set
        {
            _unread = Math.Max(0, value);
            _newsMark.Text = _unread > 0 ? $"New in your journal (J): {_unread}" : "";
            _newsMark.Visible = _unread > 0;
        }
    }

    static bool IsShort(string text) => text.Length <= ShortToast && !text.Contains('\n');

    Label MakeNewsMark() => new()
    {
        Position = new Vector2(24, 198), Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore,
        LabelSettings = Small(11, new Color("#e8cf8a")), Modulate = new Color(1, 1, 1, 0.8f),
    };

    void OnScreen(string text, double seconds)
    {
        _onScreen.Add((text, Time.GetTicksMsec() / 1000.0 + seconds));
        if (_onScreen.Count > 8) _onScreen.RemoveAt(0);
        TendToasts(Time.GetTicksMsec() / 1000.0);
    }

    /// <summary>Only what's still fresh stays on the screen, and no more than a couple of lines of it.</summary>
    void TendToasts(double now)
    {
        _onScreen.RemoveAll(t => t.Until < now);
        _toastLabel.Text = string.Join("\n", _onScreen.TakeLast(ToastsShown).Select(t => t.Text));
    }

    /// <summary>News from the shared world: to the Chronicle, and counted on the screen, never spelled out over the game.</summary>
    public void News(string text)
    {
        _toasts.Add((text, Time.GetTicksMsec() / 1000.0 + 7)); // still heard by whoever listens to the HUD (Vann's player)
        Log(text);
        Unread++;
    }

    /// <summary>Something gone wrong: to the Chronicle, and on the screen a moment, however long it is.</summary>
    public void Warn(string text)
    {
        _toasts.Add((text, Time.GetTicksMsec() / 1000.0 + WarningStays));
        Log(text);
        OnScreen(text, WarningStays);
    }

    /// <summary>
    /// A limit break: its name, small and half seen-through, just over the chat at the bottom left, coming and going in
    /// about three seconds over the faintest flash of its colour; and a line on the chat, to look back on.
    /// </summary>
    public void LimitBanner(string name, string who, Color c)
    {
        var flash = new ColorRect { Color = new Color(c, 0.12f), MouseFilter = Control.MouseFilterEnum.Ignore };
        flash.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(flash);
        var f = flash.CreateTween();
        f.SetIgnoreTimeScale();
        f.TweenProperty(flash, "color", new Color(c, 0), 0.6);
        f.TweenCallback(Callable.From(flash.QueueFree));

        if (_limitLine is not null && IsInstanceValid(_limitLine)) _limitLine.QueueFree();
        var line = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.End };
        line.AddThemeConstantOverride("separation", 0);
        var (top, _) = ChatPlace;
        (line.AnchorTop, line.AnchorBottom) = (1, 1);
        (line.OffsetLeft, line.OffsetRight, line.OffsetTop, line.OffsetBottom) = (24, 24 + 460, top - 70, top - 6);
        Label Text(string text, int size, Color colour) => new()
        {
            Text = text, MouseFilter = Control.MouseFilterEnum.Ignore, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            LabelSettings = new LabelSettings { FontSize = size, FontColor = colour, OutlineSize = 4, OutlineColor = new Color(0, 0, 0, 0.8f) },
        };
        line.AddChild(Text("LIMIT BREAK", 12, new Color("#e8cf8a")));
        line.AddChild(Text(name, 20, c.Lightened(0.35f)));
        if (who.Length > 0) line.AddChild(Text(who, 12, new Color(1, 1, 1, 0.85f)));
        _root.AddChild(line);
        _limitLine = line;
        line.Modulate = new Color(1, 1, 1, 0);
        var b = line.CreateTween();
        b.SetIgnoreTimeScale();
        b.TweenProperty(line, "modulate", new Color(1, 1, 1, LimitLineAlpha), 0.3);
        b.TweenInterval(2.2);
        b.TweenProperty(line, "modulate", new Color(1, 1, 1, 0), 0.5);
        b.TweenCallback(Callable.From(line.QueueFree));

        ChatNote($"Limit break: {name}.", quiet: true);
    }

    /// <summary>How solid the limit break's line is at its brightest: half seen-through.</summary>
    const float LimitLineAlpha = 0.55f;

    // ---- for the self-test ----------------------------------------------------------------------

    /// <summary>What's on the screen at the left now, as drawn.</summary>
    public string ToastText => _toastLabel.Text;
    public bool NewsMarkShowing => _newsMark.Visible && _newsMark.IsVisibleInTree();
    public string NewsMarkText => _newsMark.Text;

    /// <summary>The last limit break's line, while it's up: its labels' sizes, how solid it is, and where it is.</summary>
    public (int Largest, float Alpha, Rect2 Where, string Text)? LimitLineForTest =>
        _limitLine is { } l && IsInstanceValid(l) && !l.IsQueuedForDeletion()
            ? (l.GetChildren().OfType<Label>().Max(x => x.LabelSettings.FontSize), l.Modulate.A, l.GetGlobalRect(), string.Join(" ", l.GetChildren().OfType<Label>().Select(x => x.Text)))
            : null;

    public Rect2 ChatRectForTest => _chatPanel.GetGlobalRect();
    /// <summary>How solid the limit break's line is made at its brightest.</summary>
    public float LimitLinePeak => LimitLineAlpha;
}
