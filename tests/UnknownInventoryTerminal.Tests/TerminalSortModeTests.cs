// SPDX-License-Identifier: GPL-3.0-only
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class TerminalSortModeTests
{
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
