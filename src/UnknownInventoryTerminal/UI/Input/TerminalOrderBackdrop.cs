// SPDX-License-Identifier: GPL-3.0-only

using System;
using UnityEngine;
using UnityEngine.UI;

namespace UnknownInventoryTerminal
{
    // Keep the host hierarchy and menu shield alive. Only one terminal should paint at a time.
    internal sealed class TerminalOrderBackdrop : IDisposable
    {
        private readonly GraphicRaycaster _inventory;
        private readonly bool _wasEnabled;
        private readonly Canvas _canvas;
        private readonly bool _wasVisible;

        internal TerminalOrderBackdrop(GraphicRaycaster inventory)
        {
            _inventory = inventory;
            _wasEnabled = inventory.enabled;
            _canvas = inventory.gameObject.GetComponent<Canvas>();
            _wasVisible = _canvas && _canvas.enabled;
            inventory.enabled = false;
            ShowInventory(false);
        }

        // During production the NEI page is gone, but the terminal must not take input yet.
        internal void ShowInventory(bool visible)
        {
            if (_canvas) _canvas.enabled = visible && _wasVisible;
        }

        // Publish the host before NEI's LateUpdate, but keep the dismissal click out of
        // the EventSystem until all Update callbacks have run.
        internal bool Returning { get; private set; }
        internal void Resume()
        {
            Returning = true;
            ShowInventory(true);
        }

        /// <summary>Restores the terminal's original pointer state on return or teardown.</summary>
        public void Dispose()
        {
            if (_inventory) _inventory.enabled = _wasEnabled;
            ShowInventory(true);
        }
    }
}
