using Xunit;

namespace Tristinwold.Gameplay.Tests;

/// <summary>What a hero has in each hand: a second weapon in the off hand, and how each kind of weapon is held.</summary>
public class HandsTests
{
    static Pack With(params string[] ids)
    {
        var pack = new Pack();
        foreach (var id in ids) pack.Add(id);
        return pack;
    }

    [Fact]
    public void A_second_one_handed_weapon_goes_in_the_off_hand_beside_a_one_handed_weapon_at_half_its_worth()
    {
        var pack = With("iron_sword", "iron_sword", "iron_axe", "iron_shield", "iron_greatsword", "oak_wand");
        Assert.False(pack.CanPair("iron_axe")); // nothing in the main hand yet
        Assert.True(pack.Equip("iron_sword"));
        Assert.True(pack.CanPair("iron_axe"));
        Assert.True(pack.CanPair("iron_sword")); // two swords: there's another in the pack
        Assert.False(pack.CanPair("iron_greatsword")); // not a two-hander
        Assert.False(pack.CanPair("iron_shield")); // a shield goes on the ordinary way
        Assert.False(pack.CanPair("steel_sword")); // not carried

        var (sword, axe) = (Items.Get("iron_sword")!, Items.Get("iron_axe")!);
        Assert.True(pack.EquipOffhand("iron_axe"));
        Assert.True(pack.Paired);
        Assert.Equal(("iron_sword", "iron_axe", 0), (pack.WornIn(Slot.Weapon)!.Id, pack.WornIn(Slot.Offhand)!.Id, pack.Count("iron_axe")));
        Assert.Equal(sword.Damage + axe.Damage * Hands.OffhandShare, pack.Damage, 6);

        // The other sword instead: the axe goes back in the pack.
        Assert.True(pack.EquipOffhand("iron_sword"));
        Assert.Equal(("iron_sword", 1, 0), (pack.WornIn(Slot.Offhand)!.Id, pack.Count("iron_axe"), pack.Count("iron_sword")));
        Assert.Equal(sword.Damage * (1 + Hands.OffhandShare), pack.Damage, 6);

        // A shield takes the off hand back, and counts in full, as it always did.
        Assert.True(pack.Equip("iron_shield"));
        Assert.False(pack.Paired);
        Assert.Equal((1, Items.Get("iron_shield")!.Armor), (pack.Count("iron_sword"), pack.Armor));

        // A two-hander, or anything that isn't one-handed, sends a second weapon back to the pack.
        Assert.True(pack.EquipOffhand("iron_sword"));
        Assert.True(pack.Equip("iron_greatsword"));
        Assert.Null(pack.WornIn(Slot.Offhand));
        Assert.True(pack.Equip("iron_sword"));
        Assert.True(pack.EquipOffhand("iron_axe"));
        Assert.True(pack.Equip("oak_wand"));
        Assert.Null(pack.WornIn(Slot.Offhand));
        Assert.Equal(1, pack.Count("iron_axe"));
        Assert.False(pack.EquipOffhand("iron_axe")); // a wand in the main hand: no second weapon beside it
    }

    [Fact]
    public void Each_kind_of_weapon_is_held_its_own_way()
    {
        Item Of(string id) => Items.Get(id)!;
        Assert.Equal(new Holding(Hold.Fists, null, null, false, false), Hands.Of(null, null));
        Assert.Equal(new Holding(Hold.Fists, null, Of("iron_shield"), false, false), Hands.Of(null, Of("iron_shield")));
        Assert.Equal(new Holding(Hold.OneHanded, Of("iron_sword"), null, false, false), Hands.Of(Of("iron_sword"), null));
        Assert.Equal(new Holding(Hold.OneHanded, Of("iron_sword"), Of("iron_shield"), false, false), Hands.Of(Of("iron_sword"), Of("iron_shield")));
        Assert.Equal(new Holding(Hold.OneHanded, Of("iron_sword"), Of("iron_axe"), false, true), Hands.Of(Of("iron_sword"), Of("iron_axe"))); // a sword and an axe
        Assert.Equal(new Holding(Hold.OneHanded, Of("iron_sword"), Of("iron_sword"), false, true), Hands.Of(Of("iron_sword"), Of("iron_sword"))); // two swords
        Assert.Equal(new Holding(Hold.TwoHanded, Of("iron_greatsword"), null, true, false), Hands.Of(Of("iron_greatsword"), null));
        Assert.Equal(new Holding(Hold.TwoHanded, Of("iron_greataxe"), null, true, false), Hands.Of(Of("iron_greataxe"), Of("spellbook"))); // both hands are on it
        Assert.Equal(Hold.Crossbow, Hands.Of(Of("hunting_crossbow"), null).Hold);
        Assert.True(Hands.Of(Of("heavy_crossbow"), null).BothOnIt);
        Assert.Equal((Hold.Bow, true), (Hands.Of(Of("wooden_bow"), null).Hold, Hands.Of(Of("wooden_bow"), null).BothOnIt));
        Assert.Equal(new Holding(Hold.Staff, Of("apprentice_staff"), Of("spellbook"), false, false), Hands.Of(Of("apprentice_staff"), Of("spellbook")));
        Assert.Equal(Hold.OneHanded, Hands.Of(Of("oak_wand"), null).Hold);

        var pack = With("iron_sword", "iron_axe");
        pack.Equip("iron_sword");
        pack.EquipOffhand("iron_axe");
        Assert.True(Hands.Of(pack).Paired);
    }
}
