// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal
{
    // Full logical order, independent of how many native controls are mounted. Never sort
    // a viewport in isolation: duplicate patterns and ties can straddle page boundaries.
    internal sealed class StorageGrid
    {
        internal readonly struct Cell(InventoryRow? row, CraftableEntry? output, InventoryEntry? instance = null)
        {
            internal readonly InventoryRow? Row = row;
            internal readonly CraftableEntry? Output = output;
            internal readonly InventoryEntry? Entry = instance ?? row?.First;
        }

        private readonly List<Cell> _cells = new();
        private readonly HashSet<string> _seen = new(StringComparer.OrdinalIgnoreCase);
        private InventoryRow? _selection;
        internal int Count => _selection?.Count ?? _cells.Count;
        internal Cell this[int index] => _selection != null ? new Cell(null, null, _selection.Instances[index]) : _cells[index];

        internal void Clear()
        {
            _selection = null;
            _cells.Clear();
            _seen.Clear();
        }

        internal void Build(IReadOnlyList<InventoryRow> rows, IReadOnlyList<CraftableEntry> recipes,
            TerminalBrowseMode browse, TerminalSortMode sort, bool descending, InventoryRow? selection,
            IReadOnlyList<InventoryRow>? ruleRows)
        {
            Clear();
            _selection = selection;
            if (selection != null) return;
            if (browse == TerminalBrowseMode.Craftable || ruleRows != null)
            {
                // Rules are live provider results. Append recipes in NEI order in both directions.
                if (ruleRows != null && browse != TerminalBrowseMode.Craftable)
                    for (int i = 0; i < ruleRows.Count; i++) _cells.Add(new Cell(ruleRows[i], null));
                for (int i = 0; i < recipes.Count; i++) AddRecipe(recipes[i]);
                return;
            }

            // Rows already have the exact name order. Stable quantity sort only needs
            // to compare counts; recipe counts are zero and always form a separate run.
            if (sort == TerminalSortMode.Quantity && !descending) AddRecipes();
            if (sort == TerminalSortMode.Quantity)
            {
                bool sameCount = true;
                for (int i = 1; i < rows.Count; i++)
                    if (rows[i].Count != rows[0].Count) { sameCount = false; break; }
                if (!sameCount) rows = (descending ? rows.OrderByDescending(r => r.Count) : rows.OrderBy(r => r.Count)).ToArray();
            }
            if (recipes.Count == 0 || sort == TerminalSortMode.Quantity)
            {
                for (int i = 0; i < rows.Count; i++) _cells.Add(new Cell(rows[i], null));
                if (sort == TerminalSortMode.Quantity && descending) AddRecipes();
                if (sort == TerminalSortMode.Name && descending) _cells.Reverse();
                return;
            }

            // Stable merge: storage precedes patterns on an exact tie before reversal.
            var reverse = sort == TerminalSortMode.Name && descending;
            int step = reverse ? -1 : 1, index = reverse ? rows.Count - 1 : 0;
            var ordered = ByName();
            foreach (var recipe in reverse ? ordered.Reverse() : ordered)
            {
                while ((uint)index < rows.Count)
                {
                    var entry = rows[index].First;
                    int cmp = StringComparer.OrdinalIgnoreCase.Compare(entry.DisplayName, recipe.DisplayName);
                    if (cmp == 0) cmp = string.CompareOrdinal(entry.TypeId, recipe.TypeId);
                    if (cmp == 0) cmp = string.CompareOrdinal(entry.LiquidContentsKey, null);
                    if (reverse ? cmp <= 0 : cmp > 0) break;
                    _cells.Add(new Cell(rows[index], null));
                    index += step;
                }
                AddRecipe(recipe);
            }
            for (; (uint)index < rows.Count; index += step) _cells.Add(new Cell(rows[index], null));

            IEnumerable<CraftableEntry> ByName() => recipes.OrderBy(r => r.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.TypeId, StringComparer.Ordinal);
            void AddRecipes()
            {
                if (recipes.Count != 0) foreach (var recipe in ByName()) AddRecipe(recipe);
            }
        }

        private void AddRecipe(CraftableEntry recipe)
        {
            if (_seen.Add(recipe.BrowseId)) _cells.Add(new Cell(null, recipe));
        }

        internal readonly struct Viewport
        {
            internal readonly int Start, End;
            private readonly int _capacity;

            internal Viewport(int count, int scrollRow, int visibleRows)
            {
                int max = Math.Max(0, Ae2TerminalLayout.ContentRows(count) - visibleRows);
                _capacity = visibleRows * Ae2TerminalLayout.Columns;
                Start = Math.Min(max, Math.Max(0, scrollRow)) * Ae2TerminalLayout.Columns;
                End = Math.Min(count, Start + _capacity);
            }

            internal int Slot(int index) => index % _capacity;
            internal bool Mounted(int slot) => (uint)slot < _capacity &&
                (slot - Slot(Start) + _capacity) % _capacity < End - Start;
        }

        internal Viewport Visible(int scrollRow, int visibleRows) => new(Count, scrollRow, visibleRows);
    }
}
