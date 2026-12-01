// SPDX-License-Identifier: GPL-3.0-only

namespace UnknownInventoryTerminal
{
    // Vanilla polls Input independently of UGUI. Keep ownership until the release frame
    // ends even after hiding the button; cancellation disarms opening, not input ownership.
    internal sealed class BackpackButtonPress
    {
        private int _frame = -1;
        private bool _armed;
        internal bool OwnsPress { get; private set; }

        internal void Sample(int frame, bool down, bool held, bool up, bool canStart)
        {
            if (_frame == frame) return;
            _frame = frame;
            if (down)
                OwnsPress = _armed = canStart;
            else if (!held && !up)
                OwnsPress = _armed = false;
        }

        internal void CancelOpen() => _armed = false;

        internal bool ConfirmClick()
        {
            if (!_armed) return false;
            _armed = false;
            return true;
        }
    }
}
