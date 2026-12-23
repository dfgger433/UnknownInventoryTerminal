// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class Ae2ScreenStyleTests
{
    private static readonly string BundledAssetRoot = TerminalAssets.RootUnder(AppContext.BaseDirectory);

    [TestMethod]
    public void MigratedTerminalStyleDefinesEveryImageAndFitsItsPng()
    {
        var jsonPath = TerminalAssets.ScreenPath(BundledAssetRoot);
        File.Exists(jsonPath).Should().BeTrue($"the migrated terminal screen definition must be copied to test output: {jsonPath}");

        var style = Ae2ScreenStyle.Parse(File.ReadAllText(jsonPath));
        style.Warnings.Should().BeEmpty("the shipped screen definition must declare all supported images");

        foreach (Ae2Image image in Enum.GetValues(typeof(Ae2Image)))
        {
            style.TryGet(image, out var region).Should().BeTrue($"{image} must have a region");
            region.Border.Should().Be(image switch
            {
                Ae2Image.SettingsBackground => 4,
                Ae2Image.Tooltip => 3,
                Ae2Image.SettingsOption or Ae2Image.SettingsOptionDisabled or Ae2Image.SettingsOptionHover or
                    Ae2Image.SettingsOptionSelected or Ae2Image.SettingsOptionPressed or Ae2Image.SettingsOptionPressedHover or
                    Ae2Image.SettingsDropDownMenuBackground => 2,
                _ => 0
            });
            if (Ae2ScreenStyle.IsBoardPart(image))
            {
                region.Width.Should().Be(Ae2TerminalLayout.BoardWidth, "board parts are stacked unscaled");
                region.Height.Should().Be(Ae2ScreenStyle.BoardPartHeight(image), "board parts are stacked unscaled");
            }

            var texturePath = TextureFilePath(region.Texture);
            File.Exists(texturePath).Should().BeTrue($"{image} references a migrated PNG at {texturePath}");
            var (width, height) = ReadPngDimensions(texturePath);
            region.Fits(width, height).Should().BeTrue(
                $"{image} source rectangle [{region.X}, {region.Y}, {region.Width}, {region.Height}] must fit {region.Texture} ({width}x{height})");
        }
    }

    [TestMethod]
    public void BackpackButtonAtlasPreservesTheFourApprovedPixelFrames()
    {
        const string texture = "gui/backpack/open_terminal.png";
        var style = ReadBundledStyle();
        var faces = new[] { Ae2Image.BackpackOpen, Ae2Image.BackpackOpenFocus, Ae2Image.BackpackOpenHover, Ae2Image.BackpackOpenDisabled };
        var path = TextureFilePath(texture);
        ReadPngDimensions(path).Should().Be((72, 20));
        using var atlas = PngPixels.Read(path);
        for (var i = 0; i < faces.Length; i++)
        {
            style.TryGet(faces[i], out var region).Should().BeTrue();
            region.Texture.Should().Be(texture);
            (region.X, region.Y, region.Width, region.Height, region.Border).Should().Be((18 * i, 0, 18, 20, 0));
            atlas.Alpha(region.X + 9, 0).Should().Be(i < 2 ? (byte)255 : (byte)0);
            var screenPixel = atlas.Pixel(region.X + 9, i < 2 ? 9 : 10);
            screenPixel.Should().Be(atlas.Pixel(9, 9), "the screen moves one pixel with the sunken button");
            ((screenPixel >> 16) & 255).Should().BeGreaterThan(screenPixel & 255, "the selected ME Terminal has a purple screen");
        }
        var wrongSize = new Ae2ImageRegion(texture, 0, 0, 18, 19, 0);
        TerminalTexturePacks.IsUsableRegion(Ae2Image.BackpackOpen, wrongSize, 72, 20).Should().BeFalse();
    }

    [TestMethod]
    public void DarkBackpackButtonUsesDarkToolbarFacesAndPreservesThePurpleScreen()
    {
        const string backpack = "gui/backpack/open_terminal.png";
        const string controls = "gui/terminal/terminal_controls.png";
        var darkRoot = TerminalAssets.PackAssets(TerminalAssets.PacksUnder(AppContext.BaseDirectory), TerminalTexturePacks.DarkId);
        var style = ReadBundledStyle();
        var darkStyle = Ae2ScreenStyle.Parse(File.ReadAllText(TerminalAssets.ScreenPath(darkRoot)), allowMissing: true);
        using var standard = PngPixels.Read(TextureFilePath(backpack));
        using var dark = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, backpack));
        using var bases = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, controls));
        (dark.Width, dark.Height).Should().Be((standard.Width, standard.Height));

        foreach (var (backpackState, toolbarState) in new[]
        {
            (Ae2Image.BackpackOpen, Ae2Image.Button), (Ae2Image.BackpackOpenFocus, Ae2Image.ButtonFocus),
            (Ae2Image.BackpackOpenHover, Ae2Image.ButtonHover), (Ae2Image.BackpackOpenDisabled, Ae2Image.ButtonDisabled)
        })
        {
            style.TryGet(backpackState, out var frame).Should().BeTrue();
            darkStyle.TryGet(toolbarState, out var face).Should().BeTrue();
            var offset = Ae2ToolbarAppearance.OffsetY(toolbarState);
            for (var y = 0; y < frame.Height; y++)
            for (var x = 0; x < frame.Width; x++)
            {
                var faceY = y - offset;
                if (faceY < 0) dark.Alpha(frame.X + x, frame.Y + y).Should().Be(0);
                else
                {
                    var expected = x is >= 3 and < 15 && faceY is >= 3 and < 15
                        ? standard.Pixel(frame.X + x, frame.Y + y)
                        : bases.Pixel(face.X + x, face.Y + faceY);
                    dark.Pixel(frame.X + x, frame.Y + y).Should().Be(expected, $"{backpackState} pixel ({x}, {y})");
                }
            }
        }
    }

    [TestMethod]
    public void BundledDarkBoardKeepsOriginalAlphaAndGridContrast()
    {
        var darkRoot = TerminalAssets.PackAssets(TerminalAssets.PacksUnder(AppContext.BaseDirectory), TerminalTexturePacks.DarkId);
        const string board = "gui/terminal/terminal_background.png";
        using var standard = PngPixels.Read(TextureFilePath(board));
        using var dark = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, board));
        // The stepped upper board and the pinned-row strip must not fill transparent pixels.
        for (var y = 0; y < 222; y++)
        for (var x = 0; x < Ae2TerminalLayout.BoardWidth; x++)
            dark.Alpha(x, y).Should().Be(standard.Alpha(x, y), $"alpha at ({x}, {y})");
        var panel = dark.Pixel(20, 10);
        var r = (int)(panel & 255);
        var g = (int)((panel >> 8) & 255);
        var b = (int)((panel >> 16) & 255);
        (0.2126 * r + 0.7152 * g + 0.0722 * b).Should().BeLessThan(100, "the dark title area must support light text");
        var layout = new Ae2TerminalLayout(1280, 720);
        foreach (var top in new[] { Ae2TerminalLayout.Header, layout.EquipmentTop, layout.MainTop, 204 })
        {
            dark.Pixel(Ae2TerminalLayout.Inset, top).Should().NotBe(dark.Pixel(Ae2TerminalLayout.Inset + 6, top + 6),
                $"a slot edge and interior must remain distinguishable at board row {top}");
        }
    }

    [TestMethod]
    public void BundledDarkSearchFocusIsVisibleWithoutChangingTheHitBox()
    {
        var darkRoot = TerminalAssets.PackAssets(TerminalAssets.PacksUnder(AppContext.BaseDirectory), TerminalTexturePacks.DarkId);
        using var dark = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, "gui/widgets/text_field.png"));
        var pairs = from y in Enumerable.Range(0, 12) from x in Enumerable.Range(0, 128) select (x, y);
        pairs.Should().Contain(p => dark.Pixel(p.x, p.y) != dark.Pixel(p.x, p.y + 24));
        pairs.Should().OnlyContain(p => dark.Alpha(p.x, p.y) == dark.Alpha(p.x, p.y + 24));
    }

    [TestMethod]
    public void BundledDarkDropdownUsesSeparateIndicatorSprites()
    {
        var style = ReadBundledStyle();
        var darkRoot = TerminalAssets.PackAssets(TerminalAssets.PacksUnder(AppContext.BaseDirectory), TerminalTexturePacks.DarkId);
        var overlayPath = TerminalAssets.ScreenPath(darkRoot);
        var overlay = File.Exists(overlayPath) ? Ae2ScreenStyle.Parse(File.ReadAllText(overlayPath), allowMissing: true) : null;
        foreach (var indicator in new[] { Ae2Image.SettingsDropDownIndicatorCollapsed, Ae2Image.SettingsDropDownIndicatorExpanded })
        {
            if (overlay == null || !overlay.TryGet(indicator, out var region)) style.TryGet(indicator, out region).Should().BeTrue();
            ReadPngDimensions(TerminalAssets.TexturePath(darkRoot, region.Texture)).Should().Be((9, 5));
            region.Fits(9, 5).Should().BeTrue();
        }
    }

    [TestMethod]
    public void BundledDarkDropdownAtlasesAreTheSuppliedNeiSprites()
    {
        var darkRoot = TerminalAssets.PackAssets(TerminalAssets.PacksUnder(AppContext.BaseDirectory), TerminalTexturePacks.DarkId);
        var expected = new (string Texture, int Width, int Height, string Sha256)[]
        {
            ("gui/widgets/dropdown_button.png", 256, 256,
                "C067887E78B6B3A179A373CFBF84FF115AEF7DBDB7D1EF97DB1836923E63C6D6"),
            ("gui/widgets/dropdown_indicator_collapsed.png", 9, 5,
                "C2239A0250880925AF97E80311B525E8C8C4103575D59EFB63BA3E1EAD7F0199"),
            ("gui/widgets/dropdown_indicator_expanded.png", 9, 5,
                "AC087EAC024E471CF8C805DB43622CFC5F9BBB4694EE0A4E5658CCB814EF85C5"),
            ("gui/widgets/dropdown_menu_background.png", 256, 256,
                "CFDA7E9677829A3F2A40815032C21D46A8DE12E750500A29EAB2A206C603C74C")
        };
        foreach (var (texture, width, height, sha256) in expected)
        {
            var path = TerminalAssets.TexturePath(darkRoot, texture);
            ReadPngDimensions(path).Should().Be((width, height), texture);
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)))
                .Should().Be(sha256, $"{texture} must stay byte-for-byte equal to the supplied NEI sprite");
        }
    }

    [TestMethod]
    public void BundledDefaultDropdownAtlasesAreTheSuppliedNeiSprites()
    {
        var expected = new (string Texture, int Width, int Height, string Sha256)[]
        {
            ("gui/widgets/dropdown_button.png", 256, 256,
                "675A80927949C455F1EBF887EC991A1A246E51616155FDAE613FB4F55971C75F"),
            ("gui/widgets/dropdown_indicator_collapsed.png", 9, 5,
                "C2B1C60C1F53327341079D16CBB1277D6F9EA2462EBBF859B5D6EB89A8DD9362"),
            ("gui/widgets/dropdown_indicator_expanded.png", 9, 5,
                "9A12BF23D3654C79BF4BCFDD1BD1D3098E8EA2C7B8B0E0D077ACBA2C105934CD"),
            ("gui/widgets/dropdown_menu_background.png", 256, 256,
                "FADB05F040022C7A265A333A8F6DD6E5366129CE77511C1BA06D992668632CA8")
        };
        foreach (var (texture, width, height, sha256) in expected)
        {
            var path = TextureFilePath(texture);
            ReadPngDimensions(path).Should().Be((width, height), texture);
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)))
                .Should().Be(sha256, $"{texture} must stay byte-for-byte equal to the supplied NEI default sprite");
        }
    }

    [TestMethod]
    public void BundledDarkButtonWidgetsAreTheNeiNormalAndHoverRows()
    {
        var darkRoot = TerminalAssets.PackAssets(TerminalAssets.PacksUnder(AppContext.BaseDirectory), TerminalTexturePacks.DarkId);
        using var normal = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, "gui/widgets/button.png"));
        using var hover = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, "gui/widgets/button_highlighted.png"));

        (normal.Width, normal.Height).Should().Be((200, 20));
        (hover.Width, hover.Height).Should().Be((200, 20));
        normal.Sha256().Should().Be("F0B5BA1AB5367B94B6068661EDD72286C523345A8EED7AC7333BB3854628C7C3",
            "button.png must be the (0,66,200,20) normal row of NEI dark_button_backgrounds.png");
        hover.Sha256().Should().Be("82DA122DB51259A8D7A504DB18FC870EAF367F9DA6660B1554DEED9FA99FDD4F",
            "button_highlighted.png must be the (0,86,200,20) hover row of NEI dark_button_backgrounds.png");

        normal.Pixel(100, 0).Should().Be(Rgba(10, 9, 14));
        normal.Pixel(100, 1).Should().Be(Rgba(45, 47, 60));
        normal.Pixel(100, 10).Should().Be(Rgba(36, 38, 49));
        normal.Pixel(100, 16).Should().Be(Rgba(45, 47, 60), "the NEI normal row keeps its bottom bevel");
        normal.Pixel(100, 17).Should().Be(Rgba(20, 21, 29));
        normal.Pixel(100, 19).Should().Be(Rgba(10, 9, 14));
        hover.Pixel(100, 0).Should().Be(Rgba(10, 9, 14), "the NEI hover row has an opaque dark outer outline");
        hover.Pixel(100, 1).Should().Be(Rgba(218, 255, 255));
        hover.Pixel(100, 10).Should().Be(Rgba(156, 211, 255));
        hover.Pixel(100, 17).Should().Be(Rgba(218, 255, 255));
        hover.Pixel(100, 18).Should().Be(Rgba(112, 140, 186));
        hover.Pixel(100, 19).Should().Be(Rgba(10, 9, 14));
    }

    [TestMethod]
    public void BundledDarkDropdownCropsFrameEveryNeiSurfaceEdge()
    {
        var darkRoot = TerminalAssets.PackAssets(TerminalAssets.PacksUnder(AppContext.BaseDirectory), TerminalTexturePacks.DarkId);
        var style = Ae2ScreenStyle.Parse(File.ReadAllText(TerminalAssets.ScreenPath(darkRoot)), allowMissing: true);
        var faces = Enum.GetValues<Ae2Image>().Where(image =>
            image is not (Ae2Image.SettingsDropDownIndicatorCollapsed or Ae2Image.SettingsDropDownIndicatorExpanded) &&
            (image.ToString().StartsWith("SettingsDropDown", StringComparison.Ordinal) ||
             image.ToString().StartsWith("SettingsOption", StringComparison.Ordinal)));
        foreach (var face in faces)
        {
            style.TryGet(face, out var region).Should().BeTrue();
            using var png = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, region.Texture));
            for (var y = region.Y; y < region.Y + region.Height; y++)
            for (var x = region.X; x < region.X + region.Width; x++)
                png.Alpha(x, y).Should().Be(255, $"{face} must retain the complete opaque border in its crop");
        }

        style.TryGet(Ae2Image.SettingsDropDownMenuBackground, out var menu).Should().BeTrue();
        using var menuPng = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, menu.Texture));
        menuPng.Pixel(menu.X, menu.Y).Should().Be(Rgba(10, 9, 14));
        menuPng.Pixel(menu.X + 1, menu.Y + 1).Should().Be(Rgba(142, 142, 142),
            "the NEI hand-authored menu keeps its gray inset border");
        menuPng.Pixel(menu.X + 10, menu.Y + 10).Should().Be(Rgba(45, 47, 60),
            "the NEI hand-authored menu keeps its slate fill");
        menuPng.Pixel(menu.X + menu.Width - 2, menu.Y + 1).Should().Be(Rgba(142, 142, 142));

        style.TryGet(Ae2Image.SettingsOption, out var option).Should().BeTrue();
        using var optionPng = PngPixels.Read(TerminalAssets.TexturePath(darkRoot, option.Texture));
        optionPng.Pixel(option.X, option.Y).Should().Be(Rgba(10, 9, 14));
        optionPng.Pixel(option.X + 1, option.Y + 1).Should().Be(Rgba(45, 47, 60));
        optionPng.Pixel(option.X + option.Width / 2, option.Y + option.Height / 2).Should().Be(Rgba(36, 38, 49));
        optionPng.Pixel(option.X + option.Width - 1, option.Y + option.Height - 1).Should().Be(Rgba(10, 9, 14));

        style.TryGet(Ae2Image.SettingsOptionHover, out var hover).Should().BeTrue();
        optionPng.Pixel(hover.X + 1, hover.Y + 1).Should().Be(Rgba(218, 255, 255));
        optionPng.Pixel(hover.X + hover.Width / 2, hover.Y + hover.Height / 2).Should().Be(Rgba(156, 211, 255));
    }

    [TestMethod]
    [DataRow((int)Ae2Image.SettingsDropDownClosed, "gui/widgets/dropdown_button.png", 0, 18, 112, 19)]
    [DataRow((int)Ae2Image.SettingsDropDownClosedDisabled, "gui/widgets/dropdown_button.png", 0, 0, 112, 18)]
    [DataRow((int)Ae2Image.SettingsDropDownClosedHover, "gui/widgets/dropdown_button.png", 0, 37, 112, 18)]
    [DataRow((int)Ae2Image.SettingsDropDownClosedPressed, "gui/widgets/dropdown_button.png", 0, 37, 112, 18)]
    [DataRow((int)Ae2Image.SettingsDropDownOpen, "gui/widgets/dropdown_button.png", 0, 18, 112, 19)]
    [DataRow((int)Ae2Image.SettingsDropDownOpenDisabled, "gui/widgets/dropdown_button.png", 0, 0, 112, 18)]
    [DataRow((int)Ae2Image.SettingsDropDownOpenHover, "gui/widgets/dropdown_button.png", 0, 37, 112, 18)]
    [DataRow((int)Ae2Image.SettingsDropDownOpenPressed, "gui/widgets/dropdown_button.png", 0, 37, 112, 18)]
    [DataRow((int)Ae2Image.SettingsOption, "gui/widgets/dropdown_menu_background.png", 4, 82, 104, 18)]
    [DataRow((int)Ae2Image.SettingsOptionDisabled, "gui/widgets/dropdown_menu_background.png", 4, 64, 104, 18)]
    [DataRow((int)Ae2Image.SettingsOptionHover, "gui/widgets/dropdown_menu_background.png", 4, 100, 104, 18)]
    [DataRow((int)Ae2Image.SettingsOptionSelected, "gui/widgets/dropdown_menu_background.png", 4, 82, 104, 18)]
    [DataRow((int)Ae2Image.SettingsOptionPressed, "gui/widgets/dropdown_menu_background.png", 4, 100, 104, 18)]
    [DataRow((int)Ae2Image.SettingsOptionPressedHover, "gui/widgets/dropdown_menu_background.png", 4, 100, 104, 18)]
    [DataRow((int)Ae2Image.SettingsDropDownMenuBackground, "gui/widgets/dropdown_menu_background.png", 0, 0, 112, 56)]
    public void SettingsDropdownKeepsAllSourceEdges(int image, string texture, int x, int y, int width, int height)
    {
        var id = (Ae2Image)image;
        var style = ReadBundledStyle();
        style.TryGet(id, out var region).Should().BeTrue();
        region.Texture.Should().Be(texture);
        (region.X, region.Y, region.Width, region.Height).Should().Be((x, y, width, height));
        using var png = PngPixels.Read(TextureFilePath(region.Texture));
        png.Alpha(x + region.Width - 1, y + 1).Should().BeGreaterThan(0);
        png.Alpha(x + region.Width / 2, y + region.Height - 1).Should().BeGreaterThan(0,
            "the bottom border must stay inside the crop");
    }

    [TestMethod]
    public void DefaultAndDarkDropdownUseResourcepackAtlases()
    {
        var root = TerminalAssets.PackAssets(TerminalAssets.PacksUnder(AppContext.BaseDirectory), TerminalTexturePacks.DarkId);
        var darkStyle = Ae2ScreenStyle.Parse(File.ReadAllText(TerminalAssets.ScreenPath(root)), allowMissing: true);
        darkStyle.Warnings.Should().BeEmpty();
        var defaults = ReadBundledStyle();
        var cases = new (Ae2Image Face, string Texture, int X, int Y, int Width, int Height)[]
        {
            (Ae2Image.SettingsDropDownClosed, "gui/widgets/dropdown_button.png", 0, 18, 112, 19),
            (Ae2Image.SettingsDropDownClosedDisabled, "gui/widgets/dropdown_button.png", 0, 0, 112, 18),
            (Ae2Image.SettingsDropDownClosedHover, "gui/widgets/dropdown_button.png", 0, 37, 112, 18),
            (Ae2Image.SettingsDropDownClosedPressed, "gui/widgets/dropdown_button.png", 0, 37, 112, 18),
            (Ae2Image.SettingsDropDownOpen, "gui/widgets/dropdown_button.png", 0, 18, 112, 19),
            (Ae2Image.SettingsDropDownOpenDisabled, "gui/widgets/dropdown_button.png", 0, 0, 112, 18),
            (Ae2Image.SettingsDropDownOpenHover, "gui/widgets/dropdown_button.png", 0, 37, 112, 18),
            (Ae2Image.SettingsDropDownOpenPressed, "gui/widgets/dropdown_button.png", 0, 37, 112, 18),
            (Ae2Image.SettingsOption, "gui/widgets/dropdown_menu_background.png", 4, 82, 104, 18),
            (Ae2Image.SettingsOptionDisabled, "gui/widgets/dropdown_menu_background.png", 4, 64, 104, 18),
            (Ae2Image.SettingsOptionHover, "gui/widgets/dropdown_menu_background.png", 4, 100, 104, 18),
            (Ae2Image.SettingsOptionSelected, "gui/widgets/dropdown_menu_background.png", 4, 82, 104, 18),
            (Ae2Image.SettingsOptionPressed, "gui/widgets/dropdown_menu_background.png", 4, 100, 104, 18),
            (Ae2Image.SettingsOptionPressedHover, "gui/widgets/dropdown_menu_background.png", 4, 100, 104, 18),
            (Ae2Image.SettingsDropDownMenuBackground, "gui/widgets/dropdown_menu_background.png", 0, 0, 112, 56),
            (Ae2Image.SettingsDropDownIndicatorCollapsed, "gui/widgets/dropdown_indicator_collapsed.png", 0, 0, 9, 5),
            (Ae2Image.SettingsDropDownIndicatorExpanded, "gui/widgets/dropdown_indicator_expanded.png", 0, 0, 9, 5)
        };
        foreach (var (face, texture, x, y, width, height) in cases)
        {
            Check(defaults, TextureFilePath(texture));
            Check(darkStyle, TerminalAssets.TexturePath(root, texture));

            void Check(Ae2ScreenStyle style, string path)
            {
                using var png = PngPixels.Read(path);
                style.TryGet(face, out var region).Should().BeTrue();
                region.Texture.Should().Be(texture);
                (region.X, region.Y, region.Width, region.Height).Should().Be((x, y, width, height));
                TerminalTexturePacks.IsUsableRegion(face, region, png.Width, png.Height).Should().BeTrue();
            }
        }
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(4)]
    public void DropdownCaptionsStayInsideEveryFaceAndClearTheArrow(int scale)
    {
        var style = ReadBundledStyle();
        foreach (var image in Enum.GetValues<Ae2Image>().Where(image => image.ToString().StartsWith("SettingsDropDown")))
        {
            style.TryGet(image, out var region).Should().BeTrue();
            var (x, y, width, height) = Ae2SettingsLayout.CaptionBounds(region.Width * scale, region.Height * scale, scale, field: true);
            (x + width).Should().Be((region.Width - 16) * scale);
            (y + height).Should().Be((region.Height - 3) * scale);
        }
        var option = Ae2SettingsLayout.CaptionBounds(112 * scale, Ae2SettingsLayout.OptionHeight * scale, scale, field: false);
        option.Should().Be((4 * scale, scale, 104 * scale, 14 * scale));
    }

    [TestMethod]
    [DataRow(true, false, false, false, (int)Ae2Image.SettingsOption, 0xFF171920u)]
    [DataRow(true, false, false, true, (int)Ae2Image.SettingsOptionSelected, 0xFF171920u)]
    [DataRow(true, true, false, false, (int)Ae2Image.SettingsOptionHover, 0xFF294F70u)]
    [DataRow(true, true, false, true, (int)Ae2Image.SettingsOptionHover, 0xFF294F70u)]
    [DataRow(true, true, true, false, (int)Ae2Image.SettingsOptionPressedHover, 0xFF263D5Bu)]
    [DataRow(true, true, true, true, (int)Ae2Image.SettingsOptionPressedHover, 0xFF263D5Bu)]
    [DataRow(true, false, true, false, (int)Ae2Image.SettingsOptionPressed, 0xFF263D5Bu)]
    [DataRow(true, false, true, true, (int)Ae2Image.SettingsOptionPressed, 0xFF263D5Bu)]
    [DataRow(false, true, true, true, (int)Ae2Image.SettingsOptionDisabled, 0xFFBEC2D2u)]
    public void ExpandedOptionCaptionFollowsTheSameStateAsTheFace(bool enabled, bool hovered, bool pressed, bool selected,
        int image, uint expectedInk)
    {
        var face = Ae2DropdownAppearance.Option(enabled, hovered, pressed, selected);
        face.Should().Be((Ae2Image)image);
        Ae2SettingsLayout.OptionHeight.Should().Be(18);
        foreach (var scale in new[] { 1, 2, 3, 4 })
        {
            var (top, height, caption, ink) = Ae2DropdownAppearance.OptionLayout(face, scale);
            top.Should().Be(0);
            height.Should().Be(18 * scale);
            caption.Should().Be((8 * scale, scale, 96 * scale, 14 * scale));
            ink.Should().Be(expectedInk);
        }
    }

    [TestMethod]
    public void ExpandedOptionUsesResourcepackMenuBackgroundAtlas()
    {
        var style = ReadBundledStyle();
        style.TryGet(Ae2Image.SettingsOptionPressed, out var rest).Should().BeTrue();
        style.TryGet(Ae2Image.SettingsOptionPressedHover, out var hover).Should().BeTrue();
        (rest.Texture, rest.X, rest.Y, rest.Width, rest.Height).Should().Be(("gui/widgets/dropdown_menu_background.png", 4, 100, 104, 18));
        (hover.Texture, hover.X, hover.Y, hover.Width, hover.Height).Should().Be(("gui/widgets/dropdown_menu_background.png", 4, 100, 104, 18));
    }

    [TestMethod]
    [DataRow(false, true, false, false, (int)Ae2Image.SettingsDropDownClosed, 0, 0xFF413F54u)]
    [DataRow(false, true, true, false, (int)Ae2Image.SettingsDropDownClosedHover, 1, 0xFF294F70u)]
    [DataRow(false, true, true, true, (int)Ae2Image.SettingsDropDownClosedPressed, 2, 0xFF263D5Bu)]
    [DataRow(false, false, true, true, (int)Ae2Image.SettingsDropDownClosedDisabled, 2, 0xFFBEC2D2u)]
    [DataRow(true, true, false, false, (int)Ae2Image.SettingsDropDownOpen, 0, 0xFF413F54u)]
    [DataRow(true, true, true, false, (int)Ae2Image.SettingsDropDownOpenHover, 1, 0xFF294F70u)]
    [DataRow(true, true, true, true, (int)Ae2Image.SettingsDropDownOpenPressed, 2, 0xFF263D5Bu)]
    [DataRow(true, false, true, true, (int)Ae2Image.SettingsDropDownOpenDisabled, 2, 0xFFBEC2D2u)]
    public void DropdownFieldUsesOneStateForItsFaceAndContents(bool open, bool enabled, bool hover, bool pressed,
        int image, int offset, uint ink)
    {
        var visual = Ae2DropdownAppearance.Field(open, enabled, hover, pressed);
        visual.Face.Should().Be((Ae2Image)image);
        visual.Ink.Should().Be(ink);
        var style = ReadBundledStyle();
        style.TryGet(visual.Face, out var region).Should().BeTrue();
        using var png = PngPixels.Read(TextureFilePath(region.Texture));
        region.Fits(png.Width, png.Height).Should().BeTrue();
        foreach (var scale in new[] { 1, 2, 3, 4 })
        {
            var (top, height, caption) = Ae2DropdownAppearance.FieldLayout(Ae2DropdownAppearance.BundledFieldHeight(visual.Face), scale);
            top.Should().Be(offset * scale);
            (caption.Y + caption.Height / 2).Should().Be(top + 8 * scale);
            (top + height).Should().Be(Ae2SettingsLayout.FieldHeight * scale);
        }
    }

    [TestMethod]
    [DataRow(false, false, (int)Ae2Image.SettingsToggleOff, 0, 28, 0)]
    [DataRow(true, false, (int)Ae2Image.SettingsToggleOn, 0, 40, 10)]
    [DataRow(false, true, (int)Ae2Image.SettingsToggleOffHover, 22, 28, 2)]
    [DataRow(true, true, (int)Ae2Image.SettingsToggleOnHover, 22, 40, 8)]
    public void KeepDraggingSliderUsesTheMatchingAtlasFrameAtNativeSize(bool value, bool hovered, int image, int x, int y, int knobX)
    {
        var face = Ae2ToggleAppearance.Face(value, hovered);
        face.Should().Be((Ae2Image)image);
        ReadBundledStyle().TryGet(face, out var region).Should().BeTrue();
        (region.Texture, region.X, region.Y, region.Width, region.Height).Should().Be(("gui/settings/toggle.png", x, y, 22, 12));

        using var png = PngPixels.Read(TextureFilePath(region.Texture));
        for (var px = 0; px < region.Width; px++)
        {
            png.Alpha(x + px, y).Should().Be(px >= knobX && px < knobX + 12 ? (byte)255 : (byte)0,
                "only the knob protrudes above the track");
            png.Alpha(x + px, y + region.Height - 1).Should().Be(255, "the full track reaches the last scanline");
        }

        foreach (var scale in new[] { 1, 2, 3, 4 })
        {
            const int width = Ae2SettingsLayout.FieldWidth, height = Ae2SettingsLayout.KeepDraggingHeight;
            var control = Ae2SettingsLayout.ToggleControlBounds(height, region.Width, region.Height, scale);
            var caption = Ae2SettingsLayout.ToggleCaptionBounds(width, height, region.Width, scale);
            control.Should().Be((2 * scale, scale, 22 * scale, 12 * scale));
            (caption.X - control.X - control.Width).Should().Be(4 * scale);
            (caption.X + caption.Width).Should().Be((width - 4) * scale);
            (control.Y + control.Height).Should().BeLessThan(height * scale);
            caption.Height.Should().Be(height * scale);
        }
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(4)]
    public void ExpandedSettingsOptionsStayJoinedAndDoNotCoverTheNextField(int rows)
    {
        var languageList = Ae2SettingsLayout.OptionListY(Ae2SettingsLayout.LanguageY);
        var placement = Ae2SettingsLayout.PlacementFieldY(rows);
        (placement - Ae2SettingsLayout.LabelHeight).Should().BeGreaterThanOrEqualTo(languageList + Ae2SettingsLayout.OptionListHeight(rows));
        var texturePack = Ae2SettingsLayout.TexturePackFieldY(0, rows);
        (texturePack - Ae2SettingsLayout.LabelHeight).Should().BeGreaterThanOrEqualTo(
            Ae2SettingsLayout.OptionListY(Ae2SettingsLayout.PlacementY) + Ae2SettingsLayout.OptionListHeight(rows));
        var toggle = Ae2SettingsLayout.KeepDraggingY(0, 0, rows);
        (texturePack + Ae2SettingsLayout.FieldHeight).Should().BeLessThan(toggle);
        (Ae2SettingsLayout.OptionListY(Ae2SettingsLayout.TexturePackBaseY) + Ae2SettingsLayout.OptionListHeight(rows))
            .Should().BeLessThan(toggle);
        (toggle + Ae2SettingsLayout.KeepDraggingHeight).Should().BeLessThan(Ae2SettingsLayout.PageHeight(rows));
    }

    [TestMethod]
    public void MaterialDropdownRowsStayAboveTheBottomToggleWhenExpanded()
    {
        const int rows = 2;
        var placementAfterLanguage = Ae2SettingsLayout.PlacementFieldY(languageRows: rows);
        var texturePackAfterPlacement = Ae2SettingsLayout.TexturePackFieldY(languageRows: 0, placementRows: rows);
        var toggleAfterTexturePack = Ae2SettingsLayout.KeepDraggingY(languageRows: 0, placementRows: 0, texturePackRows: rows);

        (Ae2SettingsLayout.OptionListY(Ae2SettingsLayout.LanguageY) + Ae2SettingsLayout.OptionListHeight(rows))
            .Should().BeLessThanOrEqualTo(placementAfterLanguage - Ae2SettingsLayout.LabelHeight);
        (Ae2SettingsLayout.OptionListY(Ae2SettingsLayout.PlacementY) + Ae2SettingsLayout.OptionListHeight(rows))
            .Should().BeLessThanOrEqualTo(texturePackAfterPlacement - Ae2SettingsLayout.LabelHeight);
        (Ae2SettingsLayout.OptionListY(Ae2SettingsLayout.TexturePackBaseY) + Ae2SettingsLayout.OptionListHeight(rows))
            .Should().BeLessThanOrEqualTo(toggleAfterTexturePack);
        (toggleAfterTexturePack + Ae2SettingsLayout.KeepDraggingHeight)
            .Should().BeLessThan(Ae2SettingsLayout.PageHeight(rows));
    }

    [TestMethod]
    public void SettingsBackgroundKeepsBothEdgesAtEveryTerminalScale()
    {
        var style = ReadBundledStyle();
        style.TryGet(Ae2Image.SettingsBackground, out var region).Should().BeTrue();
        region.Texture.Should().Be("gui/settings/settings_background.png");
        (region.X, region.Y, region.Width, region.Height).Should().Be((0, 0, 124, 82));
        using var bitmap = PngPixels.Read(TextureFilePath(region.Texture));
        foreach (var x in new[] { region.X, region.X + region.Width - 1 })
        foreach (var y in new[] { region.Y, region.Y + region.Height - 1 })
            bitmap.Alpha(x, y).Should().BeGreaterThan(0, "the crop must include the actual border, not transparent atlas padding");
        foreach (var length in new[] { 124, 82 })
        foreach (var scale in new[] { 1, 2, 3, 4 })
        {
            var size = length * scale;
            var border = region.Border * scale;
            Ae2NineSlice.Span(size, border, 0).Should().Be((0, border));
            Ae2NineSlice.Span(size, border, 1).Should().Be((border, size - 2 * border));
            Ae2NineSlice.Span(size, border, 2).Should().Be((size - border, border));
        }
    }

    [TestMethod]
    [DataRow((int)Ae2Image.Thumb, "gui/storage/scroll_thumb.png")]
    [DataRow((int)Ae2Image.ThumbDisabled, "gui/storage/scroll_thumb_disabled.png")]
    public void ScrollThumbUsesTheWholeNativeAe2Sprite(int image, string texture)
    {
        var style = ReadBundledStyle();

        style.TryGet((Ae2Image)image, out var region).Should().BeTrue();
        region.Texture.Should().Be(texture);
        (region.X, region.Y, region.Width, region.Height).Should().Be((0, 0, 12, 15));
        ReadPngDimensions(TextureFilePath(region.Texture)).Should().Be((region.Width, region.Height));
    }

    [TestMethod]
    public void ModernityFluidSliderAssetsMatchPinnedSourceAndCropContract()
    {
        var style = ReadBundledStyle();
        var railPath = TextureFilePath("gui/fluid/fluid_slider_rail.png");
        var thumbPath = TextureFilePath("gui/fluid/fluid_slider_thumb.png");
        ReadPngDimensions(railPath).Should().Be((82, 18));
        ReadPngDimensions(thumbPath).Should().Be((5, 18));
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(railPath)))
            .Should().Be("E106B3436DCA078D64DD2EEE22D4C5D132D6002EB193141A852B216ABDE4F154");
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(thumbPath)))
            .Should().Be("F80AC493277EF8793754724B1BE00C6096995A5DDFDB950CE68B3B9ADA9D66C4");

        foreach (var (image, texture, x, y, width, height) in new[]
        {
            (Ae2Image.FluidRailLeft, "gui/fluid/fluid_slider_rail.png", 1, 7, 1, 4),
            (Ae2Image.FluidRailMiddle, "gui/fluid/fluid_slider_rail.png", 2, 7, 1, 4),
            (Ae2Image.FluidRailRight, "gui/fluid/fluid_slider_rail.png", 80, 7, 1, 4),
            (Ae2Image.FluidThumb, "gui/fluid/fluid_slider_thumb.png", 0, 0, 5, 18)
        })
        {
            style.TryGet(image, out var region).Should().BeTrue();
            (region.Texture, region.X, region.Y, region.Width, region.Height).Should().Be((texture, x, y, width, height));
            region.Fits(ReadPngDimensions(TextureFilePath(region.Texture)).Width,
                ReadPngDimensions(TextureFilePath(region.Texture)).Height).Should().BeTrue();
        }
    }

    [TestMethod]
    public void CodeAndArtworkLicensesStaySeparateAndCreativeCorePermissionIsDocumented()
    {
        var repository = FindRepositoryRoot(AppContext.BaseDirectory);
        var assetRoot = TerminalAssets.RootUnder(repository);
        var licensePath = Path.Combine(assetRoot, "licenses", "modernity", "LICENSE.txt");
        File.Exists(licensePath).Should().BeTrue();
        var licenseBytes = File.ReadAllBytes(licensePath);
        licenseBytes.Length.Should().Be(20849);
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(licenseBytes))
            .Should().Be("1349A4B6148492B44F629E64EED676612E234FE9A839E4F3B277C1482C8849F1");
        Encoding.UTF8.GetString(licenseBytes).Should().StartWith("Attribution-NonCommercial-ShareAlike 4.0 International");

        var codeLicense = File.ReadAllText(Path.Combine(repository, "LICENSE"));
        codeLicense.Should().Contain("GNU GENERAL PUBLIC LICENSE").And.Contain("Version 3, 29 June 2007")
            .And.Contain("END OF TERMS AND CONDITIONS");
        var notice = File.ReadAllText(Path.Combine(assetRoot, "NOTICE.txt"));
        var normalizedNotice = System.Text.RegularExpressions.Regex.Replace(notice, @"\s+", " ");
        normalizedNotice.Should().Contain("GPL-3.0-only").And.Contain("does not relicense the textures")
            .And.Contain("https://creativecommons.org/licenses/by-nc-sa/3.0/")
            .And.Contain("https://creativecommons.org/licenses/by-nc-sa/4.0/")
            .And.Contain("does not establish CC BY-NC-SA 4.0 permission for the CreativeCore originals");

        var project = File.ReadAllText(Path.Combine(repository, "src", "UnknownInventoryTerminal", "UnknownInventoryTerminal.csproj"));
        project.Should().Contain("Include=\"..\\..\\LICENSE\" Link=\"LICENSE\"");
        project.Should().Contain("RuntimeFiles.props").And.Contain("@(BundledResourceFile");
        var scripts = Path.Combine(repository, "scripts");
        var installer = File.ReadAllText(Path.Combine(scripts, "Install.ps1"));
        installer.Should().Contain("RuntimeFiles.ps1").And.Contain("Get-RuntimeFiles");
        var runtimeFiles = File.ReadAllText(Path.Combine(scripts, "RuntimeFiles.ps1"));
        runtimeFiles.Should().Contain("'LICENSE'").And.Contain("RuntimeFiles.props")
            .And.NotContain("index.json").And.NotContain("Get-BundledPackIndex");
        installer.Should().NotContain("resourcePackIndex").And.NotContain("Get-BundledPackIndex");
        var package = File.ReadAllText(Path.Combine(scripts, "Package.ps1"));
        package.Should().NotContain("Get-BundledPackIndex");
        var manifest = System.Xml.Linq.XDocument.Load(Path.Combine(scripts, "RuntimeFiles.props"));
        var bundled = manifest.Descendants("BundledResourceFile").Select(file => (string?)file.Attribute("Include"));
        const string root = "resourcepacks/default/assets/unknowninventoryterminal/";
        bundled.Should().Contain(root + "licenses/modernity/LICENSE.txt")
            .And.Contain(root + "textures/gui/fluid/fluid_slider_rail.png")
            .And.Contain(root + "textures/gui/fluid/fluid_slider_thumb.png");
    }

    private static string FindRepositoryRoot(string start)
    {
        for (var directory = new DirectoryInfo(start); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "scripts", "RuntimeFiles.props")))
                return directory.FullName;
        throw new DirectoryNotFoundException("Could not find the project assets from the test output directory.");
    }

    [TestMethod]
    public void DefaultStatesAtlasCropsContainVisibleArtworkWithoutPlaceholderPixels()
    {
        const string ae2 = "gui/terminal/ae2_states.png";
        const string modernity = "gui/terminal/modernity_gtnh_states.png";
        var style = ReadBundledStyle();
        using var ae2Pixels = PngPixels.Read(TextureFilePath(ae2));
        using var modernityPixels = PngPixels.Read(TextureFilePath(modernity));
        foreach (var image in Enum.GetValues<Ae2Image>())
        {
            if (style.TryGet(image, out var region) && region.Texture == ae2)
                CheckCrop(image, region, ae2Pixels);
            if (style.TryGetFallback(image, out var fallback))
            {
                fallback.Texture.Should().Be(modernity);
                CheckCrop(image, fallback, modernityPixels);
            }
        }

        static void CheckCrop(Ae2Image image, Ae2ImageRegion region, PngPixels png)
        {
            region.Fits(png.Width, png.Height).Should().BeTrue($"the {image} crop must fit its atlas");
            var visible = false;
            for (var y = region.Y; y < region.Y + region.Height; y++)
            for (var x = region.X; x < region.X + region.Width; x++)
            {
                if (png.Alpha(x, y) == 0) continue;
                visible = true;
                (png.Pixel(x, y) & 0x00ffffffu).Should().NotBe(0x00aa00ffu).And.NotBe(0x00aabeffu);
            }
            visible.Should().BeTrue($"{image} must have visible artwork");
        }
    }

    [TestMethod]
    [DataRow((int)Ae2Image.DragDrain, 1, 113, 14, 14, 2, 2, 10, 11)]
    [DataRow((int)Ae2Image.DragUse, 49, 145, 14, 14, 2, 2, 10, 11)]
    [DataRow((int)Ae2Image.DragPin, 149, 5, 6, 8, 0, 0, 6, 8)]
    [DataRow((int)Ae2Image.DragUnpin, 165, 4, 6, 9, 0, 0, 6, 9)]
    public void DragActionCropsContainVisibleIcons(int image, int x, int y, int width, int height,
        int visibleX, int visibleY, int visibleWidth, int visibleHeight)
    {
        var style = ReadBundledStyle();
        style.TryGet((Ae2Image)image, out var region).Should().BeTrue();
        region.Texture.Should().Be("gui/terminal/ae2_states.png");
        (region.X, region.Y, region.Width, region.Height).Should().Be((x, y, width, height));
        using var png = PngPixels.Read(TextureFilePath(region.Texture));
        var visible = Ae2ToolbarAppearance.VisibleBounds(region.Width, region.Height,
            (px, py) => png.Alpha(region.X + px, region.Y + py));
        visible.Should().Be((visibleX, visibleY, visibleWidth, visibleHeight));
    }

    [TestMethod]
    public void LockAndUnlockIconsShareTheToolbarHorizontalCenterAtEveryScale()
    {
        var style = ReadBundledStyle();
        using var png = PngPixels.Read(TextureFilePath("gui/terminal/ae2_states.png"));
        var icons = new[] { Ae2Image.DragPin, Ae2Image.DragUnpin };
        foreach (var scale in new[] { 1, 2, 3, 4 })
        foreach (var faceHeight in new[] { 20, 19 })
        {
            var offsets = icons.Select(icon =>
            {
                style.TryGet(icon, out var region).Should().BeTrue();
                var visible = Ae2ToolbarAppearance.VisibleBounds(region.Width, region.Height,
                    (x, y) => png.Alpha(region.X + x, region.Y + y));
                visible.Should().NotBeNull();
                return Ae2ToolbarAppearance.CenterIcon(visible!.Value, 18, faceHeight, scale);
            }).ToArray();

            offsets[0].X.Should().Be(offsets[1].X,
                $"lock state must not jump horizontally when switching at scale {scale} and face height {faceHeight}");
            offsets[0].X.Should().Be(6 * scale);
        }
    }

    [TestMethod]
    public void PinnedRowUsesTheDrawnSixSlotStripAtNativeSize()
    {
        var style = ReadBundledStyle();
        style.TryGet(Ae2Image.PinnedRow, out var row).Should().BeTrue();
        (row.Texture, row.X, row.Y, row.Width, row.Height).Should()
            .Be(("gui/terminal/terminal_background.png", 0, 204, Ae2TerminalLayout.GridWidth, Ae2TerminalLayout.Pitch));
        using var png = PngPixels.Read(TextureFilePath(row.Texture));
        png.Alpha(row.X, row.Y - 1).Should().Be(0);
        png.Alpha(row.X, row.Y + row.Height).Should().Be(0);
        for (var i = 0; i < Ae2TerminalLayout.Columns; i++)
        {
            var left = row.X + i * Ae2TerminalLayout.Pitch;
            png.Alpha(left, row.Y).Should().Be(255);
            png.Pixel(left + 9, row.Y + 7).Should().NotBe(png.Pixel(left + 3, row.Y + 7));
        }
    }

    [TestMethod]
    public void ToolbarHasDistinctPressedAndDisabledStates()
    {
        Ae2ToolbarAppearance.Face(false, false, false, true).Should().Be(Ae2Image.Button);
        Ae2ToolbarAppearance.Face(false, true, false, true).Should().Be(Ae2Image.ButtonFocus);
        Ae2ToolbarAppearance.Face(true, false, false, true).Should().Be(Ae2Image.ButtonHover);
        Ae2ToolbarAppearance.Face(true, true, true, true).Should().Be(Ae2Image.ButtonPressed);
        Ae2ToolbarAppearance.Face(false, false, true, false).Should().Be(Ae2Image.ButtonDisabled);

        var style = ReadBundledStyle();
        style.TryGet(Ae2Image.ButtonPressed, out var pressed).Should().BeTrue();
        style.TryGet(Ae2Image.ButtonDisabled, out var disabled).Should().BeTrue();
        (pressed.Texture, pressed.X, pressed.Y, pressed.Width, pressed.Height).Should()
            .Be(("gui/terminal/ae2_states.png", 212, 128, 18, 19));
        (disabled.Texture, disabled.X, disabled.Y, disabled.Width, disabled.Height).Should()
            .Be(("gui/terminal/ae2_states.png", 0, 256, 18, 19));
        style.TryGetFallback(Ae2Image.ButtonDisabled, out var fallback).Should().BeTrue();
        (fallback.Texture, fallback.X, fallback.Y, fallback.Width, fallback.Height).Should()
            .Be(("gui/terminal/modernity_gtnh_states.png", 0, 256, 18, 19));
    }

    [TestMethod]
    [DataRow(false, false, (int)Ae2Image.Button, 176, 20, 0)]
    [DataRow(false, true, (int)Ae2Image.ButtonFocus, 194, 20, 0)]
    [DataRow(true, false, (int)Ae2Image.ButtonHover, 212, 19, 1)]
    [DataRow(true, true, (int)Ae2Image.ButtonHover, 212, 19, 1)]
    public void ToolbarFaceFollowsAe2StateOrderAtOneToOnePixels(bool hovered, bool focused, int image, int x, int height, int offset)
    {
        var style = ReadBundledStyle();
        var face = Ae2ToolbarAppearance.Face(hovered, focused);

        face.Should().Be((Ae2Image)image);
        Ae2ToolbarAppearance.OffsetY(face).Should().Be(offset);
        style.TryGet(face, out var region).Should().BeTrue();
        region.Texture.Should().Be("gui/terminal/ae2_states.png");
        (region.X, region.Y, region.Width, region.Height).Should().Be((x, 128, 18, height));
        (region.Height + offset).Should().Be(Ae2TerminalLayout.ButtonHeight,
            "the shorter inset face still fills the button down to the same bottom edge");
    }

    [TestMethod]
    public void TooltipUsesTheOriginalSearchFrameWithFixedBevel()
    {
        var style = ReadBundledStyle();
        style.TryGet(Ae2Image.Tooltip, out var hint).Should().BeTrue();
        (hint.Texture, hint.X, hint.Y, hint.Width, hint.Height, hint.Border).Should()
            .Be(("gui/widgets/text_field.png", 0, 0, 128, 12, 3));

        using var png = PngPixels.Read(TextureFilePath(hint.Texture));
        for (var y = 0; y < hint.Height; y++)
            for (var x = 0; x < hint.Width; x++)
                png.Alpha(hint.X + x, hint.Y + y).Should().Be(255, "the grid must not show through the hint frame");
        var fill = png.Pixel(hint.X + hint.Border, hint.Y + hint.Border);
        for (var y = hint.Border; y < hint.Height - hint.Border; y++)
            for (var x = hint.Border; x < hint.Width - hint.Border; x++)
                png.Pixel(hint.X + x, hint.Y + y).Should().Be(fill, "only the flat face may stretch in both directions");
    }

    [TestMethod]
    public void IconCenterUsesVisiblePixelsAndKeepsIntegerScreenCoordinates()
    {
        var visible = Ae2ToolbarAppearance.VisibleBounds(16, 16,
            (x, y) => x is >= 4 and <= 12 && y is >= 3 and <= 13 ? (byte)255 : (byte)0);

        visible.Should().Be((4, 3, 9, 11));
        Ae2ToolbarAppearance.CenterIcon(visible!.Value, 18, 20, 4).Should().Be((2, 6));
        Ae2ToolbarAppearance.CenterIcon(visible.Value, 18, 19, 3).Should().Be((1, 3));
        Ae2ToolbarAppearance.VisibleBounds(16, 16, (_, _) => 0).Should().BeNull();
    }

    [TestMethod]
    public void BoardSectionsMatchTheGridsDrawnInTerminalPng()
    {
        var path = TextureFilePath("gui/terminal/terminal_background.png");
        using var bitmap = PngPixels.Read(path);
        var style = Ae2ScreenStyle.Parse(File.ReadAllText(TerminalAssets.ScreenPath(BundledAssetRoot)));
        style.TryGet(Ae2Image.Bottom, out var bottom).Should().BeTrue();
        // The shipped parts are cut from the 3-row board, which is the Small layout.
        var layout = new Ae2TerminalLayout(1280, 720);
        bottom.Y.Should().Be(layout.StatusTop, "the bottom part starts right below the last storage row");

        // Top-left frame pixels of every slot grid and the scrollbar groove sit where the layout places controls.
        bitmap.IsGridCorner(Ae2TerminalLayout.Inset, Ae2TerminalLayout.Header).Should().BeTrue("storage grid starts at the header edge");
        bitmap.IsGridCorner(Ae2TerminalLayout.Inset, layout.EquipmentTop).Should().BeTrue("equipment grid starts below the status gap");
        bitmap.IsGridCorner(Ae2TerminalLayout.Inset, layout.MainTop).Should().BeTrue("main grid starts below the equipment grid");
        bitmap.IsGridCorner(Ae2TerminalLayout.GrooveLeft, Ae2TerminalLayout.Header).Should().BeTrue("the scrollbar groove starts at its declared column");
        bitmap.Alpha(Ae2TerminalLayout.BoardWidth - 1, layout.BoardHeight - 1).Should().Be(0,
            "the area below the scrollbar is transparent in the PNG and must stay without a background");
    }

    [TestMethod]
    public void MiddleRowRepeatsAndTheScrollbarGrooveRunsThroughEveryRow()
    {
        using var bitmap = PngPixels.Read(TextureFilePath("gui/terminal/terminal_background.png"));
        var style = Ae2ScreenStyle.Parse(File.ReadAllText(TerminalAssets.ScreenPath(BundledAssetRoot)));
        style.TryGet(Ae2Image.Row, out var row).Should().BeTrue();
        // Repeated middle rows extend the groove, so its inside must reach the first and last pixel row of the part.
        foreach (var y in new[] { row.Y, row.Y + row.Height - 1 })
        {
            bitmap.Pixel(Ae2TerminalLayout.GrooveLeft + 1, y).Should().NotBe(bitmap.Pixel(Ae2TerminalLayout.GrooveLeft - 1, y),
                $"the middle row carries the scrollbar groove at y={y}");
            bitmap.Pixel(Ae2TerminalLayout.GrooveLeft + 1, y).Should().Be(bitmap.Pixel(Ae2TerminalLayout.GrooveLeft + 1, row.Y + row.Height / 2));
        }
    }

    [TestMethod]
    [DataRow((int)Ae2Image.VerticalButtonsBg)]
    [DataRow((int)Ae2Image.VerticalButtonsBgBottom)]
    public void VerticalButtonBackgroundMatchesAe2NineSliceBorders(int image)
    {
        ReadBundledStyle().TryGet((Ae2Image)image, out var region).Should().BeTrue();
        using var bitmap = PngPixels.Read(TextureFilePath(region.Texture));
        bitmap.Width.Should().Be(Ae2TerminalLayout.ButtonBarWidth);
        bitmap.Height.Should().BeGreaterThan(Ae2TerminalLayout.ButtonBarTopBorder + Ae2TerminalLayout.ButtonBarBottomBorder);
        // Between AE2's 2-row top and 4-row bottom border, every row is the same, so stretching it keeps the art.
        for (var y = Ae2TerminalLayout.ButtonBarTopBorder + 1; y < bitmap.Height - Ae2TerminalLayout.ButtonBarBottomBorder; y++)
            for (var x = 0; x < bitmap.Width; x++)
                bitmap.Pixel(x, y).Should().Be(bitmap.Pixel(x, Ae2TerminalLayout.ButtonBarTopBorder), $"middle row {y} must repeat");
    }

    [TestMethod]
    public void RecoveredButtonBarVariantMatchesItsArchivedPixelTable()
    {
        var style = ReadBundledStyle();
        style.TryGet(Ae2Image.VerticalButtonsBgBottom, out var originalRegion).Should().BeTrue();
        style.TryGet(Ae2Image.VerticalButtonsBgVariant, out var recoveredRegion).Should().BeTrue();
        recoveredRegion.Texture.Should().Be("gui/widgets/vertical_button_bar_variant.png");
        (recoveredRegion.X, recoveredRegion.Y, recoveredRegion.Width, recoveredRegion.Height)
            .Should().Be((0, 0, 21, 26));

        using var original = PngPixels.Read(TextureFilePath(originalRegion.Texture));
        using var recovered = PngPixels.Read(TextureFilePath(recoveredRegion.Texture));
        (recovered.Width, recovered.Height).Should().Be((21, 26));
        var expectedChanges = new Dictionary<(int X, int Y), uint>
        {
            [(20, 23)] = 0xFFF2F2F2,
            [(20, 24)] = 0xFFF2F2F2,
            [(20, 25)] = 0xFFF2F2F2
        };
        var actualChanges = new HashSet<(int X, int Y)>();
        for (var y = 0; y < recovered.Height; y++)
        for (var x = 0; x < recovered.Width; x++)
        {
            var pixel = recovered.Pixel(x, y);
            if (pixel == original.Pixel(x, y)) continue;
            actualChanges.Add((x, y));
            expectedChanges.TryGetValue((x, y), out var expectedPixel);
            pixel.Should().Be(expectedPixel, $"pixel ({x}, {y}) must follow the archived variant table");
        }
        actualChanges.Should().BeEquivalentTo(expectedChanges.Keys,
            "the archived table differs from the bottom-joining sprite at exactly three right-edge pixels");
    }

    [TestMethod]
    [DataRow(4, false, false)]
    [DataRow(5, false, false)]
    [DataRow(0, true, false)]
    [DataRow(0, false, true)]
    [DataRow(0, true, true)]
    public void ButtonBarSlicesMeetTheBoardWithoutBreakingItsBevel(int toolbarButtons, bool drain, bool use)
    {
        using var bar = PngPixels.Read(TextureFilePath("gui/widgets/vertical_button_bar.png"));
        using var board = PngPixels.Read(TextureFilePath("gui/terminal/terminal_background.png"));
        var flushWithBoardTop = toolbarButtons > 0;
        var layout = new Ae2TerminalLayout(320, 240);
        var actions = (drain ? TerminalDragAction.Drain : TerminalDragAction.None) |
            (use ? TerminalDragAction.Use : TerminalDragAction.None);
        var boardY = flushWithBoardTop ? Ae2TerminalLayout.ButtonBarY : layout.DragActionBackgroundBounds(actions).Y;
        var height = flushWithBoardTop ? Ae2TerminalLayout.ButtonBarHeight(toolbarButtons) : layout.DragActionBackgroundBounds(actions).Height;
        var end = 0;
        for (var i = 0; i < Ae2TerminalLayout.ButtonBarPatchCount; i++)
        {
            var (sourceY, sourceWidth, sourceRows) = Ae2TerminalLayout.ButtonBarPatch(bar.Height, i, flushWithBoardTop);
            var (y, width, rows) = Ae2TerminalLayout.ButtonBarPatch(height, i, flushWithBoardTop);
            y.Should().Be(end, "each slice meets the preceding slice exactly");
            sourceWidth.Should().Be(width);
            (sourceY + sourceRows).Should().BeLessThanOrEqualTo(bar.Height);
            if (i != 2) rows.Should().Be(sourceRows, "only the uniform middle can stretch");
            end += rows;
        }
        end.Should().Be(height);

        var (_, topWidth, _) = Ae2TerminalLayout.ButtonBarPatch(height, 0, flushWithBoardTop);
        var firstBoardColumn = Ae2TerminalLayout.Rail - Ae2TerminalLayout.ButtonBarX;
        var bevel = firstBoardColumn + 1;
        uint ComposedPixel(int x) => x < topWidth ? bar.Pixel(x, 0) : board.Pixel(x - firstBoardColumn, boardY);
        ComposedPixel(firstBoardColumn).Should().Be(bar.Pixel(0, 0), "the outer outline connects to the board");
        if (flushWithBoardTop) ComposedPixel(bevel).Should().Be(board.Pixel(1, 0), "the toolbar extends the board's top outline");
        else ComposedPixel(bevel).Should().Be(board.Pixel(1, boardY), "the lower action bar leaves the board's light bevel visible");
    }

    [TestMethod]
    [DataRow((int)TerminalHeight.Small, (int)(TerminalDragAction.Drain | TerminalDragAction.Use | TerminalDragAction.Pin), (int)TerminalDragAction.None, (int)Ae2Image.VerticalButtonsBgBottom)]
    [DataRow((int)TerminalHeight.Small, (int)(TerminalDragAction.Drain | TerminalDragAction.Pin), (int)TerminalDragAction.None, (int)Ae2Image.VerticalButtonsBgBottom)]
    [DataRow((int)TerminalHeight.Small, (int)(TerminalDragAction.Use | TerminalDragAction.Pin), (int)TerminalDragAction.Use, (int)Ae2Image.VerticalButtonsBg)]
    [DataRow((int)TerminalHeight.Small, (int)TerminalDragAction.Use, (int)TerminalDragAction.Use, (int)Ae2Image.VerticalButtonsBgBottom)]
    [DataRow((int)TerminalHeight.Medium, (int)(TerminalDragAction.Drain | TerminalDragAction.Use | TerminalDragAction.Pin), (int)TerminalDragAction.None, (int)Ae2Image.VerticalButtonsBg)]
    public void DragButtonBarUsesTheHandDrawnEndCapOnlyWhenFlushWithTheBoard(int style, int actions, int armed, int expectedArt)
    {
        var layout = new Ae2TerminalLayout(1920, 1080, (TerminalHeight)style);
        var (_, top, _, height) = layout.DragActionBackgroundBounds((TerminalDragAction)actions, (TerminalDragAction)armed);
        var art = Ae2ButtonBarAppearance.DragBackground(layout, top, height);
        art.Should().Be((Ae2Image)expectedArt);
        if (art != Ae2Image.VerticalButtonsBgBottom) return;

        ReadBundledStyle().TryGet(art, out var region).Should().BeTrue();
        using var bar = PngPixels.Read(TextureFilePath(region.Texture));
        using var board = PngPixels.Read(TextureFilePath("gui/terminal/terminal_background.png"));
        // These patches are never stretched. Compare the final column of the rail to the adjacent board pixels.
        var (_, topWidth, _) = Ae2TerminalLayout.ButtonBarPatch(region.Height, 0, flushWithBoardTop: false);
        bar.Pixel(region.X + topWidth - 1, region.Y).Should().Be(board.Pixel(0, top / layout.Scale));
        var patch = Ae2TerminalLayout.ButtonBarPatchCount - 1;
        var (sourceY, width, rows) = Ae2TerminalLayout.ButtonBarPatch(region.Height, patch, flushWithBoardTop: false);
        var (destY, _, _) = Ae2TerminalLayout.ButtonBarPatch(height / layout.Scale, patch, flushWithBoardTop: false);
        for (var row = 0; row < rows; row++)
            bar.Pixel(region.X + width - 1, region.Y + sourceY + row)
                .Should().Be(board.Pixel(Ae2TerminalLayout.ButtonBarJoinWidth, top / layout.Scale + destY + row),
                    $"the bottom bevel and outline must be continuous at row {row}");
    }

    [TestMethod]
    public void EmptyRootObjectSkipsEveryRegionAndReportsWarnings()
    {
        var style = Ae2ScreenStyle.Parse("{}");

        style.Warnings.Should().HaveCount(Enum.GetValues(typeof(Ae2Image)).Length);
        foreach (Ae2Image image in Enum.GetValues(typeof(Ae2Image)))
            style.TryGet(image, out _).Should().BeFalse();
    }

    [TestMethod]
    public void ParsesValidRegionAndDefaultsOptionalBorderToZero()
    {
        var style = Ae2ScreenStyle.Parse("""
            { "images": { "button": { "texture": "unknowninventoryterminal:textures/gui/widgets/buttons.png", "srcRect": [1, 2, 18, 18] } } }
            """);

        style.TryGet(Ae2Image.Button, out var region).Should().BeTrue();
        region.Texture.Should().Be("gui/widgets/buttons.png");
        region.X.Should().Be(1);
        region.Y.Should().Be(2);
        region.Width.Should().Be(18);
        region.Height.Should().Be(18);
        region.Border.Should().Be(0);
    }

    [TestMethod]
    public void ParsesOptionalBorderAndChecksRectangleBounds()
    {
        var style = Ae2ScreenStyle.Parse("""
            { "images": { "tooltip": { "texture": "unknowninventoryterminal:textures/gui/sprites/tooltip.png", "srcRect": [0, 0, 16, 16], "border": 6 } } }
            """);

        style.TryGet(Ae2Image.Tooltip, out var region).Should().BeTrue();
        region.Border.Should().Be(6);
        region.Fits(16, 16).Should().BeTrue();
        region.Fits(15, 16).Should().BeFalse();
        region.Fits(16, 15).Should().BeFalse();
    }

    [TestMethod]
    [DataRow("-1")]
    [DataRow("5")]
    [DataRow("1.5")]
    [DataRow("\"6\"")]
    public void SkipsRegionsWithMalformedBorders(string border)
    {
        var style = Ae2ScreenStyle.Parse("{\"images\":{\"button\":{\"texture\":\"unknowninventoryterminal:textures/gui/widgets/buttons.png\",\"srcRect\":[0,0,10,10],\"border\":" + border + "}}}");

        style.TryGet(Ae2Image.Button, out _).Should().BeFalse();
        style.Warnings.Any(warning => warning.Contains("images.button", StringComparison.Ordinal)).Should().BeTrue();
    }

    [TestMethod]
    public void RejectsDuplicatePropertiesInTheJsonDocument()
    {
        var act = () => Ae2ScreenStyle.Parse("{\"images\":{\"button\":{\"texture\":\"unknowninventoryterminal:textures/gui/widgets/buttons.png\",\"texture\":\"unknowninventoryterminal:textures/gui/widgets/other.png\",\"srcRect\":[0,0,18,18]}}}");

        act.Should().Throw<JsonReaderException>();
    }

    [TestMethod]
    [DataRow("guis/buttons.png")]
    [DataRow("sprites/buttons.png")]
    [DataRow("textures/gui/widgets/buttons.png")]
    [DataRow("ae2:textures/gui/widgets/buttons.png")]
    [DataRow("unknowninventoryterminal:gui/widgets/buttons.png")]
    [DataRow("UnknownInventoryTerminal:textures/gui/widgets/buttons.png")]
    [DataRow("unknowninventoryterminal:textures/gui/../secret.png")]
    [DataRow("unknowninventoryterminal:textures/gui/widgets/buttons.jpg")]
    [DataRow("unknowninventoryterminal:textures/GUI/widgets/buttons.png")]
    [DataRow("unknowninventoryterminal:textures/gui//widgets/buttons.png")]
    [DataRow("unknowninventoryterminal:textures/gui/widgets/../buttons.png")]
    [DataRow("unknowninventoryterminal:textures/gui/widgets/sub\\buttons.png")]
    [DataRow("unknowninventoryterminal:textures/buttons.png")]
    [DataRow("unknowninventoryterminal:textures/creativecore/textures/gui/other.png")]
    public void SkipsRegionsWithDisallowedTexturePaths(string texture)
    {
        var json = "{\"images\":{\"button\":{\"texture\":" + JsonConvert.ToString(texture) + ",\"srcRect\":[0,0,18,18]}}}";
        var style = Ae2ScreenStyle.Parse(json);

        style.TryGet(Ae2Image.Button, out _).Should().BeFalse();
        style.Warnings.Any(warning => warning.Contains("images.button", StringComparison.Ordinal)).Should().BeTrue();
    }

    [TestMethod]
    [DataRow("[0, 0, 0, 18]")]
    [DataRow("[-1, 0, 18, 18]")]
    [DataRow("[2147483648, 0, 18, 18]")]
    public void SkipsMalformedSourceRectangles(string sourceRect)
    {
        var style = Ae2ScreenStyle.Parse("{\"images\":{\"button\":{\"texture\":\"unknowninventoryterminal:textures/gui/widgets/buttons.png\",\"srcRect\":" + sourceRect + "}}}");

        style.TryGet(Ae2Image.Button, out _).Should().BeFalse();
        style.Warnings.Any(warning => warning.Contains("images.button", StringComparison.Ordinal)).Should().BeTrue();
    }

    [TestMethod]
    [DataRow("{ ")]
    [DataRow("[]")]
    [DataRow("null")]
    public void RejectsInvalidOrNonObjectJsonRoot(string json)
    {
        var act = () => Ae2ScreenStyle.Parse(json);

        act.Should().Throw<JsonReaderException>();
    }

    private static Ae2ScreenStyle ReadBundledStyle() => Ae2ScreenStyle.Parse(File.ReadAllText(
        TerminalAssets.ScreenPath(BundledAssetRoot)));

    private static string TextureFilePath(string logicalTexture) => TerminalAssets.TexturePath(BundledAssetRoot, logicalTexture);

    private static (int Width, int Height) ReadPngDimensions(string path)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream, Encoding.ASCII, leaveOpen: false);
        var signature = reader.ReadBytes(8);
        signature.Should().Equal(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }, "the texture must be a PNG");
        ReadBigEndianInt32(reader).Should().Be(13, "PNG IHDR is the first 13-byte chunk");
        reader.ReadBytes(4).Should().Equal(Encoding.ASCII.GetBytes("IHDR"));

        var width = ReadBigEndianInt32(reader);
        var height = ReadBigEndianInt32(reader);
        width.Should().BeGreaterThan(0);
        height.Should().BeGreaterThan(0);
        return (width, height);
    }

    private static int ReadBigEndianInt32(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(4);
        bytes.Should().HaveCount(4);
        return (bytes[0] << 24) | (bytes[1] << 16) | (bytes[2] << 8) | bytes[3];
    }

    // PngPixels exposes little-endian RGBA; weigh only the three opaque channels.
    private static long Luma(uint rgba) =>
        2126 * (rgba & 0xFF) + 7152 * ((rgba >> 8) & 0xFF) + 722 * ((rgba >> 16) & 0xFF);

    // PngPixels exposes little-endian RGBA; compare opaque color literals as R/G/B/A bytes.
    private static uint Rgba(byte r, byte g, byte b, byte a = 255) =>
        (uint)((a << 24) | (b << 16) | (g << 8) | r);

    // Minimal non-interlaced PNG reader (4/8-bit palette or 8-bit RGBA) for checking the shipped board art.
    private sealed class PngPixels : IDisposable
    {
        private readonly int _width;
        private readonly byte[][] _rgba;
        private PngPixels(int width, byte[][] rgba) { _width = width; _rgba = rgba; }
        public void Dispose() { }

        internal static PngPixels Read(string path)
        {
            var bytes = File.ReadAllBytes(path);
            int width = 0, height = 0, colorType = 0, bitDepth = 0;
            byte[] palette = Array.Empty<byte>(), alpha = Array.Empty<byte>();
            using var idat = new MemoryStream();
            for (var offset = 8; offset < bytes.Length;)
            {
                var length = (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
                var type = Encoding.ASCII.GetString(bytes, offset + 4, 4);
                var data = bytes.AsSpan(offset + 8, length);
                if (type == "IHDR")
                {
                    width = (data[0] << 24) | (data[1] << 16) | (data[2] << 8) | data[3];
                    height = (data[4] << 24) | (data[5] << 16) | (data[6] << 8) | data[7];
                    bitDepth = data[8];
                    colorType = data[9];
                    data[12].Should().Be(0, "the test reader does not support interlacing");
                }
                else if (type == "PLTE") palette = data.ToArray();
                else if (type == "tRNS") alpha = data.ToArray();
                else if (type == "IDAT") idat.Write(data);
                offset += 12 + length;
            }
            (colorType, bitDepth).Should().BeOneOf(new[] { (3, 4), (3, 8), (6, 8) });
            var filterBytesPerPixel = colorType == 3 ? 1 : 4;
            idat.Position = 0;
            using var inflater = new System.IO.Compression.ZLibStream(idat, System.IO.Compression.CompressionMode.Decompress);
            using var raw = new MemoryStream();
            inflater.CopyTo(raw);
            var source = raw.ToArray();
            var stride = (width * filterBytesPerPixel * bitDepth + 7) / 8;
            var previous = new byte[stride];
            var rows = new byte[height][];
            for (var y = 0; y < height; y++)
            {
                var filter = source[y * (stride + 1)];
                var line = source.AsSpan(y * (stride + 1) + 1, stride).ToArray();
                for (var i = 0; i < stride; i++)
                {
                    int left = i >= filterBytesPerPixel ? line[i - filterBytesPerPixel] : 0, up = previous[i];
                    var corner = i >= filterBytesPerPixel ? previous[i - filterBytesPerPixel] : 0;
                    line[i] = (byte)(line[i] + filter switch
                    {
                        1 => left,
                        2 => up,
                        3 => (left + up) / 2,
                        4 => Paeth(left, up, corner),
                        _ => 0
                    });
                }
                previous = line;
                var rgba = new byte[width * 4];
                for (var x = 0; x < width; x++)
                {
                    if (colorType == 6) Array.Copy(line, x * 4, rgba, x * 4, 4);
                    else
                    {
                        var index = bitDepth == 4 ? (line[x / 2] >> (x % 2 == 0 ? 4 : 0)) & 0xF : line[x];
                        Array.Copy(palette, index * 3, rgba, x * 4, 3);
                        rgba[x * 4 + 3] = index < alpha.Length ? alpha[index] : (byte)255;
                    }
                }
                rows[y] = rgba;
            }
            return new PngPixels(width, rows);
        }

        private static int Paeth(int a, int b, int c)
        {
            var p = a + b - c;
            int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
            return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
        }

        internal byte Alpha(int x, int y) => _rgba[y][x * 4 + 3];
        internal int Width => _width;
        internal int Height => _rgba.Length;
        internal uint Pixel(int x, int y) => BitConverter.ToUInt32(_rgba[y], x * 4);
        internal string Sha256()
        {
            using var hash = System.Security.Cryptography.SHA256.Create();
            foreach (var row in _rgba) hash.TransformBlock(row, 0, row.Length, null, 0);
            hash.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return Convert.ToHexString(hash.Hash!);
        }

        private bool IsFrame(int x, int y) => x >= 0 && x < _width && y >= 0 && y < _rgba.Length &&
            Alpha(x, y) == 255 && _rgba[y][x * 4] >= 0xF0 && _rgba[y][x * 4 + 1] >= 0xF0 && _rgba[y][x * 4 + 2] >= 0xF0;

        // A grid's white frame starts at (x, y) when neither its left nor upper neighbour is frame.
        internal bool IsGridCorner(int x, int y) => IsFrame(x, y) && !IsFrame(x - 1, y) && !IsFrame(x, y - 1);
    }
}
