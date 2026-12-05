namespace Tristinwold.Gameplay;

/// <summary>One of the gangs that run Tristinwold's outer ring: its id, what it's called, and what its people are.</summary>
public sealed record Gang(string Id, string Name, string House, string Kind, string Member);

/// <summary>
/// The gangs of Tristinwold's outer ring. Each has a house there, and now and then two of them fight in the streets.
/// The Watch keeps the docks, the market and the inner ring; the rest is the gangs', till heroes do the Watch's work and
/// push one out (see <see cref="CityEconomy.GangsOut"/>): it goes to a refugee camp outside the walls, and its house is a
/// Watch barracks from then on, for every hero on the server.
/// </summary>
public static class Gangs
{
    public static readonly Gang LanternBoys = new("lantern_boys", "the Lantern Boys", "The Lantern Boys' Den", "lantern_boy", "Lantern Boy");
    public static readonly Gang Ravenscrew = new("ravenscrew", "the Ravenscrew", "Ravenscrew House", "dock_thug", "Ravenscrew Knife");
    public static readonly Gang DrownedHand = new("drowned_hand", "the Drowned Hand", "The Drowned Hand's Lodge", "drowned_hand", "Drowned Hand Smuggler");

    public static IReadOnlyList<Gang> All { get; } = [LanternBoys, Ravenscrew, DrownedHand];

    public static Gang? Get(string? id) => All.FirstOrDefault(g => g.Id == id);

    /// <summary>What Captain Vale pays for a gang house cleared, and the reputation it's worth with the city.</summary>
    public const int ClearPay = 150, ClearDeed = 4;
}

public sealed partial class CityEconomy
{
    /// <summary>The gangs pushed out of Tristinwold to the refugee camps (see <see cref="Gangs"/>): their houses are the Watch's.</summary>
    public List<string> GangsOut { get; set; } = [];

    public bool GangOut(string id) => GangsOut.Contains(id);

    bool PushedOut(string? id)
    {
        if (Gangs.Get(id) is not { } gang || GangsOut.Contains(gang.Id)) return false;
        GangsOut.Add(gang.Id);
        News.Add($"The Watch has taken {gang.House} in Tristinwold: {gang.Name} have been driven out of the city, to the refugee camps outside the walls. A squad of the Watch keeps the house now.");
        return true;
    }
}
