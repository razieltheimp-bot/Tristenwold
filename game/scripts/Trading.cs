using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Deviant;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// What the company carries, finds, makes and trades: loot from what it kills (pelts from wolves, scales and hearts
/// from dragons, trophies and gear from the lairs' hoards); herbs picked in the wild; the pack (I), where gear is
/// put on and potions drunk; the market on the Gallows Perch road: Hollis's provisions, Hulda Ironhand's smithy and
/// forge, Old Saffron's remedies and her bench; and the trades, herbalism and smithing, that get better with use.
/// </summary>
public partial class Main
{
    HerbBook _herbs = new();
    HerbPatch _herbPatch = null!;
    readonly Tristinwold.Deviant.Rng _lootRng = new((ulong)DateTime.UtcNow.Ticks);

    public Pack PackOf => _player.Pack;
    public HerbBook HerbLog => _herbs;

    // ---- loot -----------------------------------------------------------------------------------

    /// <summary>A kill's spoils into the pack.</summary>
    void Spoils(Enemy victim)
    {
        var drop = Loot.Roll(victim.Kind.Id, _lootRng, victim.Young);
        // Cutthroats sometimes carry a scrap of a treasure map.
        if (victim.Kind.Id is "dock_thug" or "bandit" or "bandit_chief" or "lantern_boy" or "drowned_hand" or "goblin" or "goblin_tinker" && _lootRng.Chance(0.06))
            drop = drop with { Items = [.. drop.Items, ("torn_map", 1)] };
        if (drop.Items.Count == 0 && drop.Crowns == 0) return;
        if (PerkGather > 1) drop = drop with { Items = drop.Items.Select(i => (i.Id, Gathered(i.N))).ToList() }; // a huntsman's eye for what's worth taking
        Take(drop.Items);
        _player.Crowns += drop.Crowns;
        Sound.Ui(drop.Crowns > 0 ? "coin" : "pickup", -4);
        var what = Loot.Describe(drop.Items) + (drop.Crowns > 0 ? $"{(drop.Items.Count > 0 ? ", " : "")}{drop.Crowns} crowns" : "");
        if (victim.IsDragon) _hud.Toast($"The dragon's hoard and body: {what}.", 9);
        else _hud.Toast($"Looted: {what}", 3.5);
    }

    /// <summary>Into the pack, all of it.</summary>
    public void Take(IEnumerable<(string Id, int N)> items)
    {
        foreach (var (id, n) in items) _player.Pack.Add(id, n);
    }

    // ---- herbs ----------------------------------------------------------------------------------

    /// <summary>Picks the plant within reach, if there is one (E does this; the self-test calls it).</summary>
    public bool PickHere()
    {
        if (_herbPatch.Within(_player.GlobalPosition) is not { } plant) return false;
        Pick(plant);
        return true;
    }

    public HerbPatch HerbPatchNode => _herbPatch;

    /// <summary>Picks a wild plant: herbs into the pack (more as you get better at it), and it grows back in a while.</summary>
    void Pick(Plant plant)
    {
        var pack = _player.Pack;
        var n = Gathered(Herbs.Yield(pack.Level(Job.Herbalism), _lootRng.NextDouble()));
        var rotten = Northwood.Corrupted(plant.X, plant.Z); // it comes up black in the hand, and it's good for nothing
        pack.Add(rotten ? "spoiled_herbs" : plant.HerbId, n);
        _herbs.Picked(plant, _guilds.PlaySeconds);
        _herbPatch.Picked(plant);
        var up = pack.Practise(Job.Herbalism, 5);
        Sound.Ui("herb");
        // The bees don't give their comb up gladly, not to someone who doesn't know how to take it.
        var stung = plant.HerbId == "honeycomb" && pack.Level(Job.Herbalism) < 3 && _lootRng.Chance(0.6);
        if (stung)
        {
            _player.Stats.Lose(_player.Stats.MaxHealth * 0.06);
            Hands()?.Hurt();
        }
        _hud.Toast($"{(plant.HerbId == "honeycomb" ? "Took" : "Picked")} {Items.Count(rotten ? "spoiled_herbs" : plant.HerbId, n).ToLowerInvariant()}.{(stung ? " The bees take exception." : "")}{(up is { } level ? $" Herbalism rises to {level}!" : "")}", 3);
    }

    // ---- the pack (I) ---------------------------------------------------------------------------

    /// <summary>What's in the pack, by section, for the pack window: what's on, the trades, gear, materials, food and drink.</summary>
    List<(string Title, IReadOnlyList<string> Lines)> PackSections(Pack pack, string worn)
    {
        string[] Of(Func<Item, bool> which) => [.. pack.Contents.Where(c => which(c.Item)).Select(c => Items.Count(c.Item.Id, c.N))];
        return
        [
            ("Equipped", worn.Length > 0 ? worn.Split(", ") : ["nothing extra"]),
            ("Trades", [.. Enum.GetValues<Job>().Select(j => $"{TradeName(j).ToLowerInvariant()} {pack.Level(j)}")]),
            ("Gear", Of(i => i.Wearable || i.Kind == ItemKind.Tool)),
            ("Materials", Of(i => !i.Wearable && i.Kind is ItemKind.Material or ItemKind.Herb or ItemKind.Trophy)),
            ("Food & drink", Of(i => !i.Wearable && i.Kind is ItemKind.Food or ItemKind.Potion)),
        ];
    }

    public void ShowPack()
    {
        var pack = _player.Pack;
        var worn = string.Join(", ", new[] { Slot.Weapon, Slot.Offhand, Slot.Head, Slot.Body, Slot.Cloak, Slot.Ring, Slot.Neck }
            .Select(s => pack.WornIn(s) is { } i ? i.Name : null).Where(n => n is not null));
        var text = $"{_player.Crowns} crowns, {_player.Meat} meat. +{pack.Armor:0} armour, +{pack.Damage:P0} damage." +
                   (_player.Buffs is { } b ? $" Now: {b}." : "") + (pack.Items.Count == 0 ? " Your pack is empty." : "");
        var options = new List<(string, Action)>();
        var gear = new Dictionary<string, (Item Item, bool Worn)>(); // which replies are a piece of gear, for its picture
        foreach (var slot in new[] { Slot.Weapon, Slot.Offhand, Slot.Head, Slot.Body, Slot.Cloak, Slot.Ring, Slot.Neck })
            if (pack.WornIn(slot) is { } on)
            {
                var label = $"Take off {on.Name}";
                options.Add((label, () => { pack.Unequip(slot); Redress(); ShowPack(); }));
                gear[label] = (on, true);
            }
        foreach (var (item, n) in pack.Contents)
        {
            if (item.Wearable)
            {
                var label = $"Wear {item.Name} ({item.Text})";
                options.Add((label, () => WearFromPack(item)));
                gear.TryAdd(label, (item, false));
                if (pack.CanPair(item.Id)) // a second one-handed weapon, beside the one in hand
                {
                    var second = $"Hold {item.Name} in your off hand (a second weapon, at half its worth)";
                    options.Add((second, () => HoldInOffhand(item)));
                    gear.TryAdd(second, (item, false));
                }
            }
            else if (item.Usable) options.Add(($"{(item.Kind == ItemKind.Food ? "Eat" : "Drink")} {item.Name} ({n}): {item.Text}", () => { Consume(item); ShowPack(); }));
        }
        if (pack.Count("alchemist_kit") > 0) options.Add(("Brew potions (alchemist's kit)", () => ShowCraft(Job.Herbalism, ShowPack)));
        options.AddRange(PackPursuits());
        options.Add(("Quick keys", () => ShowQuickBar(ShowPack)));
        options.Add(("Close", _hud.EndTalk));
        _hud.Talk("Your pack", text, [.. options]);
        _hud.TallTalk(); // room for the list and the replies, both inside the screen
        _hud.PackSections(PackSections(pack, worn), title => title switch // the materials and the food as pictures, with their counts
        {
            "Materials" => [.. pack.Contents.Where(c => !c.Item.Wearable && c.Item.Kind is ItemKind.Material or ItemKind.Herb or ItemKind.Trophy)],
            "Food & drink" => [.. pack.Contents.Where(c => !c.Item.Wearable && c.Item.Kind is ItemKind.Food or ItemKind.Potion)],
            _ => null,
        });
        _hud.Gear.Show(_player.LookAlike, pack);
        foreach (var button in _hud.OptionButtons)
        {
            if (!gear.TryGetValue(button.Text, out var piece)) continue;
            button.Icon = GearIcons.For(piece.Item, better => { if (IsInstanceValid(button)) button.Icon = better; });
            button.AddThemeConstantOverride("icon_max_width", 32);
            if (piece.Worn || TouchMode) continue; // on a phone a tap tries it on (WearFromPack)
            button.MouseEntered += () => _hud.Gear.TryOn(piece.Item);
            button.FocusEntered += () => _hud.Gear.TryOn(piece.Item);
            button.MouseExited += _hud.Gear.TakeOff;
            button.FocusExited += _hud.Gear.TakeOff;
        }
    }

    /// <summary>Puts on gear from the pack. On a phone, with nothing to point with, the first tap tries it on in the preview and a second puts it on.</summary>
    void WearFromPack(Item item)
    {
        if (TouchMode && _hud.Gear.TryingOn != item.Id)
        {
            _hud.Gear.TryOn(item);
            _hud.Toast($"Tap it again to put on the {item.Name}.", 2);
            return;
        }
        _player.Pack.Equip(item.Id);
        Sound.Ui("equip");
        Redress();
        ShowPack();
    }

    /// <summary>A second weapon into the off hand, out of the pack (two swords; a sword and an axe).</summary>
    void HoldInOffhand(Item item)
    {
        if (!_player.Pack.EquipOffhand(item.Id)) { Sound.Ui("error"); return; }
        Sound.Ui("equip");
        _hud.Toast($"{item.Name} in your off hand, beside the {_player.Pack.WornIn(Slot.Weapon)?.Name}. It gives half of what it would in your main hand.", 5);
        Redress();
        ShowPack();
    }

    void Redress()
    {
        _player.Dress();
        Save();
    }

    public bool HoldInOffhandForTest(string id) { var ok = _player.Pack.CanPair(id); if (ok && Items.Get(id) is { } item) HoldInOffhand(item); return ok; }

    void Consume(Item item)
    {
        if (item.Use is null || !_player.Pack.Take(item.Id)) return;
        _player.Consume(item.Use);
        _roamers.Drank();
        Sound.Ui(item.Kind == ItemKind.Food ? "pickup" : "potion");
        _hud.Toast($"You {(item.Kind == ItemKind.Food ? "eat" : "drink")} the {item.Name.ToLowerInvariant()}.", 3);
    }

    /// <summary>H: the best healing potion in the pack, quickly.</summary>
    void QuickDrink()
    {
        var pack = _player.Pack;
        var best = new[] { "greater_healing", "healing_draught", "travel_rations", "bread" }.FirstOrDefault(id => pack.Count(id) > 0);
        if (best is null) { _hud.Toast("Nothing to heal you in your pack. Buy healing draughts from Hollis or Old Saffron, or brew them.", 4); return; }
        Consume(Items.Get(best)!);
    }

    // ---- making things --------------------------------------------------------------------------

    /// <summary>The recipes of a trade, those you can make now first.</summary>
    void ShowCraft(Job job, Action back)
    {
        var pack = _player.Pack;
        var level = pack.Level(job);
        var known = Recipes.For(job).Where(r => r.Level <= level + 1)
            // Any fish will grill: show one way to grill, with the cheapest fish you have.
            .GroupBy(r => r.Makes).SelectMany(g => g.Count() > 1 && g.All(r => r.Needs.Length == 1)
                ? [g.OrderBy(r => !pack.Has(r.Needs)).ThenBy(r => Items.Get(r.Needs[0].Id)!.Value).First()] : g.AsEnumerable())
            .OrderBy(r => !pack.Has(r.Needs) || r.Level > level).ThenBy(r => r.Level).ToList();
        var text = $"{TradeName(job)} {level} ({pack.JobXp.GetValueOrDefault(job)}/{(level < Pack.MaxJobLevel ? Pack.XpFor(level + 1) : pack.JobXp.GetValueOrDefault(job))} xp). " +
                   job switch
                   {
                       Job.Smithing => $"Smelt ore or scrap into iron, silver and gold, iron and coal into steel; tan hides into leather; forge weapons and armour. Each piece burns a log ({Recipes.Fuels.Sum(pack.Count)} in your pack).",
                       Job.Cooking => "Cook what you catch, hunt, snare and grow: any fish grills; venison roasts; stews, pies and a seafood platter fit for the Crown, as you get better. Meals heal, and some make you harder to hurt or harder-hitting for a while.",
                       Job.Crafting => "Cut gems, and make rings and amulets from silver and gold (worn on a finger and at the throat), and clothes on the loom.",
                       Job.Building => "Saw logs into planks for your house, and carve a charm to come home by.",
                       _ => "Brew potions from the herbs you pick in the wild.",
                   };
        var options = known.Select(r =>
        {
            var needs = string.Join(", ", r.Needs.Select(n => $"{Items.Count(n.Id, n.N)} ({pack.Count(n.Id)})"));
            var label = r.Level > level ? $"[{job} {r.Level}] {Items.Count(r.Makes, r.Count)}: {needs}"
                : pack.Has(r.Needs) ? $"Make {Items.Count(r.Makes, r.Count)} from {needs}" : $"({Items.Count(r.Makes, r.Count)}: needs {needs})";
            return (label, (Action)(() =>
            {
                var before = pack.Level(job);
                var fuel = job == Job.Smithing ? Recipes.Fuels.FirstOrDefault(f => pack.Count(f) > 0) : null;
                if (job == Job.Smithing && fuel is null) { Sound.Ui("error"); _hud.Toast("A forge won't get hot on nothing: you need a log to burn. Hulda sells pine, or fell your own.", 5); return; }
                if (!pack.Make(r)) { Sound.Ui("error"); _hud.Toast(r.Level > level ? $"You need {job.ToString().ToLowerInvariant()} {r.Level} for that." : "You don't have everything for that.", 3); return; }
                if (fuel is not null) pack.Take(fuel);
                if (fuel == "rotwood")
                {
                    _player.Stats.Lose(_player.Stats.MaxHealth * 0.2);
                    Hands()?.Hurt();
                    Effects.Smoke(this, _player.GlobalPosition + Vector3.Up, 2);
                    _hud.Toast("The rotwood catches with a green flame and a choking stink. You stagger back, coughing.", 5);
                }
                Sound.Ui(job == Job.Smithing ? "anvil" : job == Job.Cooking ? "herb" : "potion");
                Made(r);
                if (job == Job.Smithing && TownHere(_player.GlobalPosition) is { } forgedIn) DoCity(CityAction.Worked(forgedIn, HandiKind.Smithing));
                var unique = Forging.Unique(r) ? ForgeUnique(r, job) : null;
                _hud.Toast(unique is not null ? $"You make {unique.Name}. {unique.Text}" : $"You make {Items.Count(r.Makes, r.Count).ToLowerInvariant()}.{(pack.Level(job) > before ? $" {job} rises to {pack.Level(job)}!" : "")}", unique is not null ? 9 : 4);
                if (unique is not null) _hud.Log($"{unique.Name}: {unique.Text}");
                Save();
                ShowCraft(job, back);
            }));
        }).ToList();
        if (job == Job.Smithing && _player.Class.Id == "Saboteur")
        {
            var makings = string.Join(", ", PartyRules.MiteNeeds.Select(n => $"{Items.Count(n.Id, n.N)} ({pack.Count(n.Id)})"));
            options.Insert(0, (pack.Has(PartyRules.MiteNeeds) ? $"Forge a clockwork mite from {makings}" : $"(A clockwork mite: needs {makings})", () => ForgeMite(() => ShowCraft(job, back))));
        }
        options.Add(("Back", back));
        _hud.Talk(job switch { Job.Smithing => "The forge", Job.Cooking => "Cooking", Job.Crafting => "The bench and loom", Job.Building => "The sawhorse", _ => "Brewing" }, text, [.. options]);
    }

    // ---- shops ----------------------------------------------------------------------------------

    /// <summary>What a shopkeeper offers besides talk: buying, selling, and their forge or bench.</summary>
    IEnumerable<(string, Action)> ShopTalk(Person person)
    {
        if (Shops.Of(person.Npc.Id) is not { } shop) yield break;
        if (_city.TradeShut(person.Npc.HomeId))
        {
            yield return ("Are you open?", () => Say(person, ShutLine));
            yield break;
        }
        if (shop.Beasts)
        {
            yield return ("Show me your animals.", () => ShowMenagerie(person));
            if (shop != Shops.Menagerie) goto wares; // a ranger's shack keeps a few, and sells everything else too
            yield return ("I need meat for my beasts.", () => Buy(person, shop));
            yield return ("How do I tame one in the wild?", () => Say(person,
                "Find a young one with none of its grown kin close by: they won't let you near it, and they'll come for you. " +
                "Go up to it and press E (Use on a phone), with a bit of meat in your pack if you can. Rangers never fail; " +
                "the rest of us get better at it. Every beast you tame, feed and raise teaches you beast taming: the better " +
                "you are, the more often they take to you, the faster they learn, and the less I charge you. " +
                "The only thing you can't tame is a grown beast. Or a dragon, unless you find the egg yourself."));
            yield break;
        }
    wares:
        yield return ("Let me see what you have.", () => Buy(person, shop));
        yield return ("I've things to sell.", () => Sell(person, shop));
        if (shop.Forge) yield return ("Can I use your forge?", () => OfferForge(person, "Mind the anvil."));
        if (shop.Bench) yield return ("Can I use your bench?", () => ShowCraft(Job.Herbalism, () => Say(person, "Wash the mortar after.")));
        if (shop.Kitchen) yield return ("Can I use your kitchen?", () => ShowCraft(Job.Cooking, () => Say(person, "Leave the pans how you found them.")));
        if (shop.Workshop) yield return ("Can I use your bench and loom?", () => ShowCraft(Job.Crafting, () => Say(person, "Sweep up the filings.")));
    }

    /// <summary>How a price compares with usual, for the shop's list.</summary>
    string Dearness(string id) => CityEconomy.GoodOf(id) is { } g ? _city.Factor(g) switch
    {
        >= 1.6 => " (very dear today)", >= 1.2 => " (dear today)", <= 0.65 => " (very cheap today)", <= 0.85 => " (cheap today)", _ => "",
    } : "";

    /// <summary>
    /// A shop's wares at today's prices (the goods the city trades in cost what the market says, less the city's regard
    /// for this hero, plus their people's markup). What runs short can run out.
    /// </summary>
    void Buy(Person person, Shop shop)
    {
        if (!Serves(person)) return;
        var options = shop.Sells.Select(id =>
        {
            var item = Items.Get(id);
            var (name, price, text) = id == "meat" ? ("Meat", Shops.MeatPrice, "for your beasts") : (item!.Name, _city.Price(item), item.Text);
            price = Shops.Charge(price, ShopMarkup * RepBuy(person));
            var sold = item is not null && !_city.InStock(item);
            return (sold ? $"{name}: sold out" : $"{name}, {price} crowns{Dearness(id)}: {text}", (Action)(() =>
            {
                if (sold) { Sound.Ui("error"); Say(person, $"None left. {CityEconomy.Info(CityEconomy.GoodOf(id)!.Value).Makers} haven't brought any in."); return; }
                if (_player.Crowns < price) { Sound.Ui("error"); _hud.Toast("You can't afford that.", 3); return; }
                _player.Crowns -= price;
                if (id == "meat") _player.Meat++;
                else _player.Pack.Add(id);
                _city.Bought(id, price);
                Share(CityAction.Bought(id, price));
                Repute.TradedWith(person.Npc.Id, person.Npc.Name);
                Sound.Ui("coin");
                _hud.Toast($"Bought {name.ToLowerInvariant()}. ({_player.Crowns} crowns left)", 3);
                Save();
                Buy(person, shop);
            }));
        }).ToList();
        options.Add(("That's all.", () => Say(person, "Come back when your purse is heavier.")));
        _hud.Talk($"{shop.Name} ({_player.Crowns} crowns)", shop.Greeting, [.. options]);
    }

    /// <summary>Wren's young beasts: what each will grow into, how hard it is to raise, and the price.</summary>
    void ShowMenagerie(Person person)
    {
        var level = _player.Pack.Level(Job.Taming);
        var options = Menagerie.Stock.Select(o => ($"{o.Name}, {Menagerie.Price(o, level, _player.Markup)} crowns. Danger {Menagerie.Stars(o.Danger)}, training {Menagerie.Stars(o.Training)}. {o.Text}",
            (Action)(() => { if (BuyPet(o) is not null) Say(person, "Feed it, and don't let it chew the rope."); }))).ToList();
        options.Add(("Not today.", () => Say(person, "They'll be here. Most of them.")));
        _hud.Talk($"{Shops.Of(person.Npc.Id)?.Name ?? "The menagerie"} ({_player.Crowns} crowns)",
            $"Danger is what it grows into; training is how much patience it takes. Your beast taming: {level}" +
            $"{(level > 1 ? $", so {3 * (level - 1)}% off" : "")}. They follow you ({(FreePets ? "as many as you like, for one of your calling" : $"up to {PartyRules.MaxPets} at a time")}; the rest wait at the Gallows Perch) " +
            "and grow up at your side. Dragons aren't for sale: no one sells a dragon.", [.. options]);
    }

    Person? _sellingTo;

    /// <summary>Sells one of something at today's offer: the city's stock grows, and the price for the next one falls.</summary>
    int SellOne(string id)
    {
        if (Items.Get(id) is not { } item || !_player.Pack.Take(id)) return 0;
        var offer = (int)Math.Round(_city.Offer(item) * PerkSell * (_sellingTo is { } shop ? RepSell(shop) : 1));
        _player.Crowns += offer;
        _city.Sold(id, offer);
        Share(CityAction.Sold(id, offer));
        if (_sellingTo is { } buyer) Repute.TradedWith(buyer.Npc.Id, buyer.Npc.Name);
        return offer;
    }

    void Sell(Person person, Shop shop)
    {
        if (!Serves(person)) return;
        _sellingTo = person;
        var options = _player.Pack.Contents.Where(c => !c.Item.Bound && (c.Item.Id != "alchemist_kit" || c.N > 1)).Select(c => ($"{c.Item.Name} ({c.N}): {(int)Math.Round(_city.Offer(c.Item) * PerkSell * RepSell(person))} crowns each{Dearness(c.Item.Id)}",
            (Action)(() =>
            {
                SellOne(c.Item.Id);
                Sound.Ui("coin", -6);
                Save();
                Sell(person, shop);
            }))).ToList();
        if (_player.Pack.Contents.Any(c => c.Item.Kind is ItemKind.Material or ItemKind.Trophy))
            options.Insert(0, ("Sell every trophy and all the pelts, hides, ore, logs, fish and bits (keep herbs, potions, food and gear)", () =>
            {
                var got = 0;
                foreach (var (item, n) in _player.Pack.Contents.Where(c => c.Item.Kind is ItemKind.Material or ItemKind.Trophy).ToList())
                    for (var i = 0; i < n; i++) got += SellOne(item.Id);
                _hud.Toast($"Sold for {got} crowns. (Selling a lot at once brings the price down: the market's only so hungry.)", 5);
                Sound.Ui("coin");
                Save();
                Sell(person, shop);
            }));
        options.Add(("That's all.", () => Say(person, "Pleasure.")));
        _hud.Talk($"{shop.Name}: selling ({_player.Crowns} crowns)",
            $"{shop.Keeper} pays half today's price{(_city.Discount > 0 ? ", and a little more to someone the Exchange speaks well of" : "")}. Worn gear isn't for sale; take it off first.", [.. options]);
    }

    /// <summary>The market on the road in from the east gate, right by the Gallows Perch: two stalls and their keepers; and the shops in houses of their own about the city.</summary>
    void AddMarket()
    {
        var stalls = new (Shop Shop, Vector3 At, string Look, Sex Sex, int Age, string Who, string Story, string Temper)[]
        {
            (Shops.Provisions, new(68, 0, 13), "worker", Sex.Male, 52, "provisioner", "Hollis Brandt has sold bread and rope on the Gallows road for thirty years. He knows every company that's walked out the east gate, and which ones came back.", "warm"),
            (Shops.Smithy, new(78.75f, 0, 13), "warmaster", Sex.Female, 44, "smith of the Anvil Gate", "Hulda Ironhand learned her trade in the Sunken Forge's shadow, from a dwarf who never said where he came from. Her forge is open to anyone who'll pay for the coal.", "blunt"),
        };
        foreach (var (shop, at, look, sex, age, who, story, temper) in stalls)
        {
            Townsfolk(new Npc(shop.Id, shop.Keeper, sex, age, who, "city:tristinwold", "Tristinwold", story, ["trade", "the road"], temper, shop.Greeting, at.X, at.Z), look);
            ShopDoors[Math.Abs(shop.Id.GetHashCode())] = (_townsfolk[^1].Npc, look);
            Market.Stall(this, at, shop);
        }
        var fronts = new (Shop Shop, Vector3 At, string Look, Sex Sex, int Age, string Who, string Story, string Temper)[]
        {
            (Shops.WestForge, City.WestForge, "warmaster", Sex.Male, 49, "smith of the West Gate", "Brannoc Vale came to the city to shoe the Watch's horses and stayed for the arguments with Hulda Ironhand over whose steel is better.", "dry"),
            (Shops.Sundries, City.Sundries, "worker", Sex.Female, 58, "shopkeeper", "Odette Pell keeps the south wall's corner shop, and with it a fair record of who owes what to whom.", "warm"),
            (Shops.GiltAnvil, City.GiltAnvil, "warmaster", Sex.Female, 41, "smith of the inner ring", "Sera Quillon makes blades for people who'd rather be seen with one than use it, and is too proud to make them badly.", "blunt"),
            (Shops.HarrowGoods, City.HarrowGoods, "worker", Sex.Female, 63, "shopkeeper", "Tamsin Harrow and her daughters supply half the inner ring's households, and know what the other half are eating.", "kindly"),
            // Moved off the market road into houses of their own, east of it, where the Watch keeps the peace.
            (Shops.Apothecary, City.Apothecary, "priest", Sex.Female, 71, "apothecary", "Old Saffron has gathered herbs in the wilds since before the war. She pays fair for what you pick, and teaches anyone patient enough to grind it.", "kindly"),
            (Shops.Menagerie, City.Menagerie, "hunter", Sex.Female, 38, "beastkeeper", "Wren Halloway was raised by a ranger who brought home every orphaned thing he found. She still does. She'll sell you anything she's raised, except the ones that won't leave her.", "dry"),
        };
        foreach (var (shop, at, look, sex, age, who, story, temper) in fronts)
        {
            var by = City.Frontage(at);
            Townsfolk(new Npc(shop.Id, shop.Keeper, sex, age, who, "city:tristinwold", "Tristinwold", story, ["trade", "the road"], temper, shop.Greeting, by.X, by.Z), look);
            ShopDoors[(int)(at.X * 13 + at.Z)] = (_townsfolk[^1].Npc, look); // the seed its landmark was built with
        }
    }
}
