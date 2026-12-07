namespace Tristinwold.Gameplay;

/// <summary>How what's in a hero's hands is held, for showing it in their own sight (first person) and swinging it.</summary>
public enum Hold
{
    /// <summary>Nothing in the main hand: fists up.</summary>
    Fists,
    /// <summary>A one-handed weapon (or a wand) in the right hand; the left has whatever the off hand carries, or is free.</summary>
    OneHanded,
    /// <summary>A two-handed weapon: both hands on it.</summary>
    TwoHanded,
    /// <summary>A crossbow: levelled ahead, both hands on it.</summary>
    Crossbow,
    /// <summary>A bow: upright in the left hand, the right at the string.</summary>
    Bow,
    /// <summary>A staff: upright in the right hand; the left has the off hand's piece, or is free.</summary>
    Staff,
}

/// <summary>
/// What a hero has in each hand. <paramref name="Right"/> is the weapon; <paramref name="Left"/> is what the off hand
/// carries (a shield, a book, a second weapon), or null when it's empty or has come onto the weapon;
/// <paramref name="BothOnIt"/>: both hands are on the weapon; <paramref name="Paired"/>: a weapon in each hand.
/// </summary>
public sealed record Holding(Hold Hold, Item? Right, Item? Left, bool BothOnIt, bool Paired);

/// <summary>
/// The hero's two hands. A one-handed weapon leaves the off hand for a shield, a book, or a second one-handed weapon
/// (two swords, or a sword and an axe: see <see cref="Pack.EquipOffhand"/>), which does half of what it would in the
/// main hand. A two-handed weapon, a bow or a crossbow takes both.
/// </summary>
public static class Hands
{
    /// <summary>The share of its damage and other gifts a weapon gives from the off hand.</summary>
    public const double OffhandShare = 0.5;

    /// <summary>Whether a piece can go in the off hand as a second weapon: any one-handed weapon.</summary>
    public static bool Pairs(Item? item) => item is { Slot: Slot.Weapon, Grip: Grip.OneHand };

    /// <summary>Whether what's worn in the off hand is a second weapon (and not a shield or a book).</summary>
    public static bool IsPaired(Item? offhand) => offhand is { Slot: Slot.Weapon };

    public static Holding Of(Pack pack) => Of(pack.WornIn(Slot.Weapon), pack.WornIn(Slot.Offhand));

    public static Holding Of(Item? weapon, Item? offhand)
    {
        if (weapon is null) return new(Hold.Fists, null, offhand, false, false);
        var look = weapon.Look ?? "";
        return weapon.Grip switch
        {
            Grip.TwoHand => new(Hold.TwoHanded, weapon, null, true, false),
            Grip.Ranged => new(look.Contains("Crossbow", StringComparison.OrdinalIgnoreCase) ? Hold.Crossbow : Hold.Bow, weapon, null, true, false),
            Grip.Caster when look.Contains("Staff", StringComparison.OrdinalIgnoreCase) => new(Hold.Staff, weapon, offhand, false, false),
            _ => new(Hold.OneHanded, weapon, offhand, false, IsPaired(offhand)),
        };
    }
}
