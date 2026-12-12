using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// The hero's own chests (see <see cref="HeroChests"/>): the one at home (the house's, see <see cref="Chest"/>), a sea
/// chest on their ship's deck, a strongbox at the tail of their wagon, a chest in the yard of each colony they
/// founded, one at every hall they founded or whose guild they've joined, one in the yard of the town guild that counts
/// them a member, and one at a hold in the Hells or a colony on another world (opened from its strongbox). A hero with
/// none of those has nowhere to leave anything. The shared world keeps them, the hero's save keeps a copy (so a new server, or none, still has them), and
/// only the hero puts in or takes out. Other heroes' chests stand where theirs are: by their shopfront on the row,
/// aboard their ship tied up, at the tail of their wagon shop, and in their colonies' yards. Any of those can be broken
/// into, for a copy of what's in it; the owner loses nothing, and hears who did it.
/// </summary>
public partial class Main
{
    /// <summary>Whether the server works out break-ins itself (see <see cref="Wire.ChestFeature"/>).</summary>
    bool _serverChests;
    /// <summary>Whether the server keeps chests at the later places too (see <see cref="Wire.MoreChestsFeature"/>). Against one that doesn't, those live in the save alone.</summary>
    bool _serverMoreChests;
    /// <summary>When this hero last broke into each owner's chests, when there's no server to keep count.</summary>
    readonly Dictionary<string, double> _chestsBrokenAt = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>The chests drawn near the hero, by owner and place: what holds the model (it moves with a ship or a wagon).</summary>
    readonly Dictionary<string, (Node3D Holder, string Owner, string Place)> _chestProps = [];
    const float ChestReach = 2.2f;
    /// <summary>Where the sea chest stands on a ship's deck, against the starboard rail amidships; and the strongbox, at a wagon's tail.</summary>
    static readonly Vector3 SeaChestSpot = new(1.55f, OwnVessel.DeckTop, 0.2f);
    static float WagonTail(Wagon w) => w.Steam ? 3.7f : 2.7f;


    /// <summary>Where this hero keeps a chest besides home: on their wagon, aboard their ship, and in each of their colonies.</summary>
    IEnumerable<string> MyChestPlaces()
    {
        if (_trade.OwnWagon) yield return HeroChests.Wagon;
        if (_sea.OwnShip) yield return HeroChests.Ship;
        foreach (var h in _city.ColoniesOf(Me)) yield return Keeping.ColonyPlace(h);
        foreach (var place in MyLaterChests()) yield return place;
    }

    /// <summary>The halls this hero has a chest at: every one they founded (a colony's is in its yard already), and the one whose guild they've joined.</summary>
    IEnumerable<Hall> MyChestHalls() => _city.Halls.Values.Where(h => h.Kind != HallKind.Colony && HeroChests.Later(HeroChests.HallPlace(h))
        && (h.Owner.Equals(Me, StringComparison.OrdinalIgnoreCase) || PlayerGuilds.OnRolls(h, Me))).OrderBy(h => h.Key, StringComparer.Ordinal);

    /// <summary>The town guild that counts this hero one of its own (their calling's, once they're a Member of it and no longer an Initiate): it keeps a chest for them in its yard.</summary>
    Guild? MyChestGuild() => Guilds.Of(_player.Class.Calling) is var g && _guilds.For(g.Calling).Standing >= HeroChests.GuildChestStanding ? g : null;

    /// <summary>Where this hero keeps a chest at the later places: their halls and guilds, their holds in the Hells, their colonies on other worlds.</summary>
    IEnumerable<string> MyLaterChests()
    {
        foreach (var h in MyChestHalls()) yield return HeroChests.HallPlace(h);
        if (MyChestGuild() is { } g) yield return HeroChests.GuildPlace(g.Id);
        foreach (var hold in _standing.Hells.Holds) yield return HeroChests.HoldPlace(hold.Level);
        foreach (var world in _standing.Void.Colonies.Keys.Order(StringComparer.Ordinal).Select(HeroChests.StarPlace).Where(HeroChests.Later)) yield return world;
    }

    /// <summary>Whether the shared world keeps a chest there: always, but for the later places on a server from before it knew them (then the save keeps it).</summary>
    bool WorldKeeps(string place) => !HeroChests.Later(place) || _client is null || _serverMoreChests;

    /// <summary>Something done to one of this hero's chests: to the world's copy and the server's, or to ours alone where the server wouldn't have it.</summary>
    void ChestDo(CityAction a)
    {
        if (WorldKeeps(a.Town!)) DoCity(a);
        else _city.Apply(a);
    }

    /// <summary>Where the chest stands in a town guild's yard: a step from its master, clear of the yard's props.</summary>
    static Vector3 GuildChestSpot(Guild g)
    {
        var at = new Vector3((float)g.X + 2.6f, 0, (float)g.Z - 2.4f);
        return at with { Y = City.FloorAt(at) };
    }

    /// <summary>What a chest of this hero's is called, by where it is: "your strongbox", "your chest at the Iron Circle's yard".</summary>
    public string ChestWhere(string place)
    {
        if (place == HeroChests.Ship) return "your ship's lockbox";
        if (place == HeroChests.Wagon) return "your strongbox";
        if (place == HeroChests.Home) return "your chest at home";
        if (place.StartsWith(HeroChests.HallMark, StringComparison.Ordinal))
            return $"your chest at {_city.Halls.Values.FirstOrDefault(h => HeroChests.HallPlace(h) == place)?.Name ?? "the hall"}";
        if (place.StartsWith(HeroChests.GuildMark, StringComparison.Ordinal))
            return $"your chest in {Guilds.All.FirstOrDefault(g => HeroChests.GuildPlace(g.Id) == place)?.Hall ?? "the guild's yard"}";
        if (place.StartsWith(HeroChests.HoldMark, StringComparison.Ordinal))
            return $"your chest at {_standing.Hells.Holds.FirstOrDefault(h => HeroChests.HoldPlace(h.Level) == place)?.Name ?? "your hold"}";
        if (place.StartsWith(HeroChests.StarMark, StringComparison.Ordinal))
            return $"your chest in your colony on {TheVoid.Find(place[HeroChests.StarMark.Length..])?.Name ?? "another world"}";
        return $"your chest at {ColonyAt(place)?.Name ?? "the colony"}";
    }

    /// <summary>
    /// The shared world's chests and the save's copy of them kept as one: what the world has comes down; what it hasn't
    /// (a new server, a world that never had them) goes up whole.
    /// </summary>
    void SyncChests()
    {
        if (_client?.Status == ClientStatus.Connected && !_sharedCity) return; // the server's copy hasn't arrived yet
        foreach (var place in MyChestPlaces())
        {
            if (_city.ChestOf(Me, place) is { } kept) _pursuits.Chests[place] = new(kept);
            else if (_pursuits.Chests.TryGetValue(place, out var mine) && mine.Count > 0) ChestDo(HeroChests.Set(Me, place, mine));
        }
    }

    void TendChests()
    {
        SyncChests();
        var pos = _player.GlobalPosition;
        var want = new Dictionary<string, (Func<Node3D?> Holder, Vector3 At, float Yaw, string Owner, string Place)>();
        // Your own: at the wagon's tail, on your ship's deck.
        if (_wagon is { } wagon && _trade.OwnWagon) want[HeroChests.Key(Me, HeroChests.Wagon)] = (() => wagon, new Vector3(0, 0, WagonTail(wagon)), 0, Me, HeroChests.Wagon);
        if (_vessel is { } ship && _sea.OwnShip && _borrowed?.Kind != SeaBook.ShipKind) want[HeroChests.Key(Me, HeroChests.Ship)] = (() => ship, SeaChestSpot, -Mathf.Pi / 2, Me, HeroChests.Ship);
        // Every colony near: its chest in the yard, across from the market stall.
        foreach (var h in _city.Halls.Values.Where(h => h.Kind == HallKind.Colony))
        {
            var centre = new Vector3((float)h.X, 0, (float)h.Z);
            if (new Vector2(centre.X - pos.X, centre.Z - pos.Z).Length() > HallsDrawnWithin || !_terrain.HasGround(centre)) continue;
            var (at, a) = ColonyChestSpot(h);
            want[HeroChests.Key(h.Owner, Keeping.ColonyPlace(h))] = (() => null, at, -a, h.Owner, Keeping.ColonyPlace(h));
        }
        // Your chest at each hall of yours and at the hall of the guild you've joined, where a colony's would stand; and
        // in the yard of the town guild that counts you a member. Nobody else sees those.
        foreach (var h in MyChestHalls())
        {
            var centre = new Vector3((float)h.X, 0, (float)h.Z);
            if (new Vector2(centre.X - pos.X, centre.Z - pos.Z).Length() > HallsDrawnWithin || !_terrain.HasGround(centre)) continue;
            var (at, a) = ColonyChestSpot(h);
            want[HeroChests.Key(Me, HeroChests.HallPlace(h))] = (() => null, at, -a, Me, HeroChests.HallPlace(h));
        }
        if (MyChestGuild() is { } guild && new Vector2((float)guild.X - pos.X, (float)guild.Z - pos.Z).Length() < HallsDrawnWithin && _terrain.HasGround(new Vector3((float)guild.X, 0, (float)guild.Z)))
            want[HeroChests.Key(Me, HeroChests.GuildPlace(guild.Id))] = (() => null, GuildChestSpot(guild), 0.6f, Me, HeroChests.GuildPlace(guild.Id));
        // Other heroes' homes on the row (shop open or not), and their wagons and ships with shops, wherever those stand.
        foreach (var s in _city.Stores.Values)
        {
            if (new Vector2((float)s.X - pos.X, (float)s.Z - pos.Z).Length() > StoresDrawnWithin) continue;
            var (owner, place) = ChestOfStore(s.Owner);
            if (owner.Equals(Me, StringComparison.OrdinalIgnoreCase) || place is null) continue;
            if (place == HeroChests.Home)
            {
                if (!s.House.Furniture.Contains("chest")) continue;
                var at = new Vector3((float)s.X - 2.6f, 0, (float)s.Z + 5.2f);
                want[HeroChests.Key(owner, place)] = (() => null, at with { Y = City.FloorAt(at) }, 0, owner, place);
            }
            else if (_storeFronts.TryGetValue(s.Owner, out var front) && IsInstanceValid(front.Front))
            {
                if (front.Front.GetChildren().OfType<OwnVessel>().FirstOrDefault() is { } moored)
                    want[HeroChests.Key(owner, place)] = (() => moored, SeaChestSpot, -Mathf.Pi / 2, owner, place);
                else if (front.Front.GetChildren().OfType<Wagon>().FirstOrDefault() is { } parked)
                    want[HeroChests.Key(owner, place)] = (() => parked, new Vector3(0, 0, WagonTail(parked)), 0, owner, place);
            }
        }
        foreach (var key in _chestProps.Keys.ToList())
            if (!want.ContainsKey(key) || !IsInstanceValid(_chestProps[key].Holder) || !_chestProps[key].Holder.IsInsideTree())
            {
                if (IsInstanceValid(_chestProps[key].Holder)) _chestProps[key].Holder.QueueFree();
                _chestProps.Remove(key);
            }
        foreach (var (key, w) in want)
        {
            if (_chestProps.ContainsKey(key)) continue;
            var parent = w.Holder() ?? this;
            var model = w.Place == HeroChests.Wagon ? "dungeon/chest.glb" : w.Place == HeroChests.Ship ? "dungeon/trunk_medium_A.glb" : "dungeon/chest.glb";
            var holder = Models.Place(parent, model, w.At, 0.7f, w.Yaw, solid: false);
            _chestProps[key] = (holder, w.Owner, w.Place);
        }
    }

    /// <summary>Where a colony's chest stands in its yard, across from the market stall, and which way round (radians); a hall's chest stands the same way in its own yard.</summary>
    static (Vector3 At, float Angle) ColonyChestSpot(Hall h)
    {
        var centre = new Vector3((float)h.X, 0, (float)h.Z);
        // (A fight club's pit fills the middle of its yard: there the chest stands outside the ropes, by the way in from the gate.)
        var (turn, out_) = h.Kind == HallKind.FightClub ? (0.3f, 7.2f) : (0.75f, 4.5f);
        var a = Mathf.Atan2(-centre.Z, -centre.X) + turn;
        var at = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * out_;
        return (at with { Y = City.FloorAt(at) }, a);
    }

    /// <summary>This hero's own chests out in the world and where each is now (a wagon's and a ship's go where they go): for Vann.</summary>
    IEnumerable<(string Place, Func<Vector3?> At)> MyChestSpots()
    {
        if (_wagon is { } wagon && _trade.OwnWagon)
            yield return (HeroChests.Wagon, () => IsInstanceValid(wagon) && wagon.IsInsideTree() ? wagon.GlobalTransform * new Vector3(0, 0, WagonTail(wagon)) : null);
        if (_vessel is { } ship && _sea.OwnShip)
            yield return (HeroChests.Ship, () => IsInstanceValid(ship) && ship.IsInsideTree() ? ship.GlobalTransform * SeaChestSpot : null);
        foreach (var h in _city.ColoniesOf(Me).ToList())
        {
            var colony = h;
            yield return (Keeping.ColonyPlace(h), () => ColonyChestSpot(colony).At); // the ground's height, once it's near enough to know
        }
        foreach (var h in MyChestHalls().ToList())
        {
            var hall = h;
            yield return (HeroChests.HallPlace(h), () => ColonyChestSpot(hall).At);
        }
        if (MyChestGuild() is { } g) yield return (HeroChests.GuildPlace(g.Id), () => GuildChestSpot(g));
        if (_pursuits.House.Finished) yield return (HeroChests.Home, () => HousePlotAt + new Vector3(0, 0, 6));
    }

    /// <summary>The crowns in one of this hero's chests (the one at home is the house's own).</summary>
    public int ChestCrownsAt(string place) =>
        (place == HeroChests.Home ? _pursuits.House.Finished ? _pursuits.House.Chest : null : _city.ChestOf(Me, place))?.GetValueOrDefault(HeroChests.Crowns) ?? 0;

    /// <summary>Whose chest goes with a shop in the book of stores, and where: "Mira" at home, "Mira#ship" aboard, "Mira#colony2" in her second colony.</summary>
    static (string Owner, string? Place) ChestOfStore(string key)
    {
        var hash = key.IndexOf('#');
        if (hash < 0) return (key, HeroChests.Home);
        var (owner, mark) = (key[..hash], key[hash..]);
        return mark switch
        {
            PlayerStore.WagonMark => (owner, HeroChests.Wagon),
            PlayerStore.ShipMark => (owner, HeroChests.Ship),
            _ when mark.StartsWith(PlayerStore.ColonyMark) => (owner, Keeping.Colony + mark[PlayerStore.ColonyMark.Length..]),
            _ => (owner, null),
        };
    }

    /// <summary>At a chest: open your own, or break into someone else's. (Your chest at home is opened from the house.)</summary>
    (string Verb, Action Act)? ChestAction(Vector3 pos)
    {
        foreach (var (holder, owner, place) in _chestProps.Values)
        {
            if (!IsInstanceValid(holder) || !holder.IsInsideTree()) continue;
            var at = holder.GlobalPosition;
            if (Mathf.Abs(pos.Y - at.Y) > 2.5f || new Vector2(pos.X - at.X, pos.Z - at.Z).Length() > ChestReach) continue;
            if (owner.Equals(Me, StringComparison.OrdinalIgnoreCase)) return ($"open your {HeroChests.Name(place)}", () => OpenChest(place));
            // A ship's lockbox opens for her owner and whoever of theirs is aboard keeping her, and for nobody else: not even for whoever's made off with her.
            if (place == HeroChests.Ship) return ($"try {HeroChests.Called(owner, place)}", () => { Sound.Ui("error", -6); _hud.Toast($"{owner}'s lockbox: iron-bound, bolted to her deck, and it won't be forced. It opens for {owner} and whoever of theirs keeps her, and nobody else.", 7); });
            return ($"break into {HeroChests.Called(owner, place)}", () => ConfirmBreakIn(owner, place));
        }
        return null;
    }

    /// <summary>This hero's chest there, as the world has it (or, until the world has it, as the save does).</summary>
    Dictionary<string, int> MyChest(string place)
    {
        if (_city.ChestOf(Me, place) is { } kept) return kept;
        ChestDo(HeroChests.Set(Me, place, _pursuits.Chests.GetValueOrDefault(place) ?? []));
        return _city.ChestOf(Me, place) ?? [];
    }

    /// <summary>Your chest out in the world: take out what's in it, put in anything you carry.</summary>
    void OpenChest(string place, Action? back = null)
    {
        if (place == HeroChests.Home) { Chest(); return; }
        if (!HeroChests.Kept(place)) return;
        var chest = MyChest(place);
        var options = new List<(string, Action)>();
        foreach (var (id, n) in chest.OrderBy(kv => kv.Key).ToList())
            options.Add(($"Take out {HeroChests.Tell(id, n)}", () =>
            {
                var take = HeroChests.Take(Me, place, id, n);
                if (!_city.Apply(take)) { Sound.Ui("error"); OpenChest(place, back); return; }
                if (WorldKeeps(place)) Report(take);
                if (id == HeroChests.Crowns) { _player.Crowns += n; Sound.Ui("coin", -4); }
                else _player.Pack.Add(id, n);
                _pursuits.Chests[place] = new(MyChest(place));
                Save();
                OpenChest(place, back);
            }));
        foreach (var (item, n) in _player.Pack.Contents.Where(c => c.Item.Kind is not ItemKind.Tool).ToList())
            options.Add(($"Put in {Items.Count(item.Id, n)}", () =>
            {
                if (!_player.Pack.Take(item.Id, n)) return;
                ChestDo(HeroChests.Put(Me, place, item.Id, n));
                _pursuits.Chests[place] = new(MyChest(place));
                Save();
                OpenChest(place, back);
            }));
        // Crowns too: what's left in a chest can't be lost on the road.
        foreach (var (n, line) in CrownLines(_player.Crowns, HeroChests.CrownRoom(chest)))
            options.Add((line, () =>
            {
                if (_player.Crowns < n) return;
                _player.Crowns -= n;
                ChestDo(HeroChests.Put(Me, place, HeroChests.Crowns, n));
                Sound.Ui("coin", -4);
                _pursuits.Chests[place] = new(MyChest(place));
                Save();
                OpenChest(place, back);
            }));
        // The ship's shop keeps its takings in the lockbox too.
        if (place == HeroChests.Ship && ShopOf(Keeping.Ship) is { Till: > 0 } shop)
            options.Add(($"Take out the shop's takings ({shop.Till} crowns)", () =>
            {
                var n = shop.Till;
                shop.Till = 0;
                _player.Crowns += n;
                PushShop(Keeping.Ship);
                Sound.Ui("coin", -4);
                Save();
                OpenChest(place, back);
            }));
        options.Add(("Close it", back ?? _hud.EndTalk));
        var where = ChestWhere(place);
        _hud.Talk(char.ToUpperInvariant(where[0]) + where[1..], (chest.Count == 0 ? "Empty." : string.Join(", ", chest.Select(kv => HeroChests.Tell(kv.Key, kv.Value))) + ".") + (HeroChests.Later(place)
                ? " It's here whether you are or not, it opens for nobody but you, and crowns left in it can't be lost on the road."
                : place == HeroChests.Ship
                ? $" Iron-bound and bolted to her deck: it opens for you{(GuardsOf(SeaBook.ShipKind).Select(b => b.Name).ToList() is { Count: > 0 } keep ? $", and for {string.Join(" and ", keep)} who {(keep.Count == 1 ? "keeps" : "keep")} her" : " (and whoever of yours you leave aboard to keep her)")}, and for nobody else. Whoever makes off with the ship can't get into it, and crowns left in it can't be lost on the road."
                : " It's here whether you are or not; anyone else would have to break into it, and crowns left in it can't be lost on the road."), [.. options]);
    }

    /// <summary>
    /// The ways to put crowns in a chest, as its lines say them: a round sum, all but a little kept back, or the lot (never
    /// more than it has room for).
    /// </summary>
    public static List<(int N, string Line)> CrownLines(int have, int room)
    {
        var lines = new List<(int, string)>();
        if (have <= 0 || room <= 0) return lines;
        foreach (var n in new[] { 100, 500, 1000, 5000 }.Where(n => n < have && n <= room)) lines.Add((n, $"Put in {n} crowns."));
        foreach (var keep in new[] { 1000, 500, 100 })
            if (have > 2 * keep && have - keep <= room) lines.Add((have - keep, $"Put in {have - keep} crowns, and keep {keep}."));
        lines.Add(have <= room ? (have, $"Put in all {have} crowns.") : (room, $"Put in {room} crowns, all it has room for."));
        return lines;
    }

    void ConfirmBreakIn(string owner, string place)
    {
        var called = HeroChests.Called(owner, place);
        var chest = _city.ChestOf(owner, place);
        var inside = chest is null || chest.Values.Sum() == 0 ? "It feels light." : "Something shifts inside when you try the lid.";
        _hud.Talk(char.ToUpper(called[0]) + called[1..], $"Locked. {inside} It isn't yours: force it and {owner} will know who did.",
            ("Force the lock", () => { _hud.EndTalk(); BreakIn(owner, place); }),
            ("Leave it be", _hud.EndTalk));
    }

    /// <summary>
    /// Into someone else's chest. On a server that keeps chests, it works out the haul and tells the owner; otherwise
    /// (no server, or an old one), the game does it, once an hour for the same owner, as the server would.
    /// </summary>
    void BreakIn(string owner, string place)
    {
        var called = HeroChests.Called(owner, place);
        if (!HeroChests.Forced(place)) { Sound.Ui("error", -6); _hud.Toast($"{called} is iron-bound and bolted to her deck: it won't be forced.", 6); return; }
        if (_city.ChestOf(owner, place) is not { } chest || chest.Values.Sum() <= 0) { _hud.Toast($"You force {called}, and there's nothing in it worth the trouble.", 5); return; }
        Sound.Ui("anvil", -6);
        if (_serverChests && _sharedCity && _client is { Status: ClientStatus.Connected })
        {
            Share(HeroChests.Break(owner, place, Me));
            _hud.Toast($"You set to the lock of {called}...", 3);
            return;
        }
        if (_chestsBrokenAt.TryGetValue(owner, out var last) && _clock - last < SpoilsEvery)
        {
            var wait = (int)Math.Ceiling((SpoilsEvery - (_clock - last)) / 60);
            _hud.Toast($"You've been at {owner}'s things too lately: there's nothing more to be had from them for {wait} minute{(wait == 1 ? "" : "s")}.", 6);
            return;
        }
        _chestsBrokenAt[owner] = _clock;
        var haul = HeroChests.Copy(chest);
        ChestHaul(owner, place, haul.Items, haul.GearCrowns);
    }

    /// <summary>The server's word on a chest this hero broke into: what they made off with.</summary>
    void ChestSpoils(HeroSpoils s, string owner, string place) => ChestHaul(owner, place, [.. s.Items.Select(i => (i.Id, i.N))], s.GearCrowns + s.Crowns);

    void ChestHaul(string owner, string place, IReadOnlyList<(string Id, int N)> items, int gearCrowns)
    {
        foreach (var (id, n) in items) _player.Pack.Add(id, n);
        _player.Crowns += gearCrowns;
        _standing.Evil(2, $"broke into {HeroChests.Called(owner, place)}");
        Sound.Ui("coin", -4);
        _hud.Toast($"You force the lock of {HeroChests.Called(owner, place)} and help yourself to the like of what's in it: {Gameplay.Spoils.Tell(items, 0, gearCrowns, 0)}. Nothing's missing from it, but {owner} will hear who it was.", 10);
        _hud.Log($"Broke into {HeroChests.Called(owner, place)}.");
        Save();
    }

    // ---- for the self-test ----

    public void OpenChestForTest(string place) => OpenChest(place);
    public IEnumerable<string> MyChestPlacesForTest => MyChestPlaces();
    public IEnumerable<string> MyChestSpotsForTest => MyChestSpots().Select(s => s.Place);
    public void ServerMoreChestsForTest(bool knows) => _serverMoreChests = knows;
    public void BreakInForTest(string owner, string place) => BreakIn(owner, place);
    public void ServerChestsForTest(bool knows) => _serverChests = knows;
    public void ForgetBreakInsForTest() => _chestsBrokenAt.Clear();
    public IEnumerable<(string Owner, string Place, Vector3 At)> ChestPropsForTest =>
        _chestProps.Values.Where(p => IsInstanceValid(p.Holder) && p.Holder.IsInsideTree()).Select(p => (p.Owner, p.Place, p.Holder.GlobalPosition));
}
