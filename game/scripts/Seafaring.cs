using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Life at sea and in the shipyard (see <see cref="SeaBook"/>). The harbour master at the root of the north pier signs
/// on anyone for the Brine Company's ships: a voyage is sailed aboard, over the real sea, with deck work on every leg, a
/// call at the port, and pirates out of the Teeth who come alongside and board. Voyages home and boardings beaten off bring
/// promotion, bosun, first mate, and at last captain, with a private venture in the company's hold or a whole ship of
/// your own. The shipyard on the shore south of the piers takes on anyone to fit planks to holed hulls; a master
/// shipwright can build their own ship. And a hero whose ship the pirates take may be offered a place among them.
/// </summary>
public partial class Main
{
    SeaBook _sea = new();
    AtSea? _atSea;
    (int Left, bool Holding, bool Building)? _planking;
    Node3D? _plank;
    double _seaTick, _crewTick = 20;

    public SeaBook Sea => _sea;
    public AtSea? AtSeaNode => _atSea;

    /// <summary>The shipyard, on the shore south of the piers: the slipway, its hull, the timber, and the master.</summary>
    public static readonly Vector3 ShipyardAt = new(84, 0, 84);
    /// <summary>Where Osric stands to be found: where the boardwalk meets the east gate's pier, first thing anyone comes to on the docks.</summary>
    public static readonly Vector3 ShipwrightPost = new(City.BoardwalkX - 1, 0, 4);
    static readonly Vector3 SlipHull = new(100, 0, 84), TimberStack = new(80, 0, 78);
    static readonly Vector3[] PlankSpots = [new(92, 0, 80.6f), new(96, 0, 80.6f), new(100, 0, 80.6f), new(104, 0, 80.6f)];
    /// <summary>The harbour master's post at the root of the north pier, and the smugglers' corner by the south pier.</summary>
    public static readonly Vector3 HarbourPost = new(97, 0, -36), Smugglers = new(97, 0, 38);
    const string HarbourMaster = "tristinwold/harbourmaster", Shipwright = "tristinwold/shipwright", Smuggler = "tristinwold/smuggler";

    void AddShipyard()
    {
        Townsfolk(new Npc(HarbourMaster, "Captain Marit Hale", Sex.Female, 57, "harbour master of the Brine Company", "city:tristinwold", "Tristinwold",
            "Marit commanded the company's ships for twenty years and lost one to the Teeth. Now she signs on the crews, sends them out, and promotes the ones who come home.",
            ["the sea", "money"], "brisk", "Signing on, or shipping out?", HarbourPost.X, HarbourPost.Z), "guard");
        Townsfolk(new Npc(Shipwright, "Osric Tarr", Sex.Male, 63, "master shipwright of the Tristinwold yard", "city:tristinwold", "Tristinwold",
            "Osric has built ships on this slipway since he could lift an adze. Everything the pirates hole, he mends; everything the company sails, he built or rebuilt.",
            ["the sea", "craft"], "gruff", "Mind the adze. What do you want?", ShipwrightPost.X, ShipwrightPost.Z), "worker");
        Townsfolk(new Npc(Smuggler, "Nell Corran", Sex.Female, 34, "boatwoman of the Drowned Hand", "city:tristinwold", "Tristinwold",
            "Nell rows things out to ships at night and rows other things back. Everyone on the docks knows what she does; nobody says it to the Watch.",
            ["money", "the sea"], "sly", "Nice night for a row. Or isn't it.", Smugglers.X, Smugglers.Z), "traveller");

        // The hull on the slipway, half down the shore into the water, and the yard about it.
        if (Models.Scene("ph:ship.glb")?.Instantiate() is Node3D hull)
        {
            var slip = new Node3D { Position = SlipHull with { Y = -0.4f }, Rotation = new Vector3(0, 0, -0.05f) };
            Buildings.Structure(slip, "the hull on the slipway");
            AddChild(slip);
            slip.AddChild(hull);
        }
        var timber = new StandardMaterial3D { AlbedoColor = new Color("#8a6440"), Roughness = 0.85f };
        for (var i = 0; i < 9; i++)
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(4.2f, 0.18f, 0.32f) }, MaterialOverride = timber,
                Position = TimberStack + new Vector3(0, 0.1f + i / 3 * 0.18f, i % 3 * 0.36f - 0.36f),
            });
        foreach (var spot in PlankSpots) // where the planks go: marked in chalk on the hull
            AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.06f, 0.06f) }, Position = spot + new Vector3(0, 1.6f, 0.4f),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#f0ead0"), EmissionEnabled = true, Emission = new Color("#f0ead0"), EmissionEnergyMultiplier = 0.4f },
            });
        Models.Place(this, Cargo + "barrel_apples.glb", ShipyardAt + new Vector3(-3, 0, 3), 1.1f, 0.3f, solid: false);
        Sign(ShipyardAt + new Vector3(0, 3.4f, -6), "The Shipyard");
        Sign(HarbourPost + new Vector3(0, 3.2f, -1), "Harbour Master");
        Sign(ShipwrightPost + new Vector3(0, 3.2f, 0), "Osric Tarr, Shipwright");
        City.Zones.Add(new Zone("The Shipyard", ShipyardAt + new Vector3(6, 0, 0), 18, 9));
    }

    IEnumerable<(string, Action)> SeaTalk(Person person)
    {
        var id = person.Npc.Id;
        if (id is HarbourMaster or Smuggler) yield return ("Who's the worst on the water?", () => Say(person,
            "Black Ysolde's the one you'll meet. The Teeth are hers, and she's bad enough. But she answers to the Dread Pirate Soren of the Red Reckoning, and he's the worst name there is: a sword like a broken gate, and a fist of iron. There's small fry too, crews of a dozen in a leaky hull, on one run this week and another the next. And there's Lu Wukong of the Drunken Monkey, the Apekin king's own brother. He's never touched a company ship. He robs pirates, singing, and when Soren lands he comes and stands in the road. The company says a pirate's a pirate. I've stopped arguing with people who've seen him do it."));
        if (id is HarbourMaster or Smuggler) yield return ("Who's working the water just now?", () => Say(person, WaterNews()));
        if (id == HarbourMaster) foreach (var o in HarbourTalk(person)) yield return o;
        else if (id == Shipwright) foreach (var o in YardWork(person)) yield return o;
        else if (id.StartsWith(WrightId, StringComparison.Ordinal)) foreach (var o in DockYardWork(person)) yield return o; // every other dock's own shipwright (see DockWrights)
        else if (id == Smuggler) foreach (var o in SmugglerTalk(person)) yield return o;
        else if (_atSea?.Agent == person && _sea.Voyage is { InPort: true } v && Seas.Get(v.Port) is { } port)
        {
            if (_sea.Capacity > 0) yield return ("Trade from the hold.", () => TradeAtPort(person, _sea.Market(port, _city.Day)));
            if (v.Explore) yield return ("What is this place?", () => Say(person, $"Stranger, you're the first ship from your side of the water to find {port.Name}. Tell them we'll trade."));
            yield return ($"What news in {port.Name}?", () => Say(person, $"{char.ToUpper(port.About[0])}{port.About[1..]}. That's {port.Name} for you."));
            yield return ("Cast off for home.", () =>
            {
                _sea.CastOff();
                _atSea?.LeavePort();
                _hud.EndTalk();
                _hud.Toast($"Lines in, sails out: {_sea.Ship} stands out of {port.Name} for Tristinwold.", 6);
                Save();
            });
        }
    }

    /// <summary>The small crews on the runs the hero knows, as the quays have it.</summary>
    string WaterNews()
    {
        var t = _guilds.PlaySeconds;
        var out_ = _sea.Ports.Select(p => (Port: p, Crew: _sea.Hunters(p, t))).Where(x => x.Crew is not null).Select(x => $"{x.Crew!.Name} on the {x.Port.Name} run, in {x.Crew.Ship} under {x.Crew.Captain}").ToList();
        return out_.Count == 0 ? "Nothing small about, that I've heard. That just leaves the Teeth." : $"This week it's {string.Join("; ", out_)}. They'll be somewhere else by the next tide.";
    }

    IEnumerable<(string, Action)> HarbourTalk(Person person)
    {
        var s = _sea;
        if (s.Outlaw)
        {
            yield return ($"I want the company's pardon. ({SeaBook.PardonPrice} crowns)", () => BuyPardon(person));
            yield break;
        }
        if (s.Rank == SeaRank.Landsman && !s.OwnShip)
        {
            yield return ("Sign me on.", () =>
            {
                s.SignOn();
                Say(person, $"Deckhand, then. You haul what the bosun says, you sleep where he says, and you're paid when we're home: {s.PayFor(Seas.Ports[0])} crowns for the Druitt run, more for the long ones. Come and see me when you want a ship.");
                Save();
            });
            yield break;
        }
        if (s.Voyage is null)
        {
            yield return ("Where are the ships bound?", () => OfferVoyages(person));
            if (s.NextChart is { } edge)
                yield return ($"I want to chart new waters. ({edge.Leagues} days out, past the charts)", () => OfferChart(person, edge));
            else if (s.Rank >= SeaRank.Bosun && s.Charted.Count > 0)
                yield return ("Is there anything left to chart?", () => Say(person, "You've filled every map I own. The company's never had a better chart-maker."));
            if (s.Capacity > 0)
            {
                yield return ($"Load the hold from the Exchange. ({s.Loaded}/{s.Capacity} aboard)", () => LoadHold(person));
                if (s.Loaded > 0) yield return ("Sell the hold to the Exchange.", () => SellHold(person));
            }
            if (s.MayBuy) yield return ($"Sell me a ship of my own. ({SeaBook.ShipPrice} crowns)", () => BuyShip(person));
        }
        if (s.NextStep(_player.Hero.Level) is { } next)
            yield return ("How do I get on?", () => Say(person, $"You're {Article(SeaBook.Title(s.Rank))}, with {s.Voyages} voyage{(s.Voyages == 1 ? "" : "s")} home and {s.Repelled} boarding{(s.Repelled == 1 ? "" : "s")} beaten off. {next}"));
    }

    static string Article(string word) => ("aeiou".Contains(word[0]) ? "an " : "a ") + word;

    void OfferVoyages(Person person)
    {
        var s = _sea;
        if (s.OwnShip && s.Hull < SeaBook.Seaworthy) { Say(person, $"{s.ShipName} won't swim with her hull like that. Get her to Osric's yard."); return; }
        var options = s.Ports.Select(p => ($"{p.Name}: {p.Leagues} day{(p.Leagues == 1 ? "" : "s")} out, {(p.Pirates < 0.3 ? "quiet water" : p.Pirates < 0.6 ? "pirates about" : "the pirates' own water")}{(s.Hunters(p, _guilds.PlaySeconds) is { } crew ? $", {crew.Name} on that run" : "")}{(s.PayFor(p) > 0 ? $", {s.PayFor(p)} crowns" : "")}",
            (Action)(() => Embark(person, p)))).ToList();
        options.Add(("Not today.", () => Say(person, "The sea'll wait. It always does.")));
        _hud.Talk(Who(person.Npc), s.Rank == SeaRank.Captain
            ? $"Where will you take {s.Ship}, Captain?"
            : $"There's a berth for {Article(SeaBook.Title(s.Rank))} on {SeaBook.CompanyShip} to any of these.", [.. options]);
    }

    /// <summary>Marit's offer of a voyage past the charts: a better wage, worse water, and a new port for the company if you find it.</summary>
    void OfferChart(Person person, SeaPort port)
    {
        if (_sea.OwnShip && _sea.Hull < SeaBook.Seaworthy) { Say(person, $"{_sea.ShipName} won't swim with her hull like that. Get her to Osric's yard."); return; }
        var pay = (int)Math.Round(_sea.PayFor(port) * SeaBook.ExplorePay);
        _hud.Talk(Who(person.Npc), $"A fisherman swears there's land {port.Leagues} days past the last chart I've got. Find it, and it's a port for the company from then on. {(pay > 0 ? $"{pay} crowns, and I won't pretend the water's safe." : "It's your own ship, so it's your own risk.")}",
            ("Cast off for the edge of the chart.", () => Embark(person, port, explore: true)), ("Not today.", () => Say(person, "The edge of the map'll keep.")));
    }

    void Embark(Person? person, SeaPort port, bool explore = false)
    {
        if (_sea.Sail(port, _lootRng, explore, _sea.Hunters(port, _guilds.PlaySeconds)) is not { } v) { if (person is not null) Say(person, "Not with that ship, you're not."); return; }
        _hud.EndTalk();
        _hud.Toast(explore ? $"Aboard {_sea.Ship}, past the last line on the chart: {v.Leagues} days of open water." : $"Aboard {_sea.Ship}, bound for {port.Name}: {v.Leagues} day{(v.Leagues == 1 ? "" : "s")} out, {v.Danger}.", 7);
        GoToSea(v);
        Save();
    }

    void GoToSea(Voyage v)
    {
        _atSea?.QueueFree();
        _atSea = new AtSea(this, v);
        AddChild(_atSea); // she's put where the voyage has her: at her berth, or wherever a saved game had got to
        _terrain.EnsureAround(_atSea.GlobalPosition, 1);
        _atSea.ComeAboard();
    }

    /// <summary>Off the ship and back on the shore (at the harbour master's, or wherever the story puts the hero).</summary>
    void Ashore(Vector3 at)
    {
        _atSea?.QueueFree();
        _atSea = null;
        _terrain.EnsureAround(at, 1);
        _player.GlobalPosition = at with { Y = City.FloorAt(at) + 0.5f };
        _player.Velocity = Vector3.Zero;
        _player.ResetPhysicsInterpolation();
    }

    /// <summary>The voyage: deck work, pirates, the port, and home; a voyage from a loaded game puts to sea again.</summary>
    void TendSea(double delta)
    {
        if ((_seaTick -= delta) > 0) return;
        _seaTick = 0.25;
        if (_sea.Voyage is { } v && _atSea is null && !_player.Downed) GoToSea(v);
        if (_sea.Voyage is null && _atSea is not null) Ashore(HarbourPost + new Vector3(2, 0, 2));
        _atSea?.Tend(0.25);
        TendCrews(0.25);
    }

    /// <summary>A small crew on a run the hero trades: word comes to the quay, and that port's market pays for it.</summary>
    void TendCrews(double delta)
    {
        if ((_crewTick -= delta) > 0) return;
        _crewTick = 20;
        var t = _guilds.PlaySeconds;
        foreach (var m in _sea.Markets.Values)
        {
            if (Seas.Get(m.Id) is not { } port || _sea.Voyage?.Port == m.Id || _sea.Hunters(port, t) is not { } crew || !_sea.Hear(crew, crew.Where(t).Round) || !_lootRng.Chance(0.3)) continue;
            var loads = m.Plundered(_city.Day);
            _hud.Log($"Word on the quay: {crew.Name} took {crew.Ship} into {port.Name} and carried off {loads} loads.");
        }
    }

    /// <summary>The ring brought the hero back to the Gallows Perch: whatever was happening at sea went on without them.</summary>
    void SeaWoke()
    {
        if (_sea.Voyage is null) return;
        _sea.Voyage = null;
        _atSea?.QueueFree();
        _atSea = null;
        _hud.Toast($"{(_sea.Outlaw ? _sea.Sworn.Ship : _sea.Ship)} comes in behind you and ties up at the quay at {WakeDock.Town}, none the worse. No wage for a voyage you didn't finish.", 8);
    }

    // ---- what happens at sea ------------------------------------------------------------------------------------

    /// <summary>Home: the wage and any promotion; or for a pirate, the Teeth, the plunder and the crew's say.</summary>
    public void HomePort()
    {
        if (_sea.Voyage is not { } v) return;
        if (v.Raid)
        {
            var crew = _sea.Sworn;
            var (share, made) = _sea.Plunder(_player.Hero.Level);
            _player.Crowns += share;
            Ashore(Smugglers + new Vector3(1, 0, -2));
            _hud.Toast(share > 0 ? $"Back at {crew.Haven} with the prize. Your share: {share} crowns. Nell rows you ashore before dawn." : $"Back at {crew.Haven} with nothing to show for it. Nell rows you ashore.", 8);
            if (made is { } p) _hud.Toast($"The crew vote you {SeaBook.Title(p)} of {crew.Ship}.", 8);
        }
        else
        {
            var (pay, made) = _sea.Home(_player.Hero.Level);
            _player.Crowns += pay;
            _city.Renown += 1;
            Ashore(HarbourPost + new Vector3(2, 0, 2));
            _hud.Toast($"Home: {_sea.Ship} ties up in Tristinwold. {(pay > 0 ? $"+{pay} crowns." : "")}", 7);
            if (made is { } r) _hud.Toast(r == SeaRank.Captain
                ? "Marit Hale gives you command: you're a captain of the Brine Company. Sail where you like, and trade on your own account."
                : $"Marit Hale makes you {SeaBook.Title(r)}.", 9);
        }
        Sound.Ui("coin", -2);
        Save();
    }

    /// <summary>The pirates have the ship. Their captain looks the hero over: join, or over the side.</summary>
    public void ShipTaken()
    {
        if (_sea.Voyage is not { } v) return;
        var ship = v.Raid ? _sea.Sworn.Ship : _sea.Ship;
        // Taken by one of the crews roaming the open sea, in their own ship: pirates make the offer pirates make; sea-bandits and
        // barbarians want the ship and her cargo, and nobody off her.
        var rover = _atSea?.Rover?.Rover;
        if (rover is not null && rover.Lawless && !rover.Sorens && rover.FlagId is null && PirateCrew.Get(rover.PirateCrewId) is null)
        {
            _sea.Taken();
            _atSea?.ClearDeck();
            Ashore(HarbourPost + new Vector3(2, 0, 6));
            _hud.Toast($"{rover.Captain} and {rover.Crew} have {ship}, and her cargo, and you go over the side. You swim. A fishing boat picks you up and brings you home.", 10);
            Save();
            return;
        }
        if (rover is null ? v.Marines : !rover.Lawless)
        {
            if (rover is not null && _standing.Bounty > 0)
            {
                _standing.Bounty = 0; // collected: the company has what it wanted
                SyncOutlaw();
            }
            _sea.Taken();
            _hud.Toast($"The company's marines take {ship}. They hang the crew at the Gallows Perch, you with them; and the ring brings you back.", 10);
            Ashore(City.PlayerStart);
            Save();
            return;
        }
        var flag = rover is not null ? Seas.Flag(rover.FlagId) : v.Raid && !v.Homeward ? null : Seas.Flag(v.Flag);
        var taker = flag is { HuntsPirates: true } ? PirateCrew.DrunkenMonkey : flag is null ? PirateCrew.Get(rover is not null ? rover.PirateCrewId : v.Crew) ?? PirateCrew.WidowsTooth : PirateCrew.WidowsTooth;
        var title = _sea.Outlaw ? SeaBook.Title(_sea.Pirate) : _sea.Rank == SeaRank.Landsman ? "landsman" : SeaBook.Title(_sea.Rank);
        _sea.Taken();
        _atSea?.ClearDeck();
        _hud.Talk(flag is { } f ? $"{char.ToUpperInvariant(f.Captain[0])}{f.Captain[1..]}, of {f.Ship}" : $"{taker.Captain}, captain of {taker.Ship}",
            flag?.Offer ?? $"\"You fought well for {Article(title)}, and you're still on your feet, which is more than most. {char.ToUpperInvariant(ship[0])}{ship[1..]}'s ours now, and her cargo. There's a place in {taker.Name} for someone who can fight. Or there's the sea.\"",
            ("Join the pirates.", () =>
            {
                _sea.JoinCrew(taker);
                if (taker.Good) _standing.Good(5, "signed aboard the Drunken Monkey");
                else _standing.Evil(5, $"turned pirate aboard {taker.Ship}");
                Ashore(Smugglers + new Vector3(1, 0, -2));
                _hud.Toast($"You're a swab of {taker.Ship} now. When you want to go out on the account, find Nell Corran by the south pier.", 10);
                Save();
            }),
            ("Over the side, then.", () =>
            {
                Ashore(HarbourPost + new Vector3(2, 0, 6));
                _hud.Toast($"You swim. A fishing boat picks you up and brings you home. {ship} is lost.", 9);
                Save();
            }));
        Save();
    }

    public void Repelled()
    {
        var crew = PirateCrew.Get(_sea.Voyage?.Crew);
        var t = _guilds.PlaySeconds;
        if (_sea.Voyage is { Raid: true, Homeward: false } v)
        {
            var sworn = _sea.Sworn;
            _sea.TakePrize();
            if (sworn.Good)
            {
                if (crew is not null) _sea.Break(crew, t);
                _standing.Good(3, $"took {v.PortName} off the pirates");
                _hud.Toast($"She strikes her colours: {v.PortName} is a prize, and that's one less crew on the water. Hands to the plunder, then home to {sworn.Haven}.", 8);
            }
            else
            {
                _standing.Evil(4, $"took {v.PortName} as a prize for {sworn.Ship}");
                _hud.Toast($"She strikes her colours: {v.PortName.Replace("a ", "the ").Replace("an ", "the ")} is a prize. Hands to the plunder, then home to {sworn.Haven}.", 8);
            }
        }
        else
        {
            if (Seas.Flag(_sea.Voyage?.Flag) is { } f && _atSea?.ReachedFlag == true)
            {
                var first = !_sea.Humbled.Contains(f.Id);
                var price = _sea.Humble(f);
                _player.Crowns += price;
                if (first) Take([(f.Loot, 1)]);
                _hud.Toast($"{(_atSea.FlagSlain ? "" : f.Escape + " ")}{(first ? $"The price on {f.Captain}: {price} crowns, and {Items.Get(f.Loot)!.Name} left behind on your deck." : $"+{price} crowns.")}", 12);
            }
            _sea.Repel();
            var bounty = _sea.Rank >= SeaRank.FirstMate ? 15 + _sea.Voyage!.Leagues * 10 : 0;
            if (crew is not null)
            {
                _sea.Break(crew, t);
                bounty += crew.Bounty;
                _standing.Good(2, $"beat off {crew.Name}");
            }
            _player.Crowns += bounty;
            _hud.Toast($"{(crew is not null ? $"Beaten off! {char.ToUpperInvariant(crew.Name[0])}{crew.Name[1..]} cut their grapples and run, and they'll keep their heads down for a while." : "Beaten off! The pirates cut their grapples and run.")}{(bounty > 0 ? $" Their purses: +{bounty} crowns." : "")}", 7);
        }
        Save();
    }

    // ---- the hold -----------------------------------------------------------------------------------------------

    void LoadHold(Person master)
    {
        var options = Enum.GetValues<Good>().Where(g => _city.Stock.GetValueOrDefault(g) > 6)
            .Select(g => ($"{CityEconomy.Info(g).Name}: {ExchangeAsks(g)} a load ({_city.Stock[g]:0} in the stores)", (Action)(() =>
            {
                var n = Math.Min(Math.Min(5, _sea.Room), (int)_city.Stock[g] - 5);
                var cost = 0;
                for (var i = 0; i < n && _player.Crowns >= ExchangeAsks(g); i++)
                {
                    var price = ExchangeAsks(g);
                    _player.Crowns -= price;
                    cost += price;
                    _city.Stock[g] -= 1;
                    _sea.Hold[g] = _sea.Hold.GetValueOrDefault(g) + 1;
                    _sea.Profit -= price;
                }
                _hud.Toast(cost > 0 ? $"{cost} crowns for {CityEconomy.Info(g).Name} ({_sea.Loaded}/{_sea.Capacity} in the hold)." : _sea.Room == 0 ? "The hold's full." : "You can't afford it.", 4);
                Save();
                LoadHold(master);
            }))).Take(8).ToList();
        options.Add(("That's enough.", () => Say(master, "Fair winds.")));
        _hud.Talk(Who(master.Npc), $"What goes in the hold? {_sea.Room} loads of room, {_player.Crowns} crowns in your purse.", [.. options]);
    }

    void SellHold(Person master)
    {
        var crowns = 0;
        foreach (var (g, n) in _sea.Hold.ToList())
            for (var i = 0; i < n; i++)
            {
                crowns += (int)Math.Round(ExchangePays(g) * PerkTrade);
                _city.Stock[g] = _city.Stock.GetValueOrDefault(g) + 1;
            }
        _sea.Hold.Clear();
        _player.Crowns += crowns;
        _sea.Profit += crowns;
        Sound.Ui("coin", -2);
        Say(master, $"The Exchange takes the lot: {crowns} crowns. You're {(_sea.Profit >= 0 ? $"{_sea.Profit} up" : $"{-_sea.Profit} down")} on your trading, all told.");
        Save();
    }

    void TradeAtPort(Person person, TownMarket m)
    {
        var options = new List<(string, Action)>();
        foreach (var (g, n) in _sea.Hold.Where(c => c.Value > 0).ToList())
            options.Add(($"Sell {n} {CityEconomy.Info(g).Name} (they pay {m.Pays(g)} a load{(m.Wants.Contains(g) ? ", and they want it" : "")})", () =>
            {
                var crowns = (int)Math.Round(m.Sell(g, n) * PerkTrade * RepSellAt(m.Id));
                _sea.Hold.Remove(g);
                _player.Crowns += crowns;
                _sea.Profit += crowns;
                TradedAt(m.Id, m.Name);
                Sound.Ui("coin", -2);
                Save();
                TradeAtPort(person, m);
            }));
        foreach (var g in m.Makes.Where(g => m.ForSale(g) > 0 && _sea.Room > 0))
        {
            var n = Math.Min(Math.Min(_sea.Room, m.ForSale(g)), 8);
            options.Add(($"Buy {n} {CityEconomy.Info(g).Name} ({(int)Math.Round(m.Cost(g, n) * RepBuyAt(m.Id))} crowns; Tristinwold pays about {ExchangePays(g)} a load)", () =>
            {
                var cost = (int)Math.Round(m.Cost(g, n) * RepBuyAt(m.Id));
                if (_player.Crowns < cost) { _hud.Toast("You can't afford it.", 3); return; }
                m.Buy(g, n);
                _player.Crowns -= cost;
                _sea.Profit -= cost;
                _sea.Hold[g] = _sea.Hold.GetValueOrDefault(g) + n;
                Save();
                TradeAtPort(person, m);
            }));
        }
        options.Add(("Done.", () => Say(person, "Fair winds home.")));
        m.Visits++;
        _hud.Talk(Who(person.Npc), $"{m.Name} sells {m.MakesText} cheap and pays well for {m.WantsText}. You've {_sea.Loaded}/{_sea.Capacity} in the hold and {_player.Crowns} crowns.", [.. options]);
    }

    void BuyShip(Person master)
    {
        if (_player.Crowns < SeaBook.ShipPrice) { Say(master, $"{SeaBook.ShipPrice} crowns, Captain. Ships aren't cheap; Osric could build you one for less, if you'd the skill."); return; }
        _player.Crowns -= SeaBook.ShipPrice;
        var name = SeaBook.NameShip(_lootRng);
        _sea.Launch(name);
        Say(master, $"She's yours: {name}, a sound pinnace with a hold for fifty loads. No company wage on your own ship; every crown she makes is yours.");
        Save();
    }

    void BuyHull(Person master, ShipSize size, Vector3? berth = null)
    {
        var hull = SeaBook.Hulls[size];
        var (crowns, had) = (_player.Crowns, _sea.OwnShip);
        if (_sea.BuyHull(size, SeaBook.NameShip(_lootRng), ref crowns) is not { } paid) { Say(master, $"{_sea.HullCost(size)} crowns for a {hull.Name}. I don't build on credit."); return; }
        _player.Crowns = crowns;
        DeliverHull(berth);
        Sound.Ui("coin", -2);
        Say(master, (had ? $"Done. {_sea.ShipName} goes out as a {hull.Name} now, {paid} crowns on top of the old hull, with a hold for {_sea.Capacity} loads." : $"She's yours: {_sea.ShipName}, a {hull.Name} with a hold for {_sea.Capacity} loads. {paid} crowns, and every one of them worth it.")
            + (berth is null ? " She's tied up at the berth by the middle pier, and she's on your map." : " She's lying off the end of the pier here, and she's on your map."));
        Save();
    }

    /// <summary>The yard delivers a new hull to the berth by the middle pier (or a dock's own shipwright to the water off that dock), wherever the old one was left.</summary>
    void DeliverHull(Vector3? berth = null)
    {
        var to = berth ?? ShipBerth;
        (_sea.ShipX, _sea.ShipZ) = (to.X, to.Z);
        _vessel?.QueueFree();
        _vessel = null;
        TendVessel();
        ShipShopUnderWay(false);
    }

    public void BuyHullForTest(ShipSize size)
    {
        var crowns = _player.Crowns + 99999;
        if (_sea.BuyHull(size, "Test", ref crowns) is not null) DeliverHull();
    }

    void FitUpgrade(Person master, string id)
    {
        var kind = SeaBook.UpgradeKinds[id];
        var crowns = _player.Crowns;
        if (_sea.Upgrade(id, ref crowns) is null) { Say(master, $"{kind.Price} crowns for {kind.Name}. Come back when you have them."); return; }
        _player.Crowns = crowns;
        Sound.Ui("anvil");
        DoCity(CityAction.Worked(CityEconomy.Capital, HandiKind.Ships, 2));
        Say(master, $"{kind.Name} on {_sea.ShipName}: {kind.Text}.");
        Save();
    }

    void BuyPardon(Person master)
    {
        if (_player.Crowns < SeaBook.PardonPrice) { Say(master, $"I know what you are. The company's pardon is {SeaBook.PardonPrice} crowns, and not a copper less."); return; }
        _player.Crowns -= SeaBook.PardonPrice;
        _sea.Pardon();
        Say(master, "Your name's off the pirates' list and back on the company's books, at the bottom. Deckhand. Don't make me sorry.");
        Save();
    }

    // ---- the pirates' side --------------------------------------------------------------------------------------

    IEnumerable<(string, Action)> SmugglerTalk(Person person)
    {
        if (!_sea.Outlaw)
        {
            yield return ("Who are you rowing out to?", () => Say(person, "Nobody. Fish. Mind your own business, or the Teeth will mind it for you."));
            yield break;
        }
        var crew = _sea.Sworn;
        if (_sea.Voyage is null)
            yield return ($"Row me out to {crew.Ship}. ({SeaBook.Title(_sea.Pirate)})", () =>
            {
                if (_sea.Prowl(_lootRng, _guilds.PlaySeconds) is not { } v) return;
                _hud.EndTalk();
                _hud.Toast($"Out on the account aboard {crew.Ship}, hunting {v.PortName}.", 7);
                GoToSea(v);
                Save();
            });
        yield return ("How do I rise in the crew?", () => Say(person, _sea.Pirate switch
        {
            PirateRank.Swab => $"Take prizes. {SeaBook.ToCutthroat} and they'll call you cutthroat ({_sea.Prizes} so far).",
            PirateRank.Cutthroat => $"{SeaBook.ToQuartermaster} prizes and the crew trust you with the shares ({_sea.Prizes} so far).",
            PirateRank.Quartermaster => $"{SeaBook.ToPirateCaptain} prizes and the years for it (level {SeaBook.CaptainLevel}) and {crew.Captain} gives you a deck of your own to answer for ({_sea.Prizes} so far).",
            _ => "You're the captain. Rise any higher and you'll be a legend, or a corpse.",
        }));
    }

    // ---- the shipyard -------------------------------------------------------------------------------------------

    IEnumerable<(string, Action)> YardWork(Person master)
    {
        var s = _sea;
        if (_planking is null)
        {
            yield return ($"Any work in the yard? ({s.PlankPay} crowns a plank)", () => StartPlanking(master, building: false));
            if (s.KeelLaid) yield return ($"Work on my ship. ({s.Keel}/{SeaBook.KeelJobs} done)", () => StartPlanking(master, building: true));
        }
        foreach (var o in HullWork(master, null)) yield return o; // the yard's hulls, for anyone with the crowns, and what he'll fit to one
        foreach (var o in FleetYard(master)) yield return o;
        foreach (var o in SlipTalk(master)) yield return o;
        if (s.MayLayKeel) yield return ($"Lay down a keel for a ship of my own. ({SeaBook.KeelPrice} crowns of timber)", () => LayKeel(master));
        foreach (var o in MendWork(master)) yield return o;
        foreach (var o in SkyMends(master)) yield return o;
        foreach (var o in SkyFits(master)) yield return o;
        if (s.Wright != WrightRank.None)
            yield return ("How am I doing?", () => Say(master, s.Wright switch
            {
                WrightRank.Apprentice => $"You're an apprentice with {s.Repairs} hull{(s.Repairs == 1 ? "" : "s")} behind you. {SeaBook.JourneymanAt} and I'll call you journeyman.",
                WrightRank.Journeyman => $"Journeyman, {s.Repairs} hulls. {SeaBook.MasterAt} and you're a master, and can build your own.",
                _ => "You're a master shipwright. Build something that floats, and make me proud.",
            }));
    }

    /// <summary>A shipwright's hulls and fittings: a hull sold or traded in (delivered to the berth by the middle pier, or to this dock's own water), and what's fitted to one.</summary>
    IEnumerable<(string, Action)> HullWork(Person master, Vector3? berth)
    {
        var s = _sea;
        foreach (var size in Enum.GetValues<ShipSize>().Where(z => !s.OwnShip || z != s.Size))
        {
            var hull = SeaBook.Hulls[size];
            yield return ($"{(s.OwnShip ? "Trade her in for" : "Sell me")} a {hull.Name}. ({s.HullCost(size)} crowns; {hull.Hold} loads)", () => BuyHull(master, size, berth));
        }
        if (s.OwnShip)
            foreach (var (id, kind) in SeaBook.UpgradeKinds.Where(k => !s.HasUpgrade(k.Key)))
                yield return ($"Fit {kind.Name} to {s.ShipName}. ({kind.Price} crowns: {kind.Text})", () => FitUpgrade(master, id));
    }

    /// <summary>A shipwright mends the hero's own ship, for crowns.</summary>
    IEnumerable<(string, Action)> MendWork(Person master)
    {
        var s = _sea;
        if (s.OwnShip && s.Hull < 100)
        {
            var cost = (int)Math.Ceiling((100 - s.Hull) / SeaBook.PlankMends) * 12;
            yield return ($"Mend {s.ShipName}. ({cost} crowns; she's at {s.Hull:0}%)", () =>
            {
                if (_player.Crowns < cost) { Say(master, $"{cost} crowns, or mend her yourself."); return; }
                _player.Crowns -= cost;
                s.Hull = 100;
                Say(master, $"{s.ShipName}'s as sound as the day she was launched.");
                Save();
            });
        }
    }

    void StartPlanking(Person master, bool building)
    {
        var n = building ? 6 : SeaBook.PlanksPerJob;
        _planking = (n, false, building);
        Say(master, building
            ? $"Six strakes on your own hull today. Timber's on the stack."
            : $"{n} planks off the stack, onto the hull where they're marked in chalk. {_sea.PlankPay} crowns a plank. Pirates make work for honest folk.");
    }

    void LayKeel(Person master)
    {
        if (_player.Crowns < SeaBook.KeelPrice) { Say(master, $"{SeaBook.KeelPrice} crowns of oak and pine. Come back with them."); return; }
        _player.Crowns -= SeaBook.KeelPrice;
        _sea.LayKeel();
        Say(master, $"The keel's laid. {SeaBook.KeelJobs} days' planking and she'll swim. Ask me for work on your ship.");
        Save();
    }

    void TakePlank()
    {
        if (_planking is not { Holding: false } p) return;
        _planking = p with { Holding = true };
        _plank = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.3f, 0.12f, 2.4f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#8a6440") }, Position = new Vector3(0.4f, 1.3f, -0.3f) };
        _player.AddChild(_plank);
    }

    void FitPlank()
    {
        if (_planking is not { Holding: true } p) return;
        _plank?.QueueFree();
        _plank = null;
        _sea.FitPlank(ownShip: p.Building);
        DoCity(CityAction.Worked(CityEconomy.Capital, HandiKind.Ships)); // the yard kept busy: more ships ride in the bay
        if (!p.Building)
        {
            _player.Crowns += _sea.PlankPay;
            Sound.Ui("coin", -6);
        }
        _planking = p.Left > 1 ? (p.Left - 1, false, p.Building) : null;
        if (_planking is not null) return;
        if (p.Building)
        {
            if (_sea.Build(SeaBook.NameShip(_lootRng)))
                _hud.Toast($"She slides down the slipway and floats: {_sea.ShipName}, your own ship, built with your own hands. She's waiting at the harbour master's.", 10);
            else _hud.Toast($"A good day's planking on your ship ({_sea.Keel}/{SeaBook.KeelJobs}).", 6);
        }
        else
        {
            var made = _sea.JobDone();
            _player.Crowns += 5;
            _hud.Toast($"The hull's tight again (+5 crowns for the job).{(made is { } w ? $" Osric makes you {SeaBook.Title(w)}." : "")}", 7);
        }
        Save();
    }

    (string Verb, Action Act)? SeaAction(Vector3 pos)
    {
        if (_atSea?.Action(pos) is { } aboard) return aboard;
        if (_planking is { Holding: false } && pos.DistanceTo(TimberStack with { Y = pos.Y }) < 3.5f) return ("take a plank", TakePlank);
        if (_planking is { Holding: true } && PlankSpots.Any(s => pos.DistanceTo(s with { Y = pos.Y }) < 3.5f)) return ("fit the plank", FitPlank);
        return null;
    }

    IEnumerable<string> SeaLines(Vector3 pos)
    {
        if (_atSea?.Line() is { } at) yield return at;
        if (_planking is { } p)
            yield return p.Holding
                ? $"Shipyard: fit the plank to the hull ({Direction(pos, (PlankSpots[0].X, PlankSpots[0].Z))}). {p.Left} to go."
                : $"Shipyard: take a plank from the stack ({Direction(pos, (TimberStack.X, TimberStack.Z))}). {p.Left} to go.";
    }

    /// <summary>For the self-test: a voyage begun without the talking, and the yard's work without the walking.</summary>
    public void SailForTest(string port) => Embark(null, Seas.Get(port)!);
    /// <summary>For the self-test: the voyage under way counts as one of exploration.</summary>
    public void ExploreForTest() { if (_sea.Voyage is { } v) v.Explore = true; }
    public void ProwlForTest() { if (_sea.Prowl(_lootRng) is { } v) GoToSea(v); }
    public void PlankForTest(bool building = false)
    {
        _planking ??= (building ? 6 : SeaBook.PlanksPerJob, false, building);
        TakePlank();
        FitPlank();
    }
}
