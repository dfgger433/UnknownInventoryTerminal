// SPDX-License-Identifier: GPL-3.0-only
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class BackpackButtonPressTests
{
    [TestMethod]
    public void ButtonPressKeepsOwnershipThroughReleaseAndOpensOnlyOnce()
    {
        var press = new BackpackButtonPress();
        press.Sample(1, down: true, held: true, up: false, canStart: true);
        press.Sample(2, down: false, held: true, up: false, canStart: false);
        press.Sample(3, down: false, held: false, up: true, canStart: false);

        Assert.IsTrue(press.OwnsPress);
        Assert.IsTrue(press.ConfirmClick());
        Assert.IsFalse(press.ConfirmClick());
        Assert.IsTrue(press.OwnsPress, "the EventSystem click does not release ownership to vanilla");
        press.Sample(4, down: false, held: false, up: false, canStart: false);
        Assert.IsFalse(press.OwnsPress);
    }

    [TestMethod]
    public void HidingOrDisablingMidPressCancelsOpenWithoutGivingVanillaTheRelease()
    {
        var press = new BackpackButtonPress();
        press.Sample(1, down: true, held: true, up: false, canStart: true);
        press.CancelOpen();
        press.Sample(2, down: false, held: false, up: true, canStart: true);

        Assert.IsTrue(press.OwnsPress);
        Assert.IsFalse(press.ConfirmClick());
    }

    [TestMethod]
    public void ExternalPressCannotBeClaimedByEnteringOnHoldOrRelease()
    {
        var press = new BackpackButtonPress();
        press.Sample(1, down: true, held: true, up: false, canStart: false);
        press.Sample(2, down: false, held: true, up: false, canStart: true);
        press.Sample(3, down: false, held: false, up: true, canStart: true);

        Assert.IsFalse(press.OwnsPress);
        Assert.IsFalse(press.ConfirmClick());
    }
}
