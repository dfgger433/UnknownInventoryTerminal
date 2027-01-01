// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace UnknownInventoryTerminal
{
    // Pins refer to native objects for the current body, never item types or saved instance IDs.
    internal sealed class TerminalPins<TOwner, TItem>(int pageSize) where TOwner : class where TItem : class
    {
        private readonly List<TItem> _items = new();
        private readonly HashSet<TItem> _pinned = new(new Identity());
        private sealed class Identity : IEqualityComparer<TItem>
        {
            public bool Equals(TItem? x, TItem? y) => ReferenceEquals(x, y);
            public int GetHashCode(TItem obj) => RuntimeHelpers.GetHashCode(obj);
        }
        private TOwner? _owner;
        internal int Page { get; private set; }
        internal int Count => _items.Count;
        internal int PageCount => (_items.Count + pageSize - 1) / pageSize;
        internal bool Contains(TItem item) => _pinned.Contains(item);

        // Move the pinned item to the requested list position.
        internal bool Move(TItem item, int destinationIndex)
        {
            var sourceIndex = IndexOf(item);
            if (sourceIndex < 0) return false;

            destinationIndex = Math.Min(Math.Max(destinationIndex, 0), _items.Count - 1);
            if (destinationIndex == sourceIndex) return false;

            _items.RemoveAt(sourceIndex);
            _items.Insert(destinationIndex, item);
            Page = destinationIndex / pageSize;
            return true;
        }

        private int IndexOf(TItem item)
        {
            for (var i = 0; i < _items.Count; i++)
                if (ReferenceEquals(_items[i], item)) return i;
            return -1;
        }

        internal void SetOwner(TOwner owner)
        {
            if (ReferenceEquals(_owner, owner)) return;
            _owner = owner;
            _items.Clear();
            _pinned.Clear();
            Page = 0;
        }

        internal void Toggle(TItem item)
        {
            if (!_pinned.Add(item))
            {
                _pinned.Remove(item);
                _items.RemoveAt(IndexOf(item));
                ClampPage();
            }
            else
            {
                _items.Add(item);
                Page = PageCount - 1;
            }
        }

        internal void Prune(Predicate<TItem> keep)
        {
            _items.RemoveAll(item => !keep(item) && _pinned.Remove(item));
            ClampPage();
        }

        internal void MovePage(int direction)
        {
            if (PageCount > 1) Page = (Page + Math.Sign(direction) + PageCount) % PageCount;
        }

        internal IEnumerable<TItem> VisibleItems()
        {
            var end = Math.Min((Page + 1) * pageSize, _items.Count);
            for (var i = Page * pageSize; i < end; i++) yield return _items[i];
        }

        private void ClampPage() => Page = Math.Min(Page, Math.Max(0, PageCount - 1));
    }
}
