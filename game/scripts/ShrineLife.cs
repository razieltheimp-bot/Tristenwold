using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.Shared;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Shrines, and the faiths they're raised to (see <see cref="Faiths"/>). Any hero can raise one on open land, out of
/// the pack, and name what it's to in their own words: a religion kept in the open, or a cult kept quiet. It stands
/// there for everyone: a ring of stones round an altar and its fire, the faith's name over it, a keeper, and as many
/// of the country people at their prayers as have come to it. Other heroes join it there, are blessed there once a
/// day, and leave what they like on the altar; what's left is its founder's.
/// </summary>
public partial class Main
{
    /// <summary>The shrines drawn, by where they stand (the world's number for one changes when a shrine held up from our own record gets its own).</summary>
    readonly Dictionary<string, (Node3D Root, string Key)> _shownShrines = [];
    const float ShrinesDrawnWithin = 240;
    static readonly string[] Worshippers = ["townsfolk", "worker", "priest", "hunter", "drinker", "townsfolk", "worker", "townsfolk"];

    /// <summary>What the pack can start: a shrine here.</summary>
    IEnumerable<(string, Action)> ShrinePack()
    {
        if (!FaithsKept) yield break;
        var mine = _city.Shrines.Where(s => s.Owner.Equals(_player.Company, StringComparison.OrdinalIgnoreCase)).ToList();
        if (mine.Count == 0) yield return ($"Raise a shrine here, and found a faith or a cult of your own ({Faiths.Cost} crowns)", () => RaiseShrine());
        else if (mine.Count < Faiths.MostEach) yield return ($"Raise another shrine to {mine[0].Faith} here ({Faiths.Cost} crowns; you have {mine.Count} of {Faiths.MostEach})", () => RaiseShrine());
        // A god doesn't walk to a shrine to be blessed: the prayers of their faithful find them wherever they are, once a day.
        if (mine.MinBy(s => s.Id) is { Id: < HeldShrine } first && _city.Deified(CityEconomy.FaithKey(first)) && first.Blessed.GetValueOrDefault(_player.Company, -1) != _city.Day)
            yield return ($"Hear the prayers of {first.Faith} (a god's blessing on yourself, once a day)", () => Pray(first));
    }

    /// <summary>Why a shrine can't stand here, if it can't: it wants open land, out of the towns and out of the water.</summary>
    string? NoRoomForShrine(Vector3 at)
    {
        if (_indoors is not null || _cave is not null || _atSea is not null || Isle.Aboard || City.Afloat is not null) return "Not here. A shrine wants open land under it, and the sky over it.";
        if (new Vector2(at.X, at.Z).Length() < City.OuterRadius + 40 || TownHere(at) is not null || _world.SettlementAt(at.X, at.Z) is not null) return "Not in a town: the council wouldn't have it. Find open land, out past the walls.";
        if (_world.Height(at.X, at.Z) <= WorldGen.WaterLevel + 0.3) return "Not in the water.";
        if (_city.Halls.Values.Any(h => (h.X - at.X) * (h.X - at.X) + (h.Z - at.Z) * (h.Z - at.Z) < 30 * 30)) return "Too near a hall. Give it some room.";
        return null;
    }

    void RaiseShrine()
    {
        _hud.EndTalk();
        var at = _player.GlobalPosition;
        if (NoRoomForShrine(at) is { } why) { Sound.Ui("error"); _hud.Toast(why, 6); return; }
        if (_player.Crowns < Faiths.Cost) { Sound.Ui("error"); _hud.Toast($"The stone and the masons come to {Faiths.Cost} crowns, and you've {_player.Crowns}.", 5); return; }
        if (_city.Shrines.FirstOrDefault(s => s.Owner.Equals(_player.Company, StringComparison.OrdinalIgnoreCase)) is { } first) { BuildShrine(first.Faith, first.To, first.Cult); return; }
        AskFaithName();
    }

    void AskFaithName()
    {
        var box = new LineEdit { PlaceholderText = "The name of your faith", MaxLength = Faiths.MostName, CustomMinimumSize = new Vector2(460, 0) };
        void Done()
        {
            var name = Faiths.Tidy(box.Text);
            if (name.Length < 3) { Sound.Ui("error"); return; }
            AskFaithTo(name);
        }
        box.TextSubmitted += _ => Done();
        _hud.Talk("A shrine of your own", "What is it called, the faith you're founding? In your own words: \"the Ashen Road\", \"the Children of the Tide\", \"the Order of the Ninth Bell\".", ("That's its name", Done), ("Leave it", _hud.EndTalk));
        _hud.AddToTalk(box);
        box.GrabFocus();
    }

    void AskFaithTo(string name)
    {
        var box = new LineEdit { PlaceholderText = "Who or what it's raised to (or leave it empty)", MaxLength = Faiths.MostName, CustomMinimumSize = new Vector2(460, 0) };
        void Done() => AskFaithKind(name, Faiths.Tidy(box.Text));
        box.TextSubmitted += _ => Done();
        _hud.Talk(name, "And who, or what, is it raised to? A god, a king under the sea, the fire, yourself. Leave it empty and it's raised to nothing anyone can name.", ("That's it", Done), ("Back", AskFaithName));
        _hud.AddToTalk(box);
        box.GrabFocus();
    }

    void AskFaithKind(string name, string to) => _hud.Talk(name,
        "And how is it kept? A religion's kept in the open: white stone, a clean fire, and the news of it told in town. A cult's kept quiet: black stone, a fire the wrong colour, and nothing said to anyone. The faithful of either are blessed at its shrines.",
        ("A religion, in the open", () => { _hud.EndTalk(); BuildShrine(name, to, false); }),
        ("A cult, kept quiet", () => { _hud.EndTalk(); BuildShrine(name, to, true); }),
        ("Leave it", _hud.EndTalk));

    /// <summary>The shrine raised where the hero stands, to this faith: theirs, and everyone's to see.</summary>
    public bool BuildShrine(string faith, string to, bool cult)
    {
        var at = _player.GlobalPosition;
        if ((NoRoomForShrine(at) ?? _city.WhyNoShrine(_player.Company, faith, at.X, at.Z)) is { } why) { Sound.Ui("error"); _hud.Toast(why, 7); return false; }
        if (_player.Crowns < Faiths.Cost) { Sound.Ui("error"); _hud.Toast($"The stone and the masons come to {Faiths.Cost} crowns, and you've {_player.Crowns}.", 5); return false; }
        var first = _city.Shrines.All(s => !s.Owner.Equals(_player.Company, StringComparison.OrdinalIgnoreCase));
        var before = _city.NextShrine;
        DoCity(CityAction.FaithFound(_player.Company, _player.Company, faith, to, cult, at.X, at.Z));
        if (_city.NextShrine == before) { Sound.Ui("error"); _hud.Toast("It won't stand here.", 5); return false; }
        _player.Crowns -= Faiths.Cost;
        if (_client is not null && _city.Shrines.LastOrDefault() is { } raised) // the hero's own copy, kept whatever the server's next word
        {
            _pursuits.Shrines.Founded(raised, Faiths.Cost);
            (_pursuits.Shrines.Follows, _pursuits.Shrines.FollowTries) = (CityEconomy.FaithKey(raised), 0);
        }
        // Stood back from where it rises, so the hero isn't walled into the altar.
        var back = at + new Vector3(0, 0, 6.5f);
        _player.GlobalPosition = back with { Y = Math.Max(City.FloorAt(back), at.Y) + 0.3f };
        Sound.Ui("quest");
        Effects.Burst(this, at + Vector3.Up * 1.2f, cult ? DamageKind.Poison : DamageKind.Sun, 2.4f);
        var called = to.Length > 0 ? $"{faith}, {(cult ? "sworn" : "raised")} to {to}" : faith;
        _hud.Toast(first ? $"The stones go up, and the fire's lit. You've founded {called}. Others can join it here (E at the altar); the country people will find their own way to it."
            : $"Another shrine to {faith} stands here.", 9);
        _hud.Log($"You raised a shrine to {called}.");
        TendShrines();
        Save();
        return true;
    }

    /// <summary>Once a second: the shrines near drawn as they stand now, and the far ones put away.</summary>
    void TendShrines()
    {
        var pos = _player.GlobalPosition;
        var outside = _indoors is null && _cave is null;
        var want = outside ? _city.Shrines.Where(s => new Vector2((float)s.X - pos.X, (float)s.Z - pos.Z).Length() < ShrinesDrawnWithin && _terrain.HasGround(new Vector3((float)s.X, 0, (float)s.Z)))
            .GroupBy(s => ShrineSpot(s.X, s.Z)).ToDictionary(g => g.Key, g => g.First()) : [];
        foreach (var id in _shownShrines.Keys.Where(id => !want.ContainsKey(id)).ToList())
        {
            if (IsInstanceValid(_shownShrines[id].Root)) _shownShrines[id].Root.QueueFree();
            _shownShrines.Remove(id);
        }
        foreach (var (id, s) in want)
        {
            var key = $"{s.Faith}|{s.To}|{s.Cult}|{Math.Min(Worshippers.Length, s.Flock / 5)}|{s.X:0.0}|{s.Z:0.0}|{_city.Deified(CityEconomy.FaithKey(s))}";
            if (_shownShrines.TryGetValue(id, out var shown) && shown.Key == key && IsInstanceValid(shown.Root)) continue;
            if (shown.Root is not null && IsInstanceValid(shown.Root)) shown.Root.QueueFree();
            _shownShrines[id] = (ShrineNode(s), key);
        }
    }

    Node3D ShrineNode(Shrine s)
    {
        var root = new Node3D { Name = $"Shrine{s.Id}" };
        AddChild(root);
        var centre = new Vector3((float)s.X, 0, (float)s.Z);
        centre = centre with { Y = City.FloorAt(centre) };
        var stone = new StandardMaterial3D { AlbedoColor = new Color(s.Cult ? "#2a262e" : "#d8d2c4"), Roughness = 0.9f };
        var fire = s.Cult ? "#b050ff" : "#ffd070";
        // The dais, and the altar on it with its candles.
        var dais = new MeshInstance3D { Mesh = new CylinderMesh { TopRadius = 3.0f, BottomRadius = 3.3f, Height = 0.5f, RadialSegments = 16 }, MaterialOverride = stone };
        root.AddChild(dais);
        dais.GlobalPosition = centre + Vector3.Up * 0.05f;
        var altar = Models.Place(root, "halloween/shrine_candles.gltf", centre + Vector3.Up * 0.3f, 2);
        if (s.Cult) Models.Tint(altar, new Color("#6a5a7a"));
        // The ring of standing stones, open on the side facing home.
        var gate = Mathf.Atan2(-centre.Z, -centre.X);
        for (var i = 0; i < 7; i++)
        {
            var a = gate + Mathf.Pi / 7 * 2 + i * Mathf.Tau / 8.6f;
            var at = centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 4.9f;
            var pillar = Models.Place(root, "halloween/pillar.gltf", at with { Y = City.FloorAt(at) }, 0.7f, -a);
            if (s.Cult) Models.Tint(pillar, new Color("#5a4a6a"));
        }
        var light = Lairfolk.Light(fire, 2.4f, 16, flicker: 0.15f);
        root.AddChild(light);
        light.GlobalPosition = centre + Vector3.Up * 2.2f;
        var flame = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.22f, Height = 0.6f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(fire), EmissionEnabled = true, Emission = new Color(fire), EmissionEnergyMultiplier = 3, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded },
        };
        root.AddChild(flame);
        flame.GlobalPosition = centre + Vector3.Up * 2.0f;
        var sign = new Label3D
        {
            Text = (s.To.Length > 0 ? $"{s.Faith}\n{(s.Cult ? "sworn" : "raised")} to {s.To}" : s.Faith) + (_city.Deified(CityEconomy.FaithKey(s)) ? $"\n{s.Hero}, a god among the living" : "") + "\n(E: the shrine)",
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, FontSize = 40, PixelSize = 0.008f, OutlineSize = 10, Modulate = new Color(s.Cult ? "#d0a8ff" : "#fff0c0"),
        };
        root.AddChild(sign);
        sign.GlobalPosition = centre + Vector3.Up * 4.2f;
        // Its keeper beside the altar, and the country people who've come to it, facing the fire.
        void Stand(string look, Vector3 at, float scale = 1)
        {
            var body = Body.For(look);
            root.AddChild(body);
            body.GlobalPosition = at with { Y = centre.Y + (new Vector2(at.X - centre.X, at.Z - centre.Z).Length() < 3.1f ? 0.3f : 0) };
            body.Rotation = new Vector3(0, Mathf.Atan2(centre.X - at.X, centre.Z - at.Z), 0);
            if (scale != 1) body.Scale = Vector3.One * scale;
            if (s.Cult) Models.Tint(body, new Color("#8a7a9a"));
        }
        Stand("priest", centre + new Vector3(Mathf.Cos(gate + 2.2f), 0, Mathf.Sin(gate + 2.2f)) * 1.9f);
        var n = Math.Min(Worshippers.Length, s.Flock / 5);
        for (var i = 0; i < n; i++)
        {
            var a = gate - 0.9f + i * 1.8f / Math.Max(1, n - 1) + (i % 2) * 0.12f;
            Stand(Worshippers[(i + s.Id) % Worshippers.Length], centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * (3.9f + i % 3 * 0.7f));
        }
        return root;
    }

    (string Verb, Action Act)? ShrineAction(Vector3 pos)
    {
        if (_indoors is not null || _cave is not null || _city.ShrineAt(pos.X, pos.Z) is not { } s) return null;
        return ($"the shrine of {s.Faith}", () => ShrineTalk(s));
    }

    void ShrineTalk(Shrine s)
    {
        var me = _player.Company;
        if (_city.ShrineOf(s.Id) is null) { _hud.EndTalk(); return; }
        if (s.Id >= HeldShrine) // held up from the hero's own record of it: the server hasn't shown it yet, and nothing done here would reach it
        {
            _hud.Talk($"The shrine of {s.Faith}", "The mortar's still wet, and word of it hasn't reached the rest of the world yet. Give it a moment.", ("Rise.", _hud.EndTalk));
            return;
        }
        var faith = CityEconomy.FaithKey(s);
        var (influence, god) = (_city.InfluenceOf(faith), _city.Deified(faith));
        var followers = _city.FollowersOf(s).ToList();
        var mine = s.Owner.Equals(me, StringComparison.OrdinalIgnoreCase);
        var follow = _city.Follows(me, s);
        var other = !follow && _city.Faithful.TryGetValue(me, out var key) ? key[(key.IndexOf('|') + 1)..] : null;
        var foundedAnother = !follow && _city.Shrines.Any(o => o.Owner.Equals(me, StringComparison.OrdinalIgnoreCase));
        var options = new List<(string, Action)>();
        if (follow && s.Blessed.GetValueOrDefault(me, -1) != _city.Day) options.Add(("Pray for its blessing", () => Pray(s)));
        if (!follow && !foundedAnother) options.Add((other is null ? $"Join {s.Faith}" : $"Leave {other}, and join {s.Faith}", () => { JoinFaith(s); ShrineTalk(s); }));
        foreach (var n in new[] { 10, 50, 200, 1000 }.Where(n => n <= _player.Crowns))
            options.Add(($"Leave {n} crowns on the altar", () =>
            {
                if (_player.Crowns < n) return;
                _player.Crowns -= n;
                DoCity(CityAction.FaithOffer(s.Id, me, n));
                Sound.Ui("coin", -4);
                Save();
                ShrineTalk(s);
            }));
        if (mine && s.Offerings > 0) options.Add(($"Take what's been left on the altar ({s.Offerings} crowns)", () =>
        {
            var n = s.Offerings;
            DoCity(CityAction.FaithCollect(s.Id));
            _player.Crowns += n;
            Sound.Ui("coin");
            Save();
            ShrineTalk(s);
        }));
        if (follow && !mine) options.Add(($"Leave {s.Faith}", () => { DoCity(CityAction.FaithLeave(me)); _pursuits.Shrines.Follows = null; _hud.Toast($"You're no longer of {s.Faith}.", 5); Save(); ShrineTalk(s); }));
        options.AddRange(TheirsToJoin(s.Owner, () => ShrineTalk(s), faith: false)); // its founder's guild can be joined here too, as at anything of theirs
        options.Add(("The faiths of the land", () => FaithsOfTheLand(() => ShrineTalk(s))));
        if (mine) options.Add(("Pull this shrine down", () => _hud.Talk(s.Faith,
            _city.Shrines.Count(o => o.Owner.Equals(me, StringComparison.OrdinalIgnoreCase)) == 1 ? $"It's the last shrine of {s.Faith}: pull it down and the faith's gone, and nobody follows it. What's on the altar goes with it." : "Pull it down? What's on the altar goes with it.",
            ("Pull it down", () =>
            {
                _player.Crowns += s.Offerings;
                _pursuits.Shrines.Down(s);
                DoCity(CityAction.FaithDown(s.Id));
                TendShrines();
                _hud.EndTalk();
                _hud.Toast("The stones come down, and the fire's out.", 5);
                Save();
            }), ("Leave it standing", () => ShrineTalk(s)))));
        options.Add(("Rise.", _hud.EndTalk));
        var who = followers.Count == 0 ? "No hero follows it" : followers.Count <= 6 ? $"{string.Join(", ", followers)} follow{(followers.Count == 1 ? "s" : "")} it" : $"{followers.Count} heroes follow it, {string.Join(", ", followers.Take(5))} among them";
        var text = $"{Faiths.Called(s)}: a {(s.Cult ? "cult, kept quiet" : "faith, kept in the open")}, founded by {s.Hero}. {who}, and {(s.Flock == 0 ? "none of the country people yet" : $"{s.Flock} of the country people")} at this shrine."
            + $" Across all its shrines it's {Faiths.Standing(influence, god)} (influence {influence}: {_city.FlockOf(faith)} of the country people, {_city.HeroesOf(faith)} heroes besides its founder)."
            + (god ? $" {s.Hero} is prayed to as a god." : mine ? $" With {Faiths.GodFlock} of the country people and {Faiths.GodHeroes} heroes following it, you'd be one." : "")
            + (!follow && !foundedAnother && TooGreenToJoin is not null ? $" It takes in nobody below level {Faiths.JoinLevel}." : "")
            + (mine ? $" It's yours: what's left on the altar is yours ({s.Offerings} crowns there now), and the more who follow it, the stronger its blessing."
                : follow ? $" You're one of its faithful{(s.Blessed.GetValueOrDefault(me, -1) == _city.Day ? ", and it's blessed you today" : "")}."
                : foundedAnother ? " You've a faith of your own to keep." : other is not null ? $" You follow {other}." : " You follow nothing, yet.");
        _hud.Talk($"The shrine of {s.Faith}", text, [.. options]);
    }

    /// <summary>The faith's blessing on one of its own, once a day at any of its shrines: the stronger for a bigger flock.</summary>
    void Pray(Shrine s)
    {
        var me = _player.Company;
        var day = s.Blessed.GetValueOrDefault(me, -1);
        DoCity(CityAction.FaithBless(s.Id, me));
        if (s.Blessed.GetValueOrDefault(me, -1) == day) { Sound.Ui("error"); _hud.Toast("Once a day: it's blessed you already.", 5); ShrineTalk(s); return; }
        var strength = _city.BlessingOf(s); // by its whole faith's influence; a god's own blesses at full strength
        var seconds = Faiths.BlessingSeconds * (0.5 + strength);
        _player.Stats.Heal(_player.Stats.MaxHealth * strength);
        if (s.Cult) _player.Bless(seconds, AutoStatus.Haste, AutoStatus.Shell);
        else _player.Bless(seconds, AutoStatus.Protect, AutoStatus.Regen);
        Effects.Burst(this, _player.GlobalPosition + Vector3.Up, s.Cult ? DamageKind.Poison : DamageKind.Sun, 1.6f);
        Sound.Ui("quest", -6);
        _hud.EndTalk();
        _hud.Toast(s.Cult ? $"Something answers. Haste and Shell, for {seconds / 60:0} minutes: {s.Faith} looks after its own." : $"The fire leans towards you. Protect and Regen, for {seconds / 60:0} minutes: {s.Faith} keeps its own.", 7);
        Save();
    }

    /// <summary>For the self-test.</summary>
    public IReadOnlyList<string> ShrinePackForTest => [.. ShrinePack().Select(o => o.Item1)];
    public string? ShrineVerbForTest => ShrineAction(_player.GlobalPosition)?.Verb;
    public void ShrineTalkForTest() => ShrineAction(_player.GlobalPosition)?.Act();
    public int ShownShrinesForTest { get { TendShrines(); return _shownShrines.Values.Count(s => IsInstanceValid(s.Root)); } }
    public void PrayForTest(Shrine s) => Pray(s);
    public string? NoRoomForShrineForTest(Vector3 at) => NoRoomForShrine(at);
}
