namespace Tristinwold.Gameplay;

/// <summary>
/// A hero's apprentices left aboard: one to guard the skyboat, up to four to crew and guard the ship (sailing, flying
/// or out past the sky). While they're aboard, nobody makes off with her without killing them first, and whoever does
/// has a large price on their head for it.
/// </summary>
public static class VesselGuards
{
    /// <summary>How a vessel is told from a town or a hall, as somewhere to be posted (see <see cref="Bond.Posted"/>).</summary>
    public const string Mark = "vessel:";
    public const string Skyboat = "skyboat", Ship = "ship";
    /// <summary>The price on a hero's head for each guard they kill to take a vessel.</summary>
    public const int Bounty = 500;

    public static string Place(string kind) => Mark + kind;
    public static bool IsPlace(string? posted) => posted?.StartsWith(Mark, StringComparison.Ordinal) == true;
    public static string KindOf(string place) => place[Mark.Length..];
    /// <summary>How many she has room for.</summary>
    public static int Most(string kind) => kind == Skyboat ? 1 : 4;
    /// <summary>Who can be left aboard: an apprentice (or a squire) who isn't keeping shop, at sea, or on watch somewhere already.</summary>
    public static bool CanGuard(Bond b) => Watch.CanPost(b);

    static string Clean(string name)
    {
        var n = new string([.. name.Where(c => c is not ('|' or ';') && !char.IsControl(c))]).Trim();
        return n.Length > 40 ? n[..40] : n;
    }

    /// <summary>Who's aboard, as the shared world keeps it: "name|level;name|level".</summary>
    public static string? Join(IEnumerable<(string Name, int Level)> guards)
    {
        var all = guards.Select(g => (Name: Clean(g.Name), g.Level)).Where(g => g.Name.Length > 0).Select(g => $"{g.Name}|{Math.Clamp(g.Level, 1, 60)}").ToList();
        return all.Count == 0 ? null : string.Join(';', all);
    }

    public static List<(string Name, int Level)> Parse(string? guards) =>
        [.. (guards ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(g => g.Split('|')).Where(p => p.Length == 2 && p[0].Length > 0 && int.TryParse(p[1], out _)).Select(p => (p[0], int.Parse(p[1])))];

    /// <summary>What a game says of its guards, made safe: no more than she holds, and nothing odd in the names.</summary>
    public static string? Tidy(string? guards, string kind) => Join(Parse(guards).Take(Most(kind)));

    /// <summary>Guards killed, and who by: "name|killer;name|killer".</summary>
    public static string? Slain(IEnumerable<string> names, string killer, string? already = null)
    {
        var all = (already ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Concat(names.Select(n => $"{Clean(n)}|{Clean(killer)}")).Take(12).ToList();
        return all.Count == 0 ? null : string.Join(';', all);
    }

    public static List<(string Name, string Killer)> ParseSlain(string? slain) =>
        [.. (slain ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).Select(g => g.Split('|')).Where(p => p.Length == 2).Select(p => (p[0], p[1]))];
}
