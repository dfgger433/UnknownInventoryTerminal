// SPDX-License-Identifier: GPL-3.0-only

using System;
using UnityEngine.UI;

namespace UnknownInventoryTerminal
{
    // NEI owns the backpack, but the existing terminal canvas stays behind its IMGUI page.
    internal sealed class TerminalOrderBackdrop : IDisposable
    {
        private readonly GraphicRaycaster _inventory;
        private readonly bool _wasEnabled;

        internal TerminalOrderBackdrop(GraphicRaycaster inventory)
        {
            _inventory = inventory;
            _wasEnabled = inventory.enabled;
            inventory.enabled = false;
        }

        // Publish the host before NEI's LateUpdate, but keep the dismissal click out of
        // the EventSystem until all Update callbacks have run.
        internal bool Returning { get; private set; }
        internal void Resume() => Returning = true;

        /// <summary>Restores the terminal's original pointer state on return or teardown.</summary>
        public void Dispose()
        {
            if (_inventory) _inventory.enabled = _wasEnabled;
        }
    }
}
