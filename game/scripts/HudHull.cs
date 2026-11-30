using Godot;

namespace Tristinwold.Game;

/// <summary>
/// The hull bar: a timber-brown bar under the hero's own four, with the vessel's name and how sound she is, shown only
/// while they're aboard something that floats or flies (their ship, a voyage, the skyboat). The lines under the bars
/// step down out of its way while it shows.
/// </summary>
public partial class Hud
{
    ProgressBar? _hull;
    Label? _hullText;
    const float HullRoom = 18;

    /// <summary>Shows the hull bar (0-100) with what it's the hull of, or hides it (null).</summary>
    public void ShowHull(double? hull, string vessel = "")
    {
        if (_hull is null)
        {
            if (hull is null || _limit.GetParent() is not Container bars) return;
            _hull = Bar(bars, "#8a5a2e");
            bars.MoveChild(_hull, _limit.GetIndex() + 1);
            _hull.AddChild(_hullText = new Label
            {
                AnchorRight = 1, AnchorBottom = 1, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                LabelSettings = new LabelSettings { FontSize = 10, OutlineSize = 3, OutlineColor = Colors.Black },
            });
            _hull.Visible = false;
        }
        var show = hull is not null;
        if (show) _hull.Value = Math.Clamp(hull!.Value, 0, 100);
        if (_hullText is not null && show) _hullText.Text = $"{vessel}: hull {hull:0}%";
        if (_hull.Visible == show) return;
        _hull.Visible = show;
        foreach (var label in new Control[] { _area, _fightMark, _status, _toastLabel }) // the lines under the bars make room for it
            label.Position += new Vector2(0, show ? HullRoom : -HullRoom);
    }

    /// <summary>For the self-test: whether the hull bar shows, and what it reads.</summary>
    public bool HullShowing => _hull is { Visible: true };
    public double HullValue => _hull?.Value ?? 0;
    public string HullText => _hullText?.Text ?? "";
}
