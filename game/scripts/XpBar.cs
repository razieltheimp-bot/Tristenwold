using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// The hero's road to their next level: a thin gold bar right over the quick keys, as wide as they are, filling from the
/// left as experience comes in and empty again on a new level, with "Level 7: 340 / 512" written small across it.
/// </summary>
public partial class Hud
{
    const float XpBarTall = 12, XpBarGap = 4;

    Control _xpBar = new();
    ColorRect _xpFill = new();
    Label _xpText = new();

    Control MakeXpBar()
    {
        var bar = new Control { Visible = false, MouseFilter = Control.MouseFilterEnum.Ignore };
        var back = new ColorRect { Color = new Color(0, 0, 0, 0.55f), MouseFilter = Control.MouseFilterEnum.Ignore };
        back.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        bar.AddChild(back);
        bar.AddChild(_xpFill = new ColorRect { Color = new Color("#d8b25a"), AnchorRight = 0, AnchorBottom = 1, MouseFilter = Control.MouseFilterEnum.Ignore });
        (_xpFill.OffsetLeft, _xpFill.OffsetTop, _xpFill.OffsetRight, _xpFill.OffsetBottom) = (1, 1, -1, -1);
        bar.AddChild(_xpText = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MouseFilter = Control.MouseFilterEnum.Ignore,
            LabelSettings = new LabelSettings { FontSize = 10, FontColor = Colors.White, OutlineSize = 3, OutlineColor = new Color(0, 0, 0, 0.9f) },
        });
        _xpText.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        (_xpText.OffsetTop, _xpText.OffsetBottom) = (-3, 3); // the words a touch taller than the bar, so they read
        return bar;
    }

    /// <summary>Right over the quick keys, wherever they are (one row on a keyboard, two on a touch screen), and as wide.</summary>
    void PlaceXpBar()
    {
        (_xpBar.AnchorLeft, _xpBar.AnchorRight, _xpBar.AnchorTop, _xpBar.AnchorBottom) = (_bar.AnchorLeft, _bar.AnchorRight, _bar.AnchorTop, _bar.AnchorBottom);
        var bottom = _bar.OffsetTop - XpBarGap;
        (_xpBar.OffsetLeft, _xpBar.OffsetRight, _xpBar.OffsetTop, _xpBar.OffsetBottom) = (_bar.OffsetLeft, _bar.OffsetRight, bottom - XpBarTall, bottom);
    }

    /// <summary>How far the hero is along to their next level, drawn (with the quick keys: hidden when they are).</summary>
    public void ShowXp(int level, int xp)
    {
        if (_xpBar.OffsetRight != _bar.OffsetRight || _xpBar.OffsetBottom != _bar.OffsetTop - XpBarGap) PlaceXpBar();
        _xpBar.Visible = _bar.Visible && _bar.OffsetTop != 0;
        var need = Math.Max(1, Hero.XpToNext(level));
        _xpFill.AnchorRight = (float)Math.Clamp((double)xp / need, 0, 1);
        _xpText.Text = $"Level {level}: {xp} / {need}";
    }

    // ---- for the self-test ----------------------------------------------------------------------

    /// <summary>How much of the bar is filled (0 to 1), what it says, whether it shows, and where it and the quick keys are.</summary>
    public float XpFill => _xpFill.AnchorRight;
    public string XpText => _xpText.Text;
    public bool XpBarShowing => _xpBar.IsVisibleInTree();
    public Rect2 XpBarRect => _xpBar.GetGlobalRect();
    public Rect2 QuickKeysRect => _bar.GetGlobalRect();
}
