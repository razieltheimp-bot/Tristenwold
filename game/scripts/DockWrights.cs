using Godot;
using Tristinwold.Gameplay;
using Tristinwold.World;

namespace Tristinwold.Game;

/// <summary>
/// Every dock has a shipwright of its own, not only Tristinwold's yard: Druitt's log quay and Greywater's quay, the
/// pier at each of the hero's colonies, and the quay of every port a ship ties up at. Each sells a hull (or takes the
/// old one in trade), fits what Osric fits, builds for the fleet and mends. A hull bought at a dock out in the world
/// is delivered to the water off that dock; in a port reached on a voyage, where the hero's own ship is the one
/// alongside, the shipwright builds for the fleet and mends, and that's all.
/// </summary>
public partial class Main
{
    /// <summary>How a dock shipwright's id starts: "wright:" and then the dock.</summary>
    const string WrightId = "wright:";

    /// <summary>Each dock's shipwright standing now, by id, and where their hulls are delivered (none: a port on a voyage).</summary>
    readonly Dictionary<string, Person> _wrights = [];
    readonly Dictionary<string, Vector3> _wrightBerths = [];

    /// <summary>
    /// A dock's shipwright, stood at their post (the same one each time, by the dock): on the ground, or at
    /// <paramref name="floor"/> on a quay's planks. <paramref name="berth"/> is the water their hulls are delivered to.
    /// </summary>
    public Person DockWright(string dock, string place, string home, Vector3 stand, Vector3? berth, float? floor = null)
    {
        var id = WrightId + dock;
        if (_wrights.TryGetValue(id, out var there) && IsInstanceValid(there)) return there;
        var rng = new Tristinwold.Deviant.Rng((ulong)WorldGen.StableHash(id) ^ 0x5A1FUL);
        var sex = rng.Chance(0.5) ? Sex.Male : Sex.Female;
        var name = Names.Person(rng, sex);
        var npc = new Npc(id, name, sex, 30 + rng.Next(32), $"shipwright of {place}", home, place,
            $"{name} builds and mends at {place}: anything from a pinnace up, given the timber and the crowns.",
            ["the sea", "craft"], "gruff", "Keel, ribs and planking. What'll it be?", stand.X, stand.Z);
        var person = MeetAt(npc, "worker", floor);
        if (berth is { } water) _wrightBerths[id] = water; else _wrightBerths.Remove(id);
        return _wrights[id] = person;
    }

    /// <summary>A dock's shipwright goes (the port's left astern, or the hero's far from that pier).</summary>
    public void DismissWright(Person wright)
    {
        _wrights.Remove(wright.Npc.Id);
        _wrightBerths.Remove(wright.Npc.Id);
        Dismiss(wright);
    }

    /// <summary>What a dock's own shipwright does: hulls and fittings where there's water of the dock's to deliver to, ships for the fleet, and mending.</summary>
    IEnumerable<(string, Action)> DockYardWork(Person wright)
    {
        if (_wrightBerths.TryGetValue(wright.Npc.Id, out var berth))
            foreach (var o in HullWork(wright, berth)) yield return o;
        foreach (var o in FleetYard(wright, buys: false)) yield return o;
        foreach (var o in MendWork(wright)) yield return o;
    }

    /// <summary>For the self-test.</summary>
    public IReadOnlyCollection<string> DockWrightsForTest => _wrights.Keys;
    public Person? DockWrightForTest(string dock) => _wrights.TryGetValue(WrightId + dock, out var w) && IsInstanceValid(w) ? w : null;
    public Vector3? DockBerthForTest(string dock) => _wrightBerths.TryGetValue(WrightId + dock, out var b) ? b : null;
    public IReadOnlyList<string> DockYardWorkForTest(Person wright) => [.. DockYardWork(wright).Select(o => o.Item1)];
}
