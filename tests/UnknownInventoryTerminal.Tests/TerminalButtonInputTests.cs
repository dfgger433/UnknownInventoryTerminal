// SPDX-License-Identifier: GPL-3.0-only
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class TerminalButtonInputTests
{
    [TestMethod]
    [DataRow(640, 480)]
    [DataRow(1920, 1080)]
    [DataRow(1921, 1081)]
    public void PaintedControlsHaveSeparateFullClickRegions(int width, int height)
    {
        var layout = new Ae2TerminalLayout(width, height, TerminalHeight.Full);
        Expect(143, -2, TerminalButton.Close);
        Expect(160, 17, TerminalButton.Close);
        Expect(161, 17, TerminalButton.None);
        Expect(149, 18, TerminalButton.None); // Scrollbar starts directly below close.
        Expect(79, 3, TerminalButton.None);   // Search is not a button.
        Expect(32, 20, TerminalButton.None);  // Storage cells are not chrome.
        Expect(8, 3, TerminalButton.Sort);
        Expect(25, 22, TerminalButton.Sort);
        Expect(8, 23, TerminalButton.None);
        Expect(8, 25, TerminalButton.Direction);
        Expect(8, 47, TerminalButton.Style);
        Expect(8, 69, TerminalButton.Settings);
        Expect(8, 91, TerminalButton.Return);
        Expect(8, 91, TerminalButton.None, canReturn: false);

        void Expect(int x, int y, TerminalButton button, bool canReturn = true) =>
            TerminalButtonInput.HitTest(layout, layout.Left + x * layout.Scale,
                layout.Top + y * layout.Scale, canReturn).Should().Be(button);
    }

    [TestMethod]
    [DataRow((int)TerminalHeight.Small)]
    [DataRow((int)TerminalHeight.Full)]
    public void BrowseButtonFollowsSettingsAndReservesItsSlotEvenWhenDisabled(int height)
    {
        var layout = new Ae2TerminalLayout(1920, 1080, (TerminalHeight)height);
        var (sx, sy) = TerminalButtonInput.Origin(TerminalButton.Sort, browseAvailable: true);
        sx.Should().Be(Ae2TerminalLayout.ToolbarX);
        sy.Should().Be(Ae2TerminalLayout.ToolbarY(0));

        var (bx, by) = TerminalButtonInput.Origin(TerminalButton.Browse, browseAvailable: true);
        bx.Should().Be(Ae2TerminalLayout.ToolbarX);
        by.Should().Be(Ae2TerminalLayout.ToolbarY(4));

        var browseX = layout.Left + (bx + 1) * layout.Scale;
        var browseY = layout.Top + (by + 1) * layout.Scale;
        TerminalButtonInput.HitTest(layout, browseX, browseY, canReturn: false).Should().Be(TerminalButton.None);
        TerminalButtonInput.HitTest(layout, browseX, browseY, canReturn: true).Should().Be(TerminalButton.Return);
        TerminalButtonInput.HitTest(layout, browseX, browseY, canReturn: true, browseAvailable: true).Should().Be(TerminalButton.Browse);
        TerminalButtonInput.HitTest(layout, browseX, browseY, canReturn: true, browseAvailable: true, canChangeBrowse: false)
            .Should().Be(TerminalButton.None);

        var expectedOrder = new[]
        {
            TerminalButton.Sort,
            TerminalButton.Direction,
            TerminalButton.Style,
            TerminalButton.Settings,
            TerminalButton.Browse,
            TerminalButton.Return
        };
        for (var i = 0; i < expectedOrder.Length; i++)
        {
            var (x, y) = TerminalButtonInput.Origin(expectedOrder[i], browseAvailable: true);
            x.Should().Be(Ae2TerminalLayout.ToolbarX);
            y.Should().Be(Ae2TerminalLayout.ToolbarY(i));
            var screenX = layout.Left + (x + 1) * layout.Scale;
            var screenY = layout.Top + (y + 1) * layout.Scale;
            TerminalButtonInput.HitTest(layout, screenX, screenY, canReturn: true, browseAvailable: true)
                .Should().Be(expectedOrder[i]);
            var expectedWhenDisabled = expectedOrder[i] == TerminalButton.Browse ? TerminalButton.None : expectedOrder[i];
            TerminalButtonInput.HitTest(layout, screenX, screenY, canReturn: true, browseAvailable: true, canChangeBrowse: false)
                .Should().Be(expectedWhenDisabled);
        }
    }

    [TestMethod]
    [DataRow(640, 480)]
    [DataRow(1921, 1081)]
    public void FifthSlotClickShowsPatternsThenStorageThenRestoresMixedView(int width, int height)
    {
        var layout = new Ae2TerminalLayout(width, height, TerminalHeight.Small);
        var input = new TerminalButtonInput();
        var mode = TerminalBrowseMode.StoredAndCraftable;
        foreach (var expected in new[] { TerminalBrowseMode.Craftable, TerminalBrowseMode.Stored, TerminalBrowseMode.StoredAndCraftable })
        {
            var hit = TerminalButtonInput.HitTest(layout, layout.Left + 17 * layout.Scale, layout.Top + 101 * layout.Scale,
                canReturn: false, browseAvailable: true);
            hit.Should().Be(TerminalButton.Browse);
            input.Press(hit, 0).Should().BeTrue();
            input.Release(hit, 0).Should().Be(TerminalButton.Browse);
            input.Release(hit, 0).Should().Be(TerminalButton.None);
            mode = BrowseProjection.Next(mode);
            mode.Should().Be(expected);
        }
    }

    [TestMethod]
    public void LeftPressAndReleaseTriggersEachButtonOnceIndependentlyOfFocusAndRepaint()
    {
        var input = new TerminalButtonInput();
        foreach (var button in new[] { TerminalButton.Close, TerminalButton.Sort, TerminalButton.Direction, TerminalButton.Style, TerminalButton.Settings, TerminalButton.Return })
        {
            input.Press(button, 0).Should().BeTrue();
            input.Focused.Should().Be(button);
            input.Release(button, 0).Should().Be(button);
            input.Release(button, 0).Should().Be(TerminalButton.None);
        }
    }

    [TestMethod]
    public void ReleasesOutsideOnAnotherButtonOrAfterCloseDoNotActivate()
    {
        var input = new TerminalButtonInput();
        input.Press(TerminalButton.Sort, 0).Should().BeTrue();
        input.Release(TerminalButton.None, 0).Should().Be(TerminalButton.None);
        input.Press(TerminalButton.Style, 0).Should().BeTrue();
        input.Release(TerminalButton.Direction, 0).Should().Be(TerminalButton.None);
        input.Press(TerminalButton.Close, 0).Should().BeTrue();
        input.Reset();
        input.Focused.Should().Be(TerminalButton.None);
        input.Release(TerminalButton.Close, 0).Should().Be(TerminalButton.None);
    }

    [TestMethod]
    public void SettingsOpensFromToolbarAndReturnsFromItsOwnTopRightButton()
    {
        var input = new TerminalButtonInput();
        input.Press(TerminalButton.Settings, 0).Should().BeTrue();
        input.SettingsOpen.Should().BeFalse();
        input.Release(TerminalButton.Settings, 0).Should().Be(TerminalButton.Settings);
        input.SettingsOpen.Should().BeTrue();

        TerminalButtonInput.SettingsHitTest(8, 69).Should().Be(TerminalButton.None);
        var back = TerminalButtonInput.SettingsHitTest(103, 3);
        back.Should().Be(TerminalButton.SettingsBack);
        input.Press(back, 1).Should().BeFalse();
        input.Press(back, 0).Should().BeTrue();
        input.Release(TerminalButton.None, 0).Should().Be(TerminalButton.None);
        input.SettingsOpen.Should().BeTrue();

        input.Press(back, 0).Should().BeTrue();
        input.Release(back, 0).Should().Be(TerminalButton.SettingsBack);
        input.SettingsOpen.Should().BeFalse();
        input.Release(back, 0).Should().Be(TerminalButton.None);
    }

    [TestMethod]
    public void OnlyStyleAcceptsRightClickAndOtherButtonsCannotReleaseItsCapture()
    {
        var input = new TerminalButtonInput();
        input.Press(TerminalButton.Close, 1).Should().BeFalse();
        input.Release(TerminalButton.Close, 1).Should().Be(TerminalButton.None);
        input.Press(TerminalButton.Style, 1).Should().BeTrue();
        input.Press(TerminalButton.Style, 0).Should().BeFalse();
        input.Release(TerminalButton.Style, 0).Should().Be(TerminalButton.None);
        input.Release(TerminalButton.Style, 1).Should().Be(TerminalButton.Style);
    }
}
