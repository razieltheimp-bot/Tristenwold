using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Tristinwold.Gameplay;

/// <summary>
/// What a game had still to tell its server when it was last saved, kept on the device beside the save: the things done
/// to the city that hadn't gone (the link was down), and, for a logged-in character, the fact that the save itself
/// hadn't. A logged-in character plays from the server's copy of their save, so without this a game shut while the
/// server couldn't be reached lost everything since the server last heard from it.
/// <para>
/// It's only taken up again when nothing's moved on since: on the same server, with the save on the device still the
/// one it was written beside, and (logged in) with the server still holding the save it held then. Played on from
/// another device meanwhile, the server's copy is the newer, and this is thrown away.
/// </para>
/// </summary>
public sealed class UnsentBook
{
    public string Server { get; set; } = "";
    /// <summary>The mark of the save the server was last known to hold.</summary>
    public string Base { get; set; } = "";
    /// <summary>The mark of the save on this device that these belong with.</summary>
    public string Local { get; set; } = "";
    /// <summary>
    /// The mark of that save as the server would hold it, where that isn't the save itself (the server's copy leaves the
    /// city out). Empty in a note written before there was a difference: <see cref="Local"/> does for both then.
    /// </summary>
    public string Sent { get; set; } = "";
    /// <summary>What was done to the city and never reached the server, oldest first.</summary>
    public List<CityAction> Actions { get; set; } = [];

    public const int Most = 200;

    /// <summary>A save's mark: the same save always has the same one, and no other does.</summary>
    public static string Mark(string? save) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(save ?? "")));

    public string ToJson() => JsonSerializer.Serialize(this);

    public static UnsentBook? FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try { return JsonSerializer.Deserialize<UnsentBook>(json); }
        catch (JsonException) { return null; }
    }

    /// <summary>What's worth keeping beside a save just written, or null when the server has everything.</summary>
    /// <param name="sent">The mark of the save as the server would hold it, when that's not <paramref name="local"/>.</param>
    public static UnsentBook? Keep(string server, bool account, string serverHas, string local, IEnumerable<CityAction> actions, string? sent = null)
    {
        var held = actions.Take(Most).ToList();
        if (held.Count == 0 && !(account && (sent ?? local) != serverHas)) return null;
        return new UnsentBook { Server = server, Base = serverHas, Local = local, Sent = sent ?? "", Actions = held };
    }

    /// <summary>
    /// Starting again: whether the save on this device is the one to play (the server never got it), and what goes to
    /// the server once it's reached. Anything that doesn't fit (another server, another save, a server that's moved on)
    /// gives nothing, and the game starts as it always did.
    /// </summary>
    public static (bool UseLocal, IReadOnlyList<CityAction> Actions) Resume(UnsentBook? kept, string server, bool account, string? serverSave, string? localSave)
    {
        if (kept is null || localSave is null || kept.Server != server || kept.Local != Mark(localSave)) return (false, []);
        if (!account) return (false, kept.Actions.Take(Most).ToList());
        var theirs = Mark(serverSave);
        if (kept.Base != theirs) return (false, []);
        return (theirs != (kept.Sent.Length > 0 ? kept.Sent : kept.Local), kept.Actions.Take(Most).ToList());
    }
}
