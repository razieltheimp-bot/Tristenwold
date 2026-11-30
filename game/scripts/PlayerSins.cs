using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>What the six Sins out of the Rift can do to a hero (see <see cref="Sins"/>): Envy's eye on their last move and their potions, Sloth's lull.</summary>
public partial class Player
{
    /// <summary>The last of the hero's moves they used: Sythra, the Sin of Envy, takes it and turns it back on them.</summary>
    public Ability? LastUsed { get; private set; }

    /// <summary>Lulled by Morvane, the Sin of Sloth, until then: every move takes twice as long to come round, and the hero drags their feet.</summary>
    public double LulledUntil { get; private set; }
    public bool Lulled => LulledUntil > Now;

    /// <summary>How long a move takes to come round again, as things stand.</summary>
    public double CooldownFor(Ability a) => a.Cooldown * (Lulled ? 2 : 1);

    public void Lull(double seconds)
    {
        var was = Lulled;
        LulledUntil = Math.Max(LulledUntil, Now + seconds);
        if (!was) Fit();
        GetTree().CreateTimer(seconds + 0.05).Timeout += () => { if (IsInstanceValid(this) && !Lulled) Fit(); };
    }

    /// <summary>What one of the hero's moves does, at their strength now: the blow Envy turns back on them.</summary>
    public double MoveDamage(Ability a) => a.Power * Hero.MovePower(a.Id) * Hero.LevelPower(false) * (a.Pays == AttackKind.Spell ? Stats.SpellPower : Stats.DamageMult);

    /// <summary>Envy's touch: whatever might or ward the hero's drunk is hers now. True if there was any.</summary>
    public bool StealBuffs()
    {
        if (_mightLeft <= 0 && _wardLeft <= 0) return false;
        (_mightLeft, _wardLeft) = (0, 0);
        Fit();
        return true;
    }

    public void UsedForTest(Ability a) => LastUsed = a;
}
