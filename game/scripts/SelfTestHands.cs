using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// The hero's hands in first person, and a weapon in each (--hands-only). Out behind the shoulder there are no hands
    /// in the view; through the hero's eyes there are two, low in front, right and left; a one-handed weapon shows in the
    /// right with a shield in the left; a second one-handed weapon can be held in the off hand from the pack (a sword and
    /// an axe; two swords), at half its worth, and the body carries it too; a two-handed weapon has both hands on it and
    /// sends the second weapon back; a blow swings a hand; and stepping back out puts the hands away.
    /// </summary>
    async Task HandsTest()
    {
        var p = main.PlayerNode;
        await Frames(10);
        var wasFirst = Player.FirstPersonWanted;
        Player.FirstPersonWanted = false;
        await Teleport(new Vector3(-30, 0, 40));
        foreach (var slot in new[] { Slot.Weapon, Slot.Offhand }) p.Pack.Unequip(slot);
        foreach (var id in new[] { "iron_sword", "iron_sword", "iron_axe", "iron_shield", "iron_greatsword", "wooden_bow", "hunting_crossbow", "apprentice_staff" }) p.Pack.Add(id);
        p.Dress();
        await Frames(5);
        Check(!p.HandsForTest.Shown, "from behind the shoulder, there are no hands held up in the view");

        main.ToggleViewForTest();
        await Frames(10);
        var h = p.HandsForTest;
        var (right, left) = p.FistsForTest;
        Check(p.InFirstPerson && h.Shown && h.Right == "fist" && h.Left == "fist", $"through the hero's eyes, their two fists are up ({h.Right}, {h.Left})");
        Check(right.Z < -0.25f && left.Z < -0.25f && right.X > 0.05f && left.X < -0.05f && right.Y is < 0 and > -0.5f && left.Y is < 0 and > -0.5f,
            $"in front of them and low, one each side (right {right.X:0.00}, {right.Y:0.00}, {right.Z:0.00}; left {left.X:0.00}, {left.Y:0.00}, {left.Z:0.00})");
        var seen = p.Camera.GetNode<Node3D>("Hands").FindChildren("*", "GeometryInstance3D", true, false).OfType<GeometryInstance3D>().ToList();
        Check(seen.Count >= 4 && seen.All(m => m.CastShadow == GeometryInstance3D.ShadowCastingSetting.Off), $"they cast no shadow of their own: the body does that ({seen.Count} pieces)");

        async Task<(bool Shown, string Right, string Left, bool BothOnIt, bool Paired)> Wearing(params string[] ids)
        {
            foreach (var id in ids) p.Pack.Equip(id);
            p.Dress();
            await Frames(6);
            return p.HandsForTest;
        }

        h = await Wearing("iron_sword", "iron_shield");
        Check(h is { Right: "iron_sword", Left: "iron_shield", BothOnIt: false, Paired: false }, $"a sword in the right hand and a shield in the left ({h.Right}, {h.Left})");

        // A second weapon, from the pack.
        var damage = p.Pack.Damage;
        Check(main.HoldInOffhandForTest("iron_axe") && p.Pack.WornIn(Slot.Offhand)?.Id == "iron_axe" && p.Pack.Count("iron_shield") == 1, "the pack offers a one-handed axe for the off hand, and the shield goes back in the pack");
        main.HudNode.EndTalk();
        await Frames(6);
        h = p.HandsForTest;
        Check(h is { Right: "iron_sword", Left: "iron_axe", Paired: true }, $"a sword in one hand and an axe in the other ({h.Right}, {h.Left})");
        Check(Math.Abs(p.Pack.Damage - (damage + Items.Get("iron_axe")!.Damage * Hands.OffhandShare)) < 1e-6, $"the axe gives half of what it would in the main hand (+{p.Pack.Damage:P0} in all)");
        Check(p.Figure is Figure { Paired: true }, "and the hero's body carries them both, and swings them both");
        Check(main.HoldInOffhandForTest("iron_sword") && p.Pack.WornIn(Slot.Offhand)?.Id == "iron_sword", "or two swords");
        main.HudNode.EndTalk();
        await Frames(6);
        Check(p.HandsForTest is { Right: "iron_sword", Left: "iron_sword", Paired: true }, "one in each hand");
        Check(!main.HoldInOffhandForTest("iron_greatsword"), "a two-handed sword isn't offered for the off hand");

        // A blow: a hand swings, and with one in each hand they take turns.
        p.Figure.Attack();
        p.TendHandsForTest(0.02);
        Check(p.HandSwingingForTest, "a blow swings a hand");
        for (var i = 0; i < 40; i++) p.TendHandsForTest(0.02);
        Check(!p.HandSwingingForTest, "and it comes back to rest");

        h = await Wearing("iron_greatsword");
        Check(h is { Right: "iron_greatsword", Left: "fist", BothOnIt: true, Paired: false } && p.Pack.WornIn(Slot.Offhand) is null, $"a two-handed sword has both hands on it, and the second weapon's back in the pack ({h.Right}, {h.Left})");
        (right, left) = p.FistsForTest;
        Check(right.DistanceTo(left) is > 0.08f and < 0.4f, $"the two fists one above the other on its grip ({right.DistanceTo(left):0.00} m apart)");
        h = await Wearing("wooden_bow");
        Check(h is { Left: "wooden_bow", Right: "fist", BothOnIt: true }, $"a bow's in the left hand, the right at the string ({h.Right}, {h.Left})");
        h = await Wearing("hunting_crossbow");
        Check(h is { Right: "hunting_crossbow", BothOnIt: true }, $"a crossbow's levelled in both ({h.Right}, {h.Left})");
        h = await Wearing("apprentice_staff");
        Check(h is { Right: "apprentice_staff", Left: "fist", BothOnIt: false }, $"a staff's in the right hand, the left free ({h.Right}, {h.Left})");

        main.ToggleViewForTest();
        await Frames(10);
        Check(!p.InFirstPerson && !p.HandsForTest.Shown, "back out behind the shoulder, the hands are put away");

        foreach (var slot in new[] { Slot.Weapon, Slot.Offhand }) p.Pack.Unequip(slot);
        p.Dress();
        Player.FirstPersonWanted = wasFirst;
        await Frames(5);
    }
}
