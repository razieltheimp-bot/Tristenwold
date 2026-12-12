using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>The hero's chests at a town guild's yard, a hall of their own and at home (--chests-tour): where each stands, and what opening one says.</summary>
public partial class Shots
{
    async Task ChestsTour()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        main.RoversRoam = false;
        await Frames(60);
        var cam = new Camera3D { Far = 700, Fov = 60 };
        main.AddChild(cam);
        var own = GetViewport().GetCamera3D();
        async Task Look(string name, Vector3 eye, Vector3 at, bool withHud = false)
        {
            hud.Visible = withHud;
            cam.GlobalPosition = eye;
            cam.LookAt(at, Vector3.Up);
            cam.MakeCurrent();
            await Frames(12);
            await Shot(name);
        }
        (Vector3 At, bool Found) Prop(string place) => main.ChestPropsForTest.Where(c => c.Place == place).Select(c => (c.At, true)).FirstOrDefault();

        // The town guild's yard, as a Member.
        var g = Guilds.Of(p.Class.Calling);
        main.GuildBook.For(g.Calling).Standing = HeroChests.GuildChestStanding;
        var yard = new Vector3((float)g.X, 0, (float)g.Z);
        await Go(yard + new Vector3(5, 0, 5), 90);
        main.TendLandForTest();
        await Frames(20);
        var gp = Prop(HeroChests.GuildPlace(g.Id));
        GD.Print($"CHESTS guild {g.Name}: prop {gp.Found} at {gp.At}");
        if (gp.Found)
        {
            await Look("chests-1-guild-yard", gp.At + new Vector3(7, 5, 8), gp.At + Vector3.Up * 0.5f);
            await Look("chests-2-guild-yard-close", gp.At + new Vector3(2.5f, 1.8f, 3), gp.At + Vector3.Up * 0.4f);
            p.GlobalPosition = gp.At + new Vector3(1.1f, 0.3f, 0.6f);
            hud.Visible = true;
            own?.MakeCurrent();
            await Frames(30);
            await Shot("chests-3-guild-prompt");
            p.Crowns = 12_995;
            main.OpenChestForTest(HeroChests.GuildPlace(g.Id));
            await Frames(20);
            await Shot("chests-4-guild-chest-open");
            hud.EndTalk();
        }

        // A hall of the hero's own, out in the wilds.
        var at = new Vector3(-150, 0, -120);
        var hall = new Hall { Owner = p.Company, Hero = p.Company, Kind = HallKind.FightClub, Name = $"{p.Company}'s Fight Club", X = at.X, Z = at.Z, Members = 3 };
        city.Halls[hall.Key] = hall;
        await Go(at + new Vector3(4, 0, 4), 120);
        main.TendLandForTest();
        await Frames(30);
        var hp = Prop(HeroChests.HallPlace(hall));
        GD.Print($"CHESTS hall: prop {hp.Found} at {hp.At}");
        if (hp.Found)
        {
            await Look("chests-5-hall-yard", hp.At + new Vector3(2.5f, 1.8f, 3), hp.At + Vector3.Up * 0.4f);
        }

        // Home: a finished house, its chest there unbuilt, and crowns going into it.
        main.Pursuits.House = new House { Owned = true, Built = Housing.Stages.Count };
        await Go(Main.HousePlotAt + new Vector3(0, 0, 9), 120);
        p.Crowns = 12_995;
        main.OpenChestForTest(HeroChests.Home);
        hud.Visible = true;
        own?.MakeCurrent();
        await Frames(20);
        await Shot("chests-7-home-chest-open");
        hud.EndTalk();
        GetTree().Quit();
    }
}
