// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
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
            TerminalBrowseMode.StoredAndCraftable => TerminalBrowseMode.Stored,
            TerminalBrowseMode.Stored => TerminalBrowseMode.Craftable,
            _ => TerminalBrowseMode.StoredAndCraftable
        };

        internal static bool ShowsStorage(TerminalBrowseMode mode) => mode != TerminalBrowseMode.Craftable;

        // Craftable entries are already resolved, filtered, and ordered by NEI's OrderPatternQuery.
        // Only hide craftable-only item entries that are already represented in visible storage.
        internal static IReadOnlyList<CraftableEntry> Craftables(TerminalBrowseMode mode, IReadOnlyList<InventoryRow> visibleStorage,
            IReadOnlyList<CraftableEntry> neiCraftables)
        {
            if (mode == TerminalBrowseMode.Stored) return Array.Empty<CraftableEntry>();
            if (mode == TerminalBrowseMode.Craftable || neiCraftables.Count == 0) return neiCraftables;
            // The pattern library can be much smaller than storage. Index only its item IDs.
            var candidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < neiCraftables.Count; i++)
                if (IsItem(neiCraftables[i])) candidates.Add(neiCraftables[i].TypeId);
            for (int i = 0; i < visibleStorage.Count && candidates.Count != 0; i++)
                candidates.Remove(visibleStorage[i].First.TypeId);
            var result = new List<CraftableEntry>(neiCraftables.Count);
            for (int i = 0; i < neiCraftables.Count; i++)
            {
                var entry = neiCraftables[i];
                if (!IsItem(entry) || candidates.Contains(entry.TypeId)) result.Add(entry);
            }
            return result;

            static bool IsItem(CraftableEntry entry) => entry.BrowseId.StartsWith("item:", StringComparison.OrdinalIgnoreCase);
        }
    }
}
