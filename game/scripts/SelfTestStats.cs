using System.Text.Json;
using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

public partial class SelfTest
{
    /// <summary>
    /// Ability scores: a class's starting spread, two points a level, Strength in the blow, Constitution in the health,
    /// Charisma in the price, the scores page, an old save's points, and the guild master unpicking them for a fee.
    /// </summary>
    async Task StatsTest()
    {
        var (p, hud) = (main.PlayerNode, main.HudNode);
        var hero = p.Hero;
        var (classWas, levelWas, xpWas, trainedWas, crownsWas) = (p.Class.Id, hero.Level, hero.Xp, new Dictionary<string, int>(hero.Trained), p.Crowns);
        try
        {
            p.Join("Barbarian");
            hero.Trained.Clear();
            Check(hero.Score(AbilityScore.Strength) == 13 && hero.Score(AbilityScore.Constitution) == 12 && hero.Score(AbilityScore.Wisdom) == 10,
                $"a barbarian starts STR 13, CON 12, the rest 10 ({string.Join(", ", AbilityScores.All.Select(s => $"{AbilityScores.Short(s)} {hero.Score(s)}"))})");
            p.Join("Wizard");
            Check(hero.Score(AbilityScore.Intelligence) == 13 && hero.Score(AbilityScore.Wisdom) == 12, "a wizard starts INT 13, WIS 12");

            // A level brings two points.
            (hero.Level, hero.Xp) = (1, 0);
            Check(hero.StatPoints == 0, "a first-level hero has no ability points");
            main.GainXp(Hero.XpToNext(1) * 2);
            Check(hero.Level >= 2 && hero.StatPoints == 2 * (hero.Level - 1), $"a level gained brings two points (level {hero.Level}, {hero.StatPoints} points)");

            // Strength in the blow, Constitution in the health, Charisma in the price.
            p.Join("Paladin");
            hero.Trained.Clear();
            hero.Level = 6;
            p.Fit();
            Check(hero.StatPoints == 10, $"at level 6, ten points ({hero.StatPoints})");
            var blow = p.Stats.DamageMult;
            var arm = p.Pack.WornIn(Slot.Weapon) is { Grip: Grip.Ranged } ? AbilityScore.Dexterity : AbilityScore.Strength; // a bow in hand wants dexterity
            Check(main.RaiseScoreForTest(arm) && p.Stats.DamageMult > blow * 1.02, $"a point of {arm} and the weapon lands harder ({blow:0.000} to {p.Stats.DamageMult:0.000})");
            var health = p.Stats.MaxHealth;
            Check(main.RaiseScoreForTest(AbilityScore.Constitution) && p.Stats.MaxHealth > health * 1.03, $"a point of constitution and there's more of the hero ({health:0} to {p.Stats.MaxHealth:0})");
            var sword = Items.Get("iron_sword")!;
            var price = main.ShopPriceFor(sword);
            for (var i = 0; i < 4; i++) main.RaiseScoreForTest(AbilityScore.Charisma);
            Check(main.ShopPriceFor(sword) < price, $"charisma, and the smith asks less ({price} to {main.ShopPriceFor(sword)} crowns)");

            // The page (K, then its own page beside the skills).
            main.ShowSkills();
            Check(hud.Choose("Ability scores"), $"the skills page has the ability scores beside it ({string.Join(" | ", hud.Options.Take(3))})");
            Check(hud.TalkText.Contains($"Strength {hero.Score(AbilityScore.Strength)}:") && hud.TalkText.Contains("damage with a weapon"), $"which shows each score and what it does ({hud.TalkText})");
            var (left, dex) = (hero.StatPoints, hero.Score(AbilityScore.Dexterity));
            Check(hud.Choose("+ Dexterity") && hero.StatPoints == left - 1 && hero.Score(AbilityScore.Dexterity) == dex + 1, "and a + spends a point there");
            hud.EndTalk();

            // An old save.
            var old = JsonSerializer.Deserialize<Hero>("""{"Discipline":"Paladin","Level":6,"Points":1}""")!;
            Check(old.StatPoints == 10, $"a hero saved before there were scores, at level 6, has 10 points to spend ({old.StatPoints})");

            // The guild master unpicks them, for a fee.
            var g = Guilds.Of(Calling.Warrior);
            await Teleport(new Vector3((float)g.X + 3, 0, (float)g.Z + 3));
            var teacher = main.Locals.FirstOrDefault(x => x.Npc.Id == g.TeacherOf("Paladin")!.Id);
            Check(teacher is not null, "the paladins' teacher is in the Iron Circle's yard");
            var fee = AbilityScores.RespecFee(hero.Level);
            p.Crowns = fee + 5;
            var spent = hero.StatSpent;
            main.Talk(teacher!);
            Check(hud.Choose("Reset my stat points") && hero.StatSpent == 0 && hero.StatPoints == 10 && p.Crowns == 5,
                $"the guild master resets the points for {fee} crowns ({spent} spent; now {hero.StatSpent} spent, {hero.StatPoints} to spend, {p.Crowns} crowns left)");
            hud.EndTalk();
        }
        finally
        {
            p.Join(classWas);
            (hero.Level, hero.Xp, hero.Trained, p.Crowns) = (levelWas, xpWas, trainedWas, crownsWas);
            p.Fit();
        }
    }

    /// <summary>The company at the hero's heels joins in their fight: a foe shot from afar, and a foe set on one of the company.</summary>
    async Task CompanyFightTest()
    {
        var p = main.PlayerNode;
        var stones = new Vector3((float)Summons.StonesX, 0, (float)Summons.StonesZ) + new Vector3(30, 0, 30);
        await Teleport(stones);
        var grey = main.JoinForTest(new Bond { Name = "Greyfang", KindId = "wolf", Role = BondRole.Pet, Level = 6 });
        var tobin = main.JoinForTest(new Bond { Name = "Tobin", KindId = "apprentice", Role = BondRole.Apprentice, Trains = p.Class.Id, Level = 4 });
        await Frames(20);
        Enemy Foe(string kind, Vector3 at)
        {
            var e = Enemy.Create(Bestiary.Get(kind), at with { Y = City.FloorAt(at) + 0.5f });
            main.AddEnemy(e);
            e.Rooted = 1e9; // it stays where it's put, so the company has to come to it
            return e;
        }
        var deer = Foe("deer", p.GlobalPosition + new Vector3(8, 0, -6));
        var far = Foe("wolf", p.GlobalPosition + new Vector3(40, 0, 0));
        await Frames(10);
        p.StrikeForTest(far, 1); // a bolt from forty metres
        await Until(() => grey.Rival == far, 3);
        Check(grey.Rival == far, $"the hero shoots a wolf forty metres off, and their pet goes for it ({grey.Rival?.Stats.Name ?? "nothing"}, {far.GlobalPosition.DistanceTo(p.GlobalPosition):0} m)");
        Check(grey.Rival != deer && tobin.Rival != deer, "and nobody touches the deer grazing by the hero, that the hero never struck");
        far.Shelled(1e9, true);
        await Frames(30);

        // A foe that goes for one of the company, not the hero.
        var at = p.GlobalPosition + new Vector3(-30, 0, 10);
        var raider = Foe("boar", at);
        await Frames(5);
        raider.TakeHitFrom(tobin, 0.01, false); // it turns on Tobin
        await Until(() => grey.Rival == raider, 3);
        Check(grey.Rival == raider, $"something set on an apprentice thirty metres off, and the pet goes for it too ({grey.Rival?.Stats.Name ?? "nothing"})");
        raider.Shelled(1e9, true);
        await Frames(30);

        // Told to run when badly hurt: the pet breaks off the fight and gets clear of it, alive.
        grey.Bond!.Coward = true;
        var brute = Foe("boar", p.GlobalPosition + new Vector3(14, 0, 14));
        await Frames(5);
        brute.TakeHitFrom(grey, 0.01, false);
        await Until(() => grey.Rival == brute, 3);
        grey.Stats.Lose(grey.Stats.Health - grey.Stats.MaxHealth * 0.2);
        await Until(() => grey.Running, 2);
        await Frames(150);
        Check(grey.Running && grey.State != EnemyState.Dead && grey.GlobalPosition.DistanceTo(brute.GlobalPosition) > 9,
            $"a pet told to run when badly hurt breaks off and gets clear ({(grey.Running ? "running" : "fighting")}, {grey.GlobalPosition.DistanceTo(brute.GlobalPosition):0} m from the boar, {grey.Stats.Health / grey.Stats.MaxHealth:P0} health)");
        grey.Stats.Heal(1e9);
        await Frames(20);
        Check(!grey.Running, "and mended, it goes back in");
        brute.Shelled(1e9, true);
        deer.QueueFree();
        foreach (var b in new[] { grey.Bond!, tobin.Bond! }) main.ForgetForTest(b);
        await Frames(5);
    }

    /// <summary>
    /// The hero's own counter: a visitor's purchase survives the owner's next change to the shop, here and on a server;
    /// and another hero's counter with no list buys anything a town shop would.
    /// </summary>
    async Task OwnStoreTest()
    {
        var (p, hud, city) = (main.PlayerNode, main.HudNode, main.Economy);
        var me = p.Company;
        var house = main.HouseForTest;
        var was = PlayerStore.Copy(house);
        var bond = new Bond { Name = "Hesk", KindId = "apprentice", Role = BondRole.Apprentice, Following = false };
        main.AddBondForTest(bond);
        try
        {
            foreach (var shared in new[] { false, true })
            {
                var link = shared ? new TestLink { Status = ClientStatus.Connected } : null;
                main.UseLinkForTest(link);
                var where = shared ? "server" : "alone";
                (house.Owned, house.Built, house.IsHome, house.Furniture, house.ForSale, house.Buying, house.Till, house.Chest, house.OnlyListed) =
                    (true, Housing.Stages.Count, true, ["shop_counter"], ["iron_ingot"], [], 100, new() { ["iron_ingot"] = 5 }, false);
                main.DoCity(CityAction.StoreShut(me));
                main.ForgetStoreSeenForTest();
                main.TendStoresForTest();
                Check(city.StoreOf(me) is { Open: true }, $"[{where}] the hero's counter is up in the world");
                // A visitor buys while the owner's busy, as the world has it.
                city.Apply(CityAction.StoreBuy(me, "iron_ingot", 20));
                // The owner, not having seen it, tells the counter to buy coal in.
                house.Buying.Add("coal");
                main.TendStoresForTest();
                var world = city.StoreOf(me)!.House;
                Check(world.Chest.GetValueOrDefault("iron_ingot") == 4 && world.Till == 120 && world.Buying.Contains("coal"),
                    $"[{where}] the visitor's purchase survives the owner's change (chest {world.Chest.GetValueOrDefault("iron_ingot")}, till {world.Till}, buying {string.Join(",", world.Buying)})");
                Check(house.Chest.GetValueOrDefault("iron_ingot") == 4 && house.Till == 120, $"[{where}] and the owner's own copy shows it ({house.Chest.GetValueOrDefault("iron_ingot")}, {house.Till})");
                if (shared)
                    Check(link!.Sent.OfType<CityTrade>().LastOrDefault(t => t.Action.Kind == "store_set")?.Action.Base is not null,
                        "and the server's told what the owner last saw, so it lays the change over its own copy");
            }
            main.UseLinkForTest(null);

            // Another hero's counter with no list: it buys anything a town shop would.
            var owner = "Ona";
            var spot = p.GlobalPosition + new Vector3(-12, 0, 12);
            var open = new House { Owned = true, Built = Housing.Stages.Count, IsHome = true, Furniture = ["shop_counter"], Till = 300 };
            main.DoCity(CityAction.StoreSet(new PlayerStore { Owner = owner, Name = $"{owner}'s Shop", X = spot.X, Z = spot.Z, Workers = 1, House = open }));
            main.TendStoresForTest();
            await Ticks(5);
            var keeper = main.StoreKeepersForTest.FirstOrDefault(k => k.Npc.Id == $"store:{owner}");
            Check(keeper is not null, "a counter with nothing for sale and no list is still open: it buys");
            if (keeper is null) return;
            await Teleport(keeper.GlobalPosition + new Vector3(1.5f, 0, 0));
            p.Pack.Add("wolf_pelt", 1);
            var crowns = p.Crowns;
            main.Talk(keeper);
            Check(hud.Choose("I've things to sell"), "the keeper will buy");
            var counter = string.Join(" | ", hud.Options);
            Check(hud.Choose("Wolf Pelt") && p.Crowns > crowns && city.StoreOf(owner)!.House.Chest.GetValueOrDefault("wolf_pelt") == 1,
                $"with no list, it buys a pelt, as a town shop would ({counter}; {hud.TalkText})");
            hud.EndTalk();
            main.DoCity(CityAction.StoreShut(owner));
        }
        finally
        {
            main.UseLinkForTest(null);
            main.DoCity(CityAction.StoreShut(me));
            (house.Owned, house.Built, house.IsHome, house.Furniture) = (was.Owned, was.Built, was.IsHome, was.Furniture);
            house.Mirror(was);
            main.ForgetStoreSeenForTest();
            main.ForgetForTest(bond);
        }
    }
}
