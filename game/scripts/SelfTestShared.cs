using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// What heroes ride, seen by everyone: another hero at a skyboat's helm is drawn aboard one, her ship and her dragon
    /// likewise, and off it again when she steps down; this hero's own skyboat goes out with where they are, to a server
    /// that passes it on.
    /// </summary>
    async Task SharedRidesTest()
    {
        var (p, visitors) = (main.PlayerNode, main.VisitorsNode);
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        main.ServerRidesForTest = true;
        try
        {
            main.HandleForTest(new Roster([new GroupView(p.Company, "", [p.Company], true), new GroupView("Mira", "", ["Mira"], true)]));
            var boat = p.GlobalPosition + new Vector3(10, 8, 10);
            var helm = boat + new Vector3(0, 1.7f, 1.55f); // where she stands at the helm, with the skyboat facing north
            Moved Mira(Vector3 at, Ride? ride) => new("Ranger", null, "Mira", at.X, at.Y, at.Z, 0, 0, null, 0, Ride: ride);

            main.HandleForTest(new Seen("Mira", Mira(helm, new Ride("skyboat", boat.X, boat.Y, boat.Z, 0, 0))));
            await Frames(10);
            var (vehicle, kind) = visitors.RideOfForTest("Mira");
            Check(vehicle is Skyboat && kind == "skyboat" && vehicle.GlobalPosition.DistanceTo(boat) < 0.5f,
                $"another hero at the helm of her skyboat: it's drawn under her ({vehicle?.GetType().Name ?? "nothing"} at {vehicle?.GlobalPosition.DistanceTo(boat):0.0} m)");
            Check(visitors.FigureAtForTest("Mira") is { } stood && stood.DistanceTo(helm) < 0.5f, $"and she's at its helm ({visitors.FigureAtForTest("Mira")?.DistanceTo(helm):0.0} m off)");
            Check(!((Skyboat)vehicle!).Aboard, "nobody here is at its helm: it's only to be looked at");

            // She flies on, and turns: the boat goes, and she with it, still at the helm.
            var on = boat + new Vector3(12, 3, 0);
            main.HandleForTest(new Seen("Mira", Mira(on + new Basis(Vector3.Up, 0.8f) * new Vector3(0, 1.7f, 1.55f), new Ride("skyboat", on.X, on.Y, on.Z, 0.8f, 14))));
            await Frames(90);
            (vehicle, _) = visitors.RideOfForTest("Mira");
            var atHelm = vehicle is null ? Vector3.Zero : vehicle.GlobalPosition + vehicle.GlobalTransform.Basis.Orthonormalized() * new Vector3(0, 1.7f, 1.55f);
            Check(vehicle is not null && vehicle.GlobalPosition.DistanceTo(on) < 0.5f && Mathf.Abs(Mathf.AngleDifference(vehicle.Rotation.Y, 0.8f)) < 0.05f,
                $"she flies on and comes about, and the skyboat goes with her ({vehicle?.GlobalPosition.DistanceTo(on):0.0} m, facing {vehicle?.Rotation.Y:0.00})");
            Check(visitors.FigureAtForTest("Mira") is { } now && now.DistanceTo(atHelm) < 0.2f, "and she's still at its helm");

            // Her ship under way: drawn as hers, by name, with nothing of her to bump into.
            var sea = p.GlobalPosition + new Vector3(-20, 0, 20);
            main.HandleForTest(new Seen("Mira", Mira(sea + new Vector3(0, 3.6f, 3.75f), new Ride("ship:steam", sea.X, sea.Y, sea.Z, 0, 6, "Gull"))));
            await Frames(5);
            (vehicle, kind) = visitors.RideOfForTest("Mira");
            Check(vehicle is OwnVessel ship && kind == "ship:steam" && ship.Called == "Gull" && !ship.Aboard, $"her ship, the Gull, under her instead ({vehicle?.GetType().Name ?? "nothing"})");
            Check(vehicle!.FindChildren("*", nameof(StaticBody3D), true, false).OfType<StaticBody3D>().All(b => b.CollisionLayer == 0), "a ship of someone else's sailing by is nothing to bump into");

            // Her dragon, from the saddle.
            main.HandleForTest(new Seen("Mira", Mira(boat + Vector3.Up * 2, new Ride("mount:dragon_red", boat.X, boat.Y, boat.Z, 0, 0, "Ember", 1.5f))));
            await Frames(5);
            (vehicle, kind) = visitors.RideOfForTest("Mira");
            Check(vehicle is Body && kind == "mount:dragon_red" && Mathf.Abs(vehicle.Scale.X - 1.5f) < 0.01f, $"her red dragon under her, as big as hers ({vehicle?.GetType().Name ?? "nothing"})");

            // Down on foot again: nothing under her.
            main.HandleForTest(new Seen("Mira", Mira(boat, null)));
            await Frames(3);
            Check(visitors.RideOfForTest("Mira").Vehicle is null, "she gets down, and the ride's gone");

            // This hero's own skyboat goes out with where they are, to a server that passes it on.
            var hadSkyboat = main.Sea.Skyboat;
            main.FittedForTest(Engines.Skyboat, 10);
            main.Sea.SkyFuel = Math.Max(main.Sea.SkyFuel, 60);
            await Teleport(new Vector3((float)main.Sea.SkyX + 3, 0, (float)main.Sea.SkyZ));
            await Frames(10);
            main.TendSkyboatForTest();
            await Frames(5);
            if (main.SkyboatNode is null) { Check(false, "the hero's skyboat waits at the pier"); return; }
            main.BoardSkyboatForTest();
            await Ticks(2);
            var mine = main.RideNowForTest();
            Check(mine is { Kind: "skyboat" } && new Vector3(mine.X, mine.Y, mine.Z).DistanceTo(main.SkyboatNode.GlobalPosition) < 0.5f, $"at the helm, this hero says they're aboard their skyboat ({mine?.Kind ?? "nothing"})");
            main.ServerRidesForTest = false;
            Check(main.RideNowForTest() is null, "and an older server, that wouldn't pass it on, isn't told");
            main.ServerRidesForTest = true;
            main.LeaveSkyboatForTest();
            Check(main.RideNowForTest() is null, "stepped off, there's nothing to tell");
            main.Sea.Skyboat = hadSkyboat;
            main.TendSkyboatForTest();
        }
        finally
        {
            main.ServerRidesForTest = false;
            main.UseLinkForTest(null);
        }
    }
}
