using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// How the Nine Hells take a living soul (see <see cref="Hells"/>). Nobody down there likes the hero (they stand at -5
/// with all of them from the first step), but nobody goes for them: nothing living has ever come IN through the Rift,
/// and the demons don't know what to make of it. They stare, and mutter, and leave the hero be.
///
/// From there it's the hero's to build, and all of it is theirs to take up or leave:
///   - Muster-Captain Vhorr, by the gate, takes anything that will swing a blade into the Regent's legions. A muster
///     is a camp of the Unbowed (a colony risen against the Regent) to put down beside a squad of the legion; each
///     one served pays in Demi-crowns, raises the Hells' regard, and counts toward the next rank.
///   - Tribute left at a demon colony's fire raises it too, once a day at each.
///   - A bare rise on every level is ground for a hold of the hero's own, which fills a strongbox with Demi-crowns.
///   - Skrell sells Demi-crowns for crowns, as well as buying them.
///
/// Or the hero can draw blood. Every demon they put down puts a price on their head in Demi-crowns; the legion
/// strikes them off, the posters go up, every demon in the nine comes for the price, and hunters come down the stairs
/// after it. Brought down, the hero's purse pays what it can toward the price. Skrell can make the rest go away.
/// </summary>
public partial class Main
{
    const string Rebel = "rebel", Legion = "legion";
    /// <summary>Seconds between hunting packs while there's a price on the hero, and the most hunters after them at once.</summary>
    public const double HuntersEvery = 45;
    public const int MostHunters = 6;
    const string CaptainName = "Muster-Captain Vhorr";

    readonly List<Enemy> _hellRebels = [];
    readonly List<Enemy> _hellSquad = [];
    readonly List<Enemy> _hellHunters = [];
    readonly HashSet<Enemy> _hellBlooded = [];
    readonly HashSet<ulong> _hellTallied = [];
    readonly List<Label3D> _hellPosters = [];
    Node3D? _holdBuilt;
    double _huntersIn, _barkIn;
    int _hellDismissals;
    bool _hellHunted, _hellWarned, _musterJoined;
    int _hellSeats;

    static Vector3 HoldSite => Indoors.StageAt + new Vector3(-150, 0, -60);
    static Vector3 RebelSite => Indoors.StageAt + new Vector3(150, 0, 40);
    static Vector3 CaptainSite => Indoors.StageAt + new Vector3(-20, 0, 246);

    /// <summary>Ground kept clear on every level: the bare rise, and where the Unbowed camp.</summary>
    static bool HellSiteNear(Vector3 at, float clear) => Flat2(at, HoldSite) < 22 + clear || Flat2(at, RebelSite) < 22 + clear;

    double HellDanger(bool hard = false) => Northwood.DangerFor(hard
        ? Math.Max(18 + _hellLevel * 2, _player.Hero.Level + 2 + _hellLevel / 2)
        : Math.Max(12 + _hellLevel * 2, _player.Hero.Level + _hellLevel / 2));

    // ---- building it ----

    /// <summary>What a level holds beside its demons: the posters (when there's a price), the muster-captain at the gate, the bare rise or the hero's hold on it, and the Unbowed if there's a muster here.</summary>
    void FurnishHellStanding(Indoors room, int level)
    {
        var book = _standing.Hells;
        _hellRebels.Clear();
        _hellSquad.Clear();
        _hellHunters.Clear();
        _hellBlooded.Clear();
        _hellTallied.Clear();
        _hellPosters.Clear();
        _holdBuilt = null;
        (_hellHunted, _hellDismissals, _hellWarned, _musterJoined) = (Hells.Hunted(book), book.Dismissals, false, false);
        (_huntersIn, _barkIn) = (25, 6);
        _hellPlatoon.Clear();
        (_platoonRaised, _hellSeats) = (false, book.Seats.Count);
        var stage = Indoors.StageAt;
        if (level == 1)
        {
            foreach (var (x, z) in new[] { (-14f, 238f), (14f, 230f), (-24f, 190f), (24f, 160f), (0f, 120f) })
                _hellPosters.Add(Sign3D(room, stage + new Vector3(x, 3.2f, z), "", "#ff6a4a", 30));
            // The muster-captain, chained to his stone by the gate.
            var stone = new StandardMaterial3D { AlbedoColor = new Color("#1a1412"), Roughness = 0.9f };
            Solid(room, new BoxMesh { Size = new Vector3(3.4f, 0.8f, 3.4f) }, stone, CaptainSite + new Vector3(0, 0.4f, -2.6f), new BoxShape3D { Size = new Vector3(3.4f, 0.8f, 3.4f) });
            var captain = Body.For("hell_warden");
            captain.Position = CaptainSite + new Vector3(0, 0.8f, -2.6f);
            room.AddChild(captain);
            room.AddChild(Lairfolk.Placed(Lairfolk.Light("#ff7030", 1.6f, 14, flicker: 0.2f), CaptainSite + new Vector3(0, 5, 0)));
            Sign3D(room, CaptainSite + new Vector3(0, 6.4f, -2.6f), $"{CaptainName}\n(the Regent's legions: any blade taken)", "#ffb080", 30);
        }
        else
            foreach (var z in new[] { 190f, 120f })
                _hellPosters.Add(Sign3D(room, stage + new Vector3(z > 150 ? -12 : 12, 3.2f, z), "", "#ff6a4a", 30));
        RefreshPosters();
        BuildHoldSite(room);
        if (book.Muster is { Done: false } m && m.Level == level) RaiseRebels(room);
    }

    void RefreshPosters()
    {
        var book = _standing.Hells;
        foreach (var p in _hellPosters.Where(IsInstanceValid))
            (p.Visible, p.Text) = (Hells.Hunted(book), $"WANTED\n{_player.Company}\n{Hells.Bounty(book):N0} Demi-crowns");
    }

    /// <summary>The bare rise off the road: a cairn and a word, or the hero's hold if they've raised one on this level.</summary>
    void BuildHoldSite(Indoors room)
    {
        if (_holdBuilt is { } old && IsInstanceValid(old)) old.QueueFree();
        var site = _holdBuilt = new Node3D { Name = "HoldSite", Position = HoldSite };
        room.AddChild(site);
        var l = Hells.Level(_hellLevel);
        var rock = new StandardMaterial3D { AlbedoColor = new Color(l.Floor).Darkened(0.3f), Roughness = 1 };
        if (Hells.HoldOn(_standing.Hells, _hellLevel) is not { } hold)
        {
            for (var k = 0; k < 5; k++)
                site.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f - k * 0.25f, 0.5f, 1.4f - k * 0.2f) }, MaterialOverride = rock, Position = new Vector3(0, 0.25f + k * 0.5f, 0), RotationDegrees = new Vector3(0, k * 31, 0) });
            site.AddChild(new Label3D { Text = "A bare rise\n(ground for a hold of your own)", Position = new Vector3(0, 5, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 36, OutlineSize = 8, PixelSize = 0.02f, Modulate = new Color("#d8c8b0") });
            return;
        }
        // The hero's own: huts in a ring like any colony's, but under their colours, with a strongbox by the fire and imps who've thrown in with them.
        var wall = new StandardMaterial3D { AlbedoColor = new Color("#26222c"), Roughness = 0.95f };
        var roof = new StandardMaterial3D { AlbedoColor = new Color("#2a4a8a"), Roughness = 0.8f };
        var cloth = new StandardMaterial3D { AlbedoColor = new Color("#3a6ad0"), Roughness = 0.9f, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        for (var k = 0; k < 6; k++)
        {
            var a = k * Mathf.Tau / 6 + 0.26f;
            var (w, h) = (5f + k % 3, 3.4f + k % 2);
            var hut = new StaticBody3D { Position = new Vector3(Mathf.Cos(a) * 13, h / 2, Mathf.Sin(a) * 13), Rotation = new Vector3(0, -a, 0) };
            hut.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(w, h, w) }, MaterialOverride = wall });
            hut.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = w * 0.78f, Height = h * 1.3f, RadialSegments = 4 }, MaterialOverride = roof, Position = Vector3.Up * (h / 2 + h * 0.65f), RotationDegrees = new Vector3(0, 45, 0) });
            hut.AddChild(new CollisionShape3D { Shape = new BoxShape3D { Size = new Vector3(w, h, w) } });
            site.AddChild(hut);
        }
        site.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 1.2f, BottomRadius = 0.8f, Height = 1.2f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#1a1210"), Metallic = 0.5f }, Position = Vector3.Up * 0.6f });
        site.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 1, Height = 1.4f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#70a0ff"), EmissionEnabled = true, Emission = new Color("#5080ff"), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, Position = Vector3.Up * 1.5f });
        site.AddChild(Lairfolk.Placed(Lairfolk.Light("#7090ff", 2, 30, flicker: 0.25f), Vector3.Up * 4));
        // The banner, and the strongbox.
        site.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0.12f, BottomRadius = 0.16f, Height = 12 }, MaterialOverride = wall, Position = new Vector3(4, 6, 2) });
        site.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.06f, 4.2f, 2.6f) }, MaterialOverride = cloth, Position = new Vector3(4, 9.6f, 3.4f) });
        site.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.6f, 0.9f, 1f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#22304a"), Roughness = 0.8f }, Position = new Vector3(0, 0.45f, -3.5f) });
        site.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(1.7f, 0.12f, 1.1f) }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#c89a40"), Metallic = 0.8f }, Position = new Vector3(0, 0.95f, -3.5f) });
        foreach (var (x, z, turn) in new[] { (-4f, 3f, 40f), (5f, -2f, 200f), (-2f, -6f, 120f) })
        {
            var imp = Body.For("imp");
            (imp.Position, imp.RotationDegrees) = (new Vector3(x, 0, z), new Vector3(0, turn, 0));
            site.AddChild(imp);
        }
        site.AddChild(new Label3D { Text = $"{hold.Name}\n({_player.Company}'s hold)", Position = new Vector3(0, 13.5f, 0), Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 60, OutlineSize = 10, PixelSize = 0.02f, Modulate = new Color("#a8c8ff") });
    }

    /// <summary>The Unbowed, camped off the road on the level a muster sends the hero to, and the legion's squad waiting short of them.</summary>
    void RaiseRebels(Indoors room)
    {
        if (_hellRebels.Count > 0) return;
        var l = Hells.Level(_hellLevel);
        var rng = new Rng((ulong)(0x4EBE1 + _hellLevel * 131 + _standing.Hells.Musters * 17));
        var camp = RebelSite;
        var hide = new StandardMaterial3D { AlbedoColor = new Color("#4a3a2a"), Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        for (var k = 0; k < 4; k++)
        {
            var a = k * Mathf.Tau / 4 + 0.5f;
            room.AddChild(new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 0, BottomRadius = 2.6f, Height = 3.6f, RadialSegments = 5 }, MaterialOverride = hide, Position = camp + new Vector3(Mathf.Cos(a) * 9, 1.8f, Mathf.Sin(a) * 9) });
        }
        room.AddChild(new MeshInstance3D { Mesh = new SphereMesh { Radius = 0.9f, Height = 1.3f }, MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("#b0ff70"), EmissionEnabled = true, Emission = new Color("#80ff40"), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded }, Position = camp + Vector3.Up * 0.8f });
        room.AddChild(Lairfolk.Placed(Lairfolk.Light("#90ff60", 2, 30, flicker: 0.3f), camp + Vector3.Up * 4));
        Sign3D(room, camp + new Vector3(0, 9, 0), "The Unbowed\n(risen against the Regent)", "#b0ff80", 44);
        var danger = HellDanger();
        var count = 5 + _hellLevel / 2;
        for (var i = 0; i < count; i++)
        {
            var kind = i == 0 ? "demon_grunt" : l.Kinds[rng.Next(l.Kinds.Count)];
            var e = Enemy.Create(Bestiary.Get(kind), camp + new Vector3(rng.Next(14) - 7, 0.4f, rng.Next(14) - 7), danger);
            (e.Faction, e.Roam) = (Rebel, 8);
            e.Stats.Name = i == 0 ? "Chief of the Unbowed" : $"Unbowed {e.Kind.Name}";
            AddEnemy(e);
            e.RefreshPlate();
            _hellRebels.Add(e);
        }
        // A captain brings their own platoon to it. Anyone else finds the legion's own waiting on the road side of the
        // camp for whoever was sent: they go in when the hero comes up.
        if (Hells.Captain(_standing.Hells) && _standing.Hells.PlatoonOut) return;
        var toRoad = (Indoors.StageAt - camp) with { Y = 0 };
        var wait = camp + toRoad.Normalized() * 46;
        foreach (var (kind, dx) in new[] { ("demon_grunt", -3f), ("hellhound", 0f), ("demon_grunt", 3f) })
        {
            var e = Enemy.Create(Bestiary.Get(kind), wait + new Vector3(0, 0.4f, dx), danger);
            (e.Faction, e.Roam, e.Kin, e.Peaceable) = (Legion, 3, true, true);
            e.Stats.Name = $"Legion {e.Kind.Name}";
            AddEnemy(e);
            e.RefreshPlate();
            _hellSquad.Add(e);
        }
    }

    // ---- what the hero can do about it ----

    /// <summary>The muster-captain, the bare rise or the hero's hold, and the fire of a demon colony.</summary>
    (string Verb, Action Act)? HellStandingAction(Vector3 pos)
    {
        var book = _standing.Hells;
        if (_hellLevel == 1 && Flat2(pos, CaptainSite) < 4.5f) return ($"speak to {CaptainName}", CaptainTalk);
        if (Flat2(pos, HoldSite) < 6)
            return Hells.HoldOn(book, _hellLevel) is { } hold ? ($"see to your hold, {hold.Name}", HoldTalk) : ("look over the bare rise", HoldSiteTalk);
        foreach (var c in _hellColonies)
            if (Flat2(pos, c.At) < 4 && Flat2(pos, c.At) < Flat2(pos, c.Coffer) && !Hells.Hunted(book)
                && c.Folk.Any(e => IsInstanceValid(e) && e.State != EnemyState.Dead))
                return (Hells.Seated(book, Hells.ColonyId(_hellLevel, c.Index)) ? $"sit at the council fire of {c.Name}" : $"leave tribute at {c.Name}'s fire", () => TributeTalk(c));
        return null;
    }

    void CaptainTalk()
    {
        var book = _standing.Hells;
        var ways = new List<(string, Action)>();
        string says;
        if (Hells.Hunted(book))
        {
            says = $"He looks at you the way a butcher looks at a side of meat, and rattles the chain that keeps him at his stone. \"{Hells.Bounty(book):N0} Demi-crowns, walking about. If I could leave this post I'd have it myself. Get that price off you before you talk to me about anything.\"";
        }
        else if (!Hells.Sworn(book))
        {
            says = book.Dismissals > 0
                ? "\"You again. You were struck off for spilling our blood, and now the price is paid you want the brand back. The line always wants fodder. You'd start at the front of it, like the first time.\""
                : "\"So it's true. A living one, walked in through the Rift. Nobody down here knows what you are, and nobody likes it. I don't have to like you. The Unbowed have risen against the Regent in all nine, and the line wants anything that will swing a blade. Take the brand, do as you're told, and you'll be paid in Demi-crowns. They might even stop staring.\"";
            ways.Add(("Take the brand. (join the Regent's legions)", Enlist));
            ways.Add(("What would I be fighting?", () => _hud.Talk(CaptainName, "\"Our own. Colonies that have stopped sending the Regent his tithe and call themselves the Unbowed. I send you to a camp of them with a few of the legion; you put it down; you come back here and I pay you. Two musters and you're a legionary, five a hellblade, nine a warden. Spill the blood of anything that ISN'T Unbowed and you're struck off, with a price on you.\"", ("Back.", CaptainTalk))));
        }
        else if (book.Muster is { Done: true } done)
        {
            says = $"\"The camp on {Hells.Level(done.Level).Name}. I heard. Well?\"";
            ways.Add(($"It's done. (report: {Hells.MusterPay(book, done.Level):N0} Demi-crowns)", ReportMuster));
        }
        else if (book.Muster is { } open)
        {
            says = $"\"What are you doing here? The Unbowed are camped on {Hells.Level(open.Level).Name}, the {Ordinal(open.Level)}, off the road to the east. The legion's blades are waiting there for you. Go.\"";
        }
        else
        {
            var at = Hells.MusterLevel(book);
            says = $"\"{Capitalised(Hells.RankTitle(book.Rank))}. {Hells.NextStep(book)} There's a camp of the Unbowed on {Hells.Level(at).Name}{(at == 1 ? ", right here at the gate" : $", the {Ordinal(at)}")}.\"";
            ways.Add(($"Send me. (a muster on {Hells.Level(at).Name}: {Hells.MusterPay(book, at):N0} Demi-crowns)", TakeMuster));
        }
        if (Hells.Sworn(book))
        {
            ways.AddRange(LegionWays(book));
            ways.Add(("How do I stand down here?", () => _hud.Talk(CaptainName, $"\"With the legion: {Hells.RankTitle(book.Rank)}, {book.Musters} muster{(book.Musters == 1 ? "" : "s")} served. {Hells.NextStep(book)} With everything else in the nine: {Hells.Standing(book)}.\"", ("Back.", CaptainTalk))));
            ways.Add(("Burn the brand off. (leave the legions)", () => _hud.Talk(CaptainName, "\"Deserters aren't hunted. They're remembered. Sure?\"", ("Burn it off.", LeaveLegion), ("No.", CaptainTalk))));
        }
        ways.Add(("Leave him.", _hud.EndTalk));
        _hud.Talk(CaptainName, says, [.. ways]);
    }

    void Enlist()
    {
        var book = _standing.Hells;
        _hud.EndTalk();
        if (!Hells.Enlist(book)) { Sound.Ui("error"); _hud.Toast($"The legions won't have you: {Hells.WhyNotLegion(book)}.", 6); return; }
        Sound.Ui("quest");
        _hud.Banner("THE BRAND", "Vhorr puts the iron to the back of your hand, and it doesn't hurt as much as it should. You're fodder of the Regent's legions. Ask him where you're sent.", 8);
        _hud.Log("Took the brand: fodder of the Regent's legions.");
        Save();
    }

    void LeaveLegion()
    {
        var book = _standing.Hells;
        _hud.EndTalk();
        if (!Hells.LeaveLegion(book)) return;
        DismissPlatoon();
        TurnSquad();
        _hud.Toast($"The brand comes off with a hot knife. You're no part of the legions, and they'll remember it: {Hells.Standing(book)}.", 8);
        Save();
    }

    void TakeMuster()
    {
        var book = _standing.Hells;
        _hud.EndTalk();
        if (Hells.TakeMuster(book) is not { } m) return;
        Sound.Ui("quest", -4);
        var here = m.Level == _hellLevel;
        _hud.Toast($"A muster: the Unbowed are camped on {Hells.Level(m.Level).Name}{(here ? ", off the road to the east" : $", the {Ordinal(m.Level)}: take the stairs down, and look east of the road")}. A few of the legion are waiting short of the camp. Put it down and come back to Vhorr.", 12);
        if (here && _indoors is { } room) RaiseRebels(room);
        Save();
    }

    void ReportMuster()
    {
        var book = _standing.Hells;
        _hud.EndTalk();
        var (pay, promoted) = Hells.Report(book);
        if (pay == 0) return;
        Sound.Ui("coin");
        GainXp(120 + 20 * _player.Hero.Level);
        if (promoted is { } rank)
            _hud.Banner(rank == LegionRank.Captain ? "A CAPTAIN OF THE LEGIONS" : rank == LegionRank.Warden ? "A WARDEN OF THE HELLS" : "RAISED IN THE LEGION", rank == LegionRank.Captain
                ? $"Vhorr counts out {pay:N0} Demi-crowns and, for once, stands up. You're {Hells.RankTitle(rank)}: a platoon of six is yours (ask him to form it up), and the raids on the land above are yours to lead."
                : $"Vhorr counts out {pay:N0} Demi-crowns and marks the roll: you're {Hells.RankTitle(rank)} now. {Capitalised(Hells.Standing(book))}.", 10);
        else
            _hud.Toast($"Vhorr counts out {pay:N0} Demi-crowns. \"{Hells.NextStep(book)}\" Word of it goes round: you're {Hells.Standing(book)}.", 9);
        _hud.Log($"A muster served for the legions: {pay:N0} Demi-crowns.");
        Save();
    }

    void TributeTalk(HellColony c)
    {
        var book = _standing.Hells;
        var id = Hells.ColonyId(_hellLevel, c.Index);
        var seated = Hells.Seated(book, id);
        var council = Hells.Council(_hellLevel, c.Index);
        var ways = new List<(string, Action)>();
        var noTribute = Hells.WhyNoTribute(book, id, _city.Day);
        if (noTribute is null)
            ways.Add((seated ? "Have the council speak for you. (once a day)" : $"Put {Hells.TributeCost:N0} Demi-crowns in the fire", () =>
            {
                _hud.EndTalk();
                if (!Hells.GiveTribute(book, id, _city.Day)) return;
                Sound.Ui("coin", -4);
                _hud.Toast(seated ? $"The council of {c.Name} speaks for you. You're {Hells.Standing(book)}." : $"The coins go black and run. Something in {c.Name} grunts, not unkindly. You're {Hells.Standing(book)}.", 7);
                Save();
            }));
        if (seated)
        {
            var owed = Hells.SeatOwed(book, _hellLevel, c.Index, _city.Day);
            if (owed > 0) ways.Add(($"Draw your share of the tithe ({owed:N0} Demi-crowns)", () => DrawHellSeat(c)));
        }
        else ways.Add(("Ask for a seat on the council.", () => AskHellSeat(c)));
        ways.Add(("Step back.", _hud.EndTalk));
        var says = seated
            ? $"Your place at the fire of {c.Name} is kept, between {council[0]} and {council[2]}. A seat here is a twentieth of the colony's tithe, {Hells.SeatShare(_hellLevel, c.Index):N0} Demi-crowns a day, kept by for you up to {Hells.SeatDays} days; and once a day the council will speak for you in the Hells, for nothing."
            : $"Every colony keeps a fire, and its council sits round it: {council[0]}, {council[1]} and {council[2]}, here. What's put in the fire is the colony's. The demons of {c.Name} watch to see what you'll do. Tribute is {Hells.TributeCost:N0} Demi-crowns, once a day, and they'll think a little better of you for it (you're {Hells.Standing(book)}; you have {book.Demi:N0}). A seat at the fire costs more than coin: one of your own, an apprentice or a squire, given to it.";
        if (noTribute is not null) says += $"\n\n{noTribute}";
        _hud.Talk($"The fire of {c.Name}", says, [.. ways]);
    }

    /// <summary>The hero's apprentices and squires who are with them, and so can be given to a fire: living ones, not off keeping shop, on watch or at sea.</summary>
    List<Bond> ToGiveToTheFire() => [.. _bonds.Where(b => PartyRules.Living(b) && b.Following && b.Keeps is null && b.Posted is null && b.Sails is null)];

    /// <summary>
    /// Asking a colony's council for a seat: the Hells have to think well of the hero, and the seat is paid for with one
    /// of their own. An apprentice or a squire goes into the colony's fire, and comes out of it a demon, new-made, that
    /// serves the hero from then on.
    /// </summary>
    void AskHellSeat(HellColony c)
    {
        var book = _standing.Hells;
        var id = Hells.ColonyId(_hellLevel, c.Index);
        var elder = Hells.Council(_hellLevel, c.Index)[0];
        var mine = ToGiveToTheFire();
        if (Hells.WhyNoSeat(book, id, mine.Count) is { } why)
        {
            _hud.Talk($"{elder}, of the council of {c.Name}", $"\"A living thing, at our fire?\" {elder} doesn't laugh. Nothing here does. \"{why}\"", ("Step back.", _hud.EndTalk));
            return;
        }
        var ways = mine.Select(b => ($"Give {b.Name} to the fire", (Action)(() => GiveToTheFire(c, b)))).ToList();
        ways.Add(("Step back.", _hud.EndTalk));
        _hud.Talk($"{elder}, of the council of {c.Name}",
            $"\"A seat is paid for in the living,\" says {elder}. \"One of yours, into our fire. What walks out of it is ours in the making and yours in the keeping: a demon, new and small, that answers to the name it had and does as you say.\" Whoever you give is your apprentice no longer; what they carried comes back to you.",
            [.. ways]);
    }

    /// <summary>One of the hero's own into a colony's fire, for a seat at it: they come out an imp of the first level, in the hero's service.</summary>
    void GiveToTheFire(HellColony c, Bond given)
    {
        var book = _standing.Hells;
        var id = Hells.ColonyId(_hellLevel, c.Index);
        var elder = Hells.Council(_hellLevel, c.Index)[0];
        _hud.EndTalk();
        if (!_bonds.Contains(given) || !PartyRules.Living(given) || !Hells.TakeSeat(book, id, _city.Day)) return;
        _hellSeats = book.Seats.Count;
        var was = given.Role == BondRole.Squire ? "squire" : "apprentice";
        var at = BodyOf(given)?.GlobalPosition ?? _player.GlobalPosition + new Vector3(1.5f, 0, 1.5f);
        foreach (var slot in given.Gear.Keys.ToList()) Kit.TakeBack(given, _player.Pack, slot); // what the hero gave them, back to the hero
        if (BodyOf(given) is { } body) { _companions.Remove(body); body.QueueFree(); }
        (given.Role, given.KindId, given.Level, given.Xp, given.Trains, given.Health, given.Fed, given.Renamed) = (BondRole.Pet, Hells.FireBorn, 1, 0, null, 1, 100, true);
        given.Following = MayFollow(given);
        if (given.Following) BringCompanion(given, at);
        Effects.Burst(this, at + Vector3.Up, DamageKind.Fire, 2.2f);
        Sound.Ui("quest");
        if (c.Sign is { } sign && IsInstanceValid(sign)) sign.Text = ColonySign(c);
        _hud.Banner("A SEAT AT THE FIRE", $"{given.Name} walks into the fire of {c.Name}, and what walks out is an imp that still answers to the name. It's yours{(given.Following ? "" : $", and waits at {WaitsAt}")}. {elder} moves along the stone: a share of the colony's tithe is yours each day, and the council speaks for you. Draw blood down here, and the seat's gone.", 12);
        _hud.Log($"{given.Name}, your {was}, given to the fire of {c.Name} for a seat on its council, on {Hells.Level(_hellLevel).Name}: a demon of the first level now, and yours.");
        Save();
    }

    void DrawHellSeat(HellColony c)
    {
        _hud.EndTalk();
        var got = Hells.DrawSeat(_standing.Hells, _hellLevel, c.Index, _city.Day);
        if (got <= 0) return;
        Sound.Ui("coin");
        _hud.Toast($"Your share from the council of {c.Name}: {got:N0} Demi-crowns.", 6);
        Save();
    }

    /// <summary>What stands over a colony: its name, and what the hero is to it.</summary>
    string ColonySign(HellColony c)
    {
        var id = Hells.ColonyId(_hellLevel, c.Index);
        return _standing.Hells.Sacked.Contains(id) ? $"{c.Name}\n(its coffers emptied)"
            : Hells.Seated(_standing.Hells, id) ? $"{c.Name}\n({_player.Company} sits on its council)" : c.Name;
    }

    void HoldSiteTalk()
    {
        var book = _standing.Hells;
        var l = Hells.Level(_hellLevel);
        var cost = Hells.HoldCost(_hellLevel, book.Regard);
        var ways = new List<(string, Action)>();
        var why = Hells.WhyNoHold(book, _hellLevel);
        if (why is null) ways.Add(($"Raise a hold here ({cost:N0} Demi-crowns)", RaiseHold));
        ways.Add(("Not now.", _hud.EndTalk));
        _hud.Talk("The bare rise", $"A shelf of rock off the road on {l.Name}, with nobody's mark on it. Ground like this can be bought down here by anyone with the coin, even you: {cost:N0} Demi-crowns for the ground and the building of it{(book.Regard < -0.5 ? " (more than a demon would pay: they don't like you)" : book.Regard > 0.5 ? " (less than a stranger would pay)" : "")}. "
            + $"A hold here would take in about {Hells.HoldTakings(new HellHold { Level = _hellLevel }, book.Regard, 1):N0} Demi-crowns a day as you stand now, and more as they come to think better of you."
            + (why is null ? "" : $"\n\n{why}"), [.. ways]);
    }

    void RaiseHold()
    {
        var book = _standing.Hells;
        _hud.EndTalk();
        if (Hells.FoundHold(book, _hellLevel, _player.Company, _city.Day) is not { } hold) { Sound.Ui("error"); _hud.Toast(Hells.WhyNoHold(book, _hellLevel) ?? "Not here.", 6); return; }
        if (_indoors is { } room) BuildHoldSite(room);
        Sound.Ui("quest");
        _hud.Banner("A HOLD IN THE HELLS", $"{hold.Name}, on {Hells.Level(_hellLevel).Name}: yours. Imps who'd sooner serve a stranger than their own have moved in already. Its strongbox fills by the day.", 9);
        _hud.Log($"Raised {hold.Name}, a hold of your own on {Hells.Level(_hellLevel).Name}.");
        Save();
    }

    void HoldTalk()
    {
        var book = _standing.Hells;
        if (Hells.HoldOn(book, _hellLevel) is not { } hold) return;
        var waiting = Hells.HoldTakings(hold, book.Regard, _city.Day);
        var ways = new List<(string, Action)>();
        string says;
        if (Hells.Hunted(book))
            says = $"The imps won't meet your eye. There's a warden's seal in black wax on the strongbox: nothing comes out of {hold.Name} while there's a price on its owner. {waiting:N0} Demi-crowns sit in it.";
        else
        {
            says = $"{hold.Name}, your hold on {Hells.Level(_hellLevel).Name}. An imp with a tally-stick tells you what's come in: {waiting:N0} Demi-crowns in the strongbox ({Hells.HoldTakings(hold, book.Regard, hold.Collected + 1):N0} a day, as the Hells think of you now: {Hells.Standing(book)}). It keeps {Hells.HoldDays} days' worth and no more.";
            if (waiting > 0) ways.Add(($"Empty the strongbox ({waiting:N0} Demi-crowns)", () =>
            {
                _hud.EndTalk();
                var got = Hells.CollectHold(book, hold, _city.Day);
                if (got <= 0) return;
                Sound.Ui("coin");
                _hud.Toast($"{got:N0} Demi-crowns out of {hold.Name}'s strongbox.", 6);
                Save();
            }));
        }
        // A chest of the hero's own beside the strongbox, as at any place that's theirs (under the same seal while there's a price on them).
        if (!Hells.Hunted(book)) ways.Add(("Open your chest here.", () => OpenChest(HeroChests.HoldPlace(hold.Level), HoldTalk)));
        ways.Add(("Leave them to it.", _hud.EndTalk));
        _hud.Talk(hold.Name, says, [.. ways]);
    }

    /// <summary>What Skrell offers beside changing Demi-crowns for crowns: Demi-crowns for crowns, and a price made to go away.</summary>
    IEnumerable<(string, Action)> TurncoatExtras()
    {
        var book = _standing.Hells;
        if (Hells.Hunted(book))
        {
            var cost = Hells.BloodPrice(book);
            yield return book.Demi >= cost
                ? ($"Make the price on me go away ({cost:N0} Demi-crowns: the price, and his fifth)", PayBloodPrice)
                : ($"What would it take to make the price on me go away?", () => _hud.Talk("Skrell the Turncoat", $"\"I know a clerk. {Hells.Bounty(book):N0} for the price, a fifth on top for him and me: {cost:N0} Demi-crowns, and the posters come down. You've {book.Demi:N0}. I sell them, if you've crowns.\"", ("Back.", TurncoatTalk)));
        }
        foreach (var crowns in new[] { 100, 1_000, 10_000 })
            if (_player.Crowns >= crowns)
                yield return ($"Buy {(long)crowns * Hells.DemiForCrown:N0} Demi-crowns for {crowns:N0} crowns", () => BuyDemi(crowns));
    }

    void BuyDemi(int crowns)
    {
        if (_player.Crowns < crowns) return;
        _player.Crowns -= crowns;
        _standing.Hells.Demi += (long)crowns * Hells.DemiForCrown;
        Sound.Ui("coin", -4);
        _hud.EndTalk();
        _hud.Toast($"Skrell weighs your crowns and pushes over {(long)crowns * Hells.DemiForCrown:N0} Demi-crowns. \"{Hells.DemiForCrown} to the crown, selling. {Hells.DemiPerCrown} buying. That's how I eat.\"", 7);
        Save();
    }

    void PayBloodPrice()
    {
        var book = _standing.Hells;
        _hud.EndTalk();
        if (Hells.PayBloodPrice(book) is not { } cost) { Sound.Ui("error"); return; }
        Sound.Ui("coin");
        _hud.Toast($"Skrell takes {cost:N0} Demi-crowns and is gone a while. When he comes back the posters are down. \"Paid. They still don't like you.\"", 9);
        HellsMood();
        Save();
    }

    // ---- blood ----

    /// <summary>The hero has struck a demon that was leaving them alone: its colony stands with it, and they're told what killing it will mean.</summary>
    void HellBlooded(Enemy e)
    {
        _hellBlooded.Add(e);
        if (_hellHunted) return;
        if (_hellColonies.FirstOrDefault(c => c.Folk.Contains(e)) is { } colony)
            foreach (var f in colony.Folk.Where(f => IsInstanceValid(f) && f != e && f.State == EnemyState.Idle)) f.Provoke(_player);
        if (_hellWarned) return;
        _hellWarned = true;
        _hud.Warn("You've drawn blood. Kill it, and there's a price on your head.");
        _hud.Log("You've drawn blood in the Hells. Nothing down here was going for you. Put one of them down and there'll be a price on your head, in Demi-crowns, and every demon in the nine after it.");
    }

    /// <summary>The level catches up with what the hero is to it now: hunted or left alone, on the legion's rolls or struck off them.</summary>
    /// <param name="quiet">Something bigger is on the screen already (the Regent's fall): no banner for the price.</param>
    void HellsMood(bool quiet = false)
    {
        if (_indoors is not { Kind: HellsKind }) return;
        var book = _standing.Hells;
        if (book.Dismissals > _hellDismissals)
        {
            _hellDismissals = book.Dismissals;
            TurnSquad();
            _hud.Warn("That was the legion's blood. You're struck off its rolls.");
            _hud.Log("That was the legion's blood. You're struck off the rolls, and the brand on your hand goes cold.");
        }
        if (book.Seats.Count < _hellSeats)
        {
            _hud.Warn("Every council in the nine strikes your name from its fire.");
            foreach (var c in _hellColonies) if (c.Sign is { } sign && IsInstanceValid(sign)) sign.Text = ColonySign(c);
        }
        _hellSeats = book.Seats.Count;
        var hunted = Hells.Hunted(book);
        RefreshPosters();
        if (hunted == _hellHunted) return;
        _hellHunted = hunted;
        foreach (var e in _hellFoes.Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead))
        {
            e.Peaceable = !hunted;
            if (!hunted) e.StandDown();
        }
        if (hunted)
        {
            _huntersIn = 30;
            if (quiet) return;
            Sound.Ui("error", -4);
            _hud.Banner("A PRICE ON YOUR HEAD", $"{Hells.Bounty(book):N0} Demi-crowns, and more for every demon you put down. The word goes through the nine like fire through straw: every one of them is after it now, and the hunters are coming.", 9);
        }
        else
            _hud.Toast("The price on you is settled. The demons lower their claws.", 8);
    }

    /// <summary>The legion's squad, when the hero stops being one of theirs: no kin of the hero's, and the muster's off.</summary>
    void TurnSquad()
    {
        foreach (var e in _hellSquad.Concat(_hellPlatoon).Where(e => IsInstanceValid(e) && e.State != EnemyState.Dead))
        {
            (e.Leader, e.Kin, e.Faction, e.Foe, e.Peaceable) = (null, false, Hell, null, !Hells.Hunted(_standing.Hells));
            e.Struck = (_, _, _, _) => HellBlooded(e);
            e.RefreshPlate();
            _hellFoes.Add(e);
        }
        _hellSquad.Clear();
        _hellPlatoon.Clear();
    }

    /// <summary>The hero brought down in the Hells with a price on them: whoever did it goes through their purse for it.</summary>
    void HellsCollects()
    {
        if (_indoors is not { Kind: HellsKind }) return;
        var book = _standing.Hells;
        if (!Hells.Hunted(book)) return;
        var took = Hells.Collected(book);
        _hud.Warn(took > 0 ? $"They took {took:N0} Demi-crowns off you toward the price." : "They found no Demi-crowns on you. The price stands.");
        if (took > 0)
            _hud.Log(Hells.Hunted(book)
                ? $"They go through your purse while you're down: {took:N0} Demi-crowns toward the price. There's still {Hells.Bounty(book):N0} on you."
                : $"They go through your purse while you're down: {took:N0} Demi-crowns, and that's the price paid. They've no more quarrel with you.");
        else
            _hud.Log($"They go through your purse while you're down and find no Demi-crowns in it. The {Hells.Bounty(book):N0} is still on you.");
        Callable.From(Save).CallDeferred();
    }

    // ---- living with it, twice a second ----

    void TendHellStanding(double step)
    {
        var book = _standing.Hells;
        var pos = _player.GlobalPosition;
        // What the company finished off after the hero struck it is the hero's doing too.
        foreach (var e in _hellBlooded.Where(e => IsInstanceValid(e) && e.State == EnemyState.Dead && !_hellTallied.Contains(e.GetInstanceId())).ToList()) HellSlain(e);
        _hellBlooded.RemoveWhere(e => !IsInstanceValid(e) || e.State == EnemyState.Dead);
        HellsMood();

        // A muster: the legion's blades go in when the hero comes up, and it's done when the last of the Unbowed is down.
        _hellRebels.RemoveAll(e => !IsInstanceValid(e));
        _hellSquad.RemoveAll(e => !IsInstanceValid(e));
        // A captain's platoon: at their back on every level while it's formed up, and at full strength again on each.
        _hellPlatoon.RemoveAll(e => !IsInstanceValid(e));
        if (Hells.Captain(book) && book.PlatoonOut && !_platoonRaised && !_player.Downed)
        {
            _platoonRaised = true;
            RaisePlatoon(pos, HellDanger(), Legion, surface: false);
        }
        if (book.Muster is { Done: false } m && m.Level == _hellLevel)
        {
            if (!_musterJoined && (_hellSquad.Count > 0 || PlatoonUp) && Flat2(pos, RebelSite) < 80)
            {
                _musterJoined = true;
                var led = _hellSquad.Count == 0;
                foreach (var e in _hellSquad) e.Foe = Rebel;
                foreach (var e in _hellRebels)
                {
                    e.Foe = Legion;
                    if (led) e.Provoke(_player); // a captain's platoon fights what comes at its captain: and the Unbowed do
                }
                _hud.Toast(led ? "The Unbowed see a captain's brand, and come out at you." : "The legion's blades see the brand on your hand, and go in.", 6);
            }
            if (_hellRebels.Count > 0 && _hellRebels.All(e => e.State == EnemyState.Dead) || (_hellRebels.Count == 0 && _musterJoined))
            {
                m.Done = true;
                foreach (var e in _hellSquad) e.Foe = null;
                Sound.Ui("quest");
                _hud.Banner("THE UNBOWED ARE BROKEN", $"The camp on {Hells.Level(_hellLevel).Name} is put down. Report to {CaptainName} at the gate for your pay.", 8);
                Save();
            }
        }

        // Hunters, while there's a price: a pack down the nearer stairs every so often, after the Demi-crowns.
        _hellHunters.RemoveAll(e => !IsInstanceValid(e) || e.State == EnemyState.Dead);
        if (_hellHunted && !_player.Downed)
        {
            foreach (var e in _hellHunters.Where(e => e.State == EnemyState.Idle)) e.Provoke(_player);
            if ((_huntersIn -= step) <= 0 && _indoors is { } room)
            {
                _huntersIn = HuntersEvery;
                SendHunters(room);
            }
        }

        // And while there isn't: they stare, and say so.
        if (!_hellHunted && !_player.Downed && (_barkIn -= step) <= 0 && !_hud.Talking)
        {
            var near = _hellFoes.Where(e => IsInstanceValid(e) && e.State == EnemyState.Idle && e.Peaceable && Flat2(e.GlobalPosition, pos) < 16).MinBy(e => Flat2(e.GlobalPosition, pos));
            if (near is null) _barkIn = 2;
            else
            {
                _barkIn = 40 + GD.Randf() * 30;
                _hud.Toast(HellBark(book, near), 6);
            }
        }
    }

    /// <summary>A pack of hunters: more of them the higher the price, with a warden once it's worth a warden's while.</summary>
    void SendHunters(Indoors room)
    {
        var book = _standing.Hells;
        var price = Hells.Bounty(book);
        var pack = price < 5_000 ? 2 : price < 50_000 ? 3 : price < 500_000 ? 4 : 5;
        pack = Math.Min(pack, MostHunters - _hellHunters.Count);
        if (pack <= 0) return;
        var pos = _player.GlobalPosition;
        var up = room.WayOut + new Vector3(0, 0, -10);
        var down = _hellDown + new Vector3(0, 0, 16);
        var from = _hellLevel == Hells.Levels || Flat2(pos, up) < Flat2(pos, down) ? up : down;
        if (Flat2(pos, from) < 45) from = from == up && _hellLevel < Hells.Levels ? down : up; // not on top of them
        for (var i = 0; i < pack; i++)
        {
            var kind = i == 0 && price >= 50_000 ? "hell_warden" : i % 2 == 0 ? "hellhound" : "demon_grunt";
            // Hunters range the whole level after the hero (a creature gives up what's gone three times its roaming from home).
            var e = HellFoe(kind, from + new Vector3((i - pack / 2f) * 2.4f, 0.4f, 0), HellDanger(kind == "hell_warden"), roam: HellDeep / 2);
            e.Stats.Name = $"{e.Kind.Name}, hunting you";
            e.RefreshPlate();
            e.Provoke(_player);
            _hellHunters.Add(e);
        }
        Sound.Ui("error", -8);
        _hud.Warn($"Hunters! {pack} of them, {(from == up ? "down the stairs from above" : "up the stairs from below")}, after the price on you.");
        _hud.Log($"Hunters: {pack} of them, coming {(from == up ? "down the stairs from above" : "up from the stairs below")} with your poster in their fists, after the {price:N0} Demi-crowns.");
    }

    // Short enough to stay on the screen a moment (see Hud.Toast): the longest of them with the longest name is under seventy letters.
    static readonly string[] BarksHated =
    [
        "{0} stops dead and stares at you. Nobody does anything.",
        "{0} sniffs the air. \"Living,\" it says, and frowns.",
        "\"Nothing comes IN through the Rift,\" something mutters.",
        "{0} steps toward you, stops, and scratches its horn.",
        "{0} bares its teeth, then looks to see if that's allowed.",
    ];
    static readonly string[] BarksDisliked =
    [
        "{0} watches you go by. They only watch, now.",
        "\"That's the living one,\" a demon tells another.",
        "{0} spits as you pass, but to one side.",
    ];
    static readonly string[] BarksKnown =
    [
        "{0} grunts as you pass. It might have been a greeting.",
        "\"Rift-walker,\" a demon says, flatly, and goes on working.",
        "{0} moves half a step out of your way.",
    ];
    static readonly string[] BarksLiked =
    [
        "{0} touches a claw to its brow as you go by.",
        "\"Rift-walker!\" A demon bangs a fist on its chest.",
        "{0} scuttles out of your way, bowing as it goes.",
    ];

    static string HellBark(HellsBook book, Enemy by)
    {
        var lines = book.Regard switch { <= -4 => BarksHated, <= -1.5 => BarksDisliked, < 2 => BarksKnown, _ => BarksLiked };
        var who = by.Kind.Id switch { "imp" => "An imp", "dire_imp" => "A dire imp", "hellhound" => "A hellhound", "flame_serpent" => "A flame serpent", "hell_warden" => "A warden", "hell_regent" => "The Regent", _ => "A brute" };
        return string.Format(lines[(int)(GD.Randi() % (uint)lines.Length)], who);
    }

    // ---- for the self-test ----
    public IReadOnlyList<Enemy> HellRebelsForTest => _hellRebels;
    public IReadOnlyList<Enemy> HellSquadForTest => _hellSquad;
    public IReadOnlyList<Enemy> HellHuntersForTest => _hellHunters;
    public IReadOnlyList<Label3D> HellPostersForTest => _hellPosters;
    public static Vector3 HoldSiteForTest => HoldSite;
    public static Vector3 RebelSiteForTest => RebelSite;
    public static Vector3 CaptainSiteForTest => CaptainSite;
    public void SendHuntersForTest() { if (_indoors is { } room) SendHunters(room); }
    public void HellsCollectsForTest() => HellsCollects();
    public void HellBloodedForTest(Enemy e) => HellBlooded(e);
    public void TendHellStandingForTest(double step = 0.5) => TendHellStanding(step);
}
