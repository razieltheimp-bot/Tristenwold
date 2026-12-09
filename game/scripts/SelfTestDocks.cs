using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Every dock's own shipwright (see DockWrights): the two dock towns' quays, where a hull bought is delivered to the
/// water off that quay; ships built for the fleet from there; and more of the company crewing a fleet ship under her
/// master. (A colony pier's shipwright, and a keeper defending their stall, are checked with the colony in OpenSeaTest;
/// a refuge's smithy with its tavern in GrowthTest.)
/// </summary>
public partial class SelfTest
{
    async Task DocksTest()
    {
        var (p, hud, sea) = (main.PlayerNode, main.HudNode, main.Sea);
        foreach (var (dock, town) in new[] { ("city:druitt", "The Log Quay"), ("city:greywater", "Greywater Quay") })
        {
            var w = main.DockWrightForTest(dock);
            Check(w is not null && w.Npc.Occupation == $"shipwright of {town}" && main.DockBerthForTest(dock) is { } water && main.World.Height(water.X, water.Z) < WorldGen.WaterLevel,
                $"{town} has a shipwright of its own, with water to launch into ({w?.Npc.Name})");
        }
        Check(main.DockWrightForTest("city:druitt")!.Npc.Name != main.DockWrightForTest("city:greywater")!.Npc.Name, "and they aren't the same shipwright twice");

        // A hull bought at Greywater's quay is delivered there, not to Tristinwold.
        var wright = main.DockWrightForTest("city:greywater")!;
        var berth = main.DockBerthForTest("city:greywater")!.Value;
        (sea.OwnShip, sea.Voyage) = (false, null);
        sea.Fleet.Clear();
        p.Crowns = 500000;
        await Teleport(wright.GlobalPosition + new Vector3(0, 0.3f, 2));
        await Frames(20);
        Check(wright.GlobalPosition.Y > WorldGen.WaterLevel + 1.5 && wright.GlobalPosition.Y < WorldGen.WaterLevel + 3, $"she's stood on the quay's planks, not in the water under them ({wright.GlobalPosition.Y - WorldGen.WaterLevel:0.0} m above it)");
        main.Talk(wright);
        Check(hud.Options.Any(o => o.StartsWith("Sell me a")) && !hud.Options.Any(o => o.Contains("plank")), $"she sells hulls, and has no yard work to hand out ({hud.Options.Count()} offers)");
        Check(hud.Choose("Sell me a") && sea.OwnShip && Mathf.Abs((float)sea.ShipX - berth.X) < 0.5f && Mathf.Abs((float)sea.ShipZ - berth.Z) < 0.5f && hud.TalkText.Contains("off the end of the pier here"),
            $"buy one, and she's lying off that quay ({sea.ShipX:0}, {sea.ShipZ:0}; Tristinwold's berth is {Main.ShipBerth.X:0}, {Main.ShipBerth.Z:0})");
        hud.EndTalk();
        await Frames(20);
        main.Talk(wright);
        Check(hud.Options.Any(o => o.StartsWith("Trade her in for")) && hud.Options.Any(o => o.StartsWith("Fit ")), "with a ship of your own, she'll trade her in or fit her out");

        // A ship for the fleet, built here: she joins the others off Tristinwold's piers.
        Check(hud.Choose("Build me a") && sea.Fleet.Count == 1 && hud.TalkText.Contains("sail her round to Tristinwold"), "and builds for your fleet: her lads sail the new ship round to Tristinwold");
        hud.EndTalk();
        Check(!main.DockYardWorkForTest(wright).Any(o => o.StartsWith("Buy ")), "only the home yard buys a fleet ship back");

        // More of the company aboard her, under the one in command: each does a hand's work.
        var f = sea.Fleet[0];
        f.Hands = 0;
        var crew = Enumerable.Range(0, f.Crew + 1).Select(i => new Bond { Id = $"test/crew{i}", KindId = "apprentice", Role = BondRole.Apprentice, Name = $"Hand{i}", Race = "human", JoinAge = 15, Level = 3, Following = false }).ToList();
        foreach (var b in crew) main.AddBondForTest(b);
        main.GiveCommandForTest(f, crew[0]);
        hud.EndTalk();
        main.ShipOrdersForTest(f);
        Check(!f.Crewed && hud.Options.Count(o => o.StartsWith("Send ") && o.Contains("aboard to crew her under Hand0")) == f.Crew, $"with a master aboard, the rest of your company can be sent to crew her ({hud.Options.Count(o => o.Contains("aboard to crew her"))} could go)");
        for (var i = 1; i <= f.Crew; i++)
        {
            main.ShipOrdersForTest(f);
            Check(hud.Choose($"Send Hand{i} aboard"), $"Hand{i} goes aboard");
        }
        Check(f.Crewed && f.Hands == 0 && f.Mates.Count == f.Crew && crew.Skip(1).All(b => b.Sails == f.Name && !b.Following), $"{f.Mates.Count} of your own people crew her with nobody hired, and she's ready to sail");
        main.ShowParty();
        Check(hud.TalkLines.Any(l => l.Contains($"crewing {f.Name} under Hand0")), "the company screen says who's crewing her, and under whom");
        Check(hud.Choose("+  Hand1") && hud.Choose($"Bring Hand1 ashore from {f.Name}") && crew[1].Sails is null && f.Mates.Count == f.Crew - 1, "one of them can be brought ashore from the company screen");
        hud.EndTalk();
        main.ShipOrdersForTest(f);
        Check(hud.Choose("Bring Hand0 ashore") && !f.Mastered && f.Mates.Count == 0 && crew.All(b => b.Sails is null), "and with her master brought ashore, her crew of your own come ashore too");
        hud.EndTalk();
        foreach (var b in crew) main.ForgetForTest(b);
        foreach (var c in p.Companions().ToList()) c.QueueFree();
    }
}
