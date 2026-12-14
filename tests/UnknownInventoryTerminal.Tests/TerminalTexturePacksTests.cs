// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using FluentAssertions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace UnknownInventoryTerminal.Tests;

[TestClass]
public sealed class TerminalTexturePacksTests
{
    [TestMethod]
    public void BundledDarkPackReplacesCoreSurfacesAndInheritsUnchangedArtwork()
    {
        var warnings = new System.Collections.Generic.List<string>();
        var packs = TerminalTexturePacks.Discover(TerminalAssets.PacksUnder(AppContext.BaseDirectory), warnings.Add);
        warnings.Should().BeEmpty();
        packs.Select(p => p.Id).Should().Equal(TerminalTexturePacks.DefaultId, TerminalTexturePacks.DarkId);
        var (standard, dark) = (packs[0], packs[1]);
        standard.Dark.Should().BeFalse();
        dark.Dark.Should().BeTrue();
        var standardStyle = Ae2ScreenStyle.Parse(File.ReadAllText(TerminalAssets.ScreenPath(standard.Root)));
        var overlayScreen = TerminalAssets.ScreenPath(dark.Root);
        var overlay = File.Exists(overlayScreen) ? Ae2ScreenStyle.Parse(File.ReadAllText(overlayScreen), allowMissing: true) : null;
        if (overlay != null) overlay.Warnings.Should().BeEmpty();

        foreach (var image in Enum.GetValues<Ae2Image>())
        {
            var candidates = TerminalTexturePacks.Candidates(image, dark, standard, overlay, standardStyle).ToArray();
            var active = candidates[0];
            var path = TerminalAssets.TexturePath(active.Pack.Root, active.Region.Texture);
            var usesDarkTexture = File.Exists(path);
            if (usesDarkTexture)
            {
                IsUsablePng(active.Region, path, image).Should().BeTrue($"dark pack crop must fit: {image}");
                File.ReadAllBytes(path).Should().NotEqual(File.ReadAllBytes(TerminalAssets.TexturePath(standard.Root, candidates[1].Region.Texture)),
                    $"unchanged artwork should be inherited instead of duplicated: {image}");
            }
            if (image is Ae2Image.Header or Ae2Image.SettingsBackground or Ae2Image.SettingsDropDownClosed or
                Ae2Image.Search or Ae2Image.Button or Ae2Image.Thumb or Ae2Image.BackpackOpen or
                Ae2Image.BackpackOpenFocus or Ae2Image.BackpackOpenHover or Ae2Image.BackpackOpenDisabled)
                usesDarkTexture.Should().BeTrue($"the dark pack should provide the {image} artwork");
            if (image == Ae2Image.NativeButtonFace)
                usesDarkTexture.Should().BeFalse("the placeholder is shared with default");
            var resolved = candidates.First(candidate =>
                IsUsablePng(candidate.Region, TerminalAssets.TexturePath(candidate.Pack.Root, candidate.Region.Texture), image));
            resolved.Pack.Should().BeSameAs(usesDarkTexture ? dark : standard);
        }
    }

    [TestMethod]
    public void BundledDisabledButtonPrefersAe2AndCanFallBackToModernity()
    {
        var standard = TerminalTexturePacks.Discover(TerminalAssets.PacksUnder(AppContext.BaseDirectory))[0];
        var style = Ae2ScreenStyle.Parse(File.ReadAllText(TerminalAssets.ScreenPath(standard.Root)));
        const Ae2Image image = Ae2Image.ButtonDisabled;
        var candidates = TerminalTexturePacks.Candidates(image, standard, standard, null, style).ToArray();
        candidates.Select(c => c.Region.Texture).Should().Equal(
            "gui/terminal/ae2_states.png", "gui/terminal/modernity_gtnh_states.png");
        candidates.First(c => IsUsablePng(c.Region, TerminalAssets.TexturePath(c.Pack.Root, c.Region.Texture), image))
            .Should().Be(candidates[0]);
        // An original, unextended AE2 atlas has no adapted disabled frame at y=256.
        candidates.First(c => c.Region.Texture == candidates[0].Region.Texture
            ? TerminalTexturePacks.IsUsableRegion(image, c.Region, 256, 256)
            : IsUsablePng(c.Region, TerminalAssets.TexturePath(c.Pack.Root, c.Region.Texture), image))
            .Should().Be(candidates[1]);
    }

    [TestMethod]
    public void SparseOverlayUsesOwnCropButFallsBackToTheDefaultCropAndPack()
    {
        var standard = new TerminalTexturePack("default", "default", "Default");
        var dark = new TerminalTexturePack("night", "night", "Night", dark: true);
        var standardStyle = Ae2ScreenStyle.Parse("""
            {"images":{"search":{"texture":"unknowninventoryterminal:textures/gui/standard.png","srcRect":[0,0,128,12]},
            "thumb":{"texture":"unknowninventoryterminal:textures/gui/thumb.png","srcRect":[0,0,12,15]},
            "thumbDisabled":{"texture":"unknowninventoryterminal:textures/gui/thumb_disabled.png","srcRect":[0,0,12,15]}}}
            """, allowMissing: true);
        var overlay = Ae2ScreenStyle.Parse("""
            {"images":{"search":{"texture":"unknowninventoryterminal:textures/gui/alternate.png","srcRect":[32,8,128,12]},
            "thumbDisabled":{"texture":"unknowninventoryterminal:textures/gui/../escape.png","srcRect":[0,0,1,1]}}}
            """, allowMissing: true);
        overlay.Warnings.Should().ContainSingle().Which.Should().Contain("thumbDisabled");

        var candidates = TerminalTexturePacks.Candidates(Ae2Image.Search, dark, standard, overlay, standardStyle).ToArray();
        candidates.Select(c => c.Region.Texture).Should().Equal("gui/alternate.png", "gui/standard.png");
        var actual = candidates.First(c => TerminalTexturePacks.IsUsableRegion(Ae2Image.Search, c.Region, 128, 12));
        actual.Pack.Should().BeSameAs(standard, "the dark crop is out of bounds");
        actual.Region.X.Should().Be(0);
        TerminalTexturePacks.Candidates(Ae2Image.Thumb, dark, standard, overlay, standardStyle)
            .Select(c => (c.Pack.Id, c.Region.Texture)).Should().Equal(("night", "gui/thumb.png"), ("default", "gui/thumb.png"));
        TerminalTexturePacks.Candidates(Ae2Image.ThumbDisabled, dark, standard, overlay, standardStyle)
            .Should().ContainSingle().Which.Pack.Should().BeSameAs(standard);
        TerminalTexturePacks.Candidates(Ae2Image.Search, dark, standard, Ae2ScreenStyle.InvalidOverlay(), standardStyle)
            .Should().ContainSingle().Which.Pack.Should().BeSameAs(standard);
        TerminalTexturePacks.Candidates(Ae2Image.Search, standard, standard, overlay, standardStyle)
            .Should().ContainSingle().Which.Pack.Should().BeSameAs(standard);
    }

    [TestMethod]
    public void PackJsonDiscoveryIncludesEveryValidDirectoryAndSkipsInvalidPacks()
    {
        var temp = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "uit-packs-" + Guid.NewGuid().ToString("N")));
        try
        {
            File.WriteAllText(Path.Combine(temp.FullName, "index.json"), "not read by pack discovery");
            WriteManifest("default", """{"name":{"en_us":"Default","zh_cn":"默认"},"dark":true}""");
            WriteManifest("z_last", """{"name":"Last"}""");
            WriteManifest("a_first", """{"name":{"en_us":" First pack ","zh_cn":"首个包"},"dark":true}""");
            WriteManifest("bad", """{"name":"Bad","dark":"true"}""");
            WriteManifest("bad_names", """{"name":{"zh-CN":"重复","zh_cn":"重复"}}""");
            WriteManifest("id_fallback", """{"name":{"zh_cn":"只有中文"}}""");
            WriteManifest("Bad ID", """{"name":"Invalid directory"}""");
            temp.CreateSubdirectory("missing");

            var warnings = new System.Collections.Generic.List<string>();
            var packs = TerminalTexturePacks.Discover(temp.FullName, warnings.Add);
            packs.Select(p => p.Id).Should().Equal("default", "a_first", "id_fallback", "z_last");
            packs[0].DisplayName.Should().Be("Default");
            packs[0].DisplayNameFor("zh_cn").Should().Be("默认");
            packs[0].Dark.Should().BeFalse();
            packs[1].DisplayName.Should().Be("First pack");
            packs[1].DisplayNameFor("zh-CN").Should().Be("首个包");
            packs[1].Dark.Should().BeTrue();
            packs[2].DisplayNameFor("en_us").Should().Be("id_fallback");
            packs[2].DisplayNameFor("zh_cn").Should().Be("只有中文");
            warnings.Should().HaveCount(4);
            warnings.Should().Contain(warning => warning.Contains("bad"));
            warnings.Should().Contain(warning => warning.Contains("bad_names"));
            warnings.Should().Contain(warning => warning.Contains("missing"));
            warnings.Should().Contain(warning => warning.Contains("Bad ID"));
            TerminalTexturePacks.Find(packs, "missing").Should().BeSameAs(packs[0]);
            TerminalTexturePacks.Find(packs, "a_first").Should().BeSameAs(packs[1]);
            File.Delete(Path.Combine(temp.FullName, "index.json"));
            TerminalTexturePacks.Discover(temp.FullName).Select(p => p.Id).Should().Equal(packs.Select(p => p.Id));
        }
        finally { temp.Delete(recursive: true); }

        void WriteManifest(string id, string json)
        {
            var pack = temp.CreateSubdirectory(id);
            File.WriteAllText(Path.Combine(pack.FullName, "pack.json"), json);
        }
    }

    [TestMethod]
    public void BundledPackNamesAreLocalizedInTheirOwnManifests()
    {
        var packs = TerminalTexturePacks.Discover(TerminalAssets.PacksUnder(AppContext.BaseDirectory));
        packs.Select(pack => pack.Id).Should().Equal("default", TerminalTexturePacks.DarkId);
        packs[0].DisplayNameFor("en_us").Should().Be("Default");
        packs[0].DisplayNameFor("zh_cn").Should().Be("默认");
        packs[1].DisplayNameFor("en_us").Should().Be("Modernity Dark");
        packs[1].DisplayNameFor("zh_cn").Should().Be("Modernity 暗色");
    }

    [TestMethod]
    public void MissingPackRootKeepsFallbackAndLogsEnumerationFailure()
    {
        var missing = Path.Combine(AppContext.BaseDirectory, "uit-missing-packs-" + Guid.NewGuid().ToString("N"));
        var warnings = new System.Collections.Generic.List<string>();

        var packs = TerminalTexturePacks.Discover(missing, warnings.Add);

        packs.Should().ContainSingle().Which.Id.Should().Be(TerminalTexturePacks.DefaultId);
        warnings.Should().ContainSingle().Which.Should().Contain("Cannot enumerate terminal texture pack directories");
    }

    [TestMethod]
    public void InvalidDefaultManifestIsLoggedButKeepsFallbackAvailable()
    {
        var temp = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "uit-packs-" + Guid.NewGuid().ToString("N")));
        try
        {
            var defaultPack = temp.CreateSubdirectory("default");
            File.WriteAllText(Path.Combine(defaultPack.FullName, "pack.json"), "invalid");
            var warnings = new System.Collections.Generic.List<string>();

            var packs = TerminalTexturePacks.Discover(temp.FullName, warnings.Add);

            packs.Should().ContainSingle().Which.Id.Should().Be(TerminalTexturePacks.DefaultId);
            warnings.Should().ContainSingle().Which.Should().Contain("default");
        }
        finally { temp.Delete(recursive: true); }
    }

    private static bool IsUsablePng(Ae2ImageRegion region, string path, Ae2Image image)
    {
        if (!File.Exists(path)) return false;
        using var png = File.OpenRead(path);
        Span<byte> header = stackalloc byte[24];
        return png.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) == header.Length &&
            header[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
            TerminalTexturePacks.IsUsableRegion(image, region, BinaryPrimitives.ReadInt32BigEndian(header[16..]),
                BinaryPrimitives.ReadInt32BigEndian(header[20..]));
    }
}
