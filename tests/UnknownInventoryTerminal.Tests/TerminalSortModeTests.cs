// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class TerminalSortModeTests
{
    [TestMethod]
    [DataRow((int)TerminalSortMode.Name, "按名称排序", "Sort by name", 0, 64, 16)]
    [DataRow((int)TerminalSortMode.Quantity, "按数量排序", "Sort by quantity", 16, 64, 16)]
    [DataRow((int)TerminalSortMode.Rules, "按规则排序", "Sort by rules", 145, 65, 14)]
    public void CurrentModePairsItsLocalizedHintWithItsAtlasIcon(int mode, string chinese, string english, int x, int y, int size)
    {
        var sort = TerminalSortModes.Appearance((TerminalSortMode)mode);
        var root = TerminalAssets.RootUnder(AppContext.BaseDirectory);
        var style = Ae2ScreenStyle.Parse(File.ReadAllText(TerminalAssets.ScreenPath(root)));
        style.TryGet(sort.Icon, out var region).Should().BeTrue();
        (region.Texture, region.X, region.Y, region.Width, region.Height).Should().Be(("gui/terminal/ae2_states.png", x, y, size, size));

        foreach (var (language, expected) in new[] { ("zh_cn", chinese), ("en_us", english) })
        {
            var path = Path.Combine(AppContext.BaseDirectory, "Lang", language + ".json");
            TerminalText.Parse(File.ReadAllText(path))[sort.HintKey].Should().Be(expected);
        }
    }

    [TestMethod]
    [DataRow((int)TerminalSortMode.Name, false, (int)TerminalSortMode.Name)]
    [DataRow((int)TerminalSortMode.Quantity, false, (int)TerminalSortMode.Quantity)]
    [DataRow((int)TerminalSortMode.Rules, true, (int)TerminalSortMode.Rules)]
    [DataRow((int)TerminalSortMode.Rules, false, (int)TerminalSortMode.Name)]
    [DataRow(999, true, (int)TerminalSortMode.Name)]
    public void ResolvesSavedModeAgainstCurrentAvailability(int saved, bool rulesAvailable, int expected)
    {
        TerminalSortModes.Resolve((TerminalSortMode)saved, rulesAvailable).Should().Be((TerminalSortMode)expected);
    }

    [TestMethod]
    public void CyclesThroughRulesOnlyWhenTheProviderIsAvailable()
    {
        TerminalSortModes.Next(TerminalSortMode.Name, rulesAvailable: false).Should().Be(TerminalSortMode.Quantity);
        TerminalSortModes.Next(TerminalSortMode.Quantity, rulesAvailable: false).Should().Be(TerminalSortMode.Name);
        TerminalSortModes.Next(TerminalSortMode.Name, rulesAvailable: true).Should().Be(TerminalSortMode.Quantity);
        TerminalSortModes.Next(TerminalSortMode.Quantity, rulesAvailable: true).Should().Be(TerminalSortMode.Rules);
        TerminalSortModes.Next(TerminalSortMode.Rules, rulesAvailable: true).Should().Be(TerminalSortMode.Name);
    }
}
