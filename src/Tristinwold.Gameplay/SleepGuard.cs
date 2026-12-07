namespace Tristinwold.Gameplay;

/// <summary>
/// A hero left asleep keeps their company about them: the pets, apprentices and the rest who were at their heels when
/// the player went stand round them where they lie, and guard them the way the hero's people guard one of their halls
/// (see <see cref="HallDefence"/>). Anyone who comes near ready to fight other players, or goes for the sleeper, has
/// them to fight, till the fight's put away or they're well clear; nobody who walks by peaceably is touched. They
/// can't be killed there, only knocked out for a while: whatever happens over a sleeper, the hero wakes to the same
/// company they left.
/// </summary>
public static class SleepGuard
{
    /// <summary>How many of a company stand guard over their sleeping hero, at most.</summary>
    public const int Most = 10;
    /// <summary>How near an armed hero has to come before they take notice; and how far off that hero has to get to be let be.</summary>
    public const double Notice = 10, LetsGo = 45;
    /// <summary>How long one of them knocked out lies there before they're up again (seconds).</summary>
    public const double KnockedOut = HallDefence.Replace;

    /// <summary>
    /// Whether a sleeper's company goes for a hero: one ready to fight other players (or already fighting this sleeper)
    /// who's come close; and, once they've turned, till that hero's put the fight away or got well clear. Never in a
    /// tavern, where nobody fights.
    /// </summary>
    public static bool TurnsOn(bool fighting, double away, bool roused, bool safe) =>
        !safe && fighting && away < (roused ? LetsGo : Notice);

    /// <summary>How tough one of them is: by their own level, as one posted on watch at a hall is (a game too old to say: the level of whoever's come for them).</summary>
    public static double Danger(int level, int heroLevel) => HallDefence.WatchDanger(level > 0 ? level : heroLevel);

    /// <summary>Where the n-th of them stands, from the sleeper: a ring close about them, every other one a pace further out.</summary>
    public static (double X, double Z) Post(int n, int of)
    {
        var a = n * Math.Tau / Math.Max(3, of) + 0.4;
        var r = 2.6 + (n % 2) * 1.3;
        return (Math.Cos(a) * r, Math.Sin(a) * r);
    }
}
