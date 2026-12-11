using Godot;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>Bars, where you are, the map, conversations, quests, news from the shared world, and the F10 window.</summary>
public partial class Hud : CanvasLayer
{
    readonly List<(string Text, double Until)> _toasts = [];
    readonly List<string> _chronicle = [];
    ProgressBar _health = new(), _mana = new(), _stamina = new(), _limit = new();
    Label _area = new(), _toastLabel = new(), _status = new(), _crowns = new(), _center = new(), _party = new();
    PanelContainer _window = new();
    VBoxContainer _board = new(), _companies = new(), _deviants = new(), _journal = new(), _councils = new();
    Control _root = new();
    TabContainer _tabs = new();
    MapView? _mini, _full;
    PanelContainer _talk = new();
    Label _talkWho = new(), _talkText = new();
    VBoxContainer _tracker = new(); // the rows of the quest panel
    PanelContainer _column = new(); // the quest panel: a dark box under the mini-map
    Button _questsHead = new(); // "▾ Quests & news (N)": folds the panel
    ScrollContainer _questScroll = new();
    bool _questsFolded;
    readonly Label _lineProbe = new() { Text = "Ag", Visible = false }; // one line of the quest panel's text, for its height

    /// <summary>Everyone's names, drawn flat on the screen (see <see cref="Nameplates"/>).</summary>
    public Nameplates Plates { get; } = new();

    /// <summary>The hero is in a fight: the quest column steps back.</summary>
    public bool InFight { get; set; }
    VBoxContainer _talkOptions = new();
    readonly List<(string Label, Action Then)> _options = [];

    /// <summary>On-screen controls for touch screens; hidden unless the game turns them on.</summary>
    public TouchControls Touch { get; } = new() { Visible = false };
    public bool TouchEnabled
    {
        get => _touchEnabled;
        set { _touchEnabled = value; PlaceParty(); }
    }
    bool _touchEnabled;

    /// <summary>An upright phone has its own controller under the picture: the on-screen one steps aside.</summary>
    public bool PhonePad { get; set; }
    Label _log = new();

    public Action<Message>? Send { get; set; }
    public string Company { get; set; } = "";
    public bool WindowOpen => _window.Visible;

    public override void _Ready()
    {
        var root = _root = new Control { AnchorRight = 1, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.AddChild(Plates); // under everything else on the screen

        var bars = new VBoxContainer { Position = new Vector2(24, 24), CustomMinimumSize = new Vector2(260, 0) };
        root.AddChild(bars);
        _health = Bar(bars, "#b03a2e");
        _mana = Bar(bars, "#2e5cb0");
        _stamina = Bar(bars, "#3e9a4a");
        _limit = Bar(bars, "#d8b25a");
        bars.AddChild(ReputeMeter());
        bars.AddChild(_crowns);
        _crowns.LabelSettings = Small(12, Colors.White); // level, crowns, meat: small, outlined
        root.AddChild(_area = new Label { Position = new Vector2(24, 136), LabelSettings = Small(13, Colors.White) });
        // Ready to fight other players (B): said plainly, for as long as it's so.
        root.AddChild(_fightMark = new Label { Position = new Vector2(24, 176), Visible = false, Text = "READY TO FIGHT PLAYERS  (hold B to stand down)", LabelSettings = new LabelSettings { FontSize = 12, FontColor = new Color("#ff6a5a"), OutlineSize = 4, OutlineColor = Colors.Black } });
        root.AddChild(_status = new Label { Position = new Vector2(24, 158), Modulate = new Color(1, 1, 1, 0.8f), LabelSettings = new LabelSettings { FontSize = 10, OutlineSize = 3, OutlineColor = Colors.Black } }); // the controls, small, outlined so they read over anything
        // What just happened, for a few seconds, small, down the left where the quest list used to be; and over it, a
        // quiet word that there's news waiting in the journal (see HudNews).
        root.AddChild(_newsMark = MakeNewsMark());
        root.AddChild(_toastLabel = new Label { Position = new Vector2(24, 218), Size = new Vector2(420, 0), AutowrapMode = TextServer.AutowrapMode.Word, LabelSettings = Small(12, Colors.White) });
        // The quests and the news: a small dark panel right under the mini-map (see PlaceColumn and Track).
        root.AddChild(_column = MakeQuestPanel());
        root.AddChild(_party = new Label { Modulate = new Color("#a8e0a0"), HorizontalAlignment = HorizontalAlignment.Right });
        PlaceParty();
        root.AddChild(_center = new Label { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0.68f, OffsetLeft = -300, OffsetRight = 300, HorizontalAlignment = HorizontalAlignment.Center });

        _window = new PanelContainer { AnchorLeft = 0.1f, AnchorRight = 0.9f, AnchorTop = 0.08f, AnchorBottom = 0.92f, Visible = false };
        root.AddChild(_window);
        var windowBox = new VBoxContainer();
        _window.AddChild(windowBox);
        var close = new Button { Text = "Close", SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd, CustomMinimumSize = new Vector2(120, 40) };
        close.Pressed += ToggleWindow;
        windowBox.AddChild(close);
        var tabs = _tabs = new TabContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        windowBox.AddChild(tabs);
        tabs.AddChild(Scroll("Board", _board));
        tabs.AddChild(Scroll("Companies", _companies));
        tabs.AddChild(Scroll("Deviants", _deviants));
        var reputeScroll = new ScrollContainer { Name = "Reputation", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        reputeScroll.AddChild(_reputeSheet = new Label { AutowrapMode = TextServer.AutowrapMode.Word, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        tabs.AddChild(reputeScroll);
        var chronicle = new VBoxContainer { Name = "Chronicle" };
        var logScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        logScroll.AddChild(_log = new Label { AutowrapMode = TextServer.AutowrapMode.Word, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        chronicle.AddChild(logScroll);
        tabs.AddChild(chronicle);
        tabs.AddChild(Scroll("Journal", _journal));
        tabs.AddChild(Scroll("Towns", _councils));
        BuildChat(tabs);

        // A conversation: who, what they said, and what you can say back.
        // Long lists (a shop's stock, a full pack) scroll.
        _talk = new PanelContainer { AnchorLeft = 0.2f, AnchorRight = 0.8f, AnchorTop = 0.4f, AnchorBottom = 0.97f, Visible = false, ClipContents = true };
        var talkBox = new VBoxContainer();
        _talk.AddChild(talkBox);
        talkBox.AddChild(_talkWho = new Label { Modulate = new Color("#a8d8a0") });
        talkBox.AddChild(_talkText = new Label { AutowrapMode = TextServer.AutowrapMode.Word });
        // The pack's contents, by section, in a scroll of their own so a full pack never pushes the replies off.
        _packScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, Visible = false };
        _packScroll.AddChild(_packList = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        _packList.AddThemeConstantOverride("separation", 2);
        talkBox.AddChild(_packScroll);
        var optionScroll = new ScrollContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        optionScroll.AddChild(_talkOptions = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        optionScroll.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        var talkRow = new HBoxContainer { SizeFlagsVertical = Control.SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.4f };
        _talkRow = talkRow;
        talkRow.AddChild(optionScroll);
        talkRow.AddChild(Gear); // the hero in miniature, beside the pack's gear
        talkBox.AddChild(talkRow);
        root.AddChild(_bar = MakeBar());
        root.AddChild(_xpBar = MakeXpBar());
        root.AddChild(Touch);
        Touch.ScrollsHere = OnQuests; // a swipe on the quest panel scrolls it, rather than turning the view
        Touch.Scroll = moved => _questScroll.ScrollVertical = Math.Max(0, _questScroll.ScrollVertical - (int)moved.Y);
        root.AddChild(_talk);
    }

    public override void _Process(double delta)
    {
        // The touch controls step aside while a menu, the map or a conversation is open.
        var show = TouchEnabled && !PhonePad && !_window.Visible && !Talking && !MapOpen;
        if (Touch.Visible && !show) Touch.ReleaseAll();
        Touch.Visible = show;
        if (_mini is not null) _mini.Visible = MiniMapWanted && !_window.Visible && !MapOpen; // never over the journal's pages, or the big map
        PlaceColumn(delta);
        TendChat();
    }

    // ---- the right-hand column: mini-map, quests, (on a touch screen) the party ------------------

    const float MapSize = 200, MapMargin = 24, ColumnGap = 8;
    const int LinesShown = 7, RowFont = 11, HeadFont = 10;

    static LabelSettings Small(int size, Color colour) => new()
    {
        FontSize = size, FontColor = colour, OutlineSize = 3, OutlineColor = new Color(0, 0, 0, 0.9f), ShadowSize = 2, ShadowColor = new Color(0, 0, 0, 0.45f), ShadowOffset = new Vector2(1, 1),
    };

    /// <summary>The quest panel: a dark see-through box with a header that folds it, and the rows in a scroll under it.</summary>
    PanelContainer MakeQuestPanel()
    {
        var panel = new PanelContainer { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Pass };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = new Color(0.05f, 0.04f, 0.03f, 0.55f), CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4,
            ContentMarginLeft = 6, ContentMarginRight = 4, ContentMarginTop = 2, ContentMarginBottom = 4,
        });
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
        box.AddThemeConstantOverride("separation", 1);
        panel.AddChild(box);
        _questsHead = new Button { Flat = true, Alignment = HorizontalAlignment.Left, FocusMode = Control.FocusModeEnum.None, Text = "▾ Quests & news", ClipText = true };
        _questsHead.AddThemeFontSizeOverride("font_size", HeadFont);
        _questsHead.AddThemeColorOverride("font_color", new Color("#c8bea8"));
        _questsHead.AddThemeColorOverride("font_hover_color", new Color("#ffe6b0"));
        _questsHead.AddThemeConstantOverride("h_separation", 0);
        foreach (var state in new[] { "normal", "hover", "pressed", "focus" }) _questsHead.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
        _questsHead.Pressed += FoldQuests;
        box.AddChild(_questsHead);
        _questScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
        var bar = _questScroll.GetVScrollBar();
        bar.CustomMinimumSize = new Vector2(3, 0);
        bar.AddThemeStyleboxOverride("scroll", new StyleBoxFlat { BgColor = new Color(1, 1, 1, 0.06f) });
        foreach (var state in new[] { "grabber", "grabber_highlight", "grabber_pressed" }) bar.AddThemeStyleboxOverride(state, new StyleBoxFlat { BgColor = new Color("#c8a860") with { A = state == "grabber" ? 0.6f : 0.9f } });
        _questScroll.AddChild(_tracker = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass });
        _tracker.AddThemeConstantOverride("separation", 1);
        box.AddChild(_questScroll);
        _lineProbe.LabelSettings = Small(RowFont, Colors.White);
        box.AddChild(_lineProbe);
        return panel;
    }

    /// <summary>Folds the quest panel to its header, or opens it again.</summary>
    public void FoldQuests()
    {
        _questsFolded = !_questsFolded;
        _questScroll.Visible = !_questsFolded;
        TitleQuests();
        PlaceColumn(0);
    }

    public bool QuestsFolded => _questsFolded;

    void TitleQuests() => _questsHead.Text = $"{(_questsFolded ? "▸" : "▾")} Quests & news ({_tracker.GetChildCount()})";

    /// <summary>Scrolls the quest panel by this many rows (the mouse wheel in play, a swipe on a touch screen).</summary>
    public void ScrollQuests(float rows)
    {
        if (_questsFolded || !_column.Visible) return;
        _questScroll.ScrollVertical = Math.Max(0, _questScroll.ScrollVertical + (int)Math.Round(rows * OneLine));
    }

    /// <summary>Where the quest panel scroll is (for the self-test).</summary>
    public int QuestScroll => _questScroll.ScrollVertical;

    /// <summary>Whether a point on the screen is on the quest panel (touches there scroll it instead of turning the view).</summary>
    public bool OnQuests(Vector2 at) => _column.Visible && _column.GetGlobalRect().HasPoint(at);

    /// <summary>One line of the quest panel: its shortest row (a row that wraps is two or three of these).</summary>
    float OneLine => Math.Max(8, _lineProbe.GetCombinedMinimumSize().Y) + 1;

    /// <summary>A row's height, and one line's (for the self-test: a long row wraps rather than running on).</summary>
    public (float Row, float Line) QuestRowSize(int i) => (_tracker.GetChild<Control>(i).Size.Y, OneLine);

    public override void _UnhandledInput(InputEvent e)
    {
        // In play the pointer is held for the camera, so the wheel (free otherwise) scrolls the quest panel; with the
        // pointer out (a menu, the map) it scrolls whatever it's over, the panel included.
        if (Input.MouseMode != Input.MouseModeEnum.Captured || e is not InputEventMouseButton { Pressed: true } b) return;
        if (b.ButtonIndex == MouseButton.WheelUp) ScrollQuests(-1);
        else if (b.ButtonIndex == MouseButton.WheelDown) ScrollQuests(1);
        else return;
        GetViewport().SetInputAsHandled();
    }

    /// <summary>
    /// The quest panel hangs under the mini-map, lined up with its left edge and as wide as it is, showing seven lines at most
    /// (the rest a scroll away), and stops short of the party list (at the bottom right; on a touch screen, the party list
    /// goes under the quests instead). It steps back to half strength in a fight, or where it would print over someone's
    /// name or the words in the middle of the screen.
    /// </summary>
    void PlaceColumn(double delta)
    {
        var screen = _root.GetRect().Size;
        var left = screen.X - MapMargin - MapSize;
        var top = MiniMapWanted ? MapMargin + MapSize + ColumnGap : MapMargin; // up into the corner when the mini map's put away
        _column.Position = new Vector2(left, top);
        _column.Visible = _tracker.GetChildCount() > 0;
        var frame = _column.GetThemeStylebox("panel").GetMinimumSize().Y + _questsHead.GetCombinedMinimumSize().Y + 1;
        var content = Math.Min(_tracker.GetCombinedMinimumSize().Y, LinesShown * OneLine);
        var wanted = !_column.Visible ? 0 : _questsFolded ? frame : frame + content;
        float room;
        var line = Math.Max(1, _party.GetLineHeight() + _party.GetThemeConstant("line_spacing"));
        if (_touchEnabled)
        {
            // The touch controls have the bottom of the screen: quests, then the party, down the right side above them.
            var floor = screen.Y * 0.62f;
            room = Math.Max(0, floor - top - 2 * line);
            var used = Math.Min(wanted, room);
            (_party.AnchorTop, _party.AnchorBottom) = (0, 0);
            _party.OffsetTop = top + used + ColumnGap;
            _party.MaxLinesVisible = Math.Max(1, (int)((floor + 3 * line - _party.OffsetTop) / line));
            _party.OffsetBottom = _party.OffsetTop + _party.MaxLinesVisible * line;
        }
        else
        {
            // The party in the bottom-right corner, growing up from it, but never up into the mini-map; the quests stop short of it.
            _party.MaxLinesVisible = Math.Max(1, (int)((screen.Y - 20 - top - 3 * line) / line));
            var lines = _party.Text.Length == 0 ? 0 : Math.Min(_party.GetLineCount(), _party.MaxLinesVisible);
            var height = lines * line;
            _party.OffsetTop = -20 - Math.Max(height, 40);
            var partyTop = screen.Y - 20 - height;
            room = Math.Max(0, partyTop - ColumnGap - top);
        }
        _column.Size = new Vector2(MapSize, Math.Max(0, Math.Min(wanted, room)));
        _column.CustomMinimumSize = Vector2.Zero;
        if (room < frame) _column.Visible = false; // no room even for the header: off, rather than over the party

        var box = new Rect2(_column.Position, _column.Size);
        var crowded = InFight || Plates.Covers(box) || (_center.Text.Length > 0 && _center.GetGlobalRect().Intersects(box));
        var a = Mathf.MoveToward(_column.Modulate.A, crowded ? 0.5f : 1f, (float)delta * 3);
        _column.Modulate = new Color(1, 1, 1, a);
    }

    /// <summary>Lays the right-hand column out now, with this much time gone for its fading (for the self-test).</summary>
    public void Relayout(double delta = 0) => PlaceColumn(delta);

    /// <summary>The quest column's box on the screen (for the self-test).</summary>
    public Rect2 ColumnBox => new(_column.Position, _column.Size);

    /// <summary>The mini-map's box on the screen (for the self-test).</summary>
    public Rect2 MapBox => _mini?.GetGlobalRect() ?? default;

    /// <summary>The party list's box on the screen, as much of it as has words in it (for the self-test).</summary>
    public Rect2 PartyBox
    {
        get
        {
            var r = _party.GetGlobalRect();
            var lines = _party.Text.Length == 0 ? 0 : Math.Min(_party.GetLineCount(), _party.MaxLinesVisible < 0 ? int.MaxValue : _party.MaxLinesVisible);
            var h = lines * (_party.GetLineHeight() + _party.GetThemeConstant("line_spacing"));
            return _party.VerticalAlignment == VerticalAlignment.Bottom ? new Rect2(r.Position.X, r.End.Y - h, r.Size.X, h) : r with { Size = r.Size with { Y = h } };
        }
    }

    /// <summary>How strongly the quest column is drawn just now (for the self-test).</summary>
    public float ColumnStrength => _column.Modulate.A;

    // ---- the map ---------------------------------------------------------------------------

    /// <summary>The places the hero's councils have to do with, ringed on both maps: "rule", "seat", "held".</summary>
    public void MapHoldings(Func<IEnumerable<(double X, double Z, string Kind)>> holdings)
    {
        if (_mini is not null) _mini.Holdings = holdings;
        if (_full is not null) _full.Holdings = holdings;
    }

    /// <summary>Every other company's colonies, on both maps.</summary>
    public void MapColonies(Func<IEnumerable<(double X, double Z, string Name, string Whose)>> colonies)
    {
        if (_mini is not null) _mini.Colonies = colonies;
        if (_full is not null) _full.Colonies = colonies;
    }

    public void AttachMap(WorldGen world, ExploredMap explored, Func<Vector3> player, Func<Vector3> facing, Func<IEnumerable<(double X, double Z)>> goals,
        Func<IEnumerable<(double X, double Z, string Name)>>? lairs = null, Func<StructureChart?>? structure = null, Func<IEnumerable<(double X, double Z, string Name, string Kind)>>? belongings = null, Func<string>? title = null)
    {
        lairs ??= () => [];
        belongings ??= () => [];
        _mini = new MapView { World = world, Explored = explored, Player = player, Facing = facing, Goals = goals, Lairs = lairs, Structure = structure, Belongings = belongings, Mini = true, MetresPerPixel = 3 };
        _mini.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        (_mini.OffsetLeft, _mini.OffsetTop, _mini.OffsetRight, _mini.OffsetBottom) = (-224, 24, -24, 224);
        _root.AddChild(_mini);
        _full = new MapView { World = world, Explored = explored, Player = player, Facing = facing, Goals = goals, Lairs = lairs, Structure = structure, Belongings = belongings, Visible = false, MetresPerPixel = 6 };
        _full.Title = title;
        _full.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root.AddChild(_full);
        // Buttons for zooming and closing with a finger.
        var bar = new HBoxContainer();
        bar.SetAnchorsPreset(Control.LayoutPreset.BottomRight);
        (bar.OffsetLeft, bar.OffsetTop, bar.OffsetRight, bar.OffsetBottom) = (-330, -76, -16, -16);
        foreach (var (text, act) in new (string, Action)[] { ("-", () => _full.Zoom(1.5f)), ("+", () => _full.Zoom(1 / 1.5f)), ("Close", ToggleMap) })
        {
            var b = new Button { Text = text, CustomMinimumSize = new Vector2(text == "Close" ? 130 : 80, 56) };
            b.Pressed += act;
            bar.AddChild(b);
        }
        _full.AddChild(bar);
        // What's marked: a switch for each sort of marker, and one for the mini map itself.
        var marks = new HBoxContainer();
        marks.SetAnchorsPreset(Control.LayoutPreset.BottomLeft);
        (marks.OffsetLeft, marks.OffsetTop, marks.OffsetRight, marks.OffsetBottom) = (16, -76, 900, -16);
        marks.AddChild(new Label { Text = "Show:", VerticalAlignment = VerticalAlignment.Center });
        foreach (var (id, name) in MapView.Marks)
        {
            var mark = id;
            var b = new CheckBox { Text = name, ButtonPressed = !MapView.Off.Contains(mark) };
            b.Toggled += on => SetMark(mark, on);
            marks.AddChild(b);
            _markBoxes[mark] = b;
        }
        _miniBox = new CheckBox { Text = "Mini map (N)", ButtonPressed = MiniMapWanted };
        _miniBox.Toggled += on => { if (on != MiniMapWanted) ToggleMiniMap(); };
        // Names stay off the map until a mark is pointed at; this writes them all out, as the map used to be.
        _namesBox = new CheckBox { Text = "All names", ButtonPressed = MapView.AllNames, TooltipText = "Write every name beside its mark. Without it, point at a mark (or tap it) for its name and a few lines about it." };
        _namesBox.Toggled += SetAllNames;
        _full.AddChild(marks);
        // In the top corner, clear of the switches and the buttons along the bottom (which fill a small screen's width).
        _namesBox.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        (_namesBox.OffsetLeft, _namesBox.OffsetTop, _namesBox.OffsetRight, _namesBox.OffsetBottom) = (-150, 8, -16, 44);
        _full.AddChild(_namesBox);
        // The mini map's switch beside it: the row along the bottom is full of the sorts of marker.
        _miniBox.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        (_miniBox.OffsetLeft, _miniBox.OffsetTop, _miniBox.OffsetRight, _miniBox.OffsetBottom) = (-320, 8, -160, 44);
        _full.AddChild(_miniBox);
        // Every place has its own map; this turns back to the world it lies in, and on again.
        _areaBox = new CheckBox { Text = "This place", ButtonPressed = MapView.AreaWanted, TooltipText = "The map of the place you're in: a town's streets, a dungeon's tunnels, a Hell, another world, the dark between them. Unticked, the world it lies in." };
        _areaBox.Toggled += SetAreaMap;
        _areaBox.SetAnchorsPreset(Control.LayoutPreset.TopRight);
        (_areaBox.OffsetLeft, _areaBox.OffsetTop, _areaBox.OffsetRight, _areaBox.OffsetBottom) = (-460, 8, -330, 44);
        _full.AddChild(_areaBox);
    }

    CheckBox? _areaBox;

    /// <summary>The map of the place the hero's in, or of the world it lies in: both maps follow the switch.</summary>
    public void SetAreaMap(bool on)
    {
        MapView.AreaWanted = on;
        if (_areaBox is not null && _areaBox.ButtonPressed != on) _areaBox.SetPressedNoSignal(on);
        _full?.Recentre();
        _full?.QueueRedraw();
        _mini?.QueueRedraw();
    }

    CheckBox? _namesBox;

    /// <summary>The full map, for a picture or a test.</summary>
    public MapView? FullMapForTest => _full;

    /// <summary>Every name written out on the full map, or only the one pointed at; remembered between games.</summary>
    public void SetAllNames(bool on)
    {
        MapView.AllNames = on;
        _namesBox?.SetPressedNoSignal(on);
        StartScreen.Remember("mapNames", on ? "true" : "false");
        _full?.QueueRedraw();
    }

    readonly Dictionary<string, CheckBox> _markBoxes = [];
    CheckBox? _miniBox;

    /// <summary>The mini map in the corner: there unless the hero's put it away (N, the map's own switch, or the game menu). It steps aside for the journal and the big map whatever they've chosen.</summary>
    public static bool MiniMapWanted { get; set; } = true;
    public bool MiniMapShowing => _mini?.Visible == true;

    public void ToggleMiniMap()
    {
        MiniMapWanted = !MiniMapWanted;
        _miniBox?.SetPressedNoSignal(MiniMapWanted);
        StartScreen.Remember("miniMap", MiniMapWanted ? "true" : "false");
        Toast(MiniMapWanted ? "The mini map is back in its corner. (N puts it away.)" : "The mini map is put away. (N brings it back.)", 3);
    }

    /// <summary>One sort of marker shown or not, on the map and the mini map both; remembered between games.</summary>
    public void SetMark(string mark, bool on)
    {
        if (on) MapView.Off.Remove(mark); else MapView.Off.Add(mark);
        if (_markBoxes.GetValueOrDefault(mark) is { } box) box.SetPressedNoSignal(on);
        StartScreen.Remember("mapOff", string.Join(",", MapView.Off));
        _full?.QueueRedraw();
    }

    public void MapRevealed(List<(int Cx, int Cz)> cells)
    {
        if (cells.Count == 0) return;
        _mini?.Revealed(cells);
        _full?.Revealed(cells);
    }

    public bool MapOpen => _full?.Visible == true;

    public void ToggleMap()
    {
        if (_full is null) return;
        _full.Visible = !_full.Visible;
        _full.Recentre();
        Sound.Ui(_full.Visible ? "open" : "close", -4);
        UpdateMouse();
    }

    // ---- conversations ---------------------------------------------------------------------

    public bool Talking => _talk.Visible;
    public string TalkText => _talkText.Text;

    /// <summary>Who is talking (for the self-test).</summary>
    public string TalkTitle => _talkWho.Text;

    public void Talk(string who, string text, params (string Label, Action Then)[] options)
    {
        _talk.Visible = true;
        _talk.AnchorTop = 0.4f;
        Gear.Visible = false; // only the pack shows it
        _packScroll.Visible = false; // and its list of contents
        _skillRows = 0;
        _talkWho.Text = who;
        _talkText.Text = text;
        Clear(_talkOptions);
        _options.Clear();
        foreach (var (label, then) in options)
        {
            _options.Add((label, then));
            var b = new Button { Text = label, Alignment = HorizontalAlignment.Left, AutowrapMode = TextServer.AutowrapMode.WordSmart };
            b.Pressed += then;
            _talkOptions.AddChild(b);
        }
        UpdateMouse();
    }

    /// <summary>
    /// A conversation about several at once (the company): each one's line, and right under it a row of what can be
    /// done for that one, wrapping as it needs to; then the closing replies. The window takes the screen's height and
    /// the whole list scrolls.
    /// </summary>
    public void TalkGroups(string who, string text, IEnumerable<(string Line, List<(string Label, Action Then)> Options)> groups, params (string Label, Action Then)[] after) =>
        TalkSections(who, text, [("", groups.ToList())], after);

    readonly List<string> _talkHeadings = [];

    /// <summary>The headings of the talk window's sections, in order (for the self-test).</summary>
    public IReadOnlyList<string> TalkHeadings => _talkHeadings;
    /// <summary>Each block's own line on that screen (who they are and how they stand), in order (for the self-test).</summary>
    readonly List<string> _talkLines = [];
    public IReadOnlyList<string> TalkLines => _talkLines;

    /// <summary>
    /// The same, in sections: a heading (the company's apprentices, its pets, its mounts...), a rule under it, and that
    /// section's groups; an empty section is left out. A section with no title has no heading.
    /// </summary>
    public void TalkSections(string who, string text, IEnumerable<(string Title, List<(string Line, List<(string Label, Action Then)> Options)> Groups)> sections, params (string Label, Action Then)[] after) =>
        TalkFolds(who, text, sections.Select(s => (s.Title, (Action?)null, s.Groups)), after);

    /// <summary>
    /// The same, where a section's heading can be a button that folds the section shut and open again (a drop-down):
    /// given a <c>Fold</c>, the heading is that button, marked + when its groups are folded away (given empty) and - when
    /// they're showing.
    /// </summary>
    public void TalkFolds(string who, string text, IEnumerable<(string Title, Action? Fold, List<(string Line, List<(string Label, Action Then)> Options)> Groups)> sections, params (string Label, Action Then)[] after)
    {
        Talk(who, text, after);
        TallTalk();
        _talkHeadings.Clear();
        _talkLines.Clear();
        var at = 0;
        var place = 0;
        foreach (var (title, fold, groups) in sections)
        {
            if (groups.Count == 0 && fold is null) continue;
            if (title.Length > 0)
            {
                var head = new VBoxContainer();
                if (_talkHeadings.Count > 0) head.AddChild(new Control { CustomMinimumSize = new Vector2(0, 10) }); // a breath between sections
                if (fold is null) head.AddChild(new Label { Text = title, LabelSettings = Small(17, new Color("#d8b46a")) });
                else
                {
                    var drop = new Button { Text = $"{(groups.Count > 0 ? "-" : "+")}  {title}", Flat = true, Alignment = HorizontalAlignment.Left };
                    drop.AddThemeFontSizeOverride("font_size", 17);
                    foreach (var colour in new[] { "font_color", "font_hover_color", "font_focus_color", "font_pressed_color" }) drop.AddThemeColorOverride(colour, new Color("#d8b46a"));
                    drop.Pressed += fold;
                    head.AddChild(drop);
                    _options.Insert(at++, (title, fold));
                }
                head.AddChild(new ColorRect { Color = new Color("#d8b46a", 0.55f), CustomMinimumSize = new Vector2(0, 2) });
                _talkOptions.AddChild(head);
                _talkOptions.MoveChild(head, place++);
                _talkHeadings.Add(title);
            }
            TalkBlocks(groups, ref at, ref place);
        }
    }

    void TalkBlocks(List<(string Line, List<(string Label, Action Then)> Options)> groups, ref int at, ref int place)
    {
        foreach (var (line, options) in groups)
        {
            var block = new VBoxContainer();
            _talkLines.Add(line);
            if (line.Length > 0) block.AddChild(new Label { Text = line, AutowrapMode = TextServer.AutowrapMode.Word, Modulate = new Color("#e8dcc4") }); // a row of buttons by itself has no line over it
            var row = new HFlowContainer();
            foreach (var (label, then) in options)
            {
                var b = new Button { Text = label };
                b.Pressed += then;
                row.AddChild(b);
                _options.Insert(at++, (label, then));
            }
            block.AddChild(row);
            block.AddChild(new HSeparator());
            _talkOptions.AddChild(block);
            _talkOptions.MoveChild(block, place++); // in order, above the closing replies
        }
    }

    /// <summary>Puts a control (the volume sliders) among the replies, above them.</summary>
    public void AddToTalk(Control c)
    {
        _talkOptions.AddChild(c);
        _talkOptions.MoveChild(c, 0);
    }

    int _skillRows;

    /// <summary>The window gets the height of the screen, for a long list.</summary>
    public void TallTalk() => _talk.AnchorTop = 0.06f;

    ScrollContainer _packScroll = new();
    VBoxContainer _packList = new();
    Control _talkRow = new();
    readonly List<string> _packTitles = [];

    /// <summary>
    /// The pack's contents under the words, by section (equipped, trades, gear, materials, food), each a heading and its
    /// things wrapped under it, in a scroll of their own that shares the window with the replies.
    /// </summary>
    public void PackSections(IEnumerable<(string Title, IReadOnlyList<string> Lines)> sections, Func<string, IReadOnlyList<(Tristinwold.Gameplay.Item Item, int N)>?>? grid = null)
    {
        Clear(_packList);
        _packTitles.Clear();
        _packTiles.Clear();
        foreach (var (title, lines) in sections)
        {
            if (lines.Count == 0) continue;
            _packTitles.Add(title);
            _packList.AddChild(new Label { Text = title, LabelSettings = Small(13, new Color("#d8b46a")) });
            if (grid?.Invoke(title) is { Count: > 0 } things) { _packList.AddChild(PackGrid(things)); continue; } // a picture of each, with its count
            _packList.AddChild(new Label { Text = string.Join(", ", lines), AutowrapMode = TextServer.AutowrapMode.WordSmart, Modulate = new Color("#e8dcc4"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        }
        _packScroll.ScrollVertical = 0;
        _packScroll.Visible = _packTitles.Count > 0;
    }

    /// <summary>The pack's section headings, in order (for the self-test).</summary>
    public IReadOnlyList<string> PackTitles => _packTitles;

    /// <summary>All the words in the pack's list (for the self-test).</summary>
    public string PackLines => string.Join("\n", _packList.GetChildren().OfType<Label>().Select(l => l.Text).Concat(_packTiles.Where(IsInstanceValid).Select(t => t.TooltipText.Split('\n')[0])));

    /// <summary>The talk window, the pack's list and the replies, as boxes on the screen (for the self-test).</summary>
    public (Rect2 Window, Rect2 List, Rect2 Replies) TalkBoxes => (_talk.GetGlobalRect(), _packScroll.GetGlobalRect(), _talkRow.GetGlobalRect());

    /// <summary>The widest reply's box (for the self-test: none runs past the window).</summary>
    public Rect2 WidestReply => _talkOptions.GetChildren().OfType<Control>().Select(c => c.GetGlobalRect()).OrderByDescending(r => r.End.X).FirstOrDefault();

    /// <summary>
    /// An ability in the skills window, above the replies: its name, what it does, and a row of switches, one for each rank,
    /// lit up to the rank it's at. The next one along is the one that can be clicked, for a skill point.
    /// </summary>
    public void AddSkill(string name, string what, int rank, int most, string? locked, Action? raise)
    {
        var row = new VBoxContainer();
        var top = new HBoxContainer();
        top.AddChild(new Label { Text = name, Modulate = locked is null ? new Color("#ffd27a") : new Color("#9a948a"), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        if (locked is not null) top.AddChild(new Label { Text = locked, Modulate = new Color("#9a948a") });
        for (var i = 0; locked is null && i < most; i++)
        {
            var next = i == rank && raise is not null;
            var on = new CheckButton { ButtonPressed = i < rank, Disabled = !next, TooltipText = $"Rank {i + 1}" };
            if (next) on.Pressed += raise!;
            top.AddChild(on);
        }
        row.AddChild(top);
        row.AddChild(new Label { Text = what, AutowrapMode = TextServer.AutowrapMode.Word, Modulate = locked is null ? Colors.White : new Color("#9a948a") });
        row.AddChild(new HSeparator());
        _talkOptions.AddChild(row);
        _talkOptions.MoveChild(row, _skillRows++);
        if (raise is not null) _options.Insert(0, ($"Raise {name}", raise));
    }

    public void EndTalk()
    {
        _talk.Visible = false;
        Gear.Visible = false;
        UpdateMouse();
    }

    /// <summary>The hero in miniature beside the replies, trying gear on (the pack shows it; any other talk hides it).</summary>
    public GearPreview Gear { get; } = new() { Visible = false };

    /// <summary>The buttons of the replies now showing, in order.</summary>
    public IEnumerable<Button> OptionButtons => _talkOptions.GetChildren().OfType<Button>();

    /// <summary>Picks the first reply that starts with this text, as if clicked (for the self-test).</summary>
    public bool Choose(string startsWith)
    {
        var option = _options.FirstOrDefault(o => o.Label.StartsWith(startsWith, StringComparison.OrdinalIgnoreCase));
        if (option.Then is null) return false;
        option.Then();
        return true;
    }

    public IEnumerable<string> Options => _options.Select(o => o.Label);

    // ---- quests ----------------------------------------------------------------------------

    /// <summary>What a quest-panel row is, in the order they're listed.</summary>
    public enum QuestRow { Tracked, Quest, Work, News }

    /// <summary>One row of the quest panel: a short line, where it is, and the whole of it (for the pointer).</summary>
    public readonly record struct QuestEntry(QuestRow Kind, string Text, string Where, string Full, int Count);

    readonly List<QuestEntry> _entries = [];

    /// <summary>
    /// The quests and news, each cut down to its first clause ("Bitterwell Fort: clear 0/5" and "2.9 km NW" at the right)
    /// and wrapped inside the panel, the same thing twice shown once, in order: the tracked one bright at the top, then the
    /// other quests, then work, then world news (raids, deviants, demons, a rival). Seven lines show; the rest scroll.
    /// </summary>
    public void Track(IEnumerable<string> lines, string? tracked = null)
    {
        var all = lines.Where(l => l.Length > 0).ToList();
        var text = string.Join("\n", all) + "\n" + tracked;
        if (text == _trackedText) return;
        _trackedText = text;
        tracked ??= all.FirstOrDefault();
        _entries.Clear();
        var seen = new Dictionary<string, int>();
        foreach (var line in all)
        {
            var (head, where) = Shorten(line);
            var key = (head.IndexOf(": ", StringComparison.Ordinal) is var colon and > 0 ? head[..colon] : head).Trim().ToLowerInvariant();
            if (seen.TryGetValue(key, out var at)) { _entries[at] = _entries[at] with { Count = _entries[at].Count + 1 }; continue; }
            seen[key] = _entries.Count;
            _entries.Add(new QuestEntry(line == tracked ? QuestRow.Tracked : KindOf(line), head, where, line, 1));
        }
        var ordered = _entries.Select((e, i) => (e, i)).OrderBy(x => x.e.Kind).ThenBy(x => x.i).Select(x => x.e).ToList();
        _entries.Clear();
        _entries.AddRange(ordered);

        foreach (var old in _tracker.GetChildren()) { _tracker.RemoveChild(old); old.QueueFree(); } // gone now, not at the end of the frame, so the panel's height is right at once
        foreach (var e in _entries)
        {
            var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass, TooltipText = e.Full };
            row.AddThemeConstantOverride("separation", 4);
            var colour = e.Kind switch { QuestRow.Tracked => "#ffd84a", QuestRow.Quest => "#f2cf6b", QuestRow.Work => "#d9c78f", _ => "#ff9a7a" };
            row.AddChild(new Label
            {
                Text = e.Count > 1 ? $"{e.Text} ×{e.Count}" : e.Text, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass, TooltipText = e.Full, LabelSettings = Small(RowFont, new Color(colour)),
            });
            if (e.Where.Length > 0)
                row.AddChild(new Label { Text = e.Where, MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsVertical = Control.SizeFlags.ShrinkBegin, LabelSettings = Small(RowFont - 1, new Color("#b8b0a0")) });
            _tracker.AddChild(row);
        }
        TitleQuests();
    }

    static readonly System.Text.RegularExpressions.Regex Bearing = new(
        @"\s*\((here|\d+(?:\.\d+)? k?m (?:north|south|east|west)(?:-(?:east|west))?)[^()]*\)", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>A tracker line cut to one short line, and where it is ("2.9 km NW") pulled out to show at the right.</summary>
    public static (string Text, string Where) Shorten(string line)
    {
        var where = "";
        if (Bearing.Match(line) is { Success: true } m)
        {
            where = m.Groups[1].Value.Replace("north", "N").Replace("south", "S").Replace("east", "E").Replace("west", "W").Replace("-", "").Replace("here", "here");
            line = line.Remove(m.Index, m.Length);
        }
        // Only the first clause of what to do: "Dock work: carry the crate to the warehouse. 3 to go" → "Dock work: carry the crate to the warehouse".
        var colon = line.IndexOf(": ", StringComparison.Ordinal);
        var from = colon is > 0 and < 48 ? colon + 2 : 0;
        var stop = line.Length;
        foreach (var mark in new[] { ". ", "; " })
            if (line.IndexOf(mark, from, StringComparison.Ordinal) is var i and >= 0 && i < stop) stop = i;
        line = line[..stop].TrimEnd('.', ' ', ',');
        return (line, where);
    }

    /// <summary>Threats first after the tracked quest, then quests, then work and news.</summary>
    static QuestRow KindOf(string line)
    {
        bool Starts(params string[] heads) => heads.Any(h => line.StartsWith(h, StringComparison.OrdinalIgnoreCase));
        if (Starts("Raid", "Deviant", "Hunted by", "KORRIN", "YOUR RIVAL", "Your rival", "Outlaw", "The ambush", "News") || line.Contains("demon", StringComparison.OrdinalIgnoreCase)) return QuestRow.News;
        if (Starts("Starter work", "Dock work", "Errand", "Shipyard", "Well rested", "Snares", "Inside ")) return QuestRow.Work;
        return QuestRow.Quest;
    }

    string _trackedText = "";

    /// <summary>Everything the quest tracker was given (for the self-test).</summary>
    public IEnumerable<string> Tracked => _entries.Select(e => e.Full);

    /// <summary>The rows of the quest panel, in order (for the self-test).</summary>
    public IReadOnlyList<QuestEntry> QuestRows => _entries;

    /// <summary>The panel's header (for the self-test).</summary>
    public string QuestsTitle => _questsHead.Text;

    /// <summary>How many rows show without scrolling (for the self-test).</summary>
    public int QuestLinesInView => _questsFolded ? 0 : (int)Math.Floor(Math.Max(0, _questScroll.Size.Y + 1) / OneLine);

    /// <summary>The quest scroll's height and one line's (for the self-test).</summary>
    public (float Scroll, float Line) QuestViewSize => (_questScroll.Size.Y, OneLine);

    /// <summary>The journal: the main story's next step first (it's on the tracker too), then the quests taken.</summary>
    public void ShowJournal(QuestLog log, string? story = null)
    {
        Clear(_journal);
        if (story is not null) _journal.AddChild(new Label { Text = story, AutowrapMode = TextServer.AutowrapMode.Word, Modulate = new Color(1f, 0.85f, 0.4f) });
        foreach (var e in log.Entries.OrderBy(e => e.Stage == QuestStage.Done))
            _journal.AddChild(new Label
            {
                Text = $"{e.Quest.Title}{(e.Stage == QuestStage.Done ? "  (done)" : "")}\n   From {e.Quest.GiverName} of {e.Quest.GiverHomeName}. {e.Objective}. Reward: {e.Quest.Reward} crowns.",
                AutowrapMode = TextServer.AutowrapMode.Word,
                Modulate = e.Stage == QuestStage.Done ? new Color(1, 1, 1, 0.45f) : Colors.White,
            });
        if (log.Entries.Count == 0) _journal.AddChild(new Label { Text = story is null ? "No quests yet. Look for people marked with \"!\" and ask them for work." : "No other quests yet. Look for people marked with \"!\" and ask them for work." });
    }

    Label _fightMark = null!;

    /// <summary>The "ready to fight players" mark, shown while it's so.</summary>
    public void FightReady(bool ready)
    {
        if (_fightMark is not null && _fightMark.Visible != ready) _fightMark.Visible = ready;
    }

    public bool FightMarkShowing => _fightMark?.Visible == true;

    string _councilsShown = "";

    /// <summary>
    /// The Towns page: each town the hero sits on the council of, rules, or was thrown off, what it is and how it stands;
    /// and a button for each way they can vote on what's before its council, from wherever they are.
    /// </summary>
    public void ShowCouncils(IReadOnlyList<(string Head, string Body, IReadOnlyList<(string Label, Action Act)> Votes)> rows, bool force = false)
    {
        var key = string.Join("|", rows.Select(r => r.Head + r.Body + string.Join(",", r.Votes.Select(v => v.Label))));
        if (!force && key == _councilsShown && _councils.GetChildCount() > 0) return; // as it was: leave it, scrolled where it is
        _councilsShown = key;
        _councilVotes.Clear();
        Clear(_councils);
        if (rows.Count == 0)
            _councils.AddChild(new Label { Text = "You don't sit on any town's council yet. Do good in a town until it thinks well of you, then ask one of its councillors (or the clerk) for a seat. A colony you found has a council of its own, and you rule it.", AutowrapMode = TextServer.AutowrapMode.Word });
        foreach (var (head, body, votes) in rows)
        {
            _councils.AddChild(new Label { Text = head, AutowrapMode = TextServer.AutowrapMode.Word, Modulate = new Color(1f, 0.85f, 0.4f) });
            _councils.AddChild(new Label { Text = body, AutowrapMode = TextServer.AutowrapMode.Word });
            foreach (var (label, act) in votes)
            {
                var button = new Button { Text = label, Alignment = HorizontalAlignment.Left, SizeFlagsHorizontal = Control.SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(0, 34) };
                button.Pressed += act;
                _councils.AddChild(button);
                _councilVotes.Add((label, act));
            }
            _councils.AddChild(new Label { Text = "" });
        }
    }

    readonly List<(string Label, Action Act)> _councilVotes = [];

    /// <summary>Presses a vote button on the Towns page, by the start of its label (for the self-test).</summary>
    public bool PressCouncilVote(string startsWith)
    {
        var (label, act) = _councilVotes.FirstOrDefault(v => v.Label.StartsWith(startsWith, StringComparison.OrdinalIgnoreCase));
        if (act is null) return false;
        act();
        return true;
    }

    /// <summary>The Towns page's lines as they show (for the self-test).</summary>
    public IEnumerable<string> CouncilLines => _councils.GetChildren().OfType<Label>().Where(l => !l.IsQueuedForDeletion()).Select(l => l.Text);

    public void OpenJournal()
    {
        if (!_window.Visible) ToggleWindow();
        _tabs.CurrentTab = JournalTab;
    }

    int JournalTab => _tabs.GetTabIdxFromControl(_journal.GetParent<Control>());

    /// <summary>The window's open on the journal (J then closes it).</summary>
    public bool JournalShowing => _window.Visible && _tabs.CurrentTab == JournalTab;

    /// <summary>The journal's lines as they show (for the self-test).</summary>
    public IEnumerable<string> JournalLines => _journal.GetChildren().OfType<Label>().Where(l => !l.IsQueuedForDeletion()).Select(l => l.Text);

    void UpdateMouse()
    {
        if (DisplayServer.GetName() == "headless") return;
        Input.MouseMode = _window.Visible || Talking || MapOpen ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
    }

    Label _reputeSheet = new(), _reputeNumber = new();
    ColorRect _reputeFill = new();

    /// <summary>The reputation meter: 0 in the middle, a short bar out to the right for good standing and to the left for bad.</summary>
    Control ReputeMeter()
    {
        var meter = new Control { CustomMinimumSize = new Vector2(260, 16), TooltipText = "Your reputation here, from -5 to +5", MouseFilter = Control.MouseFilterEnum.Ignore };
        var back = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = Control.MouseFilterEnum.Ignore };
        back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        meter.AddChild(back);
        meter.AddChild(_reputeFill = new ColorRect { AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorTop = 0, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore });
        meter.AddChild(new ColorRect { Color = new Color(1, 1, 1, 0.5f), AnchorLeft = 0.5f, AnchorRight = 0.5f, AnchorBottom = 1, OffsetLeft = -1, OffsetRight = 1, MouseFilter = Control.MouseFilterEnum.Ignore });
        meter.AddChild(_reputeNumber = new Label { Text = "0", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore });
        _reputeNumber.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _reputeNumber.AddThemeFontSizeOverride("font_size", 12);
        _reputeNumber.AddThemeColorOverride("font_outline_color", Colors.Black);
        _reputeNumber.AddThemeConstantOverride("outline_size", 4);
        return meter;
    }

    /// <summary>The number on the meter (for the self-test), and how far its bar reaches from the middle, as a share of the meter.</summary>
    public string ReputeNumber => _reputeNumber.Text;
    public float ReputeReach => _reputeFill.AnchorRight - _reputeFill.AnchorLeft;

    /// <summary>How the hero stands where they are, from -5 to +5.</summary>
    public void ShowReputeMeter(double view, string where)
    {
        _reputeNumber.Text = Tristinwold.World.ReputationBook.Number(view);
        var reach = (float)(view / 10);
        (_reputeFill.AnchorLeft, _reputeFill.AnchorRight) = reach < 0 ? (0.5f + reach, 0.5f) : (0.5f, 0.5f + reach);
        _reputeFill.Color = reach < 0 ? new Color("#b03a3a") : new Color("#3e9a6a");
        _reputeNumber.GetParent<Control>().TooltipText = $"Your reputation in {where}, from -5 to +5";
    }

    public void ShowRepute(string text) => _reputeSheet.Text = text;

    static ProgressBar Bar(Container parent, string colour)
    {
        var bar = new ProgressBar { MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new Vector2(260, 14) };
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat { BgColor = new Color(colour) });
        parent.AddChild(bar);
        return bar;
    }

    static ScrollContainer Scroll(string name, VBoxContainer content)
    {
        var s = new ScrollContainer { Name = name };
        content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        s.AddChild(content);
        return s;
    }

    public void ToggleWindow()
    {
        _window.Visible = !_window.Visible;
        if (_window.Visible) Unread = 0; // the journal's open: the news waiting there has been seen
        UpdateMouse();
        Sound.Ui(_window.Visible ? "open" : "close", -4);
    }

    /// <summary>
    /// A word to the player: always in the chronicle. A short reply to what they just did shows a moment at the left too;
    /// anything longer waits in the journal, with only a count on the screen to say so (see HudNews).
    /// </summary>
    public void Toast(string text, double seconds = 7)
    {
        _toasts.Add((text, Time.GetTicksMsec() / 1000.0 + seconds));
        Log(text);
        if (IsShort(text)) OnScreen(text, ToastStays);
        else Unread++;
    }

    /// <summary>The last thing the chronicle heard (for the self-test).</summary>
    public string LastLine => _chronicle.Count > 0 ? _chronicle[^1] : "";

    /// <summary>Whether the chronicle has heard something lately (for the self-test).</summary>
    public bool Heard(string part) => _chronicle.Any(c => c.Contains(part));
    /// <summary>The last few lines of the chronicle, for the self-test's failure messages.</summary>
    public string Recent(int lines) => string.Join(" | ", _chronicle.TakeLast(lines));

    public void Log(string text)
    {
        _chronicle.Add(text);
        if (_chronicle.Count > 120) _chronicle.RemoveAt(0);
        _log.Text = string.Join("\n", _chronicle);
    }

    public void Center(string text) => _center.Text = text;
    public string CenterText => _center.Text;

    /// <summary>The companions following, one line each.</summary>
    public void Party(IEnumerable<string> lines) => _party.Text = string.Join("\n", lines);

    /// <summary>
    /// The companions' names, levels and health, out of the way in the bottom-right corner; with the on-screen
    /// controls there, under the mini-map instead.
    /// </summary>
    void PlaceParty()
    {
        if (_party is null) return;
        (_party.AnchorLeft, _party.AnchorRight) = (1, 1);
        (_party.OffsetLeft, _party.OffsetRight) = (-360, -24);
        if (_touchEnabled)
        {
            (_party.AnchorTop, _party.AnchorBottom, _party.OffsetTop, _party.OffsetBottom) = (0, 0, 236, 420);
            _party.VerticalAlignment = VerticalAlignment.Top;
        }
        else
        {
            (_party.AnchorTop, _party.AnchorBottom, _party.OffsetTop, _party.OffsetBottom) = (1, 1, -200, -20);
            _party.VerticalAlignment = VerticalAlignment.Bottom;
        }
    }

    public void Update(Player p, string area, string status)
    {
        _health.Value = p.Stats.Health / p.Stats.MaxHealth * 100;
        _mana.Value = p.Stats.Mana / p.Stats.MaxMana * 100;
        _stamina.Value = p.Stats.Stamina / p.Stats.MaxStamina * 100;
        _limit.Value = p.Stats.Limit;
        _crowns.Text = $"Level {p.Hero.Level} {p.Class.Name}{(p.GuildTitle.Length > 0 ? $", {p.GuildTitle}" : "")}{(p.Hero.Points > 0 ? $" ({p.Hero.Points} to spend, K)" : "")}    {p.Crowns} crowns    {p.Meat} meat"
            + (p.Class.Elemental ? $"    {p.Element}" : "") + (p.ElementalBarrierMax > 0 ? $"    ELEMENTAL BODY {p.ElementalBarrier:0}/{p.ElementalBarrierMax:0}" : "") + (p.BeastBodyMax > 0 ? $"    BEAST BODY {p.BeastBody:0}/{p.BeastBodyMax:0}" : p.BeastMendingFor > 0 ? $"    beast body mending {p.BeastMendingFor:0}s" : "") + (p.Stats.LimitReady ? "    LIMIT READY (R)" : "");
        _area.Text = area;
        _status.Text = status;
        var now = Time.GetTicksMsec() / 1000.0;
        _toasts.RemoveAll(t => t.Until < now);
        TendToasts(now);
        ShowXp(p.Hero.Level, p.Hero.Xp);
    }

    public void ShowBoard(IReadOnlyList<PublicContract> contracts)
    {
        Clear(_board);
        foreach (var c in contracts)
        {
            var row = new HBoxContainer();
            row.AddChild(new Label { Text = $"{c.Title}\n   {c.PostedBy} | {c.Where} | {c.Pay} crowns", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.Word, Modulate = c.Status == ContractStatus.Done ? new Color(1, 1, 1, 0.4f) : Colors.White });
            if (c.Status == ContractStatus.Open) AddButton(row, "Take it", new ClaimContract(c.Id));
            else if (c.Status == ContractStatus.Claimed && c.ClaimedBy == Company)
            {
                AddButton(row, "Done", new FinishContract(c.Id));
                AddButton(row, "Abandon", new AbandonContract(c.Id));
            }
            else row.AddChild(new Label { Text = c.Status == ContractStatus.Done ? "done" : $"{c.ClaimedBy}'s" });
            _board.AddChild(row);
        }
    }

    public void ShowCompanies(IReadOnlyList<GroupView> groups)
    {
        Clear(_companies);
        foreach (var g in groups)
            _companies.AddChild(new Label { Text = $"{g.Player}'s company {(g.Online ? "- " + (g.Area.Length > 0 ? g.Area : "somewhere") : "(resting)")}\n   {string.Join(", ", g.Party)}" });
    }

    string? _rival;
    Label? _rivalLabel;

    /// <summary>The hero's own rival, at the head of the deviants tab.</summary>
    public void ShowRival(string text)
    {
        _rival = text;
        if (_rivalLabel is not null && IsInstanceValid(_rivalLabel) && !_rivalLabel.IsQueuedForDeletion()) { _rivalLabel.Text = text; return; }
        _deviants.AddChild(_rivalLabel = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.Word, Modulate = new Color("#ff9a7a") });
        _deviants.MoveChild(_rivalLabel, 0);
    }

    public void ShowDeviants(string worldJson)
    {
        Clear(_deviants);
        if (_rival is not null) { _rivalLabel = null; ShowRival(_rival); }
        try
        {
            var world = Deviant.DeviantWorld.FromJson(worldJson);
            foreach (var n in world.All.OrderByDescending(n => n.Alive).ThenByDescending(n => n.Rank))
                _deviants.AddChild(new Label
                {
                    Text = $"{n.Rank.ToString().ToUpperInvariant()}  {n.FullName}{(n.Alive ? "" : " (fallen)")}\n   {n.Species}, level {n.Level}, from {n.HomeArea}\n   {string.Join("; ", n.Traits.Select(t => t.Label))}",
                    AutowrapMode = TextServer.AutowrapMode.Word,
                });
        }
        catch (Exception) { /* keep the last good roster */ }
    }

    void AddButton(Container row, string text, Message message)
    {
        var b = new Button { Text = text };
        b.Pressed += () => Send?.Invoke(message);
        row.AddChild(b);
    }

    static void Clear(Node n)
    {
        foreach (var child in n.GetChildren()) child.QueueFree();
    }
}
