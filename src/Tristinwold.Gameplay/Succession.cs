
namespace Tristinwold.Gameplay;

public sealed partial class CityEconomy
{
    /// <summary>The posts whose holders have been killed, by the npc's id: how many times each has changed hands.</summary>
    public Dictionary<string, int> Successions { get; set; } = [];

    /// <summary>How many posts the book keeps (the one changed hands least falls out of it past this, and its holder comes back as the first).</summary>
    public const int SuccessionsKept = 3000;

    public int Generation(string npc) => Successions.GetValueOrDefault(npc);

    bool NpcFell(string? npc, string? by)
    {
        if (npc is not { Length: > 0 and <= 120 }) return false;
        if (!Successions.ContainsKey(npc) && Successions.Count >= SuccessionsKept) Successions.Remove(Successions.MinBy(kv => kv.Value).Key); // a post changed hands only once goes first
        Successions[npc] = Successions.GetValueOrDefault(npc) + 1;
        return true;
    }
}
