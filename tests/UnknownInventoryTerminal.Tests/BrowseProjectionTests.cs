// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class BrowseProjectionTests
{
    [TestMethod]
    public void BrowseModeCyclesThroughTheThreeRequestedViews()
    {
        BrowseProjection.Next(TerminalBrowseMode.StoredAndCraftable).Should().Be(TerminalBrowseMode.Stored);
        BrowseProjection.Next(TerminalBrowseMode.Stored).Should().Be(TerminalBrowseMode.Craftable);
        BrowseProjection.Next(TerminalBrowseMode.Craftable).Should().Be(TerminalBrowseMode.StoredAndCraftable);
    }

    [TestMethod]
    public void CombinedModeHidesStoredItemsWithoutHidingOtherOutputKindsAndCraftableModePreservesNeiOrder()
    {
        var stored = InventoryProjection.Build(new[] { new InventoryEntry("1", "part", "Part", "bag", "Bag", new object(), null, "water") },
            InventoryViewMode.Merged, new SearchRegistry(), "");
        var neiCraftables = new[]
        {
            Output("item:part", "part"),
            Output("item:PART", "PART"),
            Output("liquid:part", "part", liquid: true),
            Output("virtual:part", "part"),
            Output("item:new", "new")
        };

        BrowseProjection.Craftables(TerminalBrowseMode.StoredAndCraftable, stored, neiCraftables)
            .Select(entry => (entry.BrowseId, entry.IsLiquid)).Should().Equal(("liquid:part", true), ("virtual:part", false), ("item:new", false));
        BrowseProjection.Craftables(TerminalBrowseMode.Stored, stored, neiCraftables).Should().BeEmpty();
        BrowseProjection.Craftables(TerminalBrowseMode.Craftable, stored, neiCraftables)
            .Select(entry => entry.BrowseId).Should().Equal("item:part", "item:PART", "liquid:part", "virtual:part", "item:new");
        BrowseProjection.ShowsStorage(TerminalBrowseMode.StoredAndCraftable).Should().BeTrue();
        BrowseProjection.ShowsStorage(TerminalBrowseMode.Stored).Should().BeTrue();
        BrowseProjection.ShowsStorage(TerminalBrowseMode.Craftable).Should().BeFalse();

        static CraftableEntry Output(string browseId, string typeId, bool liquid = false) => new(browseId, typeId, typeId, null, liquid);
    }
}
