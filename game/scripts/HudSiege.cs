using Godot;

namespace Tristinwold.Game;

/// <summary>
/// The siege on screen (see Main.TendSiege): a banner across the top for each wave ("WAVE II", gold between rules,
/// and a line under it), fading in and out; and a line under it while a siege is on, saying how it stands and the
/// guards' orders.
/// </summary>
public partial class Hud
{
    Control? _banner;
    Label? _bannerTitle, _bannerSub, _siegeLine;
    Tween? _bannerTween;

    /// <summary>The banner's text now (for the self-test), or null when it's gone.</summary>
    public string? BannerShowing => _banner is { Visible: true } && _bannerTitle is not null ? _bannerTitle.Text : null;
    public string? SiegeLineShowing => _siegeLine is { Visible: true } ? _siegeLine.Text : null;

    static Label Lettered(int size, Color colour)
    {
        var l = new Label { HorizontalAlignment = HorizontalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", colour);
        l.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.03f, 0.02f));
        l.AddThemeConstantOverride("outline_size", Math.Max(4, size / 6));
        return l;
    }

    void MakeBanner()
    {
        var gold = new Color("#e8c46a");
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
        box.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
        (box.OffsetLeft, box.OffsetRight, box.OffsetTop, box.OffsetBottom) = (-320, 320, 120, 230);
        box.AddThemeConstantOverride("separation", 4);
        box.AddChild(new ColorRect { Color = new Color(gold, 0.8f), CustomMinimumSize = new Vector2(0, 2), MouseFilter = Control.MouseFilterEnum.Ignore });
        box.AddChild(_bannerTitle = Lettered(44, gold));
        box.AddChild(new ColorRect { Color = new Color(gold, 0.8f), CustomMinimumSize = new Vector2(0, 2), MouseFilter = Control.MouseFilterEnum.Ignore });
        box.AddChild(_bannerSub = Lettered(18, new Color("#f2eadb")));
        _bannerSub.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        AddChild(_banner = box);
        box.Visible = false;
    }

    /// <summary>A banner across the top: a title and a line under it, for a while.</summary>
    public void Banner(string title, string line, double seconds)
    {
        if (_banner is null) MakeBanner();
        _bannerTitle!.Text = title;
        _bannerSub!.Text = line;
        _banner!.Visible = true;
        _banner.Modulate = new Color(1, 1, 1, 0);
        _bannerTween?.Kill();
        _bannerTween = CreateTween();
        _bannerTween.TweenProperty(_banner, "modulate:a", 1f, 0.35);
        _bannerTween.TweenInterval(Math.Max(0.5, seconds - 1));
        _bannerTween.TweenProperty(_banner, "modulate:a", 0f, 0.65);
        _bannerTween.TweenCallback(Callable.From(() => _banner.Visible = false));
        Log($"{title}: {line}");
    }

    Label? _hellsLine;
    public string? HellsLineShowing => _hellsLine is { Visible: true } ? _hellsLine.Text : null;

    /// <summary>Where the hero is in the Nine Hells, their Demi-crowns and the price on them; null takes it away.</summary>
    public void HellsLine(string? text)
    {
        if (text is null) { if (_hellsLine is not null) _hellsLine.Visible = false; return; }
        if (_hellsLine is null)
        {
            AddChild(_hellsLine = Lettered(16, new Color("#ffc8a0")));
            _hellsLine.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
            (_hellsLine.OffsetLeft, _hellsLine.OffsetRight, _hellsLine.OffsetTop, _hellsLine.OffsetBottom) = (-320, 320, 74, 118);
        }
        _hellsLine.Text = text;
        _hellsLine.Visible = true;
    }

    /// <summary>How the siege stands and the guards' orders, under the top of the screen; null takes it away.</summary>
    public void SiegeLine(string? text)
    {
        if (text is null) { if (_siegeLine is not null) _siegeLine.Visible = false; return; }
        if (_siegeLine is null)
        {
            AddChild(_siegeLine = Lettered(16, new Color("#f2eadb")));
            _siegeLine.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
            (_siegeLine.OffsetLeft, _siegeLine.OffsetRight, _siegeLine.OffsetTop, _siegeLine.OffsetBottom) = (-300, 300, 74, 118);
        }
        _siegeLine.Text = text;
        _siegeLine.Visible = true;
    }
}
