// SPDX-License-Identifier: GPL-3.0-only

namespace UnknownInventoryTerminal
{
    // A recycled tile, another pointer or an intervening modal invalidates the click.
    internal sealed class PatternPress
    {
        private (object Tile, string Id, int Pointer, int Button)? _press;

        internal void Press(object tile, string id, int pointer, int button, bool allowed)
        {
            _press = allowed && button is 0 or 1 or 2 && !string.IsNullOrEmpty(id)
                ? (tile, id, pointer, button) : null;
        }

        internal bool Release(object tile, string id, int pointer, int button, bool allowed)
        {
            var press = _press;
            Cancel();
            return allowed && press is { } down && ReferenceEquals(tile, down.Tile) && id == down.Id &&
                pointer == down.Pointer && button == down.Button;
        }

        internal void Leave(object tile)
        {
            if (ReferenceEquals(_press?.Tile, tile)) Cancel();
        }

        internal void Cancel() => _press = null;
    }
}
