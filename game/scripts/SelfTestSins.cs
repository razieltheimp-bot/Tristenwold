using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// Duragon is the key: every time he dies he comes back a level up, a step stronger and more demonic, leaves an
    /// iron-bound chest on his throne's steps, and lets the next Sin out of the Rift, Wrath first and Lust last. Then each
    /// of the six: their name and level, their second form at half health, their own move, and back a level up when beaten.
    /// </summary>
    async Task SinsTest()
    {
        var p = main.PlayerNode;
        await Until(() => !p.Downed, 40);
        var city = main.Economy;
        main.SinHuntLaterForTest();
        (city.SinsReleased, city.DuragonDeaths, city.DuragonWins, city.DuragonBack, city.SealsBroken, city.SinHoard) = (0, 0, 0, 0, 2, 0);
        (city.SinSeals, city.SinDeaths, city.SinWins, city.SinBack, city.SinNext) = ([], [], [], [], []);
        city.DuragonFoes.Clear();
        city.DuragonSpoils.Clear();
        city.Assaults.RemoveAll(a => a.IsSin);
        var wasLevel = p.Hero.Level;
        p.Hero.Level = Math.Max(wasLevel, 30);
        p.Fit();
        p.Stats.Heal(1e9);
        var trench = Deeps.Get(main.World, 0, 0);
        string[] marks = ["Mark_Risen", "Mark_Horned", "Mark_Towering", "Mark_Burning", "Mark_Winged", "Mark_Hellborn"];
        double lastHealth = 0, lastHit = 0;
        for (var kill = 0; kill < 7; kill++)
        {
            city.DuragonBack = 0;
            if (kill == 1) city.SealsBroken = 0; // Wrath came out with two seals broken; the rest with none
            main.GoDeepForTest("trench", trench);
            await Frames(10);
            main.GoDeepForTest("depths", null);
            await Frames(20);
            var d = main.DuragonForTest;
            Check(d is not null && d.Stats.Name == $"{Sins.DuragonTitle(kill)} (level {DemonRaids.DuragonLeast + kill})", $"after {kill} deaths, he's {d?.Stats.Name}");
            if (d is null) return;
            if (kill > 0)
                Check(d.Stats.MaxHealth > lastHealth * 1.05 && d.Stats.DamageMult > lastHit * 1.05 && marks.Take(kill).All(m => d.FindChild(m, true, false) is not null) && marks.Skip(kill).All(m => d.FindChild(m, true, false) is null),
                    $"each death brings him back stronger ({lastHealth:0} to {d.Stats.MaxHealth:0} health) and more demonic: {string.Join(", ", marks.Where(m => d.FindChild(m, true, false) is not null))}");
            if (kill == 3) Check(d.Scale.X > 1.6f, $"at three deaths he towers ({d.Scale.X:0.00})");
            (lastHealth, lastHit) = (d.Stats.MaxHealth, d.Stats.DamageMult);
            var crowns = p.Crowns;
            var forged = p.Pack.Items.Keys.Count(Forging.IsForged);
            var gems = new[] { "sapphire", "garnet", "gold_ingot", "steel_ingot" }.ToDictionary(g => g, p.Pack.Count);
            for (var i = 0; i < 8 && d.State != EnemyState.Dead; i++) { d.TakeHit(1e9, DamageKind.Sun, AttackKind.Spell, false, p); await Frames(3); }
            await Frames(10);
            var sin = kill < Sins.All.Count ? Sins.All[kill] : null;
            Check(city.DuragonDeaths == kill + 1 && city.SinsReleased == Math.Min(Sins.All.Count, kill + 1) && (sin is null || city.News.Any(n => n.Contains(sin.Name) && n.Contains("Rift"))),
                sin is null ? "with all six out, his death lets nothing else out" : $"his death lets {sin.Name}, the Sin of {sin.Sin}, out of the Rift");
            main.TendDuragonChestForTest();
            var act = main.DuragonChestActionForTest;
            Check(main.DuragonChestForTest is not null && act?.Verb == "open Duragon's chest", "an iron-bound chest on the steps of his throne");
            act?.Act();
            var spoils = string.Join(", ", gems.Keys.Select(g => $"{p.Pack.Count(g) - gems[g]} {g}"));
            Check(p.Crowns - crowns >= Sins.ChestCrowns(DemonRaids.DuragonLeast + kill) && p.Pack.Items.Keys.Count(Forging.IsForged) - forged is 3 or 4
                  && gems.All(g => p.Pack.Count(g.Key) > g.Value) && (sin is null || p.Pack.Count(sin.Sigil) == 1),
                $"in it: {p.Crowns - crowns} crowns, {p.Pack.Items.Keys.Count(Forging.IsForged) - forged} forged pieces, {spoils}{(sin is not null ? $", and the {Items.Get(sin.Sigil)?.Name}" : "")}");
            main.TendDuragonChestForTest();
            Check(main.DuragonChestForTest is null && city.DuragonSpoils.Count == 0, "and once it's taken, it's gone");
            main.GoOutsideForTest();
            await Frames(5);
        }
        Check(string.Join(",", city.SinsOut.Select(s => s.Sin)) == "Wrath,Envy,Greed,Sloth,Gluttony,Lust", "they come out in order: Wrath, Envy, Greed, Sloth, Gluttony, Lust");

        foreach (var s in Sins.All) city.SinNext[s.Id] = city.Day + 999; // none of them off at a town while we fight them here
        await Teleport(new Vector3(-150, 0, -120));
        await Frames(10);
        Enemy pet = null!;
        foreach (var s in Sins.All)
        {
            p.Stats.Heal(1e9);
            p.Frozen = false;
            if (s.Id == "sloth") { pet = main.JoinForTest(new Bond { Name = "Pip", KindId = "wolf", Role = BondRole.Pet, Level = 20 }); await Frames(5); } // a companion, for the last three
            pet?.Stats.Heal(1e9);
            var level = Drifters.LeastLevel + (s.Id == "wrath" ? 2 : 0);
            var e = main.RaiseSinForTest(s.Id, p.GlobalPosition + new Vector3(6, 0, 0));
            await Frames(5);
            Check(e.Stats.Name == $"{s.Name}, the Sin of {s.Sin} (level {level})", $"{e.Stats.Name} comes for you");
            if (pet is not null) pet.GlobalPosition = p.GlobalPosition + new Vector3(2, 0.5f, 0);
            switch (s.Id)
            {
                case "wrath":
                    {
                        var burns = main.SinBurnsForTest;
                        main.SinSignatureForTest(s.Id);
                        await Until(() => main.SinBurnsForTest > burns, 3);
                        Check(main.SinBurnsForTest > burns, "Splitting Fury: three burning fissures race out, and standing in one burns");
                        break;
                    }
                case "envy":
                    {
                        var move = p.Class.Primary;
                        p.UsedForTest(move);
                        var before = p.Stats.Health;
                        for (var i = 0; i < 6 && p.Stats.Health >= before; i++) { main.SinSignatureForTest(s.Id); await Frames(2); }
                        Check(main.MirroredForTest == move.Name && p.Stats.Health < before, $"Mirror Theft: your own {move.Name} turned back on you ({before - p.Stats.Health:0} harm)");
                        break;
                    }
                case "greed":
                    {
                        p.Crowns = 5000;
                        main.SinSignatureForTest(s.Id);
                        Check(p.Crowns < 5000 && city.SinHoard >= 5000 - p.Crowns && main.SinCoinsForTest(s.Id) > 0, $"The Tithe: {5000 - p.Crowns} crowns out of your purse into his hoard, worn as coin-mail");
                        break;
                    }
                case "sloth":
                    {
                        main.SinSignatureForTest(s.Id);
                        Check(main.LullsForTest > 0, "The Lull: a slow wave of fog rolls out");
                        await Until(() => p.Lulled && main.AsleepForTest(pet), 4);
                        var move = p.Class.Signature;
                        Check(p.Lulled && p.CooldownFor(move) == 2 * move.Cooldown && main.AsleepForTest(pet) && pet.Stunned > 0,
                            $"caught in it, {move.Name} takes twice as long to come round ({p.CooldownFor(move):0.0}s), and {pet.Stats.Name} falls asleep");
                        break;
                    }
                case "gluttony":
                    {
                        e.Stats.Lose(e.Stats.MaxHealth * 0.3);
                        var before = e.Stats.Health;
                        main.SinSignatureForTest(s.Id);
                        Check(main.SwallowedForTest == pet && !pet.Visible && e.Stats.Health > before, $"Devour: {pet.Stats.Name} is swallowed whole, and he heals ({before:0} to {e.Stats.Health:0})");
                        e.TakeHit(e.Stats.MaxHealth * 0.12, DamageKind.Sun, AttackKind.Spell, false, p);
                        await Frames(3);
                        Check(main.SwallowedForTest is null && pet.Visible && pet.State != EnemyState.Dead && pet.Stats.Health < pet.Stats.MaxHealth, "hit him in the belly and he brings it up, alive and hurt");
                        break;
                    }
                case "lust":
                    {
                        e.Stats.Lose(e.Stats.MaxHealth * 0.2);
                        var before = e.Stats.Health;
                        main.SinSignatureForTest(s.Id);
                        Check(main.SnaredForTest && p.Frozen && main.CharmedForTest == pet && pet.Stunned > 0, $"Heartsnare: the vine binds you, and {pet.Stats.Name} is charmed");
                        await Until(() => e.Stats.Health > before, 2);
                        Check(e.Stats.Health > before, "and your life runs down the vine into hers");
                        break;
                    }
            }
            // Below half health, the second form.
            p.Stats.Heal(1e9);
            e.Stats.Lose(e.Stats.Health - e.Stats.MaxHealth * 0.4);
            await Until(() => main.SinUnboundForTest(s.Id), 3); // (the game's own frames, not just the physics')
            var e2 = main.SinBodyForTest(s.Id);
            Check(e2 is not null && e2 != e && main.SinUnboundForTest(s.Id) && e2.Stats.Name == $"{s.Name}, {s.Unbound} (level {level})", $"below half health: {e2?.Stats.Name}");
            if (e2 is null) return;
            var spill = s.Id == "greed" ? city.SinHoard : 0;
            var purse = p.Crowns;
            for (var i = 0; i < 8 && e2.State != EnemyState.Dead; i++) { e2.TakeHit(1e9, DamageKind.Sun, AttackKind.Spell, false, p); await Frames(3); }
            await Frames(10);
            Check(city.SinDeaths.GetValueOrDefault(s.Id) == 1 && city.SinDown(s.Id) && city.SinLevel(s.Id) == level + 1 && main.SinBodyForTest(s.Id) is null && !p.Frozen,
                "beaten, not gone for good: down till tomorrow, and a level the stronger");
            if (s.Id == "greed") Check(p.Crowns - purse > spill && city.SinHoard == 0, $"and Aurgoth's hoard spills: {p.Crowns - purse} crowns");
            city.SinBack[s.Id] = 0;
            var back = main.RaiseSinForTest(s.Id, p.GlobalPosition + new Vector3(30, 0, 0));
            Check(back.Stats.Name.Contains($"(level {level + 1})"), $"and back again: {back.Stats.Name}");
            main.DismissSinForTest(s.Id);
            await Frames(5);
        }
        if (pet?.Bond is { } bond) main.ForgetForTest(bond);
        (city.SinsReleased, city.DuragonDeaths, city.DuragonBack, city.SealsBroken, city.SinHoard) = (0, 0, 0, 0, 0);
        (city.SinSeals, city.SinDeaths, city.SinWins, city.SinBack, city.SinNext) = ([], [], [], [], []);
        p.Hero.Level = wasLevel;
        p.Fit();
        p.Stats.Heal(1e9);
    }
}
