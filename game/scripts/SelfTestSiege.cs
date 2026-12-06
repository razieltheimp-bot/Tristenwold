using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Sieges and inked people (--siege-only). A bandit host at Tristinwold's land gate: a storm over the city, fires in
/// its streets, the guards turned out at the gate, and three waves marching on it under a banner each; the guards go
/// where they're told; the third wave brings the warlord, and breaking it lifts the siege, for the city and the hero.
/// Demons come the same way, hell's. And on Cinematic, people are real bodies drawn the cartoon way, inked round,
/// while the Sins stay cartoon figures (and the demons' brutes, real bodies at every setting, are inked too).
/// </summary>
public partial class SelfTest
{
    async Task SiegeTest()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        await Frames(10);
        city.Sieges.Clear();
        (city.NextBanditSiege, city.NextRaid) = (9999, 9999);
        city.Demons = null;
        async Task Hold(int frames)
        {
            for (var i = 0; i < frames; i++)
            {
                if (!p.Downed) p.Stats.Heal(1e9);
                await Frames(1);
            }
        }

        // Far off, nothing.
        var siege = new Siege { Id = "siege:test", By = SiegeFoe.Bandits, Town = CityEconomy.Capital, TownName = "Tristinwold", Leader = "Harrow the Red", Began = city.Day };
        city.Sieges.Add(siege);
        await Teleport(new Vector3(900, 0, 900));
        main.TendSiegeForTest();
        Check(main.SiegeHereForTest is null, "far from the town, no siege about you");

        // Inside the land gate: it's on.
        await Teleport(new Vector3(-70, 0, 6));
        main.TendSiegeForTest();
        Check(main.SiegeHereForTest == siege.Id && hud.BannerShowing == "TRISTINWOLD UNDER SIEGE" && hud.SiegeLineShowing?.Contains("hold the gate") == true,
            $"near the town, the siege is on: a banner, and how it stands ({hud.BannerShowing}; {hud.SiegeLineShowing})");
        var guards = main.SiegeGuardsForTest.ToList();
        Check(guards.Count == 10 && guards.All(g => g.Allied && g.Stats.Name == "Tristinwold Guard"), $"the guard's turned out ({guards.Count})");
        Check(main.SiegeFiresForTest == 7, $"fires in the streets on the side they're coming from ({main.SiegeFiresForTest})");
        await Until(() => main.SkiesNode?.Sky == Weather.Storm, 5);
        Check(main.SkiesNode is { Besieged: true, Sky: Weather.Storm }, $"a storm over the town, whatever the day's weather ({main.SkiesNode?.Sky})");
        Check(main.SiegeOutForTest.X < -0.9f, $"they come at the land gate, from the west ({main.SiegeOutForTest})");

        // Wave I, out on the fields, and marching on the gate.
        main.SendWaveNowForTest();
        var foes = main.SiegeFoesForTest.ToList();
        Check(foes.Count == Sieges.WaveSize(1, true) && foes.All(e => e.Raider && e.Faction == "siege:bandits" && e.Foe == "siege:town") && hud.BannerShowing == "WAVE I",
            $"wave I forms up before the gate under its banner ({foes.Count} bandits; {hud.BannerShowing})");
        var gate = main.SiegeGateForTest;
        double Off() => main.SiegeFoesForTest.Where(IsInstanceValid).DefaultIfEmpty().Average(e => e is null ? 0 : (double)e.GlobalPosition.DistanceTo(gate));
        var start = Off();
        await Hold(60 * 8);
        Check(Off() < start - 8, $"and they march on the gate ({start:0} m off it, then {Off():0})");

        // Orders.
        main.GiveOrderForTest(Main.SiegeOrder.Walls);
        main.TendSiegeForTest();
        var idle = main.SiegeGuardsForTest.Where(g => g.State == EnemyState.Idle).ToList();
        Check(main.SiegeOrderForTest == Main.SiegeOrder.Walls && idle.All(g => Mathf.Abs(new Vector2(g.Home.X, g.Home.Z).Length() - (City.OuterRadius - 4)) < 1.5f) && hud.SiegeLineShowing?.Contains("line the walls") == true,
            $"told to line the walls, the guards go up along them ({idle.Count} posted)");
        main.GiveOrderForTest(Main.SiegeOrder.Square);
        main.TendSiegeForTest();
        Check(main.SiegeGuardsForTest.Where(g => g.State == EnemyState.Idle).All(g => g.Home.DistanceTo(main.SiegeSquareForTest) < 14), "and back to the square when told");
        main.GiveOrderForTest(Main.SiegeOrder.Gate);

        // Break the waves.
        var crowns = p.Crowns;
        var reward = Sieges.Reward(p.Hero.Level); // (before the lift's XP takes them up a level)
        var striker = main.SiegeGuardsForTest.FirstOrDefault() ?? guards[0];
        for (var w = 1; w <= Sieges.Waves; w++)
        {
            if (w > 1)
            {
                main.SendWaveNowForTest();
                Check(main.SiegeFoesForTest.Count == Sieges.WaveSize(w, true) && hud.BannerShowing == $"WAVE {(w == 2 ? "II" : "III")}", $"wave {w} comes on ({main.SiegeFoesForTest.Count}; {hud.BannerShowing})");
                if (w == Sieges.Waves) Check(main.SiegeFoesForTest.Any(e => e.Stats.Name == "Harrow the Red" && e.Kind.Id == "bandit_chief"), "the last brings their warlord, Harrow the Red");
            }
            foreach (var e in main.SiegeFoesForTest.ToList()) e.TakeHitFrom(striker, 1e7, false);
            await Frames(3);
            main.TendSiegeForTest();
            if (w < Sieges.Waves) Check(siege.Broken == w && hud.BannerShowing == $"WAVE {(w == 1 ? "I" : "II")} BROKEN", $"wave {w} broken ({siege.Broken}; {hud.BannerShowing})");
        }
        Check(!city.Sieges.Contains(siege) && p.Crowns >= crowns + reward && hud.BannerShowing == "SIEGE LIFTED" && city.News.Any(n => n.Contains("broke Harrow the Red's siege")),
            $"the third broken lifts the siege, for everyone, and the town pays (+{p.Crowns - crowns} of {reward}; {hud.BannerShowing}; still listed {city.Sieges.Contains(siege)}, broken {siege.Broken}; news: {city.News.LastOrDefault()})");
        main.TendSiegeForTest();
        await Frames(5);
        Check(main.SiegeHereForTest is null && main.SiegeFiresForTest == 0 && main.SiegeGuardsForTest.Count == 0 && main.SkiesNode?.Besieged == false && hud.SiegeLineShowing is null,
            "and it's over: the fires out, the guard back in barracks, the storm let go");

        // Demons come the same way, hell's, and going for the town's guards.
        var demons = new Siege { Id = "raid:siege-test", By = SiegeFoe.Demons, Town = CityEconomy.Capital, TownName = "Tristinwold", Leader = "the Greyhollow mine", Began = city.Day };
        city.Sieges.Add(demons);
        main.TendSiegeForTest();
        main.SendWaveNowForTest();
        Check(main.SiegeFoesForTest.Count == Sieges.WaveSize(1, true) && main.SiegeFoesForTest.All(e => e.Faction == "hell" && e.Foe == "siege:town") && main.SiegeGuardsForTest.All(g => g.Foe == "hell"),
            $"demons besiege it the same way ({main.SiegeFoesForTest.Count}: {string.Join(", ", main.SiegeFoesForTest.Select(e => e.Kind.Id).Distinct())})");
        await Teleport(new Vector3(900, 0, 900));
        main.TendSiegeForTest();
        Check(main.SiegeHereForTest is null && main.SiegeFoesForTest.Count == 0, "walk away and it's let go here (the city keeps how far it's got)");
        city.Sieges.Clear();

        // Inked people.
        if (!Humans.Available) { Check(true, "(no real bodies in this build: inked people not checked)"); return; }
        var (wasEnabled, wasInked, wasRealistic) = (Humans.Enabled, Humans.Inked, Humans.Realistic);
        (Humans.Inked, Humans.Enabled, Humans.Realistic) = (true, true, false); // Cinematic, with "Realistic people" left off
        await Teleport(new Vector3(-30, 0, 40));
        var at = p.GlobalPosition + Vector3.Forward * 3;
        var folk = Figure.Create("townsfolk");
        var demon = Figure.Create("demon_grunt");
        var sin = Figure.Create("sin_wrath");
        foreach (var (f, i) in new[] { folk, demon, sin }.Select((f, i) => (f, i)))
        {
            AddChild(f);
            f.GlobalPosition = (at + Vector3.Right * i * 2) with { Y = City.FloorAt(at) };
        }
        await Frames(10);
        var inked = folk.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
            .SelectMany(m => m.Mesh is { } mesh ? Enumerable.Range(0, mesh.GetSurfaceCount()).Select(mesh.SurfaceGetMaterial) : [])
            .Count(m => m?.NextPass is ShaderMaterial pass && pass == Styled.Ink);
        var toon = folk.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
            .SelectMany(m => m.Mesh is { } mesh ? Enumerable.Range(0, mesh.GetSurfaceCount()).Select(mesh.SurfaceGetMaterial) : [])
            .Count(m => m is StandardMaterial3D { DiffuseMode: BaseMaterial3D.DiffuseModeEnum.Toon } || m is ShaderMaterial sm && sm.Shader?.Code.Contains("#define TOON") == true);
        Check(folk.IsHuman && inked > 0 && toon > 0, $"on Cinematic, a townsman is a real body drawn the cartoon way ({inked} surfaces inked round, {toon} lit in bands)");
        var demonInked = demon.FindChildren("*", "MeshInstance3D", true, false).OfType<MeshInstance3D>()
            .SelectMany(m => m.Mesh is { } mesh ? Enumerable.Range(0, mesh.GetSurfaceCount()).Select(mesh.SurfaceGetMaterial) : [])
            .Count(m => m?.NextPass is ShaderMaterial pass && pass == Styled.Ink);
        Check(!sin.IsHuman, "a Sin stays a cartoon figure among them");
        Check(demon.IsHuman && demonInked > 0, $"and a demon's brute keeps the horned body it always had, inked like the rest ({demonInked} surfaces)");
        foreach (var f in new[] { folk, demon, sin }) f.QueueFree();
        (Humans.Inked, Humans.Enabled, Humans.Realistic) = (wasInked, wasEnabled, wasRealistic);
    }
}
