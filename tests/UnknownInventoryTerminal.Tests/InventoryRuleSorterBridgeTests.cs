// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal.Tests
{
    [TestClass]
    [DoNotParallelize]
    public sealed class InventoryRuleSorterBridgeTests
    {
        private const string ProviderId = "casualtiesunknown.inventoryrulesorter";

        [TestMethod]
        public void ReadsCurrentRulesAndPreservesLiveGroupsAndCounts()
        {
            var plugins = BepInEx.Bootstrap.Chainloader.PluginInfos;
            var log = new BepInEx.Logging.ManualLogSource();
            var provider = new BepInEx.BaseUnityPlugin();
            try
            {
                InventoryRuleSorterBridge.IsAvailable(log).Should().BeFalse();
                plugins[ProviderId] = provider;
                InventoryRuleSorterBridge.IsAvailable(log).Should().BeTrue();

                var rows = InventoryProjection.Build(new[]
                {
                    Entry("a", "apple", "Food"), Entry("b", "bandage", "Medical"), Entry("c", "bandage", "Medical")
                }, InventoryViewMode.Merged, new SearchRegistry(), null);

                // The fake provider initially compares the grouped count, then switches to live metadata.
                InventoryRuleSorter.InventorySortApi.SortByCategory = false;
                InventoryRuleSorterBridge.TrySort(log, rows).Should().Equal(rows[1], rows[0]);
                InventoryRuleSorter.InventorySortApi.SortByCategory = true;
                InventoryRuleSorterBridge.TrySort(log, rows).Should().Equal(rows[0], rows[1]);
                rows[1].Instances.Select(entry => entry.InstanceKey).Should().Equal("b", "c");

                provider.isActiveAndEnabled = false;
                InventoryRuleSorterBridge.IsAvailable(log).Should().BeFalse();
                InventoryRuleSorterBridge.TrySort(log, rows).Should().BeNull();
            }
            finally
            {
                plugins.Remove(ProviderId);
                InventoryRuleSorterBridge.IsAvailable(log);
            }

            static InventoryEntry Entry(string key, string id, string category) =>
                new(key, id, id, "bag", "Bag", new Item { fullName = category });
        }
    }
}

// Minimal stand-ins for the BepInEx registry and the optional provider's public API.
namespace BepInEx
{
    internal sealed class BaseUnityPlugin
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
        internal void LogWarning(string message) => Assert.Fail(message);
    }
}

namespace InventoryRuleSorter
{
    internal sealed class ItemInfo(string category, int? count = null)
    {
        public string Category { get; } = category;
        public int? Count { get; } = count;
    }

    internal sealed class SortProfile;

    internal static class GameItemCatalog
    {
        public static ItemInfo Describe(Item item) => new(item.fullName);
    }

    internal static class InventorySortApi
    {
        internal static bool SortByCategory { get; set; }

        public static IReadOnlyList<ItemInfo> Sort(IEnumerable<ItemInfo> items, SortProfile? profile)
        {
            Assert.IsNull(profile, "The bridge should use the provider's current rules.");
            return (SortByCategory ? items.OrderBy(item => item.Category, StringComparer.Ordinal) :
                items.OrderByDescending(item => item.Count)).ToArray();
        }
    }
}
