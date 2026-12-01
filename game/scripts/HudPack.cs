using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>The pack's materials, herbs, trophies, food and drink as a grid of little pictures, each with its count.</summary>
public partial class Hud
{
    readonly List<Button> _packTiles = [];

    /// <summary>The pictures in the pack's grid (for the self-test).</summary>
    public IReadOnlyList<Button> PackTiles => _packTiles.Where(IsInstanceValid).ToList();

    /// <summary>
    /// A tile for each thing: its picture, how many there are in the corner, and its name and what it is when pointed
    /// at (or tapped, on a phone, where there's nothing to point with).
    /// </summary>
    Control PackGrid(IReadOnlyList<(Item Item, int N)> things)
    {
        var flow = new HFlowContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 4);
        flow.AddThemeConstantOverride("v_separation", 4);
        var count = new LabelSettings { FontSize = 13, FontColor = new Color("#fff4dc"), OutlineSize = 5, OutlineColor = new Color(0, 0, 0, 0.9f) };
        foreach (var (item, n) in things)
        {
            var name = Items.Count(item.Id, n);
            var tile = new Button
            {
                CustomMinimumSize = new Vector2(54, 54), TooltipText = $"{name}\n{item.Text}", ExpandIcon = true,
                IconAlignment = HorizontalAlignment.Center, VerticalIconAlignment = VerticalAlignment.Center, FocusMode = Control.FocusModeEnum.None,
            };
            tile.SetMeta("item", item.Id);
            tile.SetMeta("count", n);
            tile.Icon = ItemIcons.For(item, better => { if (IsInstanceValid(tile)) tile.Icon = better; });
            tile.AddChild(new Label
            {
                Text = n > 1 ? n.ToString() : "", LabelSettings = count, HorizontalAlignment = HorizontalAlignment.Right, MouseFilter = Control.MouseFilterEnum.Ignore,
                AnchorLeft = 0, AnchorTop = 1, AnchorRight = 1, AnchorBottom = 1, OffsetLeft = 2, OffsetTop = -19, OffsetRight = -4, OffsetBottom = -1,
            });
            tile.Pressed += () => Toast($"{name}. {item.Text}", 4);
            flow.AddChild(tile);
            _packTiles.Add(tile);
        }
        return flow;
    }
}
