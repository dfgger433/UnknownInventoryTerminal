// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal
{
    internal enum TerminalBrowseMode { StoredAndCraftable, Stored, Craftable }

    internal sealed class CraftableEntry(string typeId, string displayName, object? icon, bool isLiquid)
    {
        internal string TypeId { get; } = typeId;
        internal string DisplayName { get; } = string.IsNullOrWhiteSpace(displayName) ? typeId : displayName;
        internal object? Icon { get; } = icon;
        internal bool IsLiquid { get; } = isLiquid;
    }

    internal static class BrowseProjection
    {
        internal static TerminalBrowseMode Next(TerminalBrowseMode mode) => mode switch
        {
            TerminalBrowseMode.StoredAndCraftable => TerminalBrowseMode.Stored,
            TerminalBrowseMode.Stored => TerminalBrowseMode.Craftable,
            _ => TerminalBrowseMode.StoredAndCraftable
        };

        internal static bool ShowsStorage(TerminalBrowseMode mode) => mode != TerminalBrowseMode.Craftable;

        internal static IReadOnlyList<CraftableEntry> Craftables(TerminalBrowseMode mode, IEnumerable<InventoryEntry> visibleStorage,
            IEnumerable<CraftableEntry> recipes, string query)
        {
            if (mode == TerminalBrowseMode.Stored) return Array.Empty<CraftableEntry>();
            // Every stored entry is an item, including containers. A recipe producing a liquid is distinct.
            var stored = mode == TerminalBrowseMode.StoredAndCraftable
                ? new HashSet<string>(visibleStorage.Select(entry => entry.TypeId), StringComparer.Ordinal) : null;
            var alternatives = query.Split('|').Select(part => part.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
                .Where(terms => terms.Length != 0).ToArray();
            return recipes.Where(entry => (entry.IsLiquid || stored?.Contains(entry.TypeId) != true) &&
                    (alternatives.Length == 0 || alternatives.Any(terms => terms.All(term => Matches(entry, term)))))
                .GroupBy(entry => (entry.TypeId, entry.IsLiquid)).Select(group => group.First()).ToArray();
        }

        private static bool Matches(CraftableEntry entry, string term) => term[0] == '*'
            ? Contains(entry.TypeId, term.Substring(1)) : Contains(entry.TypeId, term) || Contains(entry.DisplayName, term);

        private static bool Contains(string value, string term) => value.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
