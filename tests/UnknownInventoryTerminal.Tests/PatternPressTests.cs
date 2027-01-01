// SPDX-License-Identifier: GPL-3.0-only

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class PatternPressTests
{
    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    public void ACompleteClickIsAcceptedExactlyOnce(int button)
    {
        var input = new PatternPress();
        var tile = new object();
        input.Press(tile, "item:part", -1, button, true);
        Assert.IsTrue(input.Release(tile, "item:part", -1, button, true));
        Assert.IsFalse(input.Release(tile, "item:part", -1, button, true));
    }

    [TestMethod]
    public void ReplacedTilesOtherButtonsAndInterruptedGesturesCannotOrder()
    {
        var input = new PatternPress();
        var tile = new object();
        void Press() => input.Press(tile, "item:part", -1, 0, true);
        bool Release() => input.Release(tile, "item:part", -1, 0, true);
        Assert.IsFalse(Release());
        input.Press(tile, "item:part", -1, 0, false);
        Assert.IsFalse(Release());
        Press();
        input.Cancel();
        Assert.IsFalse(Release());
        Press();
        input.Leave(tile);
        Assert.IsFalse(Release());
        Press();
        input.Leave(new object());
        Assert.IsTrue(Release());
        Press();
        Assert.IsFalse(input.Release(new object(), "item:part", -1, 0, true));
        Press();
        Assert.IsFalse(input.Release(tile, "liquid:part", -1, 0, true));
        Press();
        Assert.IsFalse(input.Release(tile, "item:part", -1, 2, true));
        Press();
        Assert.IsFalse(input.Release(tile, "item:part", -2, 0, true));
        Press();
        Assert.IsFalse(input.Release(tile, "item:part", -1, 0, false));
        Assert.IsFalse(Release());
    }
}
