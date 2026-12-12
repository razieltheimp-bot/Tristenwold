using Godot;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

public partial class Player
{
    /// <summary>How long a foe the hero struck stays one their company goes for.</summary>
    public const double StruckMemory = 15;

    /// <summary>What the hero has struck in the last little while (and is still standing): a shot from afar counts as much as a blow.</summary>
    public IEnumerable<Enemy> StruckLately(double within = StruckMemory)
    {
        var now = Now;
        foreach (var e in _struckAt.Keys.ToList())
            if (!IsInstanceValid(e) || e.State == EnemyState.Dead || now - _struckAt[e] > within) _struckAt.Remove(e);
        return _struckAt.Keys.ToList();
    }
}

/// <summary>
/// A hero's company in a fight: while the hero's fighting, everyone at their heels joins in. Whatever the hero has
/// struck lately, whatever's set on the hero or any of the company, anything spoiling for a fight close by, and any
/// other player the hero's at war with; the nearest first. They range a fair way from the hero for it, and only give
/// up a foe that's drawn them well off. A peaceable creature, a farm's beast or a townsman the hero hasn't touched,
/// they leave be.
/// </summary>
public partial class Enemy
{
    /// <summary>How far from the hero the company goes after a foe, and how far before they give it up and come back.</summary>
    public const float CompanyReach = 50, CompanyGivesUp = 60;
    /// <summary>How near the hero something hostile has to be, in a fight, for the company to go for it unbidden.</summary>
    public const float CompanyGuards = 18;

    /// <summary>Spoiling for a fight: it goes for people on sight (not a wary or a timid thing, a farm's beast, a guard, a youngling).</summary>
    bool Aggressive => !Kind.Wary && !Peaceable && !Kind.Timid && Owner is null && !Watch && !Young && !Kin && Hero is null && Puppet is null && !Criminal && !Yielded;

    /// <summary>Whether it's going for this hero, or any of their company.</summary>
    bool SetOn(Player hero) => FightingCompany && _target == hero || _rival is { } r && IsInstanceValid(r) && r.Leader == hero;

    /// <summary>The foe a companion goes for now, if any, as its hero's fight stands.</summary>
    Enemy? CompanyRival(Player leader, IEnumerable<Enemy> all)
    {
        var hero = leader.GlobalPosition;
        var struck = leader.StruckLately().ToHashSet();
        var rivals = (leader.Rivals?.Invoke() ?? []).Where(IsInstanceValid).ToList();
        var fighting = leader.InFight || struck.Count > 0 || rivals.Count > 0;
        return all.Where(e => !e.Friendly && !e.Sparring && e.GlobalPosition.DistanceTo(hero) < CompanyReach
                && (struck.Contains(e) || e.SetOn(leader) || fighting && e.Aggressive && e.GlobalPosition.DistanceTo(hero) < CompanyGuards))
            .Concat(rivals.Where(e => e.State != EnemyState.Dead && e.GlobalPosition.DistanceTo(hero) < CompanyReach))
            .MinBy(e => e.GlobalPosition.DistanceTo(GlobalPosition));
    }
}
