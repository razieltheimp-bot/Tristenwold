using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A dwarf city's own work, and a hero's home there. The thane has a nest of demons to clear in the old roads off the
/// city's hall (once a day, in each city): cleared, it pays, and the city remembers. Any hero who wants to can make a
/// dwarf city their home: they wake there when they fall, from then on, till they choose somewhere else.
/// </summary>
public partial class Main
{
    Vector3? _deepNest;
    readonly List<Enemy> _nestFoes = [];
    string? _nestFor;
    bool _nestCleared;
    readonly Dictionary<string, int> _nestDay = [];

    /// <summary>What a nest pays, by the hero's level.</summary>
    static int NestPay(int level) => 120 + 15 * level;

    IEnumerable<(string, Action)> NestTalk(Person thane, Trench t)
    {
        if (_nestFor == t.Id && _nestCleared)
        {
            yield return ("The nest in the old roads is cleared.", () => NestPaid(thane, t));
            yield break;
        }
        if (_nestFor == t.Id)
        {
            yield return ("About the nest...", () => Say(thane, "\"Still breathing down there, are they? The old roads off the hall. Go on.\""));
            yield break;
        }
        if (_nestDay.GetValueOrDefault(t.Id, -1) == _city.Day)
        {
            yield return ("Is there more work?", () => Say(thane, "\"Not today. Drink something. Come back tomorrow, and there'll be more of them: there always is.\""));
            yield break;
        }
        yield return ("Is there work for me?", () => StartNest(thane, t));
    }

    void StartNest(Person thane, Trench t)
    {
        if (_indoors is not { Kind: "trench" } room || room.SideRooms.Count == 0) return;
        var span = room.SideRooms.Select(m => room.RoomSpan(m)).MaxBy(x => x.At.DistanceTo(room.WayIn)); // the far side room, off the old roads
        _deepNest = span.At;
        (_nestFor, _nestCleared) = (t.Id, false);
        _nestFoes.Clear();
        var count = _player.Hero.Level >= 10 ? 6 : 5;
        _nestFoes.AddRange(DemonHorde(SpotsAbout(span.At + Vector3.Up * 0.4f, count), 4, deviants: _player.Hero.Level >= 10 ? 1 : 0));
        foreach (var e in _nestFoes) _deepFoes.Add(e);
        Say(thane, "\"There's a nest of them in the old roads off the hall, the far end. They came up through a crack we didn't know was there. Clear it, and I'll see you paid, and {0} will remember your name.\"".Replace("{0}", t.City));
        _hud.Toast($"The thane's work: clear the demons' nest in the far side room of {t.City}'s old roads, and come back.", 9);
        Sound.Ui("quest", -4);
    }

    void TendDeepNest()
    {
        if (_nestFor is null || _nestCleared || _nestFoes.Count == 0) return;
        if (_indoors?.Kind != "trench" || _deepTrench?.Id != _nestFor) { (_nestFor, _deepNest) = (null, null); _nestFoes.Clear(); return; } // left the city: the job's off
        if (_nestFoes.Any(e => IsInstanceValid(e) && e.State != EnemyState.Dead)) return;
        _nestCleared = true;
        Sound.Ui("quest");
        _hud.Toast("The nest is cleared. Back to the thane.", 7);
    }

    void NestPaid(Person thane, Trench t)
    {
        var pay = NestPay(_player.Hero.Level);
        _player.Crowns += pay;
        GainXp(80 + 15 * _player.Hero.Level);
        _player.Pack.Add("warding_draught");
        _nestDay[t.Id] = _city.Day;
        (_nestFor, _nestCleared, _deepNest) = (null, false, null);
        _nestFoes.Clear();
        Repute.Helped(thane.Npc.Id, thane.Npc.Name, $"cleared a demons' nest in the old roads of {t.City}");
        _standing.Good(2, $"cleared a demons' nest under the earth for the dwarves of {t.City}");
        Sound.Ui("coin", -2);
        Say(thane, $"\"Cleared? Good. Here: {pay} crowns, and a draught against the next lot, dwarf-brewed. {t.City} won't forget it.\"");
        _hud.Toast($"The thane pays {pay} crowns, and a warding draught.", 7);
        Save();
    }

    // ---- a home under the earth ----------------------------------------------------------------------------------

    /// <summary>The thane or the brewer can take the hero in: a dwarf city as their home, to wake in when they fall.</summary>
    IEnumerable<(string, Action)> DeepHomeTalk(Person person, Trench t)
    {
        if (_story.Home?.Id == t.Id)
        {
            yield return ("I'll wake somewhere else from now on. (Tristinwold again)", () =>
            {
                _story.Home = null;
                Settled("Tristinwold", bar: false);
                Say(person, $"\"The surface, is it? Suit yourself. There's always a bench for you in {t.City}.\"");
            });
            yield break;
        }
        yield return ($"Make {t.City} my home. (I'll wake here when I fall)", () =>
        {
            var (x, z) = TrenchMouth(t);
            _story.Home = new Hometown(t.Id, t.City, x, z);
            Settled(t.City, bar: false);
            Say(person, $"\"One of us now, near enough. There's a bench by the fire in the tavern with your name on it. When they put you down up there, you'll wake here, among friends, under {t.City}'s lamps.\"");
        });
    }

    /// <summary>The mine a dwarf city is reached from, on the surface (Greyhollow's under Tristinwold, for Khazad Greyhollow).</summary>
    (double X, double Z) TrenchMouth(Trench t) => MouthOf(t.Home ? null : t.Mines.FirstOrDefault()) is var m ? (m.X, m.Z) : (0, 0);

    /// <summary>Where a hero whose home is a dwarf city wakes: in its hall, by the way in (the room's built if they weren't there already).</summary>
    Vector3? WakeInTrench()
    {
        if (_story.Home is not { } home || !home.Id.StartsWith("trench:", StringComparison.Ordinal) || Deeps.Parse(_world, home.Id) is not { } t) return null;
        if (_indoors is { Kind: "trench" } here && _deepTrench?.Id == t.Id) return here.WayIn;
        _outside = MouthOf(t.Home ? null : t.Mines.FirstOrDefault());
        _cameDown = t.Home ? DemonRaids.Greyhollow : t.Mines.FirstOrDefault()?.Id;
        if (_player.Mount is not null) _player.Dismount();
        GoDeep("trench", t);
        return _indoors?.WayIn;
    }

    // ---- for the self-test ----
    public IReadOnlyList<Enemy> NestFoesForTest => _nestFoes;
    public bool NestClearedForTest => _nestCleared;
    public void TendNestForTest() => TendDeepNest();
    public bool InTavernNowForTest => InTavern;
    public bool InSmithyNowForTest => InSmithy;
    public static Vector3 DeepForgeForTest => DeepForgeAt;
    public static Vector3 DeepTavernForTest => TavernDoor;
    public IEnumerable<Person> MortalsForTest => Mortals;
}
