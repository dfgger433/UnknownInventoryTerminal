// SPDX-License-Identifier: GPL-3.0-only

namespace UnknownInventoryTerminal
{
    internal enum TerminalSortMode { Name, Quantity, Rules }

    internal static class TerminalSortModes
    {
        internal static TerminalSortMode Next(TerminalSortMode current, bool rulesAvailable) => current switch
        {
            TerminalSortMode.Name => TerminalSortMode.Quantity,
            TerminalSortMode.Quantity when rulesAvailable => TerminalSortMode.Rules,
            _ => TerminalSortMode.Name
        };
    }
}
