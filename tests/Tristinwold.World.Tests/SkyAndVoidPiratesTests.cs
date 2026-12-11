using Tristinwold.Deviant;
using Tristinwold.World;

namespace Tristinwold.World.Tests;

/// <summary>Sky pirates in their airships, and the raiders that hunt the dark between the worlds.</summary>
public class SkyAndVoidPiratesTests
{
    [Fact]
    public void Sky_pirates_are_a_lawless_crew_in_an_airship_with_a_full_crew_aboard()
    {
        for (ulong seed = 1; seed < 30; seed++)
        {
            var crew = SeaRover.OfTheSky(new Rng(seed), 12, 2000);
            Assert.True(crew.Aloft && crew.Lawless && !crew.Sorens && crew.Id.StartsWith("sky:"));
            Assert.Equal("sky pirates", crew.Sort);
            Assert.InRange(crew.Hands, SeaRover.FewestHands, SeaRover.MostHands);
            Assert.Equal(SeaRover.LevelFor(12, 2000) + 1, crew.Level);
            Assert.True(crew.Chest(new Rng(seed)).Crowns > 100 && crew.SkyShot > 3);
        }
        Assert.False(SeaRover.Patrol(new Rng(1), 12, 2000).Aloft); // the sea's crews stay on it
    }

    [Fact]
    public void A_raider_comes_up_only_well_clear_of_home_and_only_one_that_isnt_lying_beaten()
    {
        var rng = new Rng(5);
        Assert.Null(VoidPirates.ComeUp(rng, 0, TheVoid.HomeRadius + 100, 0, _ => false)); // over home
        Assert.False(VoidPirates.HuntedAt(1500, 700, -1300));
        var raider = VoidPirates.ComeUp(rng, 9000, 200, -400, _ => false)!;
        Assert.True(VoidPirates.IsRaider(raider) && VoidPirates.Names.Contains(raider.Name));
        Assert.Equal(VoidPirates.ComesUpAt, raider.DistanceTo(9000, 200, -400), 3);
        Assert.True(raider.DistanceTo(9000, 200, -400) < Reaving.HailWithin && raider.Level == TheVoid.LevelAt(9000, 200, -400) + 2 && raider.Reavers >= 3);
        Assert.False(VoidPirates.IsRaider(TheVoid.NearHulk));

        // All but one beaten: that's the one; all beaten: the dark's quiet.
        Assert.Equal(VoidPirates.Prefix + 4, VoidPirates.ComeUp(rng, 9000, 0, 0, id => id != VoidPirates.Prefix + 4)!.Id);
        Assert.Null(VoidPirates.ComeUp(rng, 9000, 0, 0, _ => true));
    }
}
