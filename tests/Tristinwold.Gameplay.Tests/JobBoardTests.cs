using Tristinwold.Deviant;
using Tristinwold.Gameplay;

namespace Tristinwold.Gameplay.Tests;

/// <summary>The job board: the town's trades and any hero pin notices up; anyone takes one, does it and hands it in; what's handed in waits for whoever asked.</summary>
public class JobBoardTests
{
    static CityEconomy City()
    {
        var city = new CityEconomy();
        city.PostJobs(new Rng(5));
        return city;
    }

    [Fact]
    public void The_towns_trades_post_things_made_and_beasts_raised_and_caught()
    {
        var city = City();
        Assert.InRange(city.Jobs.Count, 5, JobBoard.TownJobs);
        Assert.All(city.Jobs, j => Assert.True(j.Npc && j.Pay > 0));
        Assert.Contains(city.Jobs, j => j.Kind == BoardKind.Make && JobBoard.TradeOf(j.Want) == Job.Smithing);
        Assert.Contains(city.Jobs, j => j.Kind == BoardKind.Make && JobBoard.TradeOf(j.Want) == Job.Herbalism);
        Assert.Contains(city.Jobs, j => j.Kind == BoardKind.Make && JobBoard.TradeOf(j.Want) == Job.Crafting);
        Assert.Contains(city.Jobs, j => j.Kind == BoardKind.Grown);
        Assert.Contains(city.Jobs, j => j.Kind == BoardKind.Young);
        // Posting again the same day adds nothing of the same; days on, the stale ones come down and fresh go up.
        var before = city.Jobs.Count(j => j.Kind == BoardKind.Make);
        city.PostJobs(new Rng(6));
        Assert.Equal(before, city.Jobs.Count(j => j.Kind == BoardKind.Make));
        var old = city.Jobs.Select(j => j.Id).ToHashSet();
        city.Day += JobBoard.TownDays + 1;
        city.PostJobs(new Rng(7));
        Assert.DoesNotContain(city.Jobs, j => old.Contains(j.Id));
        Assert.Contains(city.Jobs, j => j.Kind == BoardKind.Make);
    }

    [Fact]
    public void A_baby_dragon_is_asked_for_some_weeks()
    {
        var seen = false;
        for (ulong seed = 1; seed < 40 && !seen; seed++)
        {
            var city = new CityEconomy();
            city.PostJobs(new Rng(seed));
            seen = city.Jobs.Any(j => j is { Kind: BoardKind.Young, Want: JobBoard.AnyDragon, Pay: JobBoard.DragonPay });
        }
        Assert.True(seen);
        var job = new BoardJob { Kind = BoardKind.Young, Want = JobBoard.AnyDragon };
        Assert.True(JobBoard.Answers(job, new Bond { KindId = "dragon_red", Role = BondRole.Dragon, Level = 1 }));
        Assert.False(JobBoard.Answers(job, new Bond { KindId = "dragon_red", Role = BondRole.Dragon, Level = 10 })); // grown: not a baby
        Assert.False(JobBoard.Answers(job, new Bond { KindId = "wolf", Role = BondRole.Pet, Level = 1 }));
        Assert.Equal("a baby dragon, caught alive", JobBoard.Describe(job));
    }

    [Fact]
    public void A_job_is_taken_done_and_gone_and_only_by_who_says_they_are()
    {
        var city = City();
        var job = city.Jobs.First(j => j.Kind == BoardKind.Make);
        Assert.True(city.JobActionAllowed("Dax", CityAction.JobTake(job.Id, "Dax")));
        Assert.False(city.JobActionAllowed("Dax", CityAction.JobTake(job.Id, "Mira"))); // not in someone else's name
        Assert.True(city.Apply(CityAction.JobTake(job.Id, "Dax")));
        Assert.False(city.Apply(CityAction.JobTake(job.Id, "Mira"))); // it's Dax's now
        Assert.False(city.Apply(CityAction.JobDone(job.Id, "Mira")));
        Assert.True(city.Apply(CityAction.JobDrop(job.Id, "Dax")));
        Assert.True(city.Apply(CityAction.JobDone(job.Id, "Mira", [job.Want]))); // handed in straight off the board
        Assert.Null(city.JobOf(job.Id)); // the town's own: paid on the spot, nothing to collect
    }

    [Fact]
    public void A_heros_own_notice_waits_for_them_with_what_was_handed_in()
    {
        var city = new CityEconomy();
        Assert.True(city.Apply(CityAction.JobMake("Mira", JobBoard.Makes(Job.Smithing).First().Id, 3, 90)));
        var job = Assert.Single(city.Jobs);
        Assert.Equal(("Mira", BoardKind.Make, 3, 90, false), (job.Owner, job.Kind, job.N, job.Pay, job.Npc));
        Assert.False(city.Apply(CityAction.JobTake(job.Id, "Mira"))); // not her own
        Assert.True(city.Apply(CityAction.JobDone(job.Id, "Dax", [job.Want, job.Want, job.Want, job.Want])));
        Assert.True(job.Done);
        Assert.Equal(3, job.Given.Count); // no more than was asked
        Assert.False(city.JobActionAllowed("Dax", CityAction.JobClose(job.Id))); // hers to collect
        Assert.True(city.JobActionAllowed("Mira", CityAction.JobClose(job.Id)));
        Assert.True(city.Apply(CityAction.JobClose(job.Id)));
        Assert.Empty(city.Jobs);
        // Nothing that no trade makes, no beast nobody can raise, and no more than a few at once.
        Assert.False(city.Apply(CityAction.JobMake("Mira", "no_such_thing", 1, 10)));
        Assert.False(city.Apply(CityAction.JobBeast("Mira", BoardKind.Grown, "no_such_beast", 10)));
        Assert.False(city.Apply(CityAction.JobBeast("Mira", BoardKind.Grown, JobBoard.AnyDragon, 10))); // a dragon's asked for young
        for (var i = 0; i < JobBoard.MostPosted; i++) Assert.True(city.Apply(CityAction.JobBeast("Mira", BoardKind.Young, "wolf", 100)));
        Assert.False(city.Apply(CityAction.JobBeast("Mira", BoardKind.Young, "wolf", 100)));
    }

    [Fact]
    public void A_beast_handed_in_keeps_its_kind_its_level_and_its_name()
    {
        var city = new CityEconomy();
        city.Apply(CityAction.JobBeast("Mira", BoardKind.Grown, "wolf", 400));
        var job = Assert.Single(city.Jobs);
        Assert.False(JobBoard.Answers(job, new Bond { KindId = "wolf", Role = BondRole.Pet, Level = 2 })); // not grown
        Assert.True(JobBoard.Answers(job, new Bond { KindId = "wolf", Role = BondRole.Pet, Level = 6 }));
        Assert.False(JobBoard.Answers(job, new Bond { KindId = "bear", Role = BondRole.Pet, Level = 6 }));
        Assert.False(JobBoard.Answers(job, new Bond { KindId = "wolf", Role = BondRole.Apprentice, Level = 6 })); // never one of the hero's people
        Assert.True(city.Apply(CityAction.JobBeastDone(job.Id, "Dax", "wolf", 6, "Greyfang")));
        Assert.Equal(("wolf", 6, "Greyfang", "Dax"), (job.Beast, job.Level, job.BeastName, job.TakenBy));
    }

    [Fact]
    public void A_request_in_a_heros_own_words_is_paid_when_they_say_its_done()
    {
        var city = new CityEconomy();
        Assert.False(city.Apply(CityAction.JobAsk("Mira", "  ", 50)));
        Assert.True(city.Apply(CityAction.JobAsk("Mira", "Build me a bridge over the Wend\nat the ford", 500)));
        var job = Assert.Single(city.Jobs);
        Assert.Equal("Build me a bridge over the Wendat the ford", job.Text); // one line
        Assert.True(city.Apply(CityAction.JobTake(job.Id, "Dax")));
        Assert.True(city.Apply(CityAction.JobDone(job.Id, "Dax")));
        Assert.False(city.JobActionAllowed("Dax", CityAction.JobSettle(job.Id))); // only the asker says so
        Assert.False(city.JobActionAllowed("Dax", CityAction.JobClose(job.Id))); // and the pay isn't theirs till she does
        // Not done, says Mira: it's back up for anyone.
        Assert.True(city.Apply(CityAction.JobRefuse(job.Id)));
        Assert.Equal((false, null), (job.Done, job.TakenBy));
        city.Apply(CityAction.JobDone(job.Id, "Dax"));
        Assert.True(city.Apply(CityAction.JobSettle(job.Id)));
        Assert.True(job.Settled);
        Assert.True(city.JobActionAllowed("Dax", CityAction.JobClose(job.Id))); // now it's theirs to take
        Assert.True(JobBoard.Tidy(new string('x', 500)).Length == JobBoard.MostWords);
    }

    [Fact]
    public void A_job_taken_and_never_done_is_anyones_again()
    {
        var city = City();
        var job = city.Jobs.First(j => j.Kind == BoardKind.Grown);
        city.Apply(CityAction.JobTake(job.Id, "Dax"));
        city.Apply(CityAction.JobAsk("Mira", "Something nobody will ever do", 10));
        city.Day += JobBoard.HeldDays + 1;
        job.Day = city.Day; // (still fresh on the board)
        city.PostJobs(new Rng(3));
        Assert.Null(job.TakenBy);
        Assert.Contains(city.Jobs, j => j.Owner == "Mira");
        city.Day += JobBoard.HeroDays + 1;
        city.PostJobs(new Rng(4));
        Assert.DoesNotContain(city.Jobs, j => j.Owner == "Mira"); // a hero's notice nobody ever answered comes down at last
    }
}
