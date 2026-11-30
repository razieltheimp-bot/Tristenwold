using System.Text.Json;
using Tristinwold.Gameplay;

namespace Tristinwold.Game;

/// <summary>
/// The hero's shops away from home (the wagon's, the ship's, a colony's stall) and the world's copies of them. The
/// hero's changes go up laid over the world's copy (see <see cref="House.Merge"/>), with the shop as the hero last had
/// it from the world to tell what they changed: so a visitor's purchase, made while the hero was busy at the shelves,
/// is never wiped by the hero's next change.
/// </summary>
public partial class Main
{
    /// <summary>Each shop as the hero last had it from the world (or last sent it), by its key in the book of stores.</summary>
    readonly Dictionary<string, string> _shopSeen = [];

    /// <summary>Sends a shop up, the hero's changes over whatever others did there since; and takes back the world's copy, as it now stands.</summary>
    void PushShopMerged(PlayerStore store, House mine)
    {
        var key = store.Owner;
        var seen = _city.StoreOf(key) is not null && _shopSeen.TryGetValue(key, out var was) ? JsonSerializer.Deserialize<House>(was) : null;
        store.House = PlayerStore.Copy(mine);
        DoCity(CityAction.StoreSet(store, seen));
        if (_city.StoreOf(key) is { } now) mine.Mirror(PlayerStore.Copy(now.House));
        _shopSeen[key] = JsonSerializer.Serialize(mine);
    }

    /// <summary>The world's copy of a shop, brought down into the hero's own, and noted as what they last saw.</summary>
    void PullShopMerged(string key, House mine)
    {
        if (_city.StoreOf(key) is not { } s) return;
        mine.Mirror(PlayerStore.Copy(s.House));
        _shopSeen[key] = JsonSerializer.Serialize(mine);
    }

    // ---- for the self-test ----
    public House HouseForTest => _pursuits.House;
}
