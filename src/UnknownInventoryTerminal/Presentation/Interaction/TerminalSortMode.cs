// SPDX-License-Identifier: GPL-3.0-only

namespace UnknownInventoryTerminal
{
    internal enum TerminalSortMode { Name, Quantity, Rules }

    internal static class TerminalSortModes
    {
        internal static (Ae2Image Icon, string HintKey, string Fallback) Appearance(TerminalSortMode mode) => mode switch
        {
            TerminalSortMode.Quantity => (Ae2Image.SortAmount, "terminal.sortQuantity", "#"),
            TerminalSortMode.Rules => (Ae2Image.SortRules, "terminal.sortRules", "R"),
            _ => (Ae2Image.SortName, "terminal.sortName", "A")
        };

        internal static TerminalSortMode Resolve(TerminalSortMode preferred, bool rulesAvailable) => preferred switch
        {
            TerminalSortMode.Quantity => TerminalSortMode.Quantity,
            TerminalSortMode.Rules when rulesAvailable => TerminalSortMode.Rules,
            _ => TerminalSortMode.Name
        };

        internal static TerminalSortMode Next(TerminalSortMode current, bool rulesAvailable) => current switch
        {
            TerminalSortMode.Name => TerminalSortMode.Quantity,
            TerminalSortMode.Quantity when rulesAvailable => TerminalSortMode.Rules,
            _ => TerminalSortMode.Name
        };
    }
}
