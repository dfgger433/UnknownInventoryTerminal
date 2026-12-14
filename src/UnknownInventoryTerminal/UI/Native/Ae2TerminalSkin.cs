// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.IO;
using BepInEx.Logging;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;

namespace UnknownInventoryTerminal
{
    internal sealed class Ae2TerminalSkin : IDisposable
    {
        internal static readonly Color Ink = new Color32(48, 50, 58, 255);
        internal static readonly Color Shell = new Color32(199, 201, 210, 255);
        internal static readonly Color Slot = new Color32(163, 167, 184, 255);
        internal static readonly Color Focus = new Color32(170, 216, 255, 255);
        private static readonly Color SlotHoverFill = Argb(Ae2SlotAppearance.HoverFill);
        private static readonly Color SlotHoverBorder = Argb(Ae2SlotAppearance.HoverBorder);
        private const uint DarkInk = 0xFFE7E7EB, DarkMutedInk = 0xFFB6B6C2;
        private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private readonly TerminalTexturePack _defaults;
        private TerminalTexturePack _active;
        private readonly ManualLogSource _log;
        private readonly Dictionary<string, Texture2D?> _textures = new();
        private readonly Dictionary<Ae2Image, (Ae2ImageRegion Region, Texture2D Texture, bool LightInk)?> _regions = new();
        private readonly Dictionary<Ae2Image, (int X, int Y, int Width, int Height)?> _visibleBounds = new();
        private readonly Dictionary<(Ae2Image Face, bool Open, uint Ink), Texture2D?> _dropdownFrames = new();
        private readonly Dictionary<Ae2Image, Sprite> _sprites = new Dictionary<Ae2Image, Sprite>();
        private readonly Dictionary<Ae2Image, Sprite?> _visibleSprites = new();
        private readonly Dictionary<(Ae2Image, int, int, int), Sprite> _slices = new();
        private Ae2ScreenStyle? _defaultStyle, _overlayStyle;
        private bool _loadedDefaultStyle, _loadedOverlayStyle;

        internal Ae2TerminalSkin(ManualLogSource log, TerminalTexturePack defaults, TerminalTexturePack active)
        {
            _log = log;
            _defaults = defaults;
            _active = active;
        }

        internal bool SelectPack(TerminalTexturePack pack)
        {
            if (pack.Id == _active.Id) return false;
            // Called from Update, not an IMGUI event. Destroy is deferred until Unity
            // finishes the update loop; native images rebind to the new sprites this frame.
            ReleaseArtwork();
            _active = pack;
            _overlayStyle = null;
            _loadedOverlayStyle = false;
            return true;
        }

        internal Color SettingsInk => ContrastInk(Ae2Image.SettingsBackground, Ink);
        internal Color SettingsCaptionInk => ContrastInk(Ae2Image.SettingsBackground, Argb(0xFF171920));
        internal Color ContrastInk(Ae2Image surface, Color normal, bool muted = false) =>
            Resolve(surface) is { LightInk: true } ? Argb(muted ? DarkMutedInk : DarkInk) : normal;
        internal uint ContrastInk(Ae2Image surface, uint normal, bool muted = false) =>
            Resolve(surface) is { LightInk: true } ? (muted ? DarkMutedInk : DarkInk) : normal;

        private Ae2ScreenStyle? LoadStyle(TerminalTexturePack pack)
        {
            var path = TerminalAssets.ScreenPath(pack.Root);
            var optional = pack.Id != TerminalTexturePacks.DefaultId;
            try
            {
                var style = Ae2ScreenStyle.Parse(File.ReadAllText(path), optional);
                foreach (var warning in style.Warnings) _log.LogWarning("Terminal screen (" + pack.Id + "): " + warning);
                return style;
            }
            catch (IOException ex) when (optional && ex is (FileNotFoundException or DirectoryNotFoundException))
            {
                // A PNG-only overlay inherits the default screen declarations.
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                _log.LogWarning("Terminal screen unavailable (" + path + "): " + ex.Message);
                return optional ? Ae2ScreenStyle.InvalidOverlay() : null;
            }
            return null;
        }

        private Texture2D? LoadTexture(TerminalTexturePack pack, string name)
        {
            var path = TerminalAssets.TexturePath(pack.Root, name);
            if (_textures.TryGetValue(path, out var cached)) return cached;
            Texture2D? texture = null;
            try
            {
                var bytes = File.ReadAllBytes(path);
                if (!bytes.AsSpan().StartsWith(PngSignature)) throw new InvalidDataException("Not a PNG image.");
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "UIT.AE2." + pack.Id + "." + name };
                // LoadImage can reset texture settings during decoding.
                // Keep the PNG readable so toolbar icons can be aligned to their actual alpha bounds.
                if (!ImageConversion.LoadImage(texture, bytes, false)) throw new InvalidDataException("Invalid image");
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                _textures.Add(path, texture);
                return texture;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or UnityException)
            {
                if (texture) UnityEngine.Object.Destroy(texture);
                _textures.Add(path, null);
                if (pack.Id == TerminalTexturePacks.DefaultId || ex is not (FileNotFoundException or DirectoryNotFoundException))
                    _log.LogWarning("Terminal texture unavailable (" + pack.Id + ": " + name + "): " + ex.Message);
                return null;
            }
        }

        private (Ae2ImageRegion Region, Texture2D Texture, bool LightInk)? Resolve(Ae2Image id)
        {
            if (_regions.TryGetValue(id, out var cached)) return cached;
            if (!_loadedDefaultStyle)
            {
                _defaultStyle = LoadStyle(_defaults);
                _loadedDefaultStyle = true;
            }
            if (!_loadedOverlayStyle && _active.Id != TerminalTexturePacks.DefaultId)
            {
                _overlayStyle = LoadStyle(_active);
                _loadedOverlayStyle = true;
            }
            foreach (var (pack, region) in TerminalTexturePacks.Candidates(id, _active, _defaults, _overlayStyle, _defaultStyle))
            {
                if (LoadTexture(pack, region.Texture) is not { } texture) continue;
                if (!TerminalTexturePacks.IsUsableRegion(id, region, texture.width, texture.height))
                {
                    _log.LogWarning("Terminal region has invalid bounds or dimensions (" + pack.Id + ": " + id + "): " + region.Texture);
                    continue;
                }
                if (!HasStatesArtwork(region, texture))
                {
                    _log.LogWarning("Terminal states region has no artwork (" + pack.Id + ": " + id + "): " + region.Texture);
                    continue;
                }
                return _regions[id] = (region, texture, pack.Dark && !HasBrightButtonCenter(id, region, texture));
            }
            return _regions[id] = null;
        }

        private static bool HasStatesArtwork(Ae2ImageRegion region, Texture2D texture)
        {
            if (region.Texture is not ("gui/terminal/ae2_states.png" or "gui/terminal/modernity_gtnh_states.png"))
                return true;

            // Both source sheets mark unused cells with these two opaque colors.
            var visible = false;
            var top = texture.height - 1 - region.Y;
            for (var y = 0; y < region.Height; y++)
            for (var x = 0; x < region.Width; x++)
            {
                Color32 pixel = texture.GetPixel(region.X + x, top - y);
                if (pixel.a == 0) continue;
                if (pixel.a == 255 && pixel.r == 255 && pixel.b == 170 && pixel.g is 0 or 190) return false;
                visible = true;
            }
            return visible;
        }

        // Some dark packs keep AE2's pale blue pressed/focused button. Its caption must
        // keep the dark ink even while the surrounding panel and other states use light ink.
        private static bool HasBrightButtonCenter(Ae2Image id, Ae2ImageRegion region, Texture2D texture)
        {
            if (id is not (Ae2Image.ButtonFocus or Ae2Image.ButtonHover or Ae2Image.ButtonPressed or
                Ae2Image.SettingsOption or Ae2Image.SettingsOptionHover or Ae2Image.SettingsOptionSelected or
                Ae2Image.SettingsOptionPressed or Ae2Image.SettingsOptionPressedHover or Ae2Image.SettingsDropDownClosedHover or
                Ae2Image.SettingsDropDownClosedPressed or Ae2Image.SettingsDropDownOpenHover or
                Ae2Image.SettingsDropDownOpenPressed))
                return false;
            Color32 center = texture.GetPixel(region.X + region.Width / 2, texture.height - 1 - region.Y - region.Height / 2);
            return center.a == 255 && 2126 * center.r + 7152 * center.g + 722 * center.b >= 1_500_000;
        }

        // Source pixel size, so callers can draw an image at its own size instead of stretching it.
        internal Vector2Int? SourceSize(Ae2Image id) => Resolve(id) is { Region: var region } ? new Vector2Int(region.Width, region.Height) : null;

        internal (int X, int Y, int Width, int Height)? VisibleBounds(Ae2Image id)
        {
            if (_visibleBounds.TryGetValue(id, out var cached)) return cached;
            if (Resolve(id) is not { } asset) return null;
            var (region, texture, _) = asset;
            // Unity's pixel origin is bottom-left; regions and the shared alpha scan are top-left.
            var top = texture.height - 1 - region.Y;
            var bounds = Ae2ToolbarAppearance.VisibleBounds(region.Width, region.Height,
                (x, y) => texture.GetPixel(region.X + x, top - y).a > 0 ? (byte)1 : (byte)0);
            _visibleBounds.Add(id, bounds);
            return bounds;
        }

        internal void DrawDropdownFrame(Rect bounds, Ae2Image id, bool open, uint ink, uint fallbackFill)
        {
            // Bake the state ink into a cached copy of the crop. The frame and arrow then
            // go through one IMGUI blit with exactly the same sampling, opacity and transform.
            var key = (id, open, ink);
            if (!_dropdownFrames.TryGetValue(key, out var frame))
                _dropdownFrames[key] = frame = CreateDropdownFrame(id, open, ink, fallbackFill);
            if (frame) GUI.DrawTexture(bounds, frame, ScaleMode.StretchToFill);
            else Draw(bounds, id, Argb(fallbackFill));
        }

        private Texture2D? CreateDropdownFrame(Ae2Image id, bool open, uint ink, uint fallbackFill)
        {
            var color = Argb(ink);
            Color[] pixels;
            int width, height;
            if (Resolve(id) is { } asset)
            {
                var (region, atlas, _) = asset;
                width = region.Width;
                height = region.Height;
                // Unity returns rows bottom-up; the shared atlas rules use a top-left origin.
                pixels = atlas.GetPixels(region.X, atlas.height - region.Y - height, width, height);
                if (!Ae2DropdownAppearance.TryPaintChevron(width, height, open,
                    (x, y) => PackArgb(pixels[Index(x, y)]), (x, y) => pixels[Index(x, y)] = color)) return null;
            }
            else
            {
                width = Ae2SettingsLayout.FieldWidth;
                height = Ae2DropdownAppearance.BundledFieldHeight(id);
                pixels = new Color[width * height];
                Array.Fill(pixels, Argb(fallbackFill));
                for (var column = 0; column < Ae2DropdownAppearance.ChevronWidth; column++)
                    pixels[Index(Ae2DropdownAppearance.ChevronLeft + column,
                        Ae2DropdownAppearance.ChevronTop + Ae2DropdownAppearance.ChevronRow(open, column))] = color;
            }

            var frame = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "UIT.AE2.Dropdown." + id, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            frame.SetPixels(pixels);
            frame.Apply(false, true);
            return frame;

            int Index(int x, int y) => (height - 1 - y) * width + x;
        }

        private static uint PackArgb(Color32 pixel) =>
            ((uint)pixel.a << 24) | ((uint)pixel.r << 16) | ((uint)pixel.g << 8) | pixel.b;

        internal bool Draw(Rect bounds, Ae2Image id, Color fallback)
        {
            if (Event.current.type != EventType.Repaint) return true;
            if (Resolve(id) is { } asset)
            {
                var (region, texture, _) = asset;
                GUI.DrawTextureWithTexCoords(bounds, texture,
                    new Rect((float)region.X / texture.width, (float)(texture.height - region.Y - region.Height) / texture.height,
                        (float)region.Width / texture.width, (float)region.Height / texture.height));
                return true;
            }
            if (fallback.a > 0)
            {
                var color = GUI.color;
                GUI.color = fallback;
                GUI.DrawTexture(bounds, Texture2D.whiteTexture);
                GUI.color = color;
            }
            return false;
        }

        internal void DrawPanel(Rect bounds, Ae2Image id, int scale, Color fallback, int? sourceHeight = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (Resolve(id) is not { Region: { Border: > 0 } region, Texture: var texture })
            {
                Draw(bounds, id, fallback);
                return;
            }
            var regionHeight = Math.Clamp(sourceHeight ?? region.Height, 1, region.Height);
            var border = Math.Min(region.Border, (int)Math.Min(bounds.width, bounds.height) / (2 * scale));
            for (var row = 0; row < 3; row++)
            for (var column = 0; column < 3; column++)
            {
                var (sx, sw) = Ae2NineSlice.Span(region.Width, region.Border, column);
                var (sy, sh) = Ae2NineSlice.Span(regionHeight, region.Border, row);
                var (x, w) = Ae2NineSlice.Span((int)bounds.width, border * scale, column);
                var (y, h) = Ae2NineSlice.Span((int)bounds.height, border * scale, row);
                if (w == 0 || h == 0) continue;
                GUI.DrawTextureWithTexCoords(new Rect(bounds.x + x, bounds.y + y, w, h), texture,
                    new Rect((float)(region.X + sx) / texture.width, (float)(texture.height - region.Y - sy - sh) / texture.height,
                        (float)sw / texture.width, (float)sh / texture.height));
            }
        }

        internal void DrawPanelOutline(Rect bounds, Ae2Image id, int scale, Color fallback)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (Resolve(id) is not { Region: var region, Texture: var texture })
            {
                FillOutline(bounds, Math.Max(1, scale), fallback);
                return;
            }

            var thickness = Math.Min(scale, Math.Min((int)bounds.width / 2, (int)bounds.height / 2));
            if (thickness <= 0) return;
            DrawSource(bounds.x, bounds.y, bounds.width, thickness, 0, 0, region.Width, 1);
            DrawSource(bounds.x, bounds.yMax - thickness, bounds.width, thickness, 0, region.Height - 1, region.Width, 1);
            if (region.Height > 2)
            {
                DrawSource(bounds.x, bounds.y + thickness, thickness, bounds.height - 2 * thickness,
                    0, 1, 1, region.Height - 2);
                DrawSource(bounds.xMax - thickness, bounds.y + thickness, thickness, bounds.height - 2 * thickness,
                    region.Width - 1, 1, 1, region.Height - 2);
            }
            return;

            void DrawSource(float x, float y, float width, float height, int sx, int sy, int sw, int sh) =>
                GUI.DrawTextureWithTexCoords(new Rect(x, y, width, height), texture,
                    new Rect((float)(region.X + sx) / texture.width,
                        (float)(texture.height - region.Y - sy - sh) / texture.height,
                        (float)sw / texture.width, (float)sh / texture.height));
        }

        private static void FillOutline(Rect bounds, int thickness, Color color)
        {
            if (color.a <= 0) return;
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(bounds.x, bounds.y, bounds.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(bounds.x, bounds.yMax - thickness, bounds.width, thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(bounds.x, bounds.y + thickness, thickness, bounds.height - 2 * thickness), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(bounds.xMax - thickness, bounds.y + thickness, thickness, bounds.height - 2 * thickness), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        internal Sprite? GetSprite(Ae2Image id)
        {
            if (_sprites.TryGetValue(id, out var sprite)) return sprite;
            if (Resolve(id) is not { } asset) return null;
            var (region, texture, _) = asset;
            sprite = Sprite.Create(texture, new Rect(region.X, texture.height - region.Y - region.Height, region.Width, region.Height),
                new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * region.Border, false);
            _sprites.Add(id, sprite);
            return sprite;
        }

        // A left-aligned crop inside the sprite, for button-bar borders and the stretchable middle.
        internal Sprite? GetRows(Ae2Image id, int top, int width, int height)
        {
            if (Resolve(id) is not { Region: var region, Texture: var texture } || top < 0 || width <= 0 || width > region.Width ||
                height <= 0 || top + height > region.Height) return null;
            var key = (id, top, width, height);
            if (_slices.TryGetValue(key, out var sprite)) return sprite;
            sprite = Sprite.Create(texture, new Rect(region.X, texture.height - region.Y - top - height, width, height),
                new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            _slices.Add(key, sprite);
            return sprite;
        }

        // Crop transparent atlas padding so an overlay can be stretched without leaving a
        // small icon or its neighboring atlas pixels in the slot.
        internal Sprite? GetVisibleSprite(Ae2Image id)
        {
            if (_visibleSprites.TryGetValue(id, out var cached)) return cached;
            if (Resolve(id) is not { Region: var region, Texture: var texture } || VisibleBounds(id) is not { } visible)
            {
                _visibleSprites[id] = null;
                return null;
            }
            var top = texture.height - region.Y - visible.Y - visible.Height;
            var sprite = Sprite.Create(texture, new Rect(region.X + visible.X, top, visible.Width, visible.Height),
                new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            _visibleSprites[id] = sprite;
            return sprite;
        }

        // Images are used exactly as cut from their PNG: no slicing or tiling.
        internal void Apply(Image image, Ae2Image id, Color fallback)
        {
            var sprite = GetSprite(id);
            image.sprite = sprite;
            image.type = Image.Type.Simple;
            image.color = sprite ? Color.white : fallback;
        }

        internal void ApplyTooltipFrame(Image image, int scale)
        {
            var sprite = GetSprite(Ae2Image.Tooltip);
            image.sprite = sprite;
            image.color = sprite ? Color.white : new Color32(154, 159, 180, 255);
            image.type = image.hasBorder ? Image.Type.Sliced : Image.Type.Simple;
            var multiplier = 1f / scale;
            if (image.hasBorder && image.pixelsPerUnitMultiplier != multiplier) image.pixelsPerUnitMultiplier = multiplier;
        }

        // Shared by ordinary toolbar buttons and fixed use/drain hit targets.
        internal bool ApplyToolbarFace(Image image, Image glyph, Vector2 origin, Ae2Image? icon, int scale,
            bool hovered, bool focused, bool pressed = false, bool enabled = true)
        {
            var face = Ae2ToolbarAppearance.Face(hovered, focused, pressed, enabled);
            var offset = Ae2ToolbarAppearance.OffsetY(face);
            var size = SourceSize(face) ?? new Vector2Int(Ae2TerminalLayout.ButtonWidth, Ae2TerminalLayout.ButtonHeight - offset);
            NativeFlatInventoryPanel.Position(image.rectTransform, new Rect(origin.x, origin.y + offset * scale,
                size.x * scale, size.y * scale));
            Apply(image, face, Shell);
            if (icon is not { } art || SourceSize(art) is not { } iconSize || VisibleBounds(art) is not { } bounds)
            {
                glyph.gameObject.SetActive(false);
                return false;
            }
            var (x, y) = Ae2ToolbarAppearance.CenterIcon(bounds, size.x, size.y, scale);
            NativeFlatInventoryPanel.Position(glyph.rectTransform, new Rect(x, y, iconSize.x * scale, iconSize.y * scale));
            Apply(glyph, art, Color.clear);
            glyph.gameObject.SetActive(true);
            return true;
        }

        private static Color32 Argb(uint value) => new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, (byte)(value >> 24));

        // AE2 slot highlight: a one-pixel cyan outline and a translucent blue interior.
        internal static Image CreateSlotHighlight(Transform parent)
        {
            var root = NativeFlatInventoryPanel.Add(parent, "AE2 slot highlight", typeof(Image));
            var fill = root.GetComponent<Image>();
            fill.raycastTarget = false;
            fill.color = SlotHoverFill;
            NativeFlatInventoryPanel.Stretch(fill.rectTransform, Vector2.zero, Vector2.zero);
            for (var side = 0; side < 4; ++side)
            {
                var edge = NativeFlatInventoryPanel.Add(root.transform, "Edge " + side, typeof(Image)).GetComponent<Image>();
                edge.raycastTarget = false;
                edge.color = SlotHoverBorder;
            }
            root.SetActive(false);
            return fill;
        }

        internal static void SizeSlotHighlight(Image fill, int scale)
        {
            var root = fill.rectTransform;
            for (var side = 0; side < 4; ++side)
            {
                var edge = (RectTransform)root.GetChild(side);
                // Horizontal edges stretch across the entire width; vertical edges connect them.
                var anchor = side % 2;
                edge.anchorMin = side < 2 ? new Vector2(0, anchor) : new Vector2(anchor, 0);
                edge.anchorMax = side < 2 ? new Vector2(1, anchor) : new Vector2(anchor, 1);
                edge.offsetMin = side switch
                {
                    0 => Vector2.zero, 1 => new Vector2(0, -scale),
                    2 => new Vector2(0, scale), _ => new Vector2(-scale, scale)
                };
                edge.offsetMax = side switch
                {
                    0 => new Vector2(0, scale), 1 => Vector2.zero,
                    2 => new Vector2(scale, -scale), _ => new Vector2(0, -scale)
                };
            }
        }

        internal void ApplyButtonFace(Image image)
        {
            image.overrideSprite = null;
            image.alphaHitTestMinimumThreshold = 0;
            Apply(image, Ae2Image.NativeButtonFace, Color.clear);
            if (!image.sprite) image.canvasRenderer.SetAlpha(0);
        }

        /// <summary>Releases cached Unity sprites and textures.</summary>
        public void Dispose() => ReleaseArtwork();

        private void ReleaseArtwork()
        {
            foreach (var sprite in _sprites.Values) if (sprite) UnityEngine.Object.Destroy(sprite);
            foreach (var sprite in _visibleSprites.Values) if (sprite) UnityEngine.Object.Destroy(sprite);
            foreach (var sprite in _slices.Values) if (sprite) UnityEngine.Object.Destroy(sprite);
            foreach (var texture in _textures.Values) if (texture) UnityEngine.Object.Destroy(texture);
            foreach (var frame in _dropdownFrames.Values) if (frame) UnityEngine.Object.Destroy(frame);
            _sprites.Clear();
            _visibleSprites.Clear();
            _slices.Clear();
            _textures.Clear();
            _regions.Clear();
            _visibleBounds.Clear();
            _dropdownFrames.Clear();
        }
    }
}
