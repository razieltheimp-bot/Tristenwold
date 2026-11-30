using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Deviant;

namespace Tristinwold.Game;

/// <summary>
/// The sounds of the world: every creature has its own voice, a blade rings on plate, a shield takes a blow, a
/// chest creaks open. Headless play makes no noise, so the test listens to what was asked for (Sound.Heard).
/// </summary>
public partial class SelfTest
{
    async Task SoundsTest()
    {
        var p = main.PlayerNode;
        Check(Sound.Current is not null, "the game's sound is up");

        // Every kind in the bestiary has a voice, and every cry of it is there to be played.
        var missing = Bestiary.All.SelectMany(k => Voices.Cries.Where(c => !Voices.Has(Voices.Of(k), c)).Select(c => $"{k.Id}:{Voices.Cry(Voices.Of(k), c)}")).ToList();
        Check(missing.Count == 0, $"every one of {Bestiary.All.Count} kinds has its four cries ({string.Join(", ", missing.Take(8))})");
        var sets = Bestiary.All.Select(k => Voices.Of(k).Set).Distinct().Count();
        Check(sets >= 25, $"and they don't all sound alike: {sets} sets of voices");

        // A wolf and a draugr sound nothing like each other.
        var (wolf, draugr) = (Voices.Of(Bestiary.Get("wolf")), Voices.Of(Bestiary.Get("draugr")));
        Sound.Heard.Clear();
        Sound.Cry(wolf, "aggro", p.GlobalPosition);
        Sound.Cry(draugr, "aggro", p.GlobalPosition);
        var heard = Sound.Heard.ToList();
        Check(heard.Count == 2 && heard[0].File != heard[1].File && heard[0].File.Contains("wolf") && heard[1].File.Contains("zombie"),
            $"a wolf howls and a draugr groans: different sounds ({string.Join(", ", heard.Select(h => h.File))})");

        await Until(() => !p.Downed, 40);
        await Teleport(City.PlayerStart + new Vector3(4, 0, 4));
        await Frames(10);

        // A blade on a brass golem rings like metal.
        p.Pack.Add("steel_sword");
        p.Pack.Equip("steel_sword");
        var golem = Spawn("golem", p.GlobalPosition + new Vector3(0, 0, -1.6f));
        await Frames(3);
        golem.Stats.Heal(1e6);
        Sound.Heard.Clear();
        p.StrikeForTest(golem, 5);
        Check(Voices.BlowOn(golem.Kind) == "melee/hit_metal" && Sound.WasHeard("melee/hit_metal"), $"a blade on a golem rings on metal ({string.Join(", ", Sound.Heard.Select(h => h.Name))})");
        golem.QueueFree();

        // A shield catches a blow: iron rings, wood thuds.
        var bandit = Spawn("bandit", p.GlobalPosition + new Vector3(0, 0, -1.6f));
        await Frames(3);
        Player.BlockOdds = 1;
        foreach (var (shield, sound) in new[] { ("iron_shield", "melee/block_metal"), ("wooden_shield", "melee/block_wood") })
        {
            p.Pack.Add(shield);
            p.Pack.Equip(shield);
            Sound.Heard.Clear();
            for (var i = 0; i < 12 && !Sound.WasHeard(sound); i++) // a nimble hero may slip a blow or two first
            {
                p.Stats.Heal(1e6);
                p.TakeHit(1, DamageKind.Physical, AttackKind.Weapon, false, bandit);
                await Frames(3);
            }
            Check(Sound.WasHeard(sound),$"a bandit's blow on a {shield.Replace('_', ' ')}: {sound} ({string.Join(", ", Sound.Heard.Select(h => h.Name))})");
        }
        Player.BlockOdds = null;
        bandit.QueueFree();
        p.Stats.Heal(1e6);

        // A chest creaks open.
        main.GoInsideForTest("house", 5151, City.PlayerStart);
        await Frames(10);
        var room = main.IndoorsNode!;
        Check(room.Stash is not null, "a house with a chest in it");
        p.GlobalPosition = room.Stash!.Value + Vector3.Up * 0.4f;
        await Frames(5);
        main.StashCaughtForTest = false;
        Sound.Heard.Clear();
        main.StashActionForTest(p.GlobalPosition)?.Act();
        Check(Sound.WasHeard("world/chest_open"), $"opening a chest creaks its lid ({string.Join(", ", Sound.Heard.Select(h => h.Name))})");
        main.StashCaughtForTest = null;
        Sound.Heard.Clear();
        main.GoOutsideForTest();
        await Frames(5);
        Check(Sound.WasHeard("world/door_close"), "and the door shuts behind you on the way out");

        // The sea's sounds are there for the ships.
        foreach (var name in new[] { "cannon", "cannon_hit", "cannon_hit_ship", "cannon_miss", "ship_ram", "ship_break", "ship_creak", "rope_creak", "splash", "swim", "chop", "tree_fall", "pick", "ore_break", "fish_cast", "fish_reel", "fish_catch", "lock_pick", "lock_open", "lock_fail", "door_open", "chest_close" })
            Check(Sound.Has("world/" + name), $"world/{name} is there");
        foreach (var name in new[] { "melee/clash", "melee/draw", "melee/sheathe", "melee/hit_bone", "melee/hit_stone", "melee/hit_wood", "melee/hit_spirit", "foot/armour", "creature/bones" })
            Check(Sound.Has(name), $"{name} is there");
    }
}
