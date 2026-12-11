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

    /// <summary>
    /// The same fight for every hero near it: a creature fighting this hero goes out with where the hero is, and is told
    /// once more when it falls; another hero's blow on it lands here. Another hero's foes are drawn here where their game
    /// says, as hurt as it says, take no harm here (the blow goes to the game that moves them), fall when it says, and go
    /// when it stops telling of them. This game's own copy of one is put away meanwhile, unless it's fighting here too.
    /// Against an older server every game's fights are its own.
    /// </summary>
    async Task SharedFoesTest()
    {
        var p = main.PlayerNode;
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        main.ServerFoesForTest = true;
        var spawned = new List<Enemy>();
        try
        {
            await Teleport(new Vector3(-150, 0, -120));
            Enemy Beast(string kind, Vector3 off)
            {
                var e = Spawn(kind, p.GlobalPosition + off);
                e.Rooted = 1e9;
                spawned.Add(e);
                return e;
            }
            IEnumerable<Foe> Told(Enemy e) => link.Sent.OfType<Moved>().SelectMany(m => m.Foes ?? []).Where(f => f.Id == e.Id.ToString());

            // Telling: only what's in a fight, where it is, and once more when it falls.
            var idle = Beast("deer", new Vector3(9, 0, 9)); // quarry: it has no quarrel with anyone
            var wolf = Beast("wolf", new Vector3(4, 0, 6));
            await Frames(20);
            wolf.Provoke(p);
            await Until(() => Told(wolf).Any(), 4);
            Check(Told(wolf).LastOrDefault() is { Kind: "wolf", Dead: false } f0 && Math.Abs(f0.X - wolf.GlobalPosition.X) < 1 && f0.Health > 0 && f0.MaxHealth >= f0.Health,
                $"a creature fighting the hero goes out with where the hero is ({Told(wolf).LastOrDefault()})");
            Check(!Told(idle).Any(), "one minding its own business doesn't");
            var before = wolf.Stats.Health;
            main.HandleForTest(new FoeStruck("Mira", wolf.Id.ToString(), wolf.Stats.MaxHealth * 0.2, DamageKind.Physical, AttackKind.Weapon, false));
            Check(wolf.Stats.Health < before && wolf.State != EnemyState.Dead, $"another hero's blow on it lands here ({before:0} to {wolf.Stats.Health:0})");
            main.HandleForTest(new FoeStruck("Mira", "999999", 50, DamageKind.Physical, AttackKind.Weapon, false));
            main.HandleForTest(new FoeStruck("Mira", idle.Id.ToString(), double.NaN, DamageKind.Physical, AttackKind.Weapon, false));
            Check(idle.Stats.Health >= idle.Stats.MaxHealth - 0.01, "a blow on nothing, or a blow that's no number, does nothing");
            wolf.FallForGood(byCompany: false);
            await Until(() => Told(wolf).Any(f => f.Dead), 4);
            Check(Told(wolf).Count(f => f.Dead) >= 1, "when it falls, that's told too");
            var fallen = Told(wolf).Count(f => f.Dead);
            await Frames(40);
            Check(Told(wolf).Count(f => f.Dead) == fallen, "once");

            // Seeing: another hero's foes, drawn here.
            var at = p.GlobalPosition + new Vector3(-6, 0, 5);
            Moved Word(params Foe[] foes) => new("Wizard", null, "Mira", at.X - 3, at.Y, at.Z, 0, 0, null, 0, Foes: foes.Length == 0 ? null : foes);
            var bear = new Foe("77", "bear", "bear", "Old Scar", 0, at.X, at.Y, at.Z, 0, 0, 80, 100);
            main.HandleForTest(new Seen("Mira", Word(bear)));
            await Frames(3);
            var puppet = main.FoePuppetsForTest.FirstOrDefault();
            Check(puppet is { Puppet: ("Mira", "77") } && puppet.Stats.Name == "Old Scar" && Math.Abs(puppet.Stats.Health / puppet.Stats.MaxHealth - 0.8) < 0.01 && main.Enemies().Contains(puppet),
                $"another hero's foe is drawn here, named and as hurt as their game says ({puppet?.Stats.Name}, {puppet?.Stats.Health:0}/{puppet?.Stats.MaxHealth:0})");
            main.HandleForTest(new Seen("Mira", Word(bear with { X = at.X + 3, Speed = 3 })));
            await Frames(60);
            Check(puppet is not null && Math.Abs(puppet.GlobalPosition.X - (at.X + 3)) < 0.4, $"and goes where their game says it is ({puppet?.GlobalPosition.X - at.X:0.0} m along)");
            var had = puppet!.Stats.Health;
            puppet.TakeHit(30, DamageKind.Physical, AttackKind.Weapon, false, p);
            Check(Math.Abs(puppet.Stats.Health - had) < 0.01 && link.Sent.OfType<StrikeFoe>().LastOrDefault() is { Owner: "Mira", Id: "77", Damage: 30 },
                $"this hero's blow on it does no harm here: it goes to the game that moves it ({link.Sent.OfType<StrikeFoe>().LastOrDefault()})");
            main.HandleForTest(new Seen("Mira", Word(bear with { X = at.X + 3, Health = 55 })));
            Check(Math.Abs(puppet.Stats.Health - 55) < 0.01, "and comes off it when that game says so");
            var cub = new Foe("78", "wolf", "wolf", "Wolf", 0, at.X, at.Y, at.Z + 4, 0, 0, 40, 40);
            main.HandleForTest(new Seen("Mira", Word(bear with { X = at.X + 3, Health = 0, Dead = true }, cub)));
            await Frames(3);
            Check(puppet.State == EnemyState.Dead && main.FoePuppetsForTest.Count == 2, "it falls when their game says it fell");
            main.HandleForTest(new Seen("Mira", Word()));
            await Frames(3);
            Check(!main.FoePuppetsForTest.Any(e => e.Puppet is (_, "78")), "and one they've stopped fighting goes");
            main.HandleForTest(new Seen("Mira", Word(new Foe("80", "no_such_beast", "no_such_beast", "?", 0, at.X, at.Y, at.Z, 0, 0, 5, 5))));
            Check(!main.FoePuppetsForTest.Any(e => e.Puppet is (_, "80")), "a creature this game has never heard of isn't drawn as something else");

            // This game's own copy of the same creature: put away while another hero's game is fighting it.
            var own = Beast("wolf", new Vector3(-12, 0, 12));
            own.SharedKey = "test_pack#7";
            var theirs = new Foe("81", "wolf", "wolf", "Wolf", 0, at.X, at.Y, at.Z, 0, 0, 30, 40, Key: "test_pack#7");
            main.HandleForTest(new Seen("Mira", Word(theirs)));
            await Frames(3);
            Check(!own.Visible && main.FoePuppetsForTest.Any(e => e.Puppet is (_, "81")), "this game's own copy of a creature another hero is fighting is put away, and theirs drawn");
            main.HandleForTest(new Seen("Mira", Word()));
            await Frames(3);
            Check(own.Visible && own.GlobalPosition.DistanceTo(at) < 2, $"and comes back where the fight left it ({own.GlobalPosition.DistanceTo(at):0.0} m off)");
            own.Provoke(p);
            main.HandleForTest(new Seen("Mira", Word(theirs)));
            await Frames(3);
            Check(own.Visible && !main.FoePuppetsForTest.Any(e => e.Puppet is (_, "81")), "one that's fighting here too stays this game's own");
            main.HandleForTest(new Seen("Mira", Word()));

            // Against an older server, every game's fights are its own.
            main.ServerFoesForTest = false;
            main.HandleForTest(new Seen("Mira", Word(bear with { Id = "90" })));
            await Frames(3);
            Check(!main.FoePuppetsForTest.Any(e => e.Puppet is (_, "90")) && main.FoesNowForTest() is null, "against an older server nothing of a fight is told or drawn");
        }
        finally
        {
            main.ServerFoesForTest = true;
            main.HandleForTest(new Seen("Mira", new Moved("Wizard", null, "Mira", 0, 0, 0, 0, 0, null, 0)));
            foreach (var e in spawned.Where(IsInstanceValid)) e.QueueFree();
            main.ServerFoesForTest = false;
            main.UseLinkForTest(null);
        }
    }

    /// <summary>
    /// Boats and aircraft made off with: the hero's own skyboat, lying with nobody in her, is told of, and not while they're
    /// in her; taken by another hero she's gone from here, and back where they left her afterwards; the harbour master will
    /// have her called home. Another hero's skyboat lying near is drawn, can be looked over and taken; taken, she's in this
    /// hero's book in place of their own, they're in her, and when they step out she's told of where she lies and their own
    /// is back as it was. One taken back from under them leaves them standing. Against an older server none of it.
    /// </summary>
    async Task SharedVesselsTest()
    {
        var (p, sea) = (main.PlayerNode, main.Sea);
        var link = new TestLink { Status = ClientStatus.Connected };
        main.UseLinkForTest(link);
        if (!sea.Skyboat) main.FittedForTest(Tristinwold.Gameplay.Engines.Skyboat, 10);
        (sea.SkyFuel, sea.SkyHull, sea.SkyBelts) = (600, 100, true);
        var (homeX, homeZ) = (sea.SkyX, sea.SkyZ);
        try
        {
            await Teleport(new Vector3((float)sea.SkyX + 3, 0, (float)sea.SkyZ));
            await Frames(10);
            main.ServerVesselsForTest = true;
            main.HandleForTest(new Vessels([]));
            main.TendSkyboatForTest();
            await Frames(5);
            VesselAt? Told() => link.Sent.OfType<VesselAt>().LastOrDefault();
            Check(Told() is { Vessel: { Kind: "skyboat", Holder: null } v0 } && Math.Abs(v0.X - sea.SkyX) < 0.1 && v0.Fuel == 600 && main.SkyboatNode is not null,
                $"the hero's skyboat, lying with nobody in her, is told of ({Told()?.Vessel})");
            main.BoardSkyboatForTest();
            main.TendSkyboatForTest();
            Check(link.Sent.OfType<VesselGone>().Any(g => g.Kind == "skyboat"), "and with the hero in her, she isn't lying anywhere");
            main.LeaveSkyboatForTest();
            main.TendSkyboatForTest();
            await Frames(3);

            // Someone makes off with her; she's left somewhere else.
            var mine = Told()!.Vessel with { Owner = p.Company };
            main.HandleForTest(new Vessels([mine with { Holder = "Mira", Rev = 1 }]));
            main.TendSkyboatForTest();
            await Frames(3);
            Check(main.OwnHidden("skyboat") && main.SkyboatNode is null && !main.BelongingsForTest.Any(b => b.Kind == "skyboat"), "made off with by another hero, she's gone from here");
            var calls = main.CallHomeForTest;
            Check(calls.Count == 1 && calls[0].Says.Contains("Mira has her"), $"the harbour master will have her called home ({string.Join("; ", calls.Select(c => c.Says))})");
            calls.FirstOrDefault().Act?.Invoke();
            Check(link.Sent.OfType<CallVessel>().Any(c => c.Kind == "skyboat"), "and the order goes to the server, to wait till they're out of her");
            main.HandleForTest(new Vessels([mine with { X = mine.X + 40, Z = mine.Z + 10, Fuel = 250, Rev = 2 }]));
            main.TendSkyboatForTest();
            await Frames(3);
            Check(!main.OwnHidden("skyboat") && Math.Abs(sea.SkyX - (mine.X + 40)) < 0.1 && sea.SkyFuel == 250 && main.SkyboatNode is { } moved && Math.Abs(moved.GlobalPosition.X - (mine.X + 40)) < 0.5f,
                $"left somewhere else, that's where she lies, with what they left in her ({sea.SkyX - mine.X:0} m along, {sea.SkyFuel:0} s of steam)");
            Check(main.CallHomeForTest is [{ Says: "Have my skyboat brought home." }], "with nobody in her, she can simply be brought home");

            // Another hero's, lying near: looked over, taken, flown, left.
            var (ownX, ownFuel) = (sea.SkyX, sea.SkyFuel);
            var theirs = new Vessel("Mira", "skyboat", "", "skyboat", p.GlobalPosition.X + 2, p.GlobalPosition.Z + 2, 0, 118, -30, 90, 77);
            var own = mine with { X = (float)sea.SkyX, Z = (float)sea.SkyZ, Fuel = 250, Rev = 2 };
            main.HandleForTest(new Vessels([own, theirs]));
            await Frames(3);
            Check(main.LyingForTest == 1 && main.LyingVerbForTest == "look over Mira's skyboat", $"another hero's skyboat, lying near, is there to look over ({main.LyingVerbForTest})");
            main.HandleForTest(new Vessels([own, theirs with { Holder = p.Company, Rev = 1 }]));
            await Frames(3);
            Check(main.BorrowedForTest is { Owner: "Mira" } && main.AboardSkyboat && sea.PutBy is { Has: true } put && Math.Abs(put.X - ownX) < 0.1 && sea.SkyFuel == 90 && sea.SkyHull == 77 && main.LyingForTest == 0,
                $"taken, she's the hero's while they're in her, and their own is put by ({sea.SkyFuel:0} s of steam in her, their own put by: {sea.PutBy is not null})");
            sea.SkyFuel = 60;
            var leftAt = main.SkyboatNode!.GlobalPosition;
            main.LeaveSkyboatForTest();
            main.TendSkyboatForTest();
            await Frames(3);
            Check(link.Sent.OfType<LeaveVessel>().LastOrDefault() is { Owner: "Mira", Kind: "skyboat", Fuel: 60 } gone && Math.Abs(gone.X - leftAt.X) < 0.5f && main.BorrowedForTest is null,
                $"stepping out of her, the server's told where she lies ({link.Sent.OfType<LeaveVessel>().LastOrDefault()})");
            Check(sea.PutBy is null && Math.Abs(sea.SkyX - ownX) < 0.1 && sea.SkyFuel == ownFuel, $"and the hero's own is back as it was ({sea.SkyFuel:0} s of steam)");

            // Taken back from under them (her owner got into her at the same moment).
            main.HandleForTest(new Vessels([own, theirs with { Holder = p.Company, Rev = 3 }]));
            await Frames(3);
            var had = main.AboardSkyboat;
            main.HandleForTest(new Vessels([own]));
            await Frames(3);
            Check(had && !main.AboardSkyboat && main.BorrowedForTest is null && sea.PutBy is null && link.Sent.OfType<LeaveVessel>().Count() == 1, "one taken back from under them leaves them standing, their own book as it was");

            // Against an older server, every hero's vessels are their own business.
            main.ServerVesselsForTest = false;
            main.TendSkyboatForTest();
            await Frames(2);
            var said = link.Sent.OfType<VesselAt>().Count();
            sea.SkyX += 5;
            main.TendSkyboatForTest();
            Check(link.Sent.OfType<VesselAt>().Count() == said && main.LyingForTest == 0 && main.LyingVerbForTest is null, "an older server is told nothing of them, and none are drawn");
        }
        finally
        {
            main.ServerVesselsForTest = false;
            if (main.AboardSkyboat) main.LeaveSkyboatForTest();
            sea.GiveBack();
            (sea.SkyX, sea.SkyZ) = (homeX, homeZ);
            main.TendSkyboatForTest();
            main.UseLinkForTest(null);
        }
    }
}
