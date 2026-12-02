using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>A hero's moves, shown: each special move plays its own look from <see cref="MoveFx"/>.</summary>
public partial class Player
{
    /// <summary>
    /// Plays a move's own look (see <see cref="MoveFx"/>), aimed at <paramref name="near"/> and reaching
    /// <paramref name="foes"/> (in the order they're reached); false if the move has none, and the caller shows the plain one.
    /// </summary>
    bool Fx(Ability a, Enemy? near = null, IEnumerable<Enemy>? foes = null)
    {
        var limit = a == Limit;
        var owner = limit ? Hero.UltimateOf : Class.Id;
        string? variant = null;
        var colour = limit ? LimitColour : MoveFx.ClassColour(Class.Id);
        if (a.Id == "heart_of_the_storm")
        {
            variant = ElementalKind;
            colour = new Color(Elementals.First(e => e.Id == variant).Colour);
        }
        var kind = a.Kind == DamageKind.Physical && Class.Elemental ? Element : a.Kind; // a wizard's or an alchemist's moves are their element's
        var cast = new FxCast(GetParent(), this, GlobalPosition, Hand, (-GlobalTransform.Basis.Z with { Y = 0 }).Normalized(), near?.GlobalPosition,
            foes?.Where(IsInstanceValid).Select(e => e.GlobalPosition).ToList() ?? [], (float)a.Range, kind, colour, variant);
        return MoveFx.Play(owner, a.Id, cast);
    }
}
