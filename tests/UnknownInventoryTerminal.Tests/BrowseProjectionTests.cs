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
    public void CombinedModeDeduplicatesOutputsWithoutMergingItemsAndLiquids()
    {
        var stored = new[] { new InventoryEntry("1", "part", "Part", "bag", "Bag", new object(), null, "water") };
        var outputs = new[] { Output("part"), Output("Part"), Output("part", liquid: true), Output("new"), Output("new") };

        BrowseProjection.Craftables(TerminalBrowseMode.StoredAndCraftable, stored, outputs, "")
            .Select(entry => (entry.TypeId, entry.IsLiquid)).Should().Equal(("Part", false), ("part", true), ("new", false));
        BrowseProjection.Craftables(TerminalBrowseMode.Stored, stored, outputs, "").Should().BeEmpty();
        BrowseProjection.Craftables(TerminalBrowseMode.Craftable, stored, outputs, "")
            .Select(entry => (entry.TypeId, entry.IsLiquid)).Should().Equal(("part", false), ("Part", false), ("part", true), ("new", false));
        BrowseProjection.ShowsStorage(TerminalBrowseMode.StoredAndCraftable).Should().BeTrue();
        BrowseProjection.ShowsStorage(TerminalBrowseMode.Stored).Should().BeTrue();
        BrowseProjection.ShowsStorage(TerminalBrowseMode.Craftable).Should().BeFalse();

        static CraftableEntry Output(string id, bool liquid = false) => new(id, id, null, liquid);
    }

    [TestMethod]
    public void RecipeSearchSupportsNamesExactSourceIdentityAndExistingQuerySyntax()
    {
        var outputs = new[] { new CraftableEntry("ironpart", "Iron part", null, false),
            new CraftableEntry("bronze", "Small gear", null, false), new CraftableEntry("woodpart", "Wood part", null, false) };
        BrowseProjection.Craftables(TerminalBrowseMode.Craftable, Array.Empty<InventoryEntry>(), outputs, "iron part | *BRONZE gear")
            .Select(entry => entry.TypeId).Should().Equal("ironpart", "bronze");
        BrowseProjection.Craftables(TerminalBrowseMode.Craftable, Array.Empty<InventoryEntry>(), outputs, "*gear")
            .Should().BeEmpty();
    }
}
