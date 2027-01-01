// SPDX-License-Identifier: GPL-3.0-only
using System.Linq;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class LiquidContentsSnapshotTests
{
    private static Item Bag(params (string Id, float Amount)[] contents)
    {
        var liquid = new WaterContainerItem();
        foreach (var (id, amount) in contents)
            liquid.stack.Add(new LiquidStack { liquidId = id, amount = amount });
        return new Item { Liquid = liquid };
    }

    private static InventoryEntry Capture(string key, Item item, string type = "ivbag", string parent = "pack") =>
        new(key, type, "IV bag", parent, parent, item, null, LiquidContentsSnapshot.CaptureKey(item));

    [TestMethod]
    public void Build_GroupsOnlyMatchingContentsWithinAnItemType()
    {
        var waterA = Bag(("water", 100));
        var waterB = Bag(("water", 100));
        var entries = new[]
        {
            Capture("z", waterB, parent: "other-pack"),
            Capture("b", Bag(("saline", 100))),
            Capture("c", Bag()),
            Capture("a", waterA),
            Capture("d", Bag(("water", 100)), type: "bottle"),
            Capture("e", Bag(("water", 100), ("saline", 10))),
            Capture("f", Bag(("water", 20))),
            Capture("g", Bag(("water", 20)), parent: "other-pack")
        };

        var rows = InventoryProjection.Build(entries, InventoryViewMode.Merged, new SearchRegistry(), null);

        rows.Select(row => row.First.InstanceKey).Should().BeEquivalentTo("d", "c", "f", "a", "b", "e");
        rows.Where(row => row.Count == 1).Select(row => row.First.InstanceKey).Should().BeEquivalentTo("d", "c", "b", "e");
        rows.Single(row => row.First.InstanceKey == "a").Instances.Select(entry => entry.NativeItem).Should().Equal(waterA, waterB);
        rows.Single(row => row.First.InstanceKey == "f").Instances.Select(entry => entry.InstanceKey).Should().Equal("f", "g");
        InventoryProjection.Build(entries.Reverse(), InventoryViewMode.Merged, new SearchRegistry(), null)
            .Select(row => row.First.InstanceKey).Should().Equal(rows.Select(row => row.First.InstanceKey));
        InventoryProjection.Build(entries, InventoryViewMode.ByContainer, new SearchRegistry(), null)
            .Should().OnlyContain(row => row.Count == 1);
    }

    [TestMethod]
    public void CaptureKey_NormalizesOrderButPreservesExactAmountsPerLiquid()
    {
        var first = Bag(("mod:blue", 40), ("water", 15), ("water", 20));
        var second = Bag(("water", 35), ("mod:blue", 40), ("saline", 0));

        LiquidContentsSnapshot.CaptureKey(first).Should().Be(LiquidContentsSnapshot.CaptureKey(second));
        LiquidContentsSnapshot.CaptureKey(first).Should().NotBe(LiquidContentsSnapshot.CaptureKey(Bag(("water", 40), ("mod:blue", 35))));
        LiquidContentsSnapshot.CaptureKey(first).Should().NotBe(LiquidContentsSnapshot.CaptureKey(Bag(("water", 35.001f), ("mod:blue", 40))));
        LiquidContentsSnapshot.CaptureKey(first).Should().NotBe(LiquidContentsSnapshot.CaptureKey(Bag(("water", 35))));
        LiquidContentsSnapshot.CaptureKey(first).Should().NotBe(LiquidContentsSnapshot.CaptureKey(Bag(("MOD:blue", 40), ("water", 35))));
        LiquidContentsSnapshot.CaptureKey(Bag(("a::b", 1))).Should().NotBe(LiquidContentsSnapshot.CaptureKey(Bag(("a:", 1), ("b", 1))));
    }

    [TestMethod]
    public void CaptureKey_DistinguishesEmptyContainersAndUpdatesOnTheNextSnapshot()
    {
        var item = Bag(("water", 20));
        item.Liquid!.stack.Add(null);
        item.Liquid.stack.Add(new LiquidStack { amount = 5 });
        item.Liquid.stack.Add(new LiquidStack { liquidId = "invalid", amount = float.NaN });
        var beforeDrain = Capture("a", item);

        item.Liquid.stack[0]!.amount = 0;
        var afterDrain = Capture("a", item);

        beforeDrain.LiquidContentsKey.Should().NotBeNullOrEmpty();
        afterDrain.LiquidContentsKey.Should().BeEmpty();
        LiquidContentsSnapshot.CaptureKey(new Item()).Should().BeNull();
    }
}
