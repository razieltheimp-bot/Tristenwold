using Godot;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Apprentices left aboard (see <see cref="VesselGuards"/>): one to guard the skyboat, up to four to crew and guard the
/// ship. They're seen aboard by every game. Nobody makes off with her while one of them stands: whoever wants her has
/// to kill them first, and if they then take her, the guards are dead in their owner's game too and there's a large
/// price on the thief's head. A stolen vessel is a beacon on her owner's map wherever she's taken, and getting her
/// back is on their tracker till they're aboard her again.
/// </summary>
public partial class Main
{
    /// <summary>Guards this hero's put down beside a lying vessel, by vessel, and their bodies while the fight's on.</summary>
    readonly Dictionary<(string Owner, string Kind), HashSet<string>> _guardsDown = [];
    readonly Dictionary<(string Owner, string Kind), List<(string Name, Enemy Body)>> _guardBodies = [];
    /// <summary>The hero's own that were stolen and are lying somewhere again: theirs to go and get.</summary>
    readonly Dictionary<string, string> _toRecover = [];

    static readonly Vector3[] DeckGuardSpots =
    [
        new(-1.6f, OwnVessel.DeckTop + 0.05f, -0.6f), new(1.6f, OwnVessel.DeckTop + 0.05f, -1.6f), new(-0.8f, OwnVessel.DeckTop + 0.05f, -7.0f), new(0.9f, OwnVessel.DeckTop + 0.05f, 1.3f),
    ];
    static readonly Vector3 BoatGuardSpot = new(2.0f, 0, 0.5f);

    IEnumerable<Bond> GuardsOf(string kind) => _bonds.Where(b => b.Posted == VesselGuards.Place(kind));
    string? GuardsTold(string kind) => VesselGuards.Join(GuardsOf(kind).Select(b => (b.Name, b.Level)));
    bool OwnsVessel(string kind) => _borrowed?.Kind == kind ? _sea.PutBy is not null : kind == SeaBook.SkyboatKind ? _sea.Skyboat : _sea.OwnShip;
    string OwnVesselName(string kind) => kind == SeaBook.SkyboatKind ? "your skyboat" : _sea.PutBy is null && _sea.ShipName.Length > 0 ? _sea.ShipName : "your ship";

    /// <summary>One of the company left aboard to guard her (and, on the ship, to crew her): off the road till they're sent for.</summary>
    public bool PostAboard(Bond bond, string kind)
    {
        if (!VesselGuards.CanGuard(bond) || !OwnsVessel(kind) || _borrowed is not null || OwnHidden(kind)) return false;
        if (GuardsOf(kind).Count() >= VesselGuards.Most(kind))
        {
            Sound.Ui("error");
            _hud.Toast(kind == SeaBook.SkyboatKind ? "The skyboat's a lifeboat: one of yours to guard her, and no more." : $"{OwnVesselName(kind)} has {VesselGuards.Most(kind)} of yours aboard already. Bring one off first.", 6);
            return false;
        }
        bond.Posted = VesselGuards.Place(kind);
        bond.Following = false;
        if (BodyOf(bond) is { } body) { _companions.Remove(body); body.QueueFree(); }
        StableSpareMounts();
        _vesselTold.Remove(kind);
        Sound.Ui("quest", -6);
        _hud.Toast($"{bond.Name} stays aboard {OwnVesselName(kind)} to guard her. Nobody makes off with her without killing them first, and whoever does has {VesselGuards.Bounty} crowns on their head for it. Her lockbox opens for you and for them.", 9);
        _hud.Log($"{bond.Name} went aboard {OwnVesselName(kind)} to guard her.");
        Save();
        return true;
    }

    /// <summary>Off her again: at the hero's side if there's room, else waiting at home.</summary>
    public void BringAshore(Bond bond)
    {
        if (bond.Posted is not { } place || !VesselGuards.IsPlace(place)) return;
        var kind = VesselGuards.KindOf(place);
        bond.Posted = null;
        _vesselTold.Remove(kind);
        bond.Following = MayFollow(bond);
        if (bond.Following) BringCompanion(bond);
        _hud.Toast(bond.Following ? $"{bond.Name} comes off {OwnVesselName(kind)}." : $"{bond.Name} comes off {OwnVesselName(kind)}, and waits at {WaitsAt}: no room at your side.", 6);
        Save();
    }

    /// <summary>The party's options for leaving one of the company aboard, or bringing them off.</summary>
    IEnumerable<(string, Action)> GuardOptions(Bond bond)
    {
        if (bond.Posted is { } place)
        {
            if (VesselGuards.IsPlace(place)) yield return ($"Bring {bond.Name} off {OwnVesselName(VesselGuards.KindOf(place))}", () => { BringAshore(bond); ShowParty(); });
            yield break;
        }
        if (!VesselGuards.CanGuard(bond) || _borrowed is not null) yield break;
        foreach (var kind in ServerCore.VesselKinds)
        {
            if (!OwnsVessel(kind) || OwnHidden(kind) || GuardsOf(kind).Count() >= VesselGuards.Most(kind)) continue;
            yield return (kind == SeaBook.SkyboatKind ? $"Leave {bond.Name} to guard your skyboat" : $"Leave {bond.Name} aboard {OwnVesselName(kind)}, to crew and guard her", () => { PostAboard(bond, kind); ShowParty(); });
        }
    }

    /// <summary>Guards drawn aboard a vessel (the hero's own, or another's lying near): on a ship's deck, or stood by a landed skyboat.</summary>
    static void ShowGuards(Node3D vessel, string kind, IReadOnlyList<string> names, string? whose)
    {
        var key = string.Join(';', names) + "|" + whose;
        if (vessel.HasMeta("guards") && vessel.GetMeta("guards").AsString() == key) return;
        vessel.SetMeta("guards", key);
        foreach (var old in vessel.GetChildren().Where(c => c.Name.ToString().StartsWith("Guard", StringComparison.Ordinal)).ToList()) old.QueueFree();
        for (var i = 0; i < names.Count && i < VesselGuards.Most(kind); i++)
        {
            var body = Body.For("guard");
            body.Name = $"Guard{i}x{vessel.GetChildCount()}";
            vessel.AddChild(body);
            body.Position = kind == SeaBook.SkyboatKind ? BoatGuardSpot : DeckGuardSpots[i];
            body.Rotation = new Vector3(0, 0.9f + i * 1.9f, 0);
            body.AddChild(new Label3D
            {
                Text = whose is null ? $"{names[i]}, on guard" : $"{names[i]}, on guard for {whose}", Position = new Vector3(0, 2.15f, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                FontSize = 30, PixelSize = 0.006f, OutlineSize = 8, Modulate = new Color("#a8c8f0"), NoDepthTest = false,
            });
        }
    }

    /// <summary>Once a second: guards drawn where they stand, a fight beside a lying vessel followed, and anyone whose vessel's gone sent home.</summary>
    void TendVesselGuards()
    {
        foreach (var b in _bonds.Where(b => b.Posted is { } at && VesselGuards.IsPlace(at) && !OwnsVessel(VesselGuards.KindOf(at))).ToList())
        {
            _hud.Log($"{b.Name} comes home: there's nothing left for them to guard.");
            (b.Posted, b.Following) = (null, false);
        }
        // The hero's own: on her deck, or beside the skyboat while she's down and they're not in her.
        if (_vessel is { } ship && IsInstanceValid(ship) && _borrowed?.Kind != SeaBook.ShipKind) ShowGuards(ship, SeaBook.ShipKind, [.. GuardsOf(SeaBook.ShipKind).Select(b => b.Name)], null);
        if (_skyboat is { } boat && IsInstanceValid(boat) && _borrowed?.Kind != SeaBook.SkyboatKind)
            ShowGuards(boat, SeaBook.SkyboatKind, boat.Aboard || !boat.Landed ? [] : [.. GuardsOf(SeaBook.SkyboatKind).Select(b => b.Name)], null);
        // Other heroes': whoever's still standing.
        foreach (var (key, node) in _lying)
        {
            if (!IsInstanceValid(node) || _vessels.FirstOrDefault(v => v.Owner == key.Owner && v.Kind == key.Kind) is not { } v) continue;
            ShowGuards(node, key.Kind, _guardBodies.ContainsKey(key) ? [] : [.. GuardsStanding(v)], v.Owner);
        }
        // A fight for one: who's down, and whether the hero's given it up.
        foreach (var key in _guardBodies.Keys.ToList())
        {
            var bodies = _guardBodies[key];
            var down = _guardsDown.TryGetValue(key, out var d) ? d : _guardsDown[key] = new(StringComparer.OrdinalIgnoreCase);
            foreach (var (name, body) in bodies) if (!IsInstanceValid(body) || body.State == EnemyState.Dead) down.Add(name);
            var v = _vessels.FirstOrDefault(o => o.Owner == key.Owner && o.Kind == key.Kind && o.Holder is null);
            var gone = v is null || _player.Downed || FlatGap(_player.GlobalPosition, new Vector3(v.X, 0, v.Z)) > 90;
            if (gone)
            {
                // Given up (or beaten): they're on their feet again, and she's as well guarded as she was.
                foreach (var (_, body) in bodies) if (IsInstanceValid(body)) body.QueueFree();
                _guardBodies.Remove(key);
                _guardsDown.Remove(key);
                if (v is not null) _hud.Log($"{Whose(v)} is still guarded.");
                continue;
            }
            if (bodies.All(b => down.Contains(b.Name)) && bodies.Count > 0 && !_guardWon.Contains(key))
            {
                _guardWon.Add(key);
                _hud.Toast($"{Whose(v!)} has nobody left aboard. Make off with her (E beside her), and there's {down.Count * VesselGuards.Bounty} crowns on your head for it.", 9);
            }
        }
        foreach (var key in _guardWon.Where(k => !_guardBodies.ContainsKey(k)).ToList()) _guardWon.Remove(key);
        TendRecovery();
    }

    readonly HashSet<(string Owner, string Kind)> _guardWon = [];

    IEnumerable<string> GuardsStanding(Vessel v)
    {
        var down = _guardsDown.GetValueOrDefault((v.Owner, v.Kind));
        return VesselGuards.Parse(v.Guards).Select(g => g.Name).Where(n => down is null || !down.Contains(n));
    }

    /// <summary>The hero goes at a lying vessel's guards: they come at the hero, and it's to the death.</summary>
    void FightGuards(Vessel v, Node3D node)
    {
        var key = (v.Owner, v.Kind);
        if (_guardBodies.ContainsKey(key)) return;
        var standing = VesselGuards.Parse(v.Guards).Where(g => !(_guardsDown.GetValueOrDefault(key)?.Contains(g.Name) ?? false)).ToList();
        if (standing.Count == 0) return;
        var bodies = new List<(string, Enemy)>();
        var n = 0;
        foreach (var (name, level) in standing)
        {
            // Off her and at the hero: beside the skyboat where they stood, or onto whatever the hero's standing on.
            var a = n++ * Mathf.Tau / standing.Count + 0.6f;
            var at = v.Kind == SeaBook.SkyboatKind ? node.GlobalTransform * BoatGuardSpot : _player.GlobalPosition + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 2.6f;
            at = at with { Y = Math.Max(City.FloorAt(at), v.Kind == SeaBook.SkyboatKind ? -1e9f : _player.GlobalPosition.Y) + 0.4f };
            var e = Enemy.Create(Bestiary.Get("watchman"), at, HallDefence.WatchDanger(level), look: "guard");
            e.OnHallWatch = true;
            e.Roam = 3;
            e.Stats.Name = $"{name}, on guard for {v.Owner}";
            AddEnemy(e);
            e.RefreshPlate();
            e.Provoke(_player);
            bodies.Add((name, e));
        }
        _guardBodies[key] = bodies;
        ShowGuards(node, v.Kind, [], v.Owner);
        Sound.Ui("error", -6);
        _hud.Toast(standing.Count == 1 ? $"{standing[0].Name} comes at you: {Whose(v)} isn't yours to take." : $"{Whose(v)}'s guards come at you, {standing.Count} of them.", 6);
        _hud.Log($"You went at the guard on {Whose(v)}.");
    }

    /// <summary>She's taken, over her guards' bodies: that's murder for a theft, and the price is on this hero's head.</summary>
    void GuardsPaidFor(Vessel v)
    {
        var key = (v.Owner, v.Kind);
        if (_guardBodies.Remove(key, out var bodies)) foreach (var (_, body) in bodies) if (IsInstanceValid(body)) body.QueueFree();
        _guardWon.Remove(key);
        if (!_guardsDown.Remove(key, out var down) || down.Count == 0) return;
        var price = down.Count * VesselGuards.Bounty;
        _standing.Wanted(price);
        _standing.Evil(4, $"killed {v.Owner}'s people for their {(v.Kind == SeaBook.SkyboatKind ? "skyboat" : "ship")}");
        SyncOutlaw();
        Sound.Ui("error", -4);
        _hud.Toast($"You killed {string.Join(" and ", down)} for her. There's {price} crowns more on your head, and {v.Owner} knows your name. Her lockbox stays shut to you.", 10);
        _hud.Log($"A bounty of {price} crowns for killing {v.Owner}'s guards.");
    }

    /// <summary>The server says who of the hero's own were killed for their vessel: they're dead here too.</summary>
    void GuardsSlain(Vessel mine)
    {
        var slain = VesselGuards.ParseSlain(mine.Slain);
        if (slain.Count == 0) return;
        var called = mine.Kind == SeaBook.SkyboatKind ? "your skyboat" : mine.Name.Length > 0 ? mine.Name : "your ship";
        foreach (var (name, killer) in slain)
        {
            if (GuardsOf(mine.Kind).FirstOrDefault(b => b.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is not { } bond) continue;
            foreach (var slot in bond.Gear.Keys.ToList()) Kit.TakeBack(bond, _player.Pack, slot);
            _bonds.Remove(bond);
            if (PartyRules.Raises(_player.Class.Id, bond))
            {
                _fallen.Add(bond);
                while (_fallen.Count > PartyRules.FallenKept) _fallen.RemoveAt(0);
            }
            Sound.Ui("error", -4);
            _hud.Toast($"{bond.Name} is dead: {killer} killed them aboard {called}, and took her. There's {VesselGuards.Bounty} crowns on {killer}'s head for it.", 12);
            _hud.Log($"{bond.Name}, guarding {called}, was killed by {killer}.");
        }
        _client?.Send(new VesselSeen(mine.Kind));
        Save();
    }

    // ---- stolen: a beacon on the map, and getting her back ----

    /// <summary>The hero's own vessels that aren't where they left them: in someone's hands, or lying where a thief left her.</summary>
    IEnumerable<(double X, double Z, string Name, string Kind, string Says)> StolenVessels()
    {
        foreach (var kind in ServerCore.VesselKinds)
        {
            if (_vessels.FirstOrDefault(v => MyOwn(v) && v.Kind == kind) is not { } v) continue;
            var called = kind == SeaBook.SkyboatKind ? "Your skyboat" : v.Name.Length > 0 ? v.Name : "Your ship";
            if (OwnHidden(kind)) yield return (v.X, v.Z, $"{called} (stolen)", "stolen", $"{_takenFromMe[kind]} has {called}. Get her back, or call her home at the harbour master's (the order waits till they leave her)");
            else if (_toRecover.TryGetValue(kind, out var thief)) yield return (v.X, v.Z, called, kind, $"{called} lies where {thief} left her. Go and get her, or have her called home at the harbour master's");
        }
    }

    IEnumerable<string> StolenLines(Vector3 pos) => StolenVessels().Select(s => $"Stolen: {s.Says} ({Direction(pos, (s.X, s.Z))})");

    /// <summary>A stolen vessel that's lying again is the hero's to fetch: it's done when they're aboard her, or she's home.</summary>
    void TendRecovery()
    {
        foreach (var kind in _toRecover.Keys.ToList())
        {
            if (OwnHidden(kind)) continue; // taken again
            var aboard = kind == SeaBook.SkyboatKind ? AboardSkyboat : AboardShip;
            var home = _vessels.FirstOrDefault(v => MyOwn(v) && v.Kind == kind) is { AtHome: true } || !OwnsVessel(kind);
            if (!aboard && !home) continue;
            _toRecover.Remove(kind);
            if (aboard)
            {
                GainXp(60 + 10 * _player.Hero.Level);
                Sound.Ui("quest");
                _hud.Toast($"{(kind == SeaBook.SkyboatKind ? "Your skyboat" : _sea.ShipName.Length > 0 ? _sea.ShipName : "Your ship")} is yours again.", 6);
            }
            else _hud.Log($"{(kind == SeaBook.SkyboatKind ? "Your skyboat" : "Your ship")} is home at her berth.");
        }
    }

    /// <summary>For the self-test.</summary>
    public IReadOnlyList<(string Says, Action Act)> GuardOptionsForTest(Bond bond) => [.. GuardOptions(bond)];
    public string? GuardsToldForTest(string kind) => GuardsTold(kind);
    public IReadOnlyList<string> StolenLinesForTest => [.. StolenLines(_player.GlobalPosition)];
    public void TendVesselGuardsForTest() => TendVesselGuards();
    public IReadOnlyList<Enemy> GuardBodiesForTest => [.. _guardBodies.Values.SelectMany(b => b.Select(x => x.Body)).Where(IsInstanceValid)];
    public static int GuardFiguresForTest(Node3D vessel) => vessel.GetChildren().Count(c => c.Name.ToString().StartsWith("Guard", StringComparison.Ordinal) && !c.IsQueuedForDeletion());
    public Node3D? LyingNodeForTest(string owner, string kind) => _lying.GetValueOrDefault((owner, kind));
}
