// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;

namespace UnknownInventoryTerminal.Core
{
    /// <summary>A single real inventory instance. Aggregation never replaces this identity.</summary>
    public sealed class InventoryEntry
    {
        /// <summary>Creates an immutable projection of a native item.</summary>
        /// <param name="instanceKey">Unique identity within the current game process.</param>
        /// <param name="typeId">Case-sensitive game item ID.</param>
        /// <param name="displayName">Current localized item name.</param>
        /// <param name="containerKey">Unique parent container identity.</param>
        /// <param name="containerName">Human-readable parent path.</param>
        /// <param name="nativeItem">Real item reference; never a reconstructed item.</param>
        /// <param name="icon">Optional native sprite or texture.</param>
        public InventoryEntry(string instanceKey, string typeId, string displayName,
            string containerKey, string containerName, object nativeItem, object? icon = null)
            : this(instanceKey, typeId, displayName, containerKey, containerName, nativeItem, icon, null) { }

        /// <summary>Creates an immutable projection that includes the contents of a liquid container.</summary>
        /// <param name="instanceKey">Unique identity within the current game process.</param>
        /// <param name="typeId">Case-sensitive game item ID.</param>
        /// <param name="displayName">Current localized item name.</param>
        /// <param name="containerKey">Unique parent container identity.</param>
        /// <param name="containerName">Human-readable parent path.</param>
        /// <param name="nativeItem">Real item reference; never a reconstructed item.</param>
        /// <param name="icon">Optional native sprite or texture.</param>
        /// <param name="liquidContentsKey">Canonical key for the liquid types and amounts; empty for an empty container, null when not applicable.</param>
        public InventoryEntry(string instanceKey, string typeId, string displayName,
            string containerKey, string containerName, object nativeItem, object? icon, string? liquidContentsKey)
            : this(instanceKey, typeId, displayName, containerKey, containerName, nativeItem, icon, liquidContentsKey, null) { }

        /// <summary>Captures the item state used for exact display grouping, independently of instance identity.</summary>
        /// <param name="instanceKey">Unique identity within the current game process.</param>
        /// <param name="typeId">Case-sensitive game item ID.</param>
        /// <param name="displayName">Current localized item name.</param>
        /// <param name="containerKey">Unique parent container identity.</param>
        /// <param name="containerName">Human-readable parent path.</param>
        /// <param name="nativeItem">Real item reference; never a reconstructed item.</param>
        /// <param name="icon">Optional native sprite or texture.</param>
        /// <param name="liquidContentsKey">Liquid composition and amounts, or null for a non-liquid item.</param>
        /// <param name="itemStateKey">Immutable, ordinal state key, or null for a legacy projection.</param>
        public InventoryEntry(string instanceKey, string typeId, string displayName,
            string containerKey, string containerName, object nativeItem, object? icon, string? liquidContentsKey, string? itemStateKey)
        {
            if (string.IsNullOrEmpty(instanceKey)) throw new ArgumentException("Instance key is required.", nameof(instanceKey));
            InstanceKey = instanceKey;
            TypeId = typeId ?? throw new ArgumentNullException(nameof(typeId));
            DisplayName = string.IsNullOrEmpty(displayName) ? TypeId : displayName;
            ContainerKey = containerKey ?? throw new ArgumentNullException(nameof(containerKey));
            ContainerName = containerName ?? throw new ArgumentNullException(nameof(containerName));
            NativeItem = nativeItem ?? throw new ArgumentNullException(nameof(nativeItem));
            Icon = icon;
            LiquidContentsKey = liquidContentsKey;
            ItemStateKey = itemStateKey;
        }
        /// <summary>Unique instance identity, independent of type ID.</summary>
        public string InstanceKey { get; }
        /// <summary>Native, case-sensitive item type ID.</summary>
        public string TypeId { get; }
        /// <summary>Localized display name.</summary>
        public string DisplayName { get; }
        /// <summary>Unique parent identity, so identical bags remain distinct.</summary>
        public string ContainerKey { get; }
        /// <summary>Display path of the containing bag, equipment, or hands.</summary>
        public string ContainerName { get; }
        /// <summary>Real game item. Consumers must validate ownership again before interaction.</summary>
        public object NativeItem { get; }
        /// <summary>Native sprite or texture; null when unavailable.</summary>
        public object? Icon { get; }
        /// <summary>Liquid types and amounts; empty for empty liquid containers, null for other items.</summary>
        public string? LiquidContentsKey { get; }
        /// <summary>Opaque snapshot of item data, excluding identity and parent location. Compare ordinally within a session.</summary>
        public string? ItemStateKey { get; }

        internal (string Type, string? LiquidContents, string? State) GroupKey => (TypeId, LiquidContentsKey, ItemStateKey);
    }

    /// <summary>Display grouping mode. Neither mode mutates native inventories.</summary>
    public enum InventoryViewMode
    {
        /// <summary>Combine instances with identical type, liquid contents and item state.</summary>
        Merged,
        /// <summary>Keep parent containers distinct and group identical items within each.</summary>
        ByContainer
    }

    /// <summary>A display row retains every underlying real instance.</summary>
    public sealed class InventoryRow
    {
        internal InventoryRow(List<InventoryEntry> entries, bool sorted = false)
        {
            // The projection owns this list and never mutates it after publication.
            if (!sorted && entries.Count > 1) entries.Sort((a, b) => string.CompareOrdinal(a.InstanceKey, b.InstanceKey));
            Instances = entries.AsReadOnly();
        }
        /// <summary>Instances represented by this row; choose one explicitly for interaction.</summary>
        public IReadOnlyList<InventoryEntry> Instances { get; }
        /// <summary>Number of real item objects, not fluid volume or ammunition loaded into a weapon.</summary>
        public int Count => Instances.Count;
        /// <summary>Representative entry for text and icon rendering.</summary>
        public InventoryEntry First => Instances[0];

        internal InventoryRow? Filter(Func<InventoryEntry, bool> keep)
        {
            int i = 0;
            while (i < Count && keep(Instances[i])) i++;
            if (i == Count) return this;
            if (Count == 1) return null;
            var subset = new List<InventoryEntry>();
            for (int j = 0; j < i; j++) subset.Add(Instances[j]);
            for (i++; i < Count; i++)
                if (keep(Instances[i])) subset.Add(Instances[i]);
            return subset.Count == 0 ? null : new InventoryRow(subset, sorted: true);
        }
    }

    /// <summary>Builds filtered, sorted display rows without changing the source snapshot.</summary>
    public static class InventoryProjection
    {
        /// <summary>Deduplicates instance identities, filters, then groups by exact type, state, contents and optional parent identity.</summary>
        /// <param name="source">Snapshot of native item projections.</param>
        /// <param name="mode">Merged or by-container view.</param>
        /// <param name="search">Search matcher registry.</param>
        /// <param name="query">Search expression; whitespace separates AND terms and | separates alternatives.</param>
        /// <returns>Read-only deterministic display rows, preserving native instances.</returns>
        public static IReadOnlyList<InventoryRow> Build(IEnumerable<InventoryEntry> source,
            InventoryViewMode mode, SearchRegistry search, string? query)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            if (search == null) throw new ArgumentNullException(nameof(search));
            int capacity = source is IReadOnlyCollection<InventoryEntry> items ? items.Count : 0;
            var seen = new HashSet<string>(capacity, StringComparer.Ordinal);
            var matches = search.Compile(query);
            bool byContainer = mode == InventoryViewMode.ByContainer;
            var groups = new Dictionary<((string, string?, string?), string), List<InventoryEntry>>();
            foreach (var entry in source)
            {
                if (!seen.Add(entry.InstanceKey) || !matches(entry)) continue;
                var key = (entry.GroupKey, byContainer ? entry.ContainerKey : "");
                if (!groups.TryGetValue(key, out var group)) groups.Add(key, group = new List<InventoryEntry>(1));
                group.Add(entry);
            }
            var rows = new InventoryRow[groups.Count];
            int index = 0;
            foreach (var group in groups.Values) rows[index++] = new InventoryRow(group);
            // Distinct groups always differ in at least one of the ordinal tie breakers.
            Array.Sort(rows, (a, b) => Compare(a.First, b.First, byContainer));
            return Array.AsReadOnly(rows);
        }

        // Subsets keep their instance order and grouping. Only a different representative
        // can affect the name order. Do not mutate rows held by TerminalItemsApi callers.
        internal static IReadOnlyList<InventoryRow> FilterMerged(IReadOnlyList<InventoryRow> rows, Func<InventoryEntry, bool> keep)
        {
            List<InventoryRow>? result = null;
            bool reorder = false;
            for (int r = 0; r < rows.Count; r++)
            {
                var row = rows[r];
                var filtered = row.Filter(keep);
                if (result == null)
                {
                    if (ReferenceEquals(row, filtered)) continue;
                    result = new List<InventoryRow>(rows.Count);
                    for (int j = 0; j < r; j++) result.Add(rows[j]);
                }
                if (filtered == null) continue;
                reorder |= row.First.DisplayName != filtered.First.DisplayName;
                result.Add(filtered);
            }
            if (result == null) return rows;
            if (reorder) result.Sort((a, b) => Compare(a.First, b.First, false));
            return result.AsReadOnly();
        }

        private static int Compare(InventoryEntry a, InventoryEntry b, bool byContainer)
        {
            var names = StringComparer.OrdinalIgnoreCase;
            int result = byContainer ? names.Compare(a.ContainerName, b.ContainerName) : 0;
            if (result == 0) result = names.Compare(a.DisplayName, b.DisplayName);
            if (result == 0) result = string.CompareOrdinal(a.TypeId, b.TypeId);
            if (result == 0 && byContainer) result = string.CompareOrdinal(a.ContainerKey, b.ContainerKey);
            if (result == 0) result = string.CompareOrdinal(a.LiquidContentsKey, b.LiquidContentsKey);
            return result != 0 ? result : string.CompareOrdinal(a.ItemStateKey, b.ItemStateKey);
        }
    }
}
