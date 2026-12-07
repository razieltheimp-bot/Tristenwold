using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.Shared;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// A sleeping hero's company guards them (--sleepguards-only): the pets and apprentices who were with them stand
    /// round them under their own names; walk by peaceably and they leave you be; come close ready to fight other
    /// players and they go for you; beat one down and it's knocked out, not dead, and up again in a while; put the
    /// fight away and they stand down; nobody's guards fight in a tavern; and when the player's back, they're gone.
    /// </summary>
    async Task SleepGuardsTest()
    {
        var (p, visitors, hud) = (main.PlayerNode, main.VisitorsNode, main.HudNode);
        await Teleport(City.PlayerStart + new Vector3(0, 0, 6));
        await Frames(10);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
        main.DrawOnHeroesForTest(false);
        var at = p.GlobalPosition + new Vector3(30, 0, 0);
        at.Y = City.FloorAt(at);
        SleeperGuard[] company = [new("Bubbles", "wolf", 0.9f, null, "wolf", 6), new("Pip", "apprentice", 1, "Weapon:iron_sword", "apprentice", 4), new("Old Tam", "squire", 1)];
        SleeperView Joe(bool safe = false, bool guarded = true, bool fallen = false) =>
            new("Joe", "Sir Joe", "Knight", null, at.X, at.Y, at.Z, 0, fallen ? 0 : 1, safe, fallen, null, guarded ? company : null);

        main.HandleForTest(new Sleepers([Joe(), new(p.Company, "Me", "Wizard", null, at.X + 8, at.Y, at.Z, 0, 1, false, false, null, [new("Mine", "wolf", 1, null, "wolf", 3)])]));
        main.KeepSleepersForTest();
        await Frames(10);
        var guards = main.SleepGuardsForTest("Joe");
        Check(guards.Count == 3 && guards.All(g => g.Allied && g.State != EnemyState.Dead && Flat(g.GlobalPosition, at) < 6),
            $"a sleeping hero's company stands round them ({string.Join("; ", guards.Select(g => $"{g.Stats.Name} {Flat(g.GlobalPosition, at):0.0} m"))})");
        Check(guards.Select(g => g.Stats.Name).SequenceEqual(["Bubbles, guarding Sir Joe", "Pip, guarding Sir Joe", "Old Tam, guarding Sir Joe"]) && guards[0].Kind.Id == "wolf" && guards[1].Kind.Id == "apprentice",
            $"each under its own name, as what it is ({string.Join(", ", guards.Select(g => g.Kind.Id))})");
        Check(guards[2].Kind.Id == "squire", $"one a game too old to say what it is goes by how it's drawn ({guards[2].Kind.Id})");
        Check(main.SleepGuardsForTest(p.Company).Count == 0, "and this hero's own sleeper has none here: they're awake");

        // Peaceably by: nothing.
        p.GlobalPosition = at + new Vector3(5, 0.3f, 0);
        main.KeepSleepersForTest();
        await Frames(3);
        Check(guards.All(g => g.Allied && g.Foe3D != p) && !main.SleepGuardsRousedForTest("Joe"), "walk by peaceably, and they leave you be");

        // Ready to fight other players, right beside them: they turn.
        main.DrawOnHeroesForTest(true);
        main.KeepSleepersForTest();
        await Frames(3);
        Check(guards.All(g => IsInstanceValid(g) && !g.Allied && g.Foe3D == p) && main.SleepGuardsRousedForTest("Joe") && hud.Heard("company turned on you"),
            $"come close ready to fight other players, and they go for you ({hud.LastLine})");

        // One beaten down: knocked out, not dead, and up again in a while.
        p.Stats.Heal(1e9);
        var wolf = guards[0];
        wolf.TakeHit(1e7, DamageKind.Physical, AttackKind.Weapon, false, p);
        await Frames(3);
        Check(IsInstanceValid(wolf) && wolf.KnockedOut, "beat one down, and it lies there knocked out");
        main.KeepSleepersForTest();
        await Frames(2);
        Check(main.SleepGuardsOutForTest("Joe") == 1 && main.SleepGuardsForTest("Joe").Count == 2 && hud.Heard("is knocked out"), $"it's out of the fight for a while ({hud.LastLine})");
        p.Stats.Heal(1e9);
        main.KeepSleepersForTest(SleepGuard.KnockedOut + 1);
        await Frames(5);
        var again = main.SleepGuardsForTest("Joe");
        Check(again.Count == 3 && again.Any(g => g.Stats.Name == "Bubbles, guarding Sir Joe" && g.State != EnemyState.Dead && !g.Allied) && main.SleepGuardsOutForTest("Joe") == 0,
            $"and a couple of minutes on it's up again, and still after you ({again.Count} standing)");

        // Put the fight away: they stand down.
        p.Stats.Heal(1e9);
        main.DrawOnHeroesForTest(false);
        main.KeepSleepersForTest();
        await Frames(3);
        Check(again.All(g => IsInstanceValid(g) && g.Allied && g.Foe3D != p) && !main.SleepGuardsRousedForTest("Joe") && hud.Heard("company lets you be"), "put the fight away, and they stand down");

        // In a tavern nobody fights, guards or not.
        main.HandleForTest(new Sleepers([Joe(safe: true)]));
        main.DrawOnHeroesForTest(true);
        main.KeepSleepersForTest();
        await Frames(3);
        Check(main.SleepGuardsForTest("Joe").Count == 3 && !main.SleepGuardsRousedForTest("Joe"), "a hero asleep in a tavern keeps their company, and nobody fights there");
        main.DrawOnHeroesForTest(false);

        // The sleeper cut down: their company's still theirs. Back in the game: gone from here.
        main.HandleForTest(new Sleepers([Joe(fallen: true)]));
        main.KeepSleepersForTest();
        await Frames(3);
        Check(main.SleepGuardsForTest("Joe").Count == 3, "cut the sleeper down, and their company still stands over them");
        var were = main.SleepGuardsForTest("Joe");
        main.HandleForTest(new Sleepers([]));
        await Frames(5);
        Check(main.SleepGuardsForTest("Joe").Count == 0 && were.All(g => !IsInstanceValid(g) || g.IsQueuedForDeletion()), "and when their player's back, the guards are gone with them");
        p.Stats.Heal(1e9);

        static float Flat(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
    }
}
