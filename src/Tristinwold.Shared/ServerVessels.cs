namespace Tristinwold.Shared;

/// <summary>
/// The heroes' boats and aircraft, where they've been left, for anyone to make off with (see <see cref="Wire.VesselsFeature"/>).
/// A game says where its hero's own vessels lie when nobody's in them; the server keeps that (for a hero who's away, too) and
/// tells every game, so they're seen lying there by everyone. Another hero who walks up to one can take her: she's theirs to
/// drive till they leave her, and she lies where they left her. She's still her owner's, who can call her home: at once if
/// nobody's in her, and otherwise the order waits, and she goes the moment whoever took her steps out, leaving them where
/// they stand. At her own berth she's in the harbour master's keeping, and safe.
/// </summary>
public sealed partial class ServerCore
{
    readonly HashSet<string> _vesselKnowers = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>The kinds of vessel that can be taken, and how near a hero must be to one to take her (metres).</summary>
    public static readonly IReadOnlyList<string> VesselKinds = ["skyboat", "ship"];
    public const float VesselReach = 60;

    void KnowsVessels(string player, Hello hello)
    {
        if (hello.Knows?.Contains(Wire.VesselsFeature) == true) _vesselKnowers.Add(player);
        else _vesselKnowers.Remove(player);
    }

    Vessel? VesselOf(string owner, string kind) =>
        State.Vessels.FirstOrDefault(v => v.Owner.Equals(owner, StringComparison.OrdinalIgnoreCase) && v.Kind == kind);

    Vessels VesselsMessage() => new([.. State.Vessels]);

    /// <summary>The vessels as they lie, for a game that's just joined (and can draw them).</summary>
    Vessels? VesselsFor(string player) => _vesselKnowers.Contains(player) ? VesselsMessage() : null;

    /// <summary>They've changed: every game that knows them is told.</summary>
    List<Outgoing> VesselsChanged()
    {
        Dirty = true;
        var word = VesselsMessage();
        return [.. _online.Where(_vesselKnowers.Contains).Select(p => new Outgoing(p, word))];
    }

    void Swap(Vessel was, Vessel now) => State.Vessels[State.Vessels.IndexOf(was)] = now;

    static bool Whole(params double[] numbers) => numbers.All(double.IsFinite);

    /// <summary>A hero's word on where their own vessel lies, nobody in her. Stale word (she's been moved since they heard) and word on one somebody's in are let go by.</summary>
    IReadOnlyList<Outgoing> OnVesselAt(string player, VesselAt at)
    {
        var v = at.Vessel;
        if (v is null || !_vesselKnowers.Contains(player) || !VesselKinds.Contains(v.Kind) || !Whole(v.X, v.Z, v.Yaw, v.HomeX, v.HomeZ, v.Fuel, v.Hull)) return [];
        var mine = v with
        {
            Owner = player, Name = Clip(v.Name ?? "", 60), Look = Clip(v.Look ?? "", 60), Holder = null, Called = false,
            Guards = Gameplay.VesselGuards.Tidy(v.Guards, v.Kind), Slain = null,
            Fuel = Math.Clamp(v.Fuel, 0, 1e9), Hull = Math.Clamp(v.Hull, 0, 100),
        };
        if (VesselOf(player, v.Kind) is { } was)
        {
            if (was.Holder is not null || v.Rev < was.Rev) return [];
            mine = mine with { Rev = was.Rev, Slain = was.Slain };
            if (mine == was) return [];
            Swap(was, mine);
        }
        else State.Vessels.Add(mine);
        return VesselsChanged();
    }

    /// <summary>
    /// A hero's vessel isn't lying anywhere any more: they're in her themselves, or she's gone. If someone had just taken her
    /// (the two happened at once), she's her owner's: whoever took her finds her gone from under them.
    /// </summary>
    IReadOnlyList<Outgoing> OnVesselGone(string player, VesselGone gone)
    {
        if (VesselOf(player, gone.Kind) is not { } was) return [];
        State.Vessels.Remove(was);
        return VesselsChanged();
    }

    /// <summary>A hero takes another's vessel: she must be lying there with nobody in her, and they must be beside her, with no other they've taken.</summary>
    IReadOnlyList<Outgoing> OnTakeVessel(string player, TakeVessel take)
    {
        if (!_vesselKnowers.Contains(player) || take.Owner is null || VesselOf(take.Owner.Trim(), take.Kind) is not { } v) return [];
        if (v.Owner.Equals(player, StringComparison.OrdinalIgnoreCase)) return [];
        if (v.Holder is not null) return [Refused(player, $"{v.Holder} has her already.")];
        if (v.AtHome) return [Refused(player, "She's at her own berth, in the harbour master's keeping.")];
        if (State.Vessels.Any(o => player.Equals(o.Holder, StringComparison.OrdinalIgnoreCase))) return [Refused(player, "You've one taken already. Leave her first.")];
        if (!_sights.TryGetValue(player, out var at) || (at.X - v.X) * (at.X - v.X) + (at.Z - v.Z) * (at.Z - v.Z) > VesselReach * VesselReach) return [Refused(player, "You're nowhere near her.")];
        // Anyone her owner left aboard is in the way: she isn't taken while one of them stands.
        var guards = Gameplay.VesselGuards.Parse(v.Guards);
        var killed = (take.Killed ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (guards.FirstOrDefault(g => !killed.Contains(g.Name, StringComparer.OrdinalIgnoreCase)) is { Name: { } stands })
            return [Refused(player, $"{stands} is guarding her for {v.Owner}, and won't stand aside.")];
        Swap(v, v with { Holder = player, Rev = v.Rev + 1, Guards = null, Slain = Gameplay.VesselGuards.Slain(guards.Select(g => g.Name), player, v.Slain) });
        var told = VesselsChanged();
        if (guards.Count == 0) Word(told, v.Owner, $"{player} has made off with {Called(v)}. Your map shows where she is: go and get her, or call her home at the harbour master's (the order waits till they leave her).");
        else
        {
            var names = string.Join(" and ", guards.Select(g => g.Name));
            var price = guards.Count * Gameplay.VesselGuards.Bounty;
            Word(told, v.Owner, $"{player} killed {names}, who you left guarding {Called(v)}, and made off with her. There's {price} crowns on {player}'s head for it. Your map shows where she is: go and get her, or call her home at the harbour master's.");
            told.Add(new(null, new Notice(NoticeKind.World, $"{player} has killed {v.Owner}'s people and stolen {(v.Kind == "skyboat" ? "their skyboat" : v.Name.Length > 0 ? v.Name : "their ship")}. There's {price} crowns on {player}'s head: whoever brings them down collects."), Except: v.Owner));
        }
        return told;
    }

    /// <summary>Her owner's heard which of their guards were killed for her: that's forgotten here.</summary>
    IReadOnlyList<Outgoing> OnVesselSeen(string player, VesselSeen seen)
    {
        if (VesselOf(player, seen.Kind) is not { Slain: not null } v) return [];
        Swap(v, v with { Slain = null });
        return VesselsChanged();
    }

    /// <summary>
    /// Whoever has a taken vessel has moved: where she is goes with them, so her owner's map shows it (told to her owner
    /// alone, and only when she's gone a fair way).
    /// </summary>
    IEnumerable<Outgoing> VesselCarried(string player, Moved where)
    {
        if (State.Vessels.FirstOrDefault(o => player.Equals(o.Holder, StringComparison.OrdinalIgnoreCase)) is not { } v) yield break;
        var (x, z) = (where.Ride?.X ?? where.X, where.Ride?.Z ?? where.Z);
        if (!float.IsFinite(x) || !float.IsFinite(z) || (x - v.X) * (x - v.X) + (z - v.Z) * (z - v.Z) < BeaconStep * BeaconStep) yield break;
        Swap(v, v with { X = x, Z = z });
        if (_online.FirstOrDefault(o => o.Equals(v.Owner, StringComparison.OrdinalIgnoreCase)) is { } owner && _vesselKnowers.Contains(owner)) yield return new(owner, VesselsMessage());
    }

    /// <summary>How far a taken vessel goes before her owner's map is told again (metres).</summary>
    public const float BeaconStep = 80;

    /// <summary>Whoever took a vessel has left her: she lies where they say, unless her owner's called her home, and then that's where she's gone.</summary>
    IReadOnlyList<Outgoing> OnLeaveVessel(string player, LeaveVessel left)
    {
        if (left.Owner is null || VesselOf(left.Owner.Trim(), left.Kind) is not { } v || !player.Equals(v.Holder, StringComparison.OrdinalIgnoreCase)) return [];
        if (!Whole(left.X, left.Z, left.Yaw, left.Fuel, left.Hull)) left = left with { X = v.X, Z = v.Z, Yaw = v.Yaw, Fuel = v.Fuel, Hull = v.Hull };
        return Released(v, left.X, left.Z, left.Yaw, left.Fuel, left.Hull);
    }

    List<Outgoing> Released(Vessel v, float x, float z, float yaw, double fuel, double hull)
    {
        var thief = v.Holder!;
        var now = v with { Holder = null, Called = false, Rev = v.Rev + 1, Fuel = Math.Clamp(fuel, 0, 1e9), Hull = Math.Clamp(hull, 0, 100) };
        now = v.Called ? now with { X = v.HomeX, Z = v.HomeZ, Yaw = 0 } : now with { X = x, Z = z, Yaw = yaw };
        Swap(v, now);
        var told = VesselsChanged();
        if (v.Called)
        {
            if (_online.Contains(thief)) told.Add(new(thief, new Notice(NoticeKind.World, $"{v.Owner} has called {Called(v, theirs: true)} home: she's gone without you, and here you are.")));
            Word(told, v.Owner, $"{thief} left {Called(v)}, and she's come home as you ordered.");
        }
        else Word(told, v.Owner, $"{thief} has left {Called(v)}. She lies where they left her: your map shows where.");
        return told;
    }

    /// <summary>Her owner calls a vessel home: at once if nobody's in her; if someone is, the order waits till they leave her.</summary>
    IReadOnlyList<Outgoing> OnCallVessel(string player, CallVessel call)
    {
        if (VesselOf(player, call.Kind) is not { } v) return [];
        if (v.Holder is null)
        {
            if (v.AtHome) return [];
            Swap(v, v with { X = v.HomeX, Z = v.HomeZ, Yaw = 0, Rev = v.Rev + 1 });
            return VesselsChanged();
        }
        if (v.Called) return [new(player, new Notice(NoticeKind.World, $"{v.Holder} still has her. She'll come the moment they leave her."))];
        Swap(v, v with { Called = true, Rev = v.Rev + 1 });
        var told = VesselsChanged();
        told.Add(new(player, new Notice(NoticeKind.World, $"{v.Holder} has {Called(v)}. The order's given: she comes home the moment they leave her.")));
        return told;
    }

    /// <summary>A hero's gone: any vessel they'd taken is left where they were last seen.</summary>
    List<Outgoing> LeaveVesselsOf(string player)
    {
        _vesselKnowers.Remove(player);
        var told = new List<Outgoing>();
        foreach (var v in State.Vessels.Where(v => player.Equals(v.Holder, StringComparison.OrdinalIgnoreCase)).ToList())
        {
            var (x, z) = _sights.TryGetValue(player, out var at) ? (at.Ride?.X ?? at.X, at.Ride?.Z ?? at.Z) : (v.X, v.Z);
            told.AddRange(Released(v, x, z, 0, v.Fuel, v.Hull));
        }
        return told;
    }

    static string Called(Vessel v, bool theirs = false) =>
        v.Kind == "skyboat" ? theirs ? "their skyboat" : "your skyboat" : v.Name.Length > 0 ? v.Name : theirs ? "their ship" : "your ship";

    /// <summary>Word for a hero: now if they're here, and kept for them if they're away.</summary>
    void Word(List<Outgoing> told, string player, string text)
    {
        if (_online.FirstOrDefault(o => o.Equals(player, StringComparison.OrdinalIgnoreCase)) is { } here) { told.Add(new(here, new Notice(NoticeKind.World, text))); return; }
        var mail = State.Mail.TryGetValue(player, out var m) ? m : State.Mail[player] = [];
        if (mail.Count < 20) mail.Add(text);
        Dirty = true;
    }
}
