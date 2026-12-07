using Xunit;

namespace Tristinwold.Gameplay.Tests;

/// <summary>A sleeping hero's company on guard over them: who they turn on, how tough they are, and where they stand.</summary>
public class SleepGuardTests
{
    [Fact]
    public void They_turn_on_a_hero_who_comes_close_ready_to_fight_and_let_go_once_the_fight_is_put_away_or_the_hero_is_clear()
    {
        Assert.False(SleepGuard.TurnsOn(fighting: false, away: 2, roused: false, safe: false)); // walking by peaceably
        Assert.True(SleepGuard.TurnsOn(fighting: true, away: 2, roused: false, safe: false));
        Assert.False(SleepGuard.TurnsOn(fighting: true, away: SleepGuard.Notice + 1, roused: false, safe: false)); // armed, but not near
        Assert.True(SleepGuard.TurnsOn(fighting: true, away: SleepGuard.Notice + 1, roused: true, safe: false)); // once turned, they keep at it
        Assert.False(SleepGuard.TurnsOn(fighting: true, away: SleepGuard.LetsGo + 1, roused: true, safe: false)); // till the hero's well clear
        Assert.False(SleepGuard.TurnsOn(fighting: false, away: 2, roused: true, safe: false)); // or puts the fight away
        Assert.False(SleepGuard.TurnsOn(fighting: true, away: 2, roused: true, safe: true)); // and never in a tavern
    }

    [Fact]
    public void They_are_as_tough_as_one_posted_on_watch_at_a_hall_and_stand_close_about_the_sleeper()
    {
        Assert.Equal(HallDefence.WatchDanger(7), SleepGuard.Danger(7, 20));
        Assert.Equal(HallDefence.WatchDanger(12), SleepGuard.Danger(0, 12)); // a game too old to say: the level of whoever came for them
        Assert.True(SleepGuard.Danger(10, 1) > SleepGuard.Danger(2, 1));
        Assert.Equal(HallDefence.Replace, SleepGuard.KnockedOut);

        var posts = Enumerable.Range(0, SleepGuard.Most).Select(n => SleepGuard.Post(n, SleepGuard.Most)).ToList();
        Assert.All(posts, p => Assert.InRange(Math.Sqrt(p.X * p.X + p.Z * p.Z), 2, 5));
        Assert.Equal(SleepGuard.Most, posts.Select(p => (Math.Round(p.X, 1), Math.Round(p.Z, 1))).Distinct().Count()); // nobody standing in anyone else
        for (var i = 0; i < posts.Count; i++)
            for (var j = i + 1; j < posts.Count; j++)
                Assert.True(Math.Sqrt(Math.Pow(posts[i].X - posts[j].X, 2) + Math.Pow(posts[i].Z - posts[j].Z, 2)) > 1.2, $"{i} and {j} stand apart");
    }
}
