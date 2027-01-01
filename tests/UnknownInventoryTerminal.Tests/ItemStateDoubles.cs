// SPDX-License-Identifier: GPL-3.0-only
using System.Collections.Generic;
using UnityEngine;

namespace UnityEngine { internal class MonoBehaviour; }

internal sealed partial class Item
{
    internal string id = "widget";
    internal float condition = 1, wetTime = 0, decayMultiplier = 1;
    internal bool favourited = false, canGetWet = true;
    internal string? label = null, nameAppend = null;
    internal int colorSwatch = 0;
    internal Container? container => Container;
    internal Container? Parent { get; set; }
    internal bool TryGetParentContainer(out Container? parent) => (parent = Parent) != null;
    internal Dictionary<string, object>? ModData { get; init; }
    internal List<MonoBehaviour> Components { get; } = [];
    internal void GetComponents(List<MonoBehaviour> results)
    {
        results.Clear();
        results.AddRange(Components);
        if (battery != null) results.Add(battery);
    }
}

internal sealed partial class Container
{
    internal List<Item> Children { get; } = [];
    internal float maxWeight = 10, maxWeightPerItem = 5, encumberanceMult = 1;
    internal string[] tagRestriction = [];
    public static implicit operator bool(Container? container) => container != null;
}

internal static class GameInventoryAdapter
{
    internal static IEnumerable<Item> DirectItems(Container? container) => container!.Children;
    internal static string Key(Item item) => item.GetHashCode().ToString();
}

internal sealed partial class BatteryItem
{
    internal string batteryType = "cell";
    internal float maxCharge = 1;
    internal bool batteryWasFavourited = false;
    internal int preset = 0;
}

internal sealed class AmmoScript : MonoBehaviour
{
    internal int itemType = 0, ammoType = 0, rounds = 0, maxRounds = 12;
}
internal sealed class GunScript : MonoBehaviour
{
    internal int ammoType = 0, roundInChamber = 0, firingMode = 0, feedType = 0, roundsInMag = 0, magCapacity = 12;
    internal bool hasMag = true, safe = false, racked = false, firingPinStruck = false;
}
internal sealed class LightItem : MonoBehaviour { internal bool shouldEnable = false; }
internal sealed class FlareScript : MonoBehaviour { internal bool activated = false; }
internal sealed class GeigerCounterAudio : MonoBehaviour { internal bool active = false; }
internal sealed class EPdaScript : MonoBehaviour { internal int savedIndex = 0; internal bool hasBeenRead = false; }
internal sealed class NonDescriptCan : MonoBehaviour
{
    internal float waterValue = 0, fatValue = 0, foodValue = 0, happinessValue = 0, sicknessValue = 0;
    internal List<string> liquidIds = [];
    internal List<float> liquidWeights = [];
}
internal sealed class CustomItemBehaviour : MonoBehaviour { internal int state = 0; internal object[] data = []; }

namespace CUCoreLib.Registries
{
    internal static class ItemRegistry
    {
        internal static bool TryGetCustomInfo(Item item, out object? info) => (info = item.ModData) != null;
        internal static IReadOnlyDictionary<string, object> GetAllCustomData(Item item) => item.ModData!;
    }
}
