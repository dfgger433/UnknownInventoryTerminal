// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UnknownInventoryTerminal.Core;
using InventoryRuleSorter;
using SorterItemInfo = InventoryRuleSorter.ItemInfo;

namespace UnknownInventoryTerminal.Tests
{
    [TestClass]
    [DoNotParallelize]
    public sealed class InventoryRuleSorterBridgeTests
    {
        private const string ProviderId = "casualtiesunknown.inventoryrulesorter";

        [TestCleanup]
        public void ResetProvider()
        {
            BepInEx.Bootstrap.Chainloader.PluginInfos.Remove(ProviderId);
            InventoryRuleSorterBridge.IsAvailable(new BepInEx.Logging.ManualLogSource());
            InventorySortApi.CurrentRule = items => items;
        }

        [TestMethod]
        public void ReadsCurrentRulesAndPreservesLiveGroupsAndCounts()
        {
            var plugins = BepInEx.Bootstrap.Chainloader.PluginInfos;
            var log = new BepInEx.Logging.ManualLogSource();
            var provider = new BepInEx.BaseUnityPlugin();
            InventoryRuleSorterBridge.IsAvailable(log).Should().BeFalse();
            plugins[ProviderId] = provider;
            InventoryRuleSorterBridge.IsAvailable(log).Should().BeTrue();

            var apple = Metadata("apple", "Food");
            var bandage = Metadata("bandage", "Medical");
            var rows = InventoryProjection.Build(new[] { Entry("a", apple), Entry("b", bandage), Entry("c", bandage) },
                InventoryViewMode.Merged, new SearchRegistry(), null);

            InventorySortApi.CurrentRule = items => items.OrderByDescending(item => item.Count);
            InventoryRuleSorterBridge.TrySort(log, rows).Should().Equal(rows[1], rows[0]);
            InventoryRuleSorterBridge.TrySort(log, rows, descending: true).Should().Equal(rows[0], rows[1]);
            InventorySortApi.CurrentRule = items => items.OrderBy(item => item.Category, StringComparer.Ordinal);
            InventoryRuleSorterBridge.TrySort(log, rows).Should().Equal(rows[0], rows[1]);
            InventoryRuleSorterBridge.TrySort(log, rows, descending: true).Should().Equal(rows[1], rows[0]);
            rows[1].Instances.Select(entry => entry.InstanceKey).Should().Equal("b", "c");

            provider.isActiveAndEnabled = false;
            InventoryRuleSorterBridge.IsAvailable(log).Should().BeFalse();
            InventoryRuleSorterBridge.TrySort(log, rows, descending: true).Should().BeNull();
        }

        [TestMethod]
        public void ReplacesOnlyTheCountOnTheRepresentativeSnapshot()
        {
            BepInEx.Bootstrap.Chainloader.PluginInfos[ProviderId] = new BepInEx.BaseUnityPlugin();
            var loaded = Metadata("magazine").WithRuntimeState(ammoRounds: 7, ammoMaxRounds: 12, ammoType: "rifle");
            var charged = Metadata("battery").WithRuntimeState(batteryCharge: 3.5, batteryMaxCharge: 8, batteryType: "cell");
            var mixture = Metadata("bottle").WithRuntimeState(liquidCapacity: 10,
                    liquidContents: new Dictionary<string, double> { ["water"] = 2, ["juice"] = 1.5 })
                .WithLiquidQualities(id => id == "water" ? new[] { "wash" } : new[] { "sweet" })
                .WithCraftingRoles(CraftingRole.Tool | CraftingRole.Material);
            var empty = Metadata("flask").WithRuntimeState(liquidCapacity: 6,
                liquidContents: Array.Empty<KeyValuePair<string, double>>()).WithCraftingRoles(CraftingRole.None);
            var representatives = new[] { loaded, charged, mixture, empty };
            var rows = InventoryProjection.Build(representatives.SelectMany(item => new[]
                {
                    Entry(item.Id + "-1", item), Entry(item.Id + "-2", Metadata(item.Id))
                }), InventoryViewMode.Merged, new SearchRegistry(), null);
            var received = Array.Empty<SorterItemInfo>();
            InventorySortApi.CurrentRule = items => received = items.Reverse().ToArray();

            InventoryRuleSorterBridge.TrySort(new BepInEx.Logging.ManualLogSource(), rows).Should().Equal(rows.Reverse());
            received.Select(item => item.Count).Should().Equal(2, 2, 2, 2);
            received.Should().BeEquivalentTo(representatives, options => options.Excluding(item => item.Count));
        }

        private static SorterItemInfo Metadata(string id, string category = "Parts") =>
            new(id, id, "Game", true, category, "slot", weight: 0.5, value: 8, condition: 0.7, count: 1,
                registryOrder: 4, modId: "game", tags: new[] { "tag" }, wearable: false,
                craftingQualities: new Dictionary<string, double> { ["cut"] = 2 });

        private static InventoryEntry Entry(string key, SorterItemInfo metadata) =>
            new(key, metadata.Id, metadata.Name, "bag", "Bag", new Item { Stats = new CatalogFixture(metadata) });
    }

    internal sealed class CatalogFixture(SorterItemInfo metadata) : global::ItemInfo
    {
        internal SorterItemInfo Metadata { get; } = metadata;
    }
}

// Minimal stand-ins for the BepInEx registry and the optional provider's public API.
namespace BepInEx
{
    internal class BaseUnityPlugin
    {
        public bool isActiveAndEnabled { get; set; } = true;
        public static implicit operator bool(BaseUnityPlugin? plugin) => plugin != null;
    }
}

namespace BepInEx.Bootstrap
{
    internal static class Chainloader
    {
        internal static Dictionary<string, PluginInfo> PluginInfos { get; } = new();
    }

    internal sealed class PluginInfo(BaseUnityPlugin instance)
    {
        internal BaseUnityPlugin Instance { get; } = instance;
        public static implicit operator PluginInfo(BaseUnityPlugin instance) => new(instance);
    }
}

namespace BepInEx.Logging
{
    internal sealed class ManualLogSource
    {
        internal Action<string> Warning { get; init; } = message => Assert.Fail(message);
        internal void LogWarning(string message) => Warning(message);
    }
}

namespace InventoryRuleSorter
{
    [Flags]
    internal enum CraftingRole { None = 0, Tool = 1, Material = 2 }

    internal sealed class ItemInfo(string? id, string? name, string? modName, bool isVanilla, string? category,
        string? equipmentSlot, double? weight = null, int? value = null, double? condition = null, int? count = null,
        int? registryOrder = null, string? modId = null, IEnumerable<string>? tags = null, bool? wearable = null,
        IEnumerable<KeyValuePair<string, double>>? craftingQualities = null)
    {
        public string Id { get; } = id ?? "";
        public string Name { get; } = name ?? "";
        public string ModName { get; } = modName ?? "";
        public bool IsVanilla { get; } = isVanilla;
        public string Category { get; } = category ?? "";
        public string EquipmentSlot { get; } = equipmentSlot ?? "";
        public double? Weight { get; } = weight;
        public int? Value { get; } = value;
        public double? Condition { get; } = condition;
        public int? Count { get; } = count;
        public int? RegistryOrder { get; } = registryOrder;
        public string ModId { get; } = modId ?? "";
        public IReadOnlyList<string> Tags { get; } = tags?.ToArray() ?? Array.Empty<string>();
        public bool? Wearable { get; } = wearable;
        public IReadOnlyDictionary<string, double> CraftingQualities { get; } = new Dictionary<string, double>(craftingQualities ?? []);
        public int? AmmoRounds { get; private set; }
        public int? AmmoMaxRounds { get; private set; }
        public string AmmoType { get; private set; } = "";
        public double? BatteryCharge { get; private set; }
        public double? BatteryMaxCharge { get; private set; }
        public string BatteryType { get; private set; } = "";
        public double? LiquidTotal { get; private set; }
        public double? LiquidCapacity { get; private set; }
        public IReadOnlyDictionary<string, double> LiquidContents { get; private set; } = new Dictionary<string, double>();
        public IReadOnlyList<string> LiquidQualities { get; private set; } = Array.Empty<string>();
        public CraftingRole? CraftingRoles { get; private set; }

        public ItemInfo WithRuntimeState(int? ammoRounds = null, int? ammoMaxRounds = null, string? ammoType = null,
            double? batteryCharge = null, double? batteryMaxCharge = null, string? batteryType = null,
            double? liquidTotal = null, double? liquidCapacity = null, IEnumerable<KeyValuePair<string, double>>? liquidContents = null)
        {
            var copy = (ItemInfo)MemberwiseClone();
            copy.AmmoRounds = ammoRounds;
            copy.AmmoMaxRounds = ammoMaxRounds;
            copy.AmmoType = ammoType ?? "";
            copy.BatteryCharge = batteryCharge;
            copy.BatteryMaxCharge = batteryMaxCharge;
            copy.BatteryType = batteryType ?? "";
            copy.LiquidCapacity = liquidCapacity;
            copy.LiquidContents = new Dictionary<string, double>(liquidContents ?? []);
            // The provider infers zero only when the catalog supplies a known, empty collection.
            copy.LiquidTotal = liquidTotal ?? (liquidContents == null ? null : copy.LiquidContents.Values.Sum());
            copy.LiquidQualities = Array.Empty<string>();
            return copy;
        }

        public ItemInfo WithLiquidQualities(Func<string, IEnumerable<string>?> resolve)
        {
            if (LiquidContents.Count == 0) return this;
            var copy = (ItemInfo)MemberwiseClone();
            copy.LiquidQualities = LiquidContents.Keys.SelectMany(id => resolve(id) ?? [])
                .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
            return copy;
        }

        public ItemInfo WithCraftingRoles(CraftingRole? roles)
        {
            var copy = (ItemInfo)MemberwiseClone();
            copy.CraftingRoles = roles;
            return copy;
        }
    }

    internal sealed class SortProfile;

    internal static class GameItemCatalog
    {
        public static ItemInfo Describe(Item item) => ((UnknownInventoryTerminal.Tests.CatalogFixture)item.Stats).Metadata;
    }

    internal static class InventorySortApi
    {
        internal static Func<IEnumerable<ItemInfo>, IEnumerable<ItemInfo>> CurrentRule { get; set; } = items => items;

        public static IReadOnlyList<ItemInfo> Sort(IEnumerable<ItemInfo> items, SortProfile? profile = null)
        {
            Assert.IsNull(profile, "The bridge should use the provider's current rules.");
            return CurrentRule(items).ToArray();
        }
    }
}
