namespace Tristinwold.Gameplay;

/// <summary>Who's at a town's gates: demons up out of a mine, or a bandit host off the roads.</summary>
public enum SiegeFoe { Demons, Bandits }

/// <summary>
/// A town under siege: a host coming at it in waves, across the fields to its gate. Demons, when a raid out of the Dark
/// Depths has broken the surface and heaven hasn't answered (see <see cref="DemonRaids"/>): they're at the town nearest
/// the mine until it's ravaged. Bandits, every few days, at one of the towns on the roads or at Tristinwold itself:
/// they sack it if nobody breaks them in time. Break all three waves and the siege is lifted, for everyone; every hero
/// near the town fights the same wave (the count of waves broken is the city's, kept for the whole server).
/// </summary>
public sealed class Siege
{
    public string Id { get; set; } = "";
    public SiegeFoe By { get; set; }
    public string Town { get; set; } = "";
    public string TownName { get; set; } = "";
    /// <summary>Who leads them: a bandit warlord's name, or the mine the demons came out of.</summary>
    public string Leader { get; set; } = "";
    /// <summary>Where they came from: the mine's mouth; for bandits, nothing (they come off the road, from a bearing of their own).</summary>
    public double X { get; set; }
    public double Z { get; set; }
    public int Began { get; set; }
    /// <summary>How many of the three waves have been broken.</summary>
    public int Broken { get; set; }

    /// <summary>The wave coming now (1 to 3), or past the last when it's lifted.</summary>
    public int Wave => Broken + 1;
    public bool Lifted => Broken >= Sieges.Waves;
    public bool FromAMine => By == SiegeFoe.Demons && (X != 0 || Z != 0);

    /// <summary>The bearing they come at the town from, in radians: off the mine, or one of their own for bandits.</summary>
    public double Bearing(double townX, double townZ)
    {
        if (FromAMine) return Math.Atan2(Z - townZ, X - townX);
        var h = 7u;
        foreach (var c in Id) h = h * 31 + c;
        return h % 360 * Math.PI / 180;
    }
}

public static class Sieges
{
    /// <summary>Waves to a siege; days between bandit sieges; days a bandit siege lasts before the town is sacked.</summary>
    public const int Waves = 3, Every = 5, Lasts = 2;

    /// <summary>How many come in a wave: more each wave, and more for a bigger town.</summary>
    public static int WaveSize(int wave, bool capital) => Math.Clamp(10 + 4 * wave + (capital ? 4 : 0), 10, 26);

    /// <summary>The crowns a hero has for breaking the last wave, by their years.</summary>
    public static int Reward(int level) => 150 + 40 * Math.Max(1, level);

    static readonly string[] Warlords = ["Harrow the Red", "Black Tamsin", "Corvin Ironhand", "Mad Aldo", "Greta Gallows", "Ulric the Flayer", "Sable Knife", "Old Mother Rook"];

    public static string WarlordFor(string id)
    {
        var h = 11u;
        foreach (var c in id) h = h * 31 + c;
        return Warlords[h % (uint)Warlords.Length];
    }
}

public sealed partial class CityEconomy
{
    /// <summary>Towns under siege now (see <see cref="Siege"/>).</summary>
    public List<Siege> Sieges { get; set; } = [];
    public int NextBanditSiege { get; set; } = 4;

    /// <summary>No bandit host comes by itself (the game's self-test, whose scripted heroes stand about Tristinwold's gates: its own siege test brings one).</summary>
    public static bool NoBanditSieges { get; set; }

    public Siege? SiegeOn(string? town) => town is null ? null : Sieges.FirstOrDefault(s => s.Town == town);

    /// <summary>The city's clock for sieges: the demons at a town once a raid's surfaced, bandits every few days, and towns nobody saved sacked.</summary>
    public void TendSieges()
    {
        if (Demons is { Surfaced: true, Heaven: false } r && r.Town.Length > 0 && Sieges.All(s => s.Id != r.Id))
        {
            Sieges.Add(new Siege { Id = r.Id, By = SiegeFoe.Demons, Town = r.Town, TownName = r.TownName, Leader = r.MineName, X = r.X, Z = r.Z, Began = r.SurfacedOn });
            News.Add($"The demons out of {r.MineName} are marching on {r.TownName}: they'll come at its gates in waves. Break all three and the town is saved.");
        }
        Sieges.RemoveAll(s => s.By == SiegeFoe.Demons && Demons?.Id != s.Id); // their raid is over, one way or another

        foreach (var s in Sieges.Where(s => s.By == SiegeFoe.Bandits && Day >= s.Began + global::Tristinwold.Gameplay.Sieges.Lasts).ToList())
        {
            Sieges.Remove(s);
            FabricOf(s.Town).Burnt += 2;
            Apply(CityAction.Plundered(s.Town));
            News.Add($"Nobody broke {s.Leader}'s siege: the bandits are in {s.TownName}, and they've sacked it. Homes burned, its stores carried off.");
        }

        if (NoBanditSieges || Day < NextBanditSiege || Sieges.Any(s => s.By == SiegeFoe.Bandits)) return;
        var towns = Roads.Towns.Keys.Append(Capital).Where(t => SiegeOn(t) is null && AssaultOn(t) is null).OrderBy(t => t, StringComparer.Ordinal).ToList();
        NextBanditSiege = Day + global::Tristinwold.Gameplay.Sieges.Every;
        if (towns.Count == 0) return;
        var h = (uint)Day * 2654435761u;
        var town = towns[(int)(h % (uint)towns.Count)];
        var id = $"siege:{Day}:{town}";
        var leader = global::Tristinwold.Gameplay.Sieges.WarlordFor(id);
        var name = TownName(town);
        Sieges.Add(new Siege { Id = id, By = SiegeFoe.Bandits, Town = town, TownName = name, Leader = leader, Began = Day });
        News.Add($"A bandit host under {leader} has come down on {name} and is at its gates. They'll come in waves; break all three before two days are out, or they'll sack it.");
    }

    /// <summary>A wave broken by a hero (or a hero's company): the third lifts the siege, and a demon siege ends its raid.</summary>
    bool SiegeWave(string? id, string? by)
    {
        if (Sieges.FirstOrDefault(s => s.Id == id) is not { } s) return false;
        s.Broken++;
        if (!s.Lifted) return true;
        Sieges.Remove(s);
        if (s.By == SiegeFoe.Demons) return RaidEnded(s.Id, by, cleared: true);
        News.Add($"{by ?? "Heroes"} broke {s.Leader}'s siege of {s.TownName}: the bandits are scattered.");
        return true;
    }
}
