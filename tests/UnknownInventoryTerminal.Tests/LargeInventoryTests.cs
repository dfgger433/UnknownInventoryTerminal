// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class LargeInventoryTests
{
    private const TerminalBrowseMode Mixed = TerminalBrowseMode.StoredAndCraftable;
    private static InventoryEntry Item(string key, string type, string name, string? liquid = null) =>
        new(key, type, name, "bag", "Pack", new object(), null, liquid);

    [TestMethod]
    public void CaptureReusesUnchangedEntriesButNeverMutatesPublishedSnapshots()
    {
        var a = Item("a", "type", "A");
        var b = Item("b", "type", "B");
        var c = Item("c", "type", "C");
        InventoryEntry[] original = [a, b, c];
        IReadOnlyList<InventoryEntry> Capture(params InventoryEntry[] values)
        {
            var scan = new StorageProjection.Capture(original);
            foreach (var e in values)
                scan.Add(e.InstanceKey, e.TypeId, e.DisplayName, e.ContainerKey, e.ContainerName, e.NativeItem, e.Icon, e.LiquidContentsKey);
            return scan.Finish();
        }

        Assert.AreSame(original, Capture(a, b, c));
        Assert.AreEqual(2, Capture(a, b).Count);
        Assert.AreEqual(4, Capture(a, b, c, Item("d", "type", "D")).Count);
        Assert.AreSame(c.NativeItem, Capture(c, b, a)[0].NativeItem);
        foreach (var changed in new InventoryEntry[]
        {
            new("b", "type", "B", "bag", "Pack", new object()),
            new("b", "type", "B", "bag", "Pack", b.NativeItem, new object()),
            new("b", "type", "B", "bag", "Pack", b.NativeItem, null, ""),
            new("b", "type", "B", "bag2", "Pack", b.NativeItem),
            new("b", "type", "B", "bag", "Other", b.NativeItem),
            new("b", "type", "Another", "bag", "Pack", b.NativeItem),
            new("b", "TYPE", "B", "bag", "Pack", b.NativeItem),
            new("new", "type", "B", "bag", "Pack", b.NativeItem)
        })
        {
            var entries = Capture(a, changed, c);
            Assert.AreSame(a, entries[0]);
            Assert.AreNotSame(b, entries[1]);
            Assert.AreSame(c, entries[2]);
            Assert.AreSame(b, original[1]);
        }
    }

    [TestMethod]
    public void SearchesReevaluateLiveMatchersInSourceOrderAndReplaceRepresentatives()
    {
        var projection = new StorageProjection();
        var search = new SearchRegistry();
        InventoryEntry[] source = [Item("b", "t", "Z"), Item("a", "t", "A"), Item("c", "u", "M")];
        var before = projection.Rows(source, search, "");
        Assert.AreSame(before, projection.Rows(source, search, " "));
        var calls = new List<string>();
        string excluded = "a";
        using var token = search.RegisterMatcher((entry, term) =>
        {
            calls.Add(entry.InstanceKey);
            return entry.InstanceKey != excluded;
        });
        var filtered = projection.Rows(source, search, "live");
        CollectionAssert.AreEqual(new[] { "b", "a", "c" }, calls);
        Assert.AreSame(source[2], filtered[0].First);
        Assert.AreSame(source[0], filtered[1].First);
        excluded = "b";
        Assert.AreSame(source[1], projection.Rows(source, search, "live")[0].First);
        token.Dispose();
        Assert.IsEmpty(projection.Rows(source, search, "live"));
        Assert.AreEqual(2, before[0].Count);
        Assert.AreSame(before, projection.Rows(source, search, ""));
        Assert.AreEqual(1, projection.Rows([source[2]], search, "").Count);
        Assert.IsEmpty(projection.Rows([source[1], Item("a", "x", "duplicate")], search, "duplicate"));
    }

    [TestMethod]
    public void ProviderChangesTakeEffectBetweenTermsAndNeverDuringTheCurrentCallback()
    {
        var search = new SearchRegistry();
        var item = Item("a", "t", "A");
        IDisposable? first = null;
        first = search.RegisterMatcher((_, _) =>
        {
            first!.Dispose();
            search.RegisterMatcher((_, _) => true);
            return false;
        });
        Assert.IsFalse(search.Matches(item, "absent"));
        Assert.IsTrue(search.Matches(item, "absent"));
        Assert.IsFalse(search.Matches(item, "*absent"));
        Assert.IsTrue(search.Matches(item, "| * |"));
    }

    [TestMethod]
    [DataRow(2001, 2)]
    [DataRow(5000, 3)]
    [DataRow(10003, 8)]
    public void RingCoversEveryInstanceAndDropsUnusedSlotsAfterShrinking(int count, int rows)
    {
        var source = Enumerable.Range(0, count).Select(i => Item(i.ToString("D6"), "same", "A")).ToArray();
        var merged = InventoryProjection.Build(source, InventoryViewMode.Merged, new SearchRegistry(), "");
        var grid = new StorageGrid();
        grid.Build(merged, [], Mixed, TerminalSortMode.Quantity, true, merged.Single(), null);
        var seen = new HashSet<object>();
        for (int row = 0; row <= Ae2TerminalLayout.ContentRows(count) - rows; row++)
        {
            var view = grid.Visible(row, rows);
            var occupied = new HashSet<int>();
            for (int i = view.Start; i < view.End; i++)
            {
                Assert.IsTrue(occupied.Add(view.Slot(i)));
                Assert.AreSame(source[i], grid[i].Entry);
                seen.Add(grid[i].Entry!.NativeItem);
            }
            for (int slot = -1; slot <= rows * 6; slot++) Assert.AreEqual(occupied.Contains(slot), view.Mounted(slot));
        }
        Assert.AreEqual(count, seen.Count);
        Assert.AreEqual(count, grid.Visible(int.MaxValue, rows).End);
        grid.Build(merged, [], Mixed, TerminalSortMode.Name, false, null, null);
        var shrunk = grid.Visible(999, 2);
        Assert.AreEqual(0, shrunk.Start);
        Assert.AreEqual(1, shrunk.End);
        Assert.IsFalse(shrunk.Mounted(1));
        Assert.AreSame(merged[0], grid[0].Row);
        grid.Clear();
        Assert.AreEqual(0, grid.Count);
    }

    [TestMethod]
    public void CombinedGridMatchesStableLegacyOrderingIncludingTiesAndDuplicatePatterns()
    {
        var source = Enumerable.Range(0, 5000).Select(i => Item(i.ToString(), $"t{i % 2600}", $"N{i % 7}",
            i % 3 == 0 ? "" : null)).ToArray();
        var rows = InventoryProjection.Build(source, InventoryViewMode.Merged, new SearchRegistry(), "");
        CraftableEntry[] recipes = [new("virtual:t1", "t1", "N1", null, false), new("liquid:t2", "t2", "N2", null, true),
            new("VIRTUAL:T1", "t1", "Z", null, false), new("virtual:q", "t1", "n1", null, false)];
        var grid = new StorageGrid();
        foreach (var sort in new[] { TerminalSortMode.Name, TerminalSortMode.Quantity, TerminalSortMode.Rules })
        foreach (bool descending in new[] { true, false })
        {
            grid.Build(rows, recipes, Mixed, sort, descending, null, null);
            IEnumerable<StorageGrid.Cell> expected = rows.Select(r => new StorageGrid.Cell(r, null))
                .Concat(recipes.Select(c => new StorageGrid.Cell(null, c)))
                .OrderBy(c => c.Entry?.DisplayName ?? c.Output!.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Entry?.TypeId ?? c.Output!.TypeId, StringComparer.Ordinal)
                .ThenBy(c => c.Entry?.LiquidContentsKey, StringComparer.Ordinal);
            if (sort == TerminalSortMode.Quantity) expected = descending
                ? expected.OrderByDescending(c => c.Row?.Count ?? 0) : expected.OrderBy(c => c.Row?.Count ?? 0);
            if (sort == TerminalSortMode.Name && descending) expected = expected.Reverse();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var ordered = expected.Where(c => c.Output == null || seen.Add(c.Output.BrowseId)).ToArray();
            Assert.AreEqual(ordered.Length, grid.Count);
            for (int i = 0; i < ordered.Length; i++)
            {
                Assert.AreSame(ordered[i].Row, grid[i].Row);
                Assert.AreSame(ordered[i].Output, grid[i].Output);
            }
        }
        grid.Build(rows, recipes, Mixed, TerminalSortMode.Rules, true, null, rows.Reverse().ToArray());
        Assert.AreSame(rows[^1], grid[0].Row);
        Assert.AreSame(recipes[0], grid[rows.Count].Output);
        grid.Build(rows, recipes, TerminalBrowseMode.Craftable, TerminalSortMode.Quantity, true, null, null);
        Assert.AreEqual(3, grid.Count);
        Assert.AreSame(recipes[0], grid[0].Output);
    }
}
