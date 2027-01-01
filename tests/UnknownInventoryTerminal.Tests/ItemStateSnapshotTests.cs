// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class ItemStateSnapshotTests
{
    private static string Key(Item item) => new ItemStateSnapshot().Capture(item, LiquidContentsSnapshot.CaptureKey(item));

    [TestMethod]
    public void EachStateHasItsOwnCountAndNativePickupAcrossContainers()
    {
        Item[] items = [new(), new() { condition = .5f }, new(), new() { condition = .5f }, new()];
        var entries = items.Select((item, i) => new InventoryEntry(i.ToString(), item.id, "Widget", (i % 3).ToString(),
            "Bag", item, null, null, Key(item))).ToArray();
        var rows = InventoryProjection.Build(entries.Reverse().Append(entries[1]), InventoryViewMode.Merged, new(), "Widget");
        var grid = new StorageGrid();
        grid.Build(rows, [], TerminalBrowseMode.Stored, TerminalSortMode.Quantity, true, null, null);

        grid.Count.Should().Be(2);
        grid[0].Row!.Count.Should().Be(3);
        grid[1].Row!.Count.Should().Be(2);
        grid[0].Entry!.NativeItem.Should().BeSameAs(items[0]);
        grid[1].Entry!.NativeItem.Should().BeSameAs(items[1]);
        var remaining = InventoryProjection.Build(entries.Where(e => e != grid[1].Entry), InventoryViewMode.Merged, new(), "");
        remaining.Single(r => r.Count == 1).First.NativeItem.Should().BeSameAs(items[3]);
        remaining.Single(r => r.Count == 3).First.NativeItem.Should().BeSameAs(items[0]);
        rows.Sum(r => r.Count).Should().Be(5);
    }

    [TestMethod]
    public void SnapshotReuseEndsWhenOnlyTheNativeStateChanges()
    {
        var item = new Item();
        var saved = new InventoryEntry("a", item.id, "Item", "p", "Pack", item, null, null, Key(item));
        InventoryEntry[] original = [saved];
        var scan = new StorageProjection.Capture(original);
        scan.Add("a", item.id, "Item", "p", "Pack", item, null, null, Key(item));
        scan.Finish().Should().BeSameAs(original);

        item.condition = MathF.BitDecrement(item.condition);
        scan = new StorageProjection.Capture(original);
        scan.Add("a", item.id, "Item", "p", "Pack", item, null, null, Key(item));
        var updated = scan.Finish().Single();
        updated.ItemStateKey.Should().NotBe(saved.ItemStateKey);
        updated.NativeItem.Should().BeSameAs(saved.NativeItem);
    }

    [TestMethod]
    public void StateDistinguishesDataNotShownInTheNameOrRoundedTooltip()
    {
        var items = new Item[]
        {
            new(), new() { label = "A" }, new() { label = "a" }, new() { nameAppend = "A" },
            new() { colorSwatch = 1 }, new() { favourited = true }, new() { wetTime = .1f },
            new() { battery = new() { maxCharge = 9 } }, new() { battery = new() { maxCharge = 10 } },
            new() { Components = { new AmmoScript { rounds = 1 } } }, new() { Components = { new AmmoScript { rounds = 2 } } },
            new() { Components = { new GunScript { safe = true } } }, new() { Components = { new GunScript { safe = false } } },
            new() { Components = { new CustomItemBehaviour { data = [1, "x"] } } },
            new() { Components = { new CustomItemBehaviour { data = ["1", "x"] } } }
        };
        items.Select(Key).Should().OnlyHaveUniqueItems();
    }

    [TestMethod]
    public void CustomDataIsIndependentOfDictionaryInsertionOrderAndFrozenOnCapture()
    {
        var first = new Item { ModData = new() { ["a"] = 5, ["b"] = "a:1" } };
        var second = new Item { ModData = new() { ["b"] = "a:1", ["a"] = 5 } };
        var key = Key(first);
        Key(second).Should().Be(key);
        second.ModData["a"] = 6;
        Key(second).Should().NotBe(key);
    }

    [TestMethod]
    public void NestedBagsCompareVerifiedContentsIncludingMultiplicityAndLiquidAmounts()
    {
        static Item Bag(params Item[] children)
        {
            var bag = new Container();
            foreach (var child in children) { child.Parent = bag; bag.Children.Add(child); }
            return new Item { Container = bag };
        }
        static Item Water() => new() { Liquid = new() { stack = { new() { liquidId = "water", amount = 15 } } } };
        var water = Water();
        var first = Bag(Bag(water), new Item());
        var second = Bag(new Item(), Bag(Water()));
        second.Container!.Children.Add(new Item()); // not a direct inventory member
        Key(first).Should().Be(Key(second));
        Key(first).Should().NotBe(Key(Bag(new Item(), new Item(), Bag(Water()))));
        water.Liquid!.stack[0]!.amount++;
        Key(first).Should().NotBe(Key(second));
    }

    [TestMethod]
    public void GroupRelaysPickupButDraggingBackOrRebindingCannotOpenTheList()
    {
        var press = new GroupPress();
        var entry = new object();
        GroupPress.RelayToItem(grouped: true, dragging: false).Should().BeTrue();
        GroupPress.RelayToItem(grouped: true, dragging: true).Should().BeFalse();
        GroupPress.RelayToItem(grouped: false, dragging: true).Should().BeTrue();
        press.Press(entry);
        press.Move(100f);
        press.Release(entry, 0).Should().BeFalse();
        press.Press(entry);
        press.Release(new object(), 0).Should().BeFalse();
        press.Press(entry);
        press.Release(entry, 1).Should().BeTrue();
        press.Release(entry, 0).Should().BeFalse();
    }
}
