using Tristinwold.Deviant;

namespace Tristinwold.Deviant.Tests;

/// <summary>One health for a deviant, whoever's game it's fought in; and where a roaming one walks, kept with it.</summary>
public class SharedHealthTests
{
    static Deviant Ringleader(DeviantWorld world, Hoard? carrying = null)
    {
        world.RecordBattle(new BattleReport("The Warrens", BattleResult.Defeat,
            [new EnemyReport(0, "wolf", "Wolf", 300, false, false)], ["Joe"], PartyLevel: 10, KillerSlot: 0, Dropped: carrying));
        return world.Living.Last();
    }

    [Fact]
    public void Blows_from_two_heroes_wear_down_the_one_health_and_it_falls_once_to_the_last_blow()
    {
        var world = new DeviantWorld(5);
        var n = Ringleader(world, new Hoard { Crowns = 30, Items = { ["iron_ore"] = 2 } });
        Assert.Equal(1, n.Health);
        var events = new List<WorldEvent>();

        Assert.Equal((0.6, false), Round(world.Strike(n.Id, 0.4, "Joe", "the Northwood", events)));
        Assert.Equal(0.6, n.Health, 6);
        Assert.Equal((0.3, false), Round(world.Strike(n.Id, 0.3, "Mira", "the Northwood", events)));
        Assert.Empty(world.TakeRecovered());

        Assert.Equal((0.0, true), Round(world.Strike(n.Id, 0.5, "Mira", "the Northwood", events)));
        Assert.False(n.Alive);
        Assert.Contains(events, e => e.Kind == WorldEventKind.Slain && e.DeviantId == n.Id && e.Text.Contains("Mira"));
        var hoard = Assert.Single(world.TakeRecovered());
        Assert.Equal("Mira", hoard.By); // the one whose blow brought it down
        Assert.Equal(30, hoard.Hoard.Crowns);

        // Dead is dead: another blow does nothing, and there's nothing more to hand out.
        Assert.Null(world.Strike(n.Id, 0.5, "Joe", "the Northwood", events));
        Assert.Single(events, e => e.Kind == WorldEventKind.Slain);
        Assert.Empty(world.TakeRecovered());
        Assert.Equal(1, n.Losses);
    }

    [Fact]
    public void Nonsense_blows_do_nothing_and_a_day_heals_it()
    {
        var world = new DeviantWorld(5);
        var n = Ringleader(world);
        var events = new List<WorldEvent>();
        Assert.Null(world.Strike(n.Id, double.NaN, "Joe", null, events));
        Assert.Null(world.Strike(n.Id, -1, "Joe", null, events));
        Assert.Null(world.Strike(Guid.NewGuid(), 0.5, "Joe", null, events));
        Assert.Equal((0.25, false), Round(world.Strike(n.Id, 0.75, "Joe", null, events)));
        world.AdvanceDay();
        Assert.Equal(1, n.Health);
    }

    [Fact]
    public void A_roaming_deviant_keeps_its_path_through_a_save_and_is_never_dropped_into_someone_elses_fight()
    {
        var world = new DeviantWorld(5);
        var n = Ringleader(world);
        Assert.True(world.SetRoam(n.Id, new RoamPath(-150, -120, 77, 1234.5)));
        var back = DeviantWorld.FromJson(world.ToJson()).Find(n.Id)!;
        Assert.Equal(new RoamPath(-150, -120, 77, 1234.5), back.Roam);

        // It's out walking the wilds with a body of its own: no fight anywhere gets a second one.
        var plain = new DeviantWorld(5, new DeviantRules { AppearanceChance = 1, HomeAreaAppearanceChance = 1 });
        var m = Ringleader(plain);
        Assert.NotEmpty(plain.PlanEncounter("The Warrens", [new FormationSlot(0, "wolf", "Wolf")], ["Joe"]));
        plain.SetRoam(m.Id, new RoamPath(0, 0, 1, 0));
        Assert.Empty(plain.PlanEncounter("The Warrens", [new FormationSlot(0, "wolf", "Wolf")], ["Joe"]));

        // Nor one already in another hero's fight.
        var third = new DeviantWorld(5, new DeviantRules { AppearanceChance = 1, HomeAreaAppearanceChance = 1 });
        var o = Ringleader(third);
        Assert.Empty(third.PlanEncounter("The Warrens", [new FormationSlot(0, "wolf", "Wolf")], ["Joe"], busy: d => d.Id == o.Id));

        // A dead one goes nowhere.
        var events = new List<WorldEvent>();
        world.Strike(n.Id, 1, "Joe", null, events);
        Assert.False(world.SetRoam(n.Id, new RoamPath(0, 0, 2, 0)));
    }

    static (double, bool)? Round((double Health, bool Fell)? hit) => hit is { } h ? (Math.Round(h.Health, 6), h.Fell) : null;
}
