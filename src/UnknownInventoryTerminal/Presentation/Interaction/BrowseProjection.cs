// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Linq;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal
{
    internal enum TerminalBrowseMode { StoredAndCraftable, Stored, Craftable }

    internal sealed class CraftableEntry(string browseId, string typeId, string displayName, object? icon, bool isLiquid,
        string? recipeName = null, string? badgeText = null)
    {
        internal string BrowseId { get; } = browseId;
        internal string TypeId { get; } = typeId;
        internal string DisplayName { get; } = string.IsNullOrWhiteSpace(displayName) ? typeId : displayName;
        internal object? Icon { get; } = icon;
        internal bool IsLiquid { get; } = isLiquid;
        internal string? RecipeName { get; } = recipeName;
        internal string? BadgeText { get; } = badgeText;
    }

    internal static class BrowseProjection
    {
        internal static TerminalBrowseMode Next(TerminalBrowseMode mode) => mode switch
        {
            TerminalBrowseMode.StoredAndCraftable => TerminalBrowseMode.Craftable,
            TerminalBrowseMode.Craftable => TerminalBrowseMode.Stored,
            _ => TerminalBrowseMode.StoredAndCraftable
        };

        internal static bool ShowsStorage(TerminalBrowseMode mode) => mode != TerminalBrowseMode.Craftable;

        // Craftable entries are already resolved, filtered, and ordered by NEI's OrderPatternQuery.
        // Only hide craftable-only item entries that are already represented in visible storage.
        internal static IReadOnlyList<CraftableEntry> Craftables(TerminalBrowseMode mode, IEnumerable<InventoryEntry> visibleStorage,
            IEnumerable<CraftableEntry> neiCraftables)
        {
            if (mode == TerminalBrowseMode.Stored) return Array.Empty<CraftableEntry>();
            if (mode == TerminalBrowseMode.Craftable) return neiCraftables as IReadOnlyList<CraftableEntry> ?? neiCraftables.ToArray();
            var stored = new HashSet<string>(visibleStorage.Select(entry => entry.TypeId), StringComparer.OrdinalIgnoreCase);
            return neiCraftables.Where(entry => !entry.BrowseId.StartsWith("item:", StringComparison.OrdinalIgnoreCase) ||
                !stored.Contains(entry.TypeId)).ToArray();
        }
    }
}
