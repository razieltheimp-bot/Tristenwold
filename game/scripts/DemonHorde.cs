using Godot;
using Tristinwold.Deviant;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// A demon raid in full (see <see cref="DemonRaids"/>): while one's on, the mine it comes up and the dwarf city it falls
/// on first are full of demons. Not one kind at one strength: imps a few levels under the hero, brutes about their
/// level, dire imps over it, Rift-brutes well over it, and at their head a deviant or two, demons with names and
/// strengths of their own.
/// </summary>
public partial class Main
{
    /// <summary>The tiers of a horde, round and round: kind, levels against the hero's, and what the bigger ones are called.</summary>
    static readonly (string Kind, int Levels, string? Called)[] HordeTiers =
    [
        ("imp", -4, null), ("demon_grunt", 0, null), ("imp", -2, null), ("dire_imp", 3, null), ("demon_grunt", 6, "Rift-brute"), ("imp", -4, null),
    ];

    static readonly string[] DemonNames = ["Gorrath", "Vexmaw", "Ulcerine", "Skarn", "Thessaly the Flayed", "Mordrake", "Ashgut", "Velkra", "Brimm", "Sorrowjaw", "Kethis", "Ruinhide"];
    static readonly string[] DemonEpithets = ["the Unburnt", "Who Climbs", "of the Seventh Pit", "the Gate-Eater", "Ember-Tongue", "the Hollow", "Rift-Born", "the Bleak"];

    /// <summary>
    /// Demons at these spots, the tiers in turn, the first <paramref name="deviants"/> of them deviants; on the side of
    /// hell, and going for <paramref name="foe"/>'s side as well as the hero. The hero's level, not under <paramref name="least"/>, sets them.
    /// </summary>
    List<Enemy> DemonHorde(IReadOnlyList<Vector3> spots, int least, int deviants, string? foe = null)
    {
        var level = Math.Max(least, _player.Hero.Level);
        var list = new List<Enemy>();
        for (var i = 0; i < spots.Count; i++)
        {
            var deviant = i < deviants;
            var (kind, up, called) = deviant ? ("demon_grunt", 5, null) : HordeTiers[i % HordeTiers.Length];
            var e = Enemy.Create(Bestiary.Get(kind), spots[i], Northwood.DangerFor(Math.Max(1, level + up)), look: kind == "demon_grunt" ? kind : null);
            (e.Faction, e.Foe, e.Roam) = (Hell, foe, 10);
            AddEnemy(e);
            if (deviant)
            {
                var name = $"{DemonNames[(int)(GD.Randi() % DemonNames.Length)]} {DemonEpithets[(int)(GD.Randi() % DemonEpithets.Length)]}";
                var id = Guid.NewGuid();
                e.MakeDeviant(id, DemonMods(name), null);
                e.Crown(name, id);
            }
            else if (called is not null)
            {
                e.Stats.Name = called;
                e.RefreshPlate();
            }
            list.Add(e);
        }
        return list;
    }

    /// <summary>The raid's coming up this mine (its settlement id, or Greyhollow): it's full of demons while the raid's on.</summary>
    public bool RaidUp(string mine) => _city.Demons is { } r && r.Mine == mine;

    /// <summary>A raided mine's horde: every kind at every strength, two deviants at its head.</summary>
    public List<Enemy> MineHorde(IReadOnlyList<Vector3> spots)
    {
        var horde = DemonHorde(spots, 6, deviants: 2);
        RaidKnowsTheBrand(horde); // (the legion's own, sent up with this raid, are let by)
        return horde;
    }

    /// <summary>A country mine the raid's coming up: demons at the face and in every side drift, not the month's usual trouble.</summary>
    bool RaidTheShaft(Indoors room, Settlement s, Vector3 back)
    {
        if (!RaidUp(s.Id)) return false;
        var spots = SpotsAbout(back + Vector3.Up * 0.3f, 7);
        foreach (var m in room.SideRooms) spots.AddRange(SpotsAbout(room.RoomSpan(m).At + Vector3.Up * 0.4f, 4));
        if (spots.Count < 14) spots.AddRange(SpotsAbout(back + new Vector3(0, 0.3f, 7), 14 - spots.Count));
        _shaftFoes.AddRange(MineHorde(spots));
        _shaftDemons = true;
        _hud.Toast($"{s.Name} is crawling with demons: up from the Depths, on their way to the surface. Deviants among them.", 8);
        return true;
    }
    bool _shaftDemons;

    /// <summary>What makes a demon a deviant: hit harder, harder to hurt, fire to it like water, holy light its weakness.</summary>
    static BattleModifiers DemonMods(string name) => new(name,
        new Dictionary<Stat, double> { [Stat.Health] = 1.8, [Stat.Damage] = 1.35, [Stat.Armor] = 1.25 },
        new Dictionary<DamageKind, Affinity> { [DamageKind.Fire] = Affinity.Resist, [DamageKind.Sun] = Affinity.Weak },
        [], Rank.Ringleader, Victories: 2);

    /// <summary>Spots in a block, a pace or two apart, filling a space from its middle out.</summary>
    public static List<Vector3> SpotsAbout(Vector3 centre, int count, float apart = 2.6f)
    {
        var spots = new List<Vector3>();
        for (var ring = 0; spots.Count < count; ring++)
        {
            var n = ring == 0 ? 1 : ring * 6;
            for (var k = 0; k < n && spots.Count < count; k++)
            {
                var a = k * Mathf.Tau / n;
                spots.Add(centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ring * apart);
            }
        }
        return spots;
    }
}
