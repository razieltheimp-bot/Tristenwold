using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Tristinwold's gangs (see <see cref="Gangs"/>) and the Watch's hold on the inner ring.
/// <para>Each gang keeps a crew at its house in the outer ring (or, pushed out, at its refugee camp outside the walls),
/// and now and then two of them have it out in the street between their houses. The Watch leaves them to it.</para>
/// <para>Captain Vale sends a hero of the Watch to clear a gang house: its crew and the one who runs it. Cleared and
/// reported, the gang's out of the city for every hero on the server, and a squad of the Watch keeps the house.</para>
/// <para>The inner ring is kept: its gate guards turn back anyone the city doesn't think well of (under +2 with
/// Tristinwold), unless they sit on its council or serve in the Watch; and anyone like that a watchman sees inside
/// anyway gets a price on their head, ten crowns at a time.</para>
/// </summary>
public partial class Main
{
    /// <summary>What Tristinwold has to think of a hero for the inner ring's gates to let them through.</summary>
    public const double InnerRingRegard = 2;
    /// <summary>The price for being seen in the inner ring without leave, and how often a watchman can add it.</summary>
    public const int InnerRingFine = 10;
    const double InnerRingFineEvery = 60;
    /// <summary>How often two gangs go at each other, in seconds, at the shortest and the longest.</summary>
    const double SkirmishLeast = 240, SkirmishMost = 480;

    readonly Dictionary<string, (Vector3 At, List<Enemy> Crew)> _gangCrews = [];
    readonly List<Enemy> _skirmish = [];
    readonly List<Enemy> _houseCrew = [];
    double _gangTick, _gangRespawn, _nextSkirmish = 120, _skirmishEnds, _finedAt = -999, _turnedBackAt = -999;
    bool _wasOutsideInner = true;
    bool? _innerKept;

    /// <summary>Whether the inner ring's gates are kept (the self-test leaves them open, but for its own test of them).</summary>
    public bool InnerRingKept { get => _innerKept ??= !(_args.ContainsKey("selftest") || _args.ContainsKey("shots")); set => _innerKept = value; }

    /// <summary>Whether the inner ring lets this hero in: the city thinks well of them, or they sit on its council, or serve in its Watch.</summary>
    public bool InnerRingLetsIn => Repute.Town(ReputationBook.Capital) >= InnerRingRegard
        || _city.CouncilOf(CityEconomy.Capital).Heroes.Contains(_player.Company) || _standing.Watch.In;

    /// <summary>Within the inner ring's wall (the Crown too), on the ground of the city, not below it or indoors.</summary>
    static bool InInnerRing(Vector3 at) => new Vector2(at.X, at.Z).Length() < City.InnerRadius - 1.5f && at.Y > -3 && at.Y < 30;

    void TendGangs(double delta)
    {
        if ((_gangTick -= delta) > 0) return;
        _gangTick = 0.25;
        KeepInnerRing();
        TendGangCellar();
        if ((_gangRespawn -= 0.25) <= 0)
        {
            _gangRespawn = 10;
            TendCrews();
            TendGangJob();
        }
        TendSkirmish();
    }

    // ---- the inner ring ----

    void KeepInnerRing()
    {
        var pos = _player.GlobalPosition;
        var inside = _indoors is null && City.Afloat is null && InInnerRing(pos);
        var cameFromOutside = _wasOutsideInner;
        _wasOutsideInner = !inside;
        if (!inside || !InnerRingKept || InnerRingLetsIn || _player.Downed) return;
        // Coming through a gate, past the man on it: turned back.
        foreach (var (key, gap, outside) in new[]
                 {
                     ("inner east gate", new Vector3(City.InnerRadius, 0, 0), new Vector3(68, 0, -2)),
                     ("inner west gate", InnerGap(200, City.InnerRadius), InnerGap(200, 68)),
                 })
        {
            if (!cameFromOutside || new Vector2(pos.X - gap.X, pos.Z - gap.Z).Length() > 14) continue;
            if (_watch.GateGuards(key).Where(g => g.GlobalPosition.DistanceTo(pos) <= 30).MinBy(g => g.GlobalPosition.DistanceTo(pos)) is not { } guard) continue;
            _player.GlobalPosition = outside with { Y = City.FloorAt(outside) + 0.2f };
            _player.Velocity = Vector3.Zero;
            _wasOutsideInner = true;
            if (_clock - _turnedBackAt > 6)
            {
                _turnedBackAt = _clock;
                Sound.Ui("error", -6);
                StoppedAtGate(guard);
            }
            return;
        }
        // In without leave (over the wall, or the gate standing empty): a watchman who sees them puts a price on their head.
        if (_clock - _finedAt < InnerRingFineEvery || !_watch.InnerGuards.Any(g => g.GlobalPosition.DistanceTo(pos) < 16)) return;
        _finedAt = _clock;
        _standing.Wanted(InnerRingFine);
        SyncOutlaw();
        Sound.Ui("error", -4);
        _hud.Toast($"A patrol of the Watch sees you in the inner ring without leave: {InnerRingFine} crowns on your head ({_standing.Bounty} in all). Pay it at the Watch House.", 9);
        _hud.Log($"Seen in the inner ring without leave: {InnerRingFine} crowns on your head.");
        Save();
    }

    /// <summary>
    /// The watch on an inner gateway stops a hero who hasn't leave to go in, and says so to their face: who the inner
    /// ring's for, and (asked) what would get them in. Nothing's taken and nobody's hurt; they're simply not let past.
    /// </summary>
    void StoppedAtGate(Enemy guard)
    {
        var who = guard.Stats.Name;
        var regard = ReputationBook.Number(Repute.Town(ReputationBook.Capital));
        _hud.Log($"Stopped at the inner gate by {who}: not allowed in without leave.");
        if (_hud.Talking) // already in a conversation: a word over it, not another on top
        {
            _hud.Toast($"\"Hold there. You're not allowed in here.\" {who} bars the gateway. The inner ring's for those Tristinwold thinks well of (+{InnerRingRegard:0}; you're {regard}), its council, and the Watch.", 9);
            return;
        }
        _hud.Talk(who, $"\"Hold there.\" {who} steps into the gateway, a hand up, and the other of the watch comes off the wall behind. \"You're not allowed in here. The inner ring's for those the city thinks well of, for its council, and for the Watch. You're none of those. Back the way you came.\"",
            ("What would get me in?", () => _hud.Talk(who, $"\"A good name in Tristinwold: +{InnerRingRegard:0} with the city, and yours stands at {regard}. Do some good out here, where it's needed, and they'll hear of it. Or a seat on the council. Or the Watch's badge: ask at the Watch House, by the east gate. Then I'll stand aside and call you by name.\"",
                ("I'll be back, then.", () => _hud.EndTalk()))),
            ("I'll go.", () => _hud.EndTalk()));
    }

    static Vector3 InnerGap(float degrees, float radius)
    {
        var a = Mathf.DegToRad(degrees);
        return new Vector3(Mathf.Cos(a) * radius, 0, Mathf.Sin(a) * radius);
    }

    // ---- the crews ----

    /// <summary>Each gang's crew, at its house or its camp; one that's been cut down comes back once the hero's well away.</summary>
    void TendCrews()
    {
        SignBarracks();
        var pos = _player.GlobalPosition;
        foreach (var gang in Gangs.All)
        {
            var (house, camp) = City.GangPlaces[gang.Id];
            var home = _city.GangOut(gang.Id) ? camp : house;
            if (pos.DistanceTo(home) > 260) // nobody near to see: nothing there
            {
                if (_gangCrews.Remove(gang.Id, out var gone)) Clear(gone.Crew);
                continue;
            }
            if (_gangCrews.TryGetValue(gang.Id, out var crew))
            {
                crew.Crew.RemoveAll(e => !IsInstanceValid(e) || e.State == EnemyState.Dead);
                if (crew.At.DistanceTo(home) > 1 && crew.Crew.All(e => e.GlobalPosition.DistanceTo(pos) > 60)) { Clear(crew.Crew); _gangCrews.Remove(gang.Id); } // moved out to the camp
                else if (crew.Crew.Count > 0 || pos.DistanceTo(home) < 60) continue;
            }
            _gangCrews[gang.Id] = (home, Crew(gang, home, 3, 4));
        }
    }

    List<Enemy> Crew(Gang gang, Vector3 at, int count, float spread)
    {
        var list = new List<Enemy>();
        for (var i = 0; i < count; i++)
        {
            var spot = at + new Vector3((float)GD.RandRange(-spread, spread), 0, (float)GD.RandRange(-spread, spread)) + Frontward(at) * 6;
            var e = Enemy.Create(Bestiary.Get(gang.Kind), spot with { Y = City.FloorAt(spot) + 0.5f });
            e.Faction = gang.Id;
            e.Roam = 5;
            AddEnemy(e);
            e.Stats.Name = gang.Member;
            e.RefreshPlate();
            list.Add(e);
        }
        return list;
    }

    /// <summary>Out of a house's front door: the way to the city's middle (or, at a camp, just anywhere).</summary>
    static Vector3 Frontward(Vector3 at) => new Vector2(at.X, at.Z).Length() is > 1 and < 110 ? new Vector3(-at.X, 0, -at.Z).Normalized() : Vector3.Zero;

    static void Clear(List<Enemy> crew)
    {
        foreach (var e in crew.Where(IsInstanceValid)) e.QueueFree();
        crew.Clear();
    }

    // ---- the gangs at war ----

    /// <summary>Now and then, while the hero's in the city, two gangs still in it fight in the street between their houses.</summary>
    void TendSkirmish()
    {
        if (_skirmish.Count > 0)
        {
            _skirmish.RemoveAll(e => !IsInstanceValid(e) || e.State == EnemyState.Dead);
            if (_clock > _skirmishEnds && _skirmish.All(e => e.GlobalPosition.DistanceTo(_player.GlobalPosition) > 50)) Clear(_skirmish);
            return;
        }
        if (_clock < _nextSkirmish || !TownWatch.InTristinwold(_player.GlobalPosition)) return;
        _nextSkirmish = _clock + SkirmishLeast + GD.Randf() * (SkirmishMost - SkirmishLeast);
        var here = Gangs.All.Where(g => !_city.GangOut(g.Id)).ToList();
        if (here.Count < 2) return;
        var a = here[(int)(GD.Randi() % here.Count)];
        var b = here.Where(g => g != a).ElementAt((int)(GD.Randi() % (here.Count - 1)));
        Skirmish(a, b);
    }

    /// <summary>Two gangs at it in the street halfway between their houses, three a side.</summary>
    public Vector3 Skirmish(Gang a, Gang b)
    {
        var (ha, hb) = (City.GangPlaces[a.Id].House, City.GangPlaces[b.Id].House);
        var mid = (ha + hb) / 2;
        var spot = new Vector3(mid.X, 0, mid.Z).Normalized() * 80; // out on the ring's street, not in through the inner wall
        var along = (hb - ha).Normalized();
        foreach (var (gang, foe, side) in new[] { (a, b, -1f), (b, a, 1f) })
            foreach (var e in Crew(gang, spot + along * 4 * side, 3, 2))
            {
                (e.Foe, e.Roam) = (foe.Id, 12);
                e.Wander(spot);
                _skirmish.Add(e);
            }
        _skirmishEnds = _clock + 150;
        var near = _player.GlobalPosition.DistanceTo(spot) < 100;
        var words = $"{char.ToUpper(a.Name[0])}{a.Name[1..]} and {b.Name} are at each other in the street, {Direction(_player.GlobalPosition, (spot.X, spot.Z))}. The Watch is staying out of it.";
        if (near) _hud.Toast($"Shouting and steel: {words}", 8);
        _hud.Log(near ? words : $"Word in the streets: {a.Name} and {b.Name} have been fighting in the outer ring.");
        return spot;
    }

    // ---- the Watch's work: a gang house cleared ----

    IEnumerable<(string, Action)> GangTalk(Person person)
    {
        if (person.Npc.Id != WatchCaptain) yield break;
        var w = _standing.Watch;
        if (w.GangJob is { } id && Gangs.Get(id) is { } gang)
        {
            if (_city.GangOut(id) && !w.GangCleared)
                yield return ($"About {gang.House}...", () => { (w.GangJob, w.GangCleared) = (null, false); Say(person, $"Someone beat you to it: {gang.Name} are out, and we've a squad in their house. Good work all the same. Ask me for another."); Save(); });
            else if (w.GangCleared)
                yield return ($"{gang.House} is cleared.", () => GangCleared(person, gang));
            else
                yield return ($"About {gang.House}...", () => Say(person, $"Still standing, is it? {gang.Name} have {gang.House}, {Direction(person.GlobalPosition, (City.GangPlaces[id].House.X, City.GangPlaces[id].House.Z))} of here. Clear the lot of them out of it, and the one who runs it, and come back to me."));
            yield break;
        }
        var left = Gangs.All.Where(g => !_city.GangOut(g.Id)).ToList();
        if (left.Count == 0)
        {
            yield return ("What about the gangs?", () => Say(person, "Gone, every one, out to the camps past the walls. My squads keep their houses now. The outer ring's ours again: thanks to people like you."));
            yield break;
        }
        if (!w.In)
        {
            yield return ("What about the gangs?", () => Say(person, $"They run the outer ring, the west and north of it: {string.Join(", ", left.Select(g => $"{g.Name} out of {g.House}"))}. I've men enough for the docks, the market and the inner ring, and no more. Join the Watch, and I'll send you to clear a house; we'll keep it once it's ours."));
            yield break;
        }
        yield return ("Send me to clear a gang house.", () => StartGangJob(person, left[0]));
    }

    void StartGangJob(Person captain, Gang gang)
    {
        if (_standing.Outlaw) { Say(captain, "With a price on your own head? Pay it first."); return; }
        var w = _standing.Watch;
        (w.GangJob, w.GangCleared) = (gang.Id, false);
        Clear(_houseCrew);
        var house = City.GangPlaces[gang.Id].House;
        Say(captain, $"{gang.House}. {gang.Name} run that part of the ring out of it, and everyone knows it. Go in hard: every one of them, and whoever runs the house. Then come back to me, and I'll put a squad in it.");
        _hud.Toast($"The Watch's work: clear {gang.House} ({Direction(_player.GlobalPosition, (house.X, house.Z))}) of {gang.Name}, and report to Captain Vale.", 10);
        Sound.Ui("quest", -4);
        Save();
    }

    /// <summary>The house's crew for the job, met when the hero gets near it: the one who runs it, and four more. All down, it's cleared.</summary>
    void TendGangJob()
    {
        var w = _standing.Watch;
        if (w.GangJob is not { } id || w.GangCleared || Gangs.Get(id) is not { } gang) return;
        var house = City.GangPlaces[id].House;
        _houseCrew.RemoveAll(e => !IsInstanceValid(e));
        if (_houseCrew.Count == 0)
        {
            if (_player.GlobalPosition.DistanceTo(house) > 90 || _city.GangOut(id)) return;
            _houseCrew.AddRange(Crew(gang, house, 5, 3));
            _houseCrew[0].Crown($"{gang.Member} Boss");
            return;
        }
        if (_houseCrew.Any(e => e.State != EnemyState.Dead)) return;
        _houseCrew.Clear();
        w.GangCleared = true;
        if (_gangCrews.Remove(id, out var crew)) Clear(crew.Crew);
        Sound.Ui("quest");
        _hud.Toast($"{gang.House} is cleared: {gang.Name} have scattered. Report to Captain Vale at the Watch House.", 9);
        Save();
    }

    void GangCleared(Person captain, Gang gang)
    {
        var w = _standing.Watch;
        (w.GangJob, w.GangCleared) = (null, false);
        var first = !_city.GangOut(gang.Id);
        DoCity(CityAction.GangOut(gang.Id));
        _player.Crowns += Gangs.ClearPay;
        _standing.Good(3, $"drove {gang.Name} out of Tristinwold for the Watch");
        WellDone(Gangs.ClearDeed);
        Repute.Helped(WatchCaptain, captain.Npc.Name, $"cleared {gang.House} for the Watch");
        if (first) Spread($"gang_out|{gang.Id}", $"cleared {gang.House} for the Watch and drove {gang.Name} out of the city", false);
        Sound.Ui("coin", -2);
        Say(captain, $"Cleared? Then it's ours. I'll have a squad in {gang.House} by tonight, and {gang.Name} can make what they like of the camps outside the walls. {Gangs.ClearPay} crowns, and the city won't forget it.");
        _hud.Toast($"{gang.Name} are out of Tristinwold, to the refugee camps past the walls: a squad of the Watch keeps {gang.House} now. +{Gangs.ClearPay} crowns.", 10);
        Save();
    }

    /// <summary>The houses taken for the Watch: their signs say so.</summary>
    void SignBarracks()
    {
        foreach (var gang in Gangs.All)
            if (City.GangSigns.TryGetValue(gang.Id, out var sign) && IsInstanceValid(sign))
                sign.Text = _city.GangOut(gang.Id) ? $"Watch Barracks\n(once {gang.House})" : gang.House;
    }

    // ---- for the self-test ----
    public IReadOnlyDictionary<string, (Vector3 At, List<Enemy> Crew)> GangCrewsForTest => _gangCrews;
    public List<Enemy> HouseCrewForTest => _houseCrew;
    public void TendGangsForTest() { _gangRespawn = 0; _gangTick = 0; TendGangs(0.25); }
    public void KeepInnerRingForTest() => KeepInnerRing();
    public IReadOnlyList<Enemy> SkirmishForTest => _skirmish;
    public void SignBarracksForTest() => SignBarracks();
}
