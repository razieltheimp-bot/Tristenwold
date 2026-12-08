using Godot;
using Tristinwold.Deviant;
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

    /// <summary>
    /// The deviants every hero on a server shares: a roaming one the server walks is out in the wilds here, where the
    /// server's clock puts it; harm done to it here goes to the server, harm done in other games comes off it here, and
    /// when someone else brings it down it falls here too, with no bounty. One dropped into a fight is as hurt as the shared
    /// world has it; the hero's own named one is handed to the server; Turlin's kind isn't shared; and against an older
    /// server nothing is.
    /// </summary>
    async Task SharedDeviantsTest()
    {
        var (p, roamers) = (main.PlayerNode, main.RoamersNode);
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        main.ServerDeviantsForTest = true;
        Enemy.DeathOdds = 0; // nothing gets up and runs in this test
        var spawned = new List<Enemy>();
        Roamer? mine = null;
        try
        {
            var here = new Vector3(-150, 0, -120);
            await Teleport(here + new Vector3(30, 0, 0));
            var world = new DeviantWorld(11);
            Tristinwold.Deviant.Deviant Born(string kind)
            {
                world.RecordBattle(new BattleReport("the wilds", BattleResult.Defeat, [new EnemyReport(0, kind, kind, 300, false, false, BaseForm: kind)], ["Mira"], 10, KillerSlot: 0));
                return world.Living.Last();
            }
            void Tell() => main.HandleForTest(new DeviantSnapshot(world.ToJson()));
            StrikeDeviant? Struck(Guid id) => link.Sent.OfType<StrikeDeviant>().LastOrDefault(s => s.Id == id);
            double Left(Enemy e) => e.Stats.Health / e.Stats.MaxHealth;

            // A wolf the server walks: out in the wilds here, where the server's clock puts it.
            var wolf = Born("wolf");
            main.ServerSecondsForTest(1000);
            world.SetRoam(wolf.Id, new RoamPath(here.X, here.Z, 77, 1000));
            Tell();
            await Until(() => roamers.SharedRoamer(wolf.Id) is { } w && roamers.BodyOf(w) is not null, 6);
            var r = roamers.SharedRoamer(wolf.Id);
            var body = r is null ? null : roamers.BodyOf(r);
            Check(body is not null && body.DeviantId == wolf.Id, $"a wolf the server walks is out in the wilds, the same one everyone meets ({body?.Stats.Name ?? "none"})");
            if (body is null || r is null) return;
            var (x, z) = r.Where(main.World, main.ServerSeconds);
            Check(new Vector2(body.GlobalPosition.X - (float)x, body.GlobalPosition.Z - (float)z).Length() < 20, $"where the server's clock puts it ({x:0},{z:0})");
            Check(!main.RaidLog.Roamers.Any(m => m.DeviantId == wolf.Id), "and it isn't the hero's own to keep in their save");

            // Harm done here goes to the server, as a share of its health.
            main.TendSharedDeviantsForTest();
            body.Stats.Lose(body.Stats.MaxHealth * 0.3);
            main.TendSharedDeviantsForTest();
            Check(Struck(wolf.Id) is { } hit && Math.Abs(hit.Share - 0.3) < 0.01, $"harm done to it here goes to the server ({Struck(wolf.Id)?.Share:0.00} of it)");
            main.HandleForTest(new DeviantHurt(wolf.Id, 0.4));
            Check(Math.Abs(Left(body) - 0.4) < 0.01, $"harm done in another hero's game comes off it here ({Left(body):0.00} left)");
            var crowns = p.Crowns;
            main.HandleForTest(new DeviantHurt(wolf.Id, 0, "Mira"));
            Check(body.State == EnemyState.Dead && p.Crowns == crowns, "brought down by another hero, it falls here too, and the bounty isn't this hero's");
            world.Strike(wolf.Id, 1, "Mira", null, []);
            Tell();
            await Until(() => roamers.SharedRoamer(wolf.Id) is null, 3);
            Check(roamers.SharedRoamer(wolf.Id) is null, "and once the roster has it dead, it walks nowhere");

            // One dropped into a fight here is as hurt as the shared world has it, and its last blow here is told.
            var boar = Born("boar");
            boar.Health = 0.5;
            Tell();
            var e = Spawn("boar", p.GlobalPosition + new Vector3(6, 0, 0));
            spawned.Add(e);
            e.Rooted = 1e9;
            await Frames(5);
            e.MakeDeviant(boar.Id, world.ModifiersFor(boar), null);
            main.TendSharedDeviantsForTest();
            Check(Math.Abs(Left(e) - 0.5) < 0.02, $"a deviant dropped into a fight is as hurt as the shared world has it ({Left(e):0.00})");
            e.TakeHit(1e9, DamageKind.Physical, AttackKind.Weapon, false, p);
            main.TendSharedDeviantsForTest();
            Check(e.State == EnemyState.Dead && Struck(boar.Id) is { } last && Math.Abs(last.Share - 0.5) < 0.02, $"cut down here, the last of it goes to the server ({Struck(boar.Id)?.Share:0.00})");

            // A hero's own rival (Turlin) isn't the shared world's.
            var rival = Spawn("bandit", p.GlobalPosition + new Vector3(-6, 0, 0));
            spawned.Add(rival);
            rival.HeroesRival = true;
            var rivalId = Guid.NewGuid();
            rival.MakeDeviant(rivalId, world.ModifiersFor(boar), null);
            main.TendSharedDeviantsForTest();
            rival.Stats.Lose(rival.Stats.MaxHealth * 0.5);
            main.TendSharedDeviantsForTest();
            Check(Struck(rivalId) is null, "a hero's own rival's wounds are nobody else's business");

            // The hero's own named roamer is handed to the server, and then it's the server's.
            var troll = Born("frost_troll");
            Tell();
            mine = main.RaidLog.Took("frost_troll", here.X + 250, here.Z, main.GuildBook.PlaySeconds, 99);
            mine.DeviantId = troll.Id;
            await Until(() => link.Sent.OfType<DeviantRoams>().Any(m => m.Id == troll.Id), 4);
            var handed = link.Sent.OfType<DeviantRoams>().FirstOrDefault(m => m.Id == troll.Id);
            Check(handed is not null && Math.Abs(handed.X - mine.StartX) < 0.01 && handed.Seed == 99, "the hero's own named deviant is handed to the server, to walk for everyone");
            world.SetRoam(troll.Id, new RoamPath(mine.StartX, mine.StartZ, 99, 1000));
            Tell();
            await Until(() => roamers.SharedRoamer(troll.Id) is not null, 4);
            Check(roamers.SharedRoamer(troll.Id) is not null && roamers.Spots.Count() == main.RaidLog.Roamers.Count(m => m.DeviantId != troll.Id) + 1,
                "and from then on it's the server's that's out there, not a second one of the hero's");

            // The link drops for a moment (a sync the server was slow over): the server's deviants stay out there. Down a good while, they go.
            link.Status = ClientStatus.Disconnected;
            await Until(() => false, 2.2);
            Check(main.SharesDeviants && roamers.SharedRoamer(troll.Id) is not null, "a link that drops for a moment doesn't take the shared world's deviants away");
            main.LinkLostForTest(Main.LinkGrace + 1);
            await Until(() => roamers.SharedRoamer(troll.Id) is null, 3);
            Check(!main.SharesDeviants && roamers.SharedRoamer(troll.Id) is null, "down for a good while, they're let go");
            link.Status = ClientStatus.Connected;
            await Until(() => roamers.SharedRoamer(troll.Id) is not null, 3);
            Check(roamers.SharedRoamer(troll.Id) is not null, "and back they come with the link");

            // Against an older server, nothing's shared.
            main.ServerDeviantsForTest = false;
            var sent = link.Sent.OfType<StrikeDeviant>().Count();
            var plain = Spawn("boar", p.GlobalPosition + new Vector3(0, 0, 6));
            spawned.Add(plain);
            plain.MakeDeviant(Guid.NewGuid(), world.ModifiersFor(boar), null);
            main.TendSharedDeviantsForTest();
            plain.Stats.Lose(plain.Stats.MaxHealth * 0.5);
            main.TendSharedDeviantsForTest();
            await Until(() => roamers.SharedRoamer(troll.Id) is null, 3);
            Check(link.Sent.OfType<StrikeDeviant>().Count() == sent && roamers.SharedRoamer(troll.Id) is null, "an older server is told nothing, and the hero's deviants are their own again");
        }
        finally
        {
            Enemy.DeathOdds = null;
            if (mine is not null) main.RaidLog.Slain(mine);
            foreach (var e in spawned.Where(IsInstanceValid)) e.QueueFree();
            main.ServerDeviantsForTest = false;
            main.UseLinkForTest(null);
        }
    }

    /// <summary>
    /// The wild's creatures shared: every one is named by its herd and its place in it; a blow on one here goes to the
    /// server, another hero's blow on the same one comes off it here, one killed elsewhere is dead here, and one the
    /// server says is dead isn't brought back with its herd. Against an older server nothing is shared.
    /// </summary>
    async Task SharedCreaturesTest()
    {
        var p = main.PlayerNode;
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        main.ServerCreaturesForTest = true;
        var spawned = new List<Enemy>();
        try
        {
            await Teleport(new Vector3(-150, 0, -120));
            await Until(() => main.WildsNode.Creatures.Any(), 8);
            var wild = main.WildsNode.Creatures.ToList();
            Check(wild.All(e => e.SharedKey is { } k && k.Contains('#')) && wild.Select(e => e.SharedKey).Distinct().Count() == wild.Count,
                $"every creature of the wilds is named by its herd and its place in it ({wild.Count}: {string.Join(", ", wild.Take(3).Select(e => e.SharedKey))})");

            Enemy Wolf(string key, float x)
            {
                var e = Spawn("wolf", p.GlobalPosition + new Vector3(x, 0, 8));
                e.Rooted = 1e9;
                e.SharedKey = key;
                spawned.Add(e);
                return e;
            }
            double Left(Enemy e) => e.Stats.Health / e.Stats.MaxHealth;
            StrikeCreature? Struck(string key) => link.Sent.OfType<StrikeCreature>().LastOrDefault(s => s.Key == key);

            var wolf = Wolf("test_pack#0", 0);
            await Frames(5);
            main.TendSharedDeviantsForTest();
            wolf.Stats.Lose(wolf.Stats.MaxHealth * 0.25);
            main.TendSharedDeviantsForTest();
            Check(Struck("test_pack#0") is { } s && Math.Abs(s.Share - 0.25) < 0.01, $"a blow on a wolf of a pack here goes to the server ({Struck("test_pack#0")?.Share:0.00})");
            main.HandleForTest(new CreatureHurt("test_pack#0", 0.5));
            Check(Math.Abs(Left(wolf) - 0.5) < 0.01, $"another hero's blow on the same wolf comes off it here: the two add up ({Left(wolf):0.00} left)");
            main.HandleForTest(new CreatureHurt("test_pack#0", 0, "Mira"));
            Check(wolf.State == EnemyState.Dead, "killed by another hero, it's dead here too");

            // Joining: the server says one of the pack is dead and one hurt.
            main.HandleForTest(new Creatures([new CreatureHurt("test_pack#1", 0), new CreatureHurt("test_pack#2", 0.3)]));
            var gone = Wolf("test_pack#1", 3);
            var hurt = Wolf("test_pack#2", 6);
            await Frames(3);
            main.TendSharedDeviantsForTest();
            await Frames(2);
            Check(!IsInstanceValid(gone), "a wolf someone killed isn't brought back with its pack");
            Check(Math.Abs(Left(hurt) - 0.3) < 0.02, $"and one hurt comes out as hurt ({Left(hurt):0.00})");

            // Against an older server, every game's wilds are its own.
            main.ServerCreaturesForTest = false;
            var sent = link.Sent.OfType<StrikeCreature>().Count();
            hurt.Stats.Lose(hurt.Stats.MaxHealth * 0.1);
            main.TendSharedDeviantsForTest();
            Check(link.Sent.OfType<StrikeCreature>().Count() == sent, "an older server is told nothing of them");
        }
        finally
        {
            foreach (var e in spawned.Where(IsInstanceValid)) e.QueueFree();
            main.ServerCreaturesForTest = false;
            main.UseLinkForTest(null);
        }
    }
}
