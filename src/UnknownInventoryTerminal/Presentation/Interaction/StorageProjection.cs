// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal
{
    // Only cache the unfiltered projection. A registered matcher can inspect arbitrary live state.
    internal sealed class StorageProjection
    {
        private IReadOnlyList<InventoryEntry>? _source;
        private IReadOnlyList<InventoryRow>? _all;
        private readonly HashSet<InventoryEntry> _matches = new();
        private bool _unique;

        internal IReadOnlyList<InventoryRow> Rows(IReadOnlyList<InventoryEntry> source, SearchRegistry search, string query)
        {
            if (!ReferenceEquals(source, _source))
            {
                _source = source;
                _all = null;
                _matches.Clear();
            }
            if (_all == null)
            {
                _all = InventoryProjection.Build(source, InventoryViewMode.Merged, search, "");
                int count = 0;
                for (int i = 0; i < _all.Count; i++) count += _all[i].Count;
                _unique = count == source.Count;
            }
            if (string.IsNullOrWhiteSpace(query)) return _all;
            // Preserve registration side effects and failure order: test in original source
            // order, never sorted order. Duplicates require first-key-wins before matching.
            if (!_unique)
                return InventoryProjection.Build(source, InventoryViewMode.Merged, search, query);
            var matches = search.Compile(query);
            _matches.Clear();
            for (int i = 0; i < source.Count; i++)
                if (matches(source[i])) _matches.Add(source[i]);
            if (_matches.Count == source.Count) return _all;
            if (_matches.Count == 0) return Array.Empty<InventoryRow>();
            return InventoryProjection.FilterMerged(_all, _matches.Contains);
        }

        // Capture still checks every native field each poll. Copy only on the first change;
        // snapshots retained by integrations must never be modified behind their backs.
        internal struct Capture(IReadOnlyList<InventoryEntry> previous)
        {
            private List<InventoryEntry>? _changed;
            private int _index;

            internal InventoryEntry? Current => _index < previous.Count ? previous[_index] : null;

            internal void Add(string key, string type, string name, string parent, string parentName,
                object item, object? icon, string? contents, string? state = null)
            {
                var old = Current;
                if (old != null && ReferenceEquals(item, old.NativeItem) && ReferenceEquals(icon, old.Icon) &&
                    key == old.InstanceKey && type == old.TypeId && name == old.DisplayName && parent == old.ContainerKey &&
                    parentName == old.ContainerName && contents == old.LiquidContentsKey && state == old.ItemStateKey)
                    _changed?.Add(old);
                else
                    CopyPrefix().Add(new InventoryEntry(key, type, name, parent, parentName, item, icon, contents, state));
                _index++;
            }

            private List<InventoryEntry> CopyPrefix()
            {
                if (_changed != null) return _changed;
                _changed = new List<InventoryEntry>(previous.Count);
                for (int i = 0; i < _index; i++) _changed.Add(previous[i]);
                return _changed;
            }

            internal IReadOnlyList<InventoryEntry> Finish() => _changed == null && _index == previous.Count
                ? previous : CopyPrefix().AsReadOnly();
        }
    }
}
