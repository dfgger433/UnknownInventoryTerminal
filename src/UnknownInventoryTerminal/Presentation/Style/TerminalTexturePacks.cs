// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UnknownInventoryTerminal
{
    internal sealed class TerminalTexturePack(string id, string root, string? displayName, bool dark = false)
    {
        internal string Id { get; } = id;
        internal string Root { get; } = root;
        internal string? DisplayName { get; } = displayName;
        internal bool Dark { get; } = dark;
    }

    internal static class TerminalTexturePacks
    {
        internal const string DefaultId = TerminalAssets.DefaultPackId, DarkId = "modernity_dark";

        internal static IReadOnlyList<TerminalTexturePack> Discover(string directory, Action<string>? warn = null)
        {
            // Keep the built-in fallback addressable even when the index or default manifest is missing.
            var packs = new List<TerminalTexturePack> { new(DefaultId, TerminalAssets.PackAssets(directory, DefaultId), null) };
            var seen = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                var index = ReadObject(Path.Combine(directory, "index.json"));
                if (index["packs"] is not JArray entries) throw new InvalidDataException("Expected a 'packs' array.");
                foreach (var entry in entries)
                {
                    if (entry is not JValue { Value: string id } || !IsPackId(id))
                    {
                        warn?.Invoke("Ignored an invalid ID in the terminal texture pack index.");
                        continue;
                    }
                    if (!seen.Add(id)) continue;
                    try
                    {
                        var manifest = ReadObject(Path.Combine(directory, id, "pack.json"));
                        if (manifest["name"] is not JValue { Value: string name } || string.IsNullOrWhiteSpace(name) || name.Length > 80 ||
                            name.Any(c => char.IsControl(c) || c is '<' or '>') ||
                            (manifest.TryGetValue("dark", out var dark) && dark.Type != JTokenType.Boolean))
                            throw new InvalidDataException("Expected a plain display name and optional boolean 'dark'.");
                        var pack = new TerminalTexturePack(id, TerminalAssets.PackAssets(directory, id), name.Trim(),
                            id != DefaultId && (bool?)manifest["dark"] == true);
                        if (id == DefaultId) packs[0] = pack;
                        else packs.Add(pack);
                    }
                    catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
                    {
                        warn?.Invoke("Terminal texture pack unavailable (" + id + "): " + ex.Message);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
            {
                warn?.Invoke("Cannot read terminal texture pack index: " + ex.Message);
            }
            return packs.AsReadOnly();
        }

        private static JObject ReadObject(string path) => JObject.Parse(File.ReadAllText(path),
            new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

        private static bool IsPackId(string id) => id.Length is > 0 and <= 48 &&
            (id[0] is >= 'a' and <= 'z' or >= '0' and <= '9') &&
            id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '_' or '-');

        internal static TerminalTexturePack Find(IReadOnlyList<TerminalTexturePack> packs, string? id)
        {
            for (var i = 0; i < packs.Count; i++)
                if (string.Equals(packs[i].Id, id, StringComparison.Ordinal)) return packs[i];
            return packs[0];
        }

        // A pack may only replace the PNG, or replace the crop as well. Never try an override
        // crop on default pixels: it may refer to a completely different atlas arrangement.
        internal static IEnumerable<(TerminalTexturePack Pack, Ae2ImageRegion Region)> Candidates(Ae2Image id,
            TerminalTexturePack active, TerminalTexturePack defaults, Ae2ScreenStyle? overlay, Ae2ScreenStyle? standard)
        {
            Ae2ImageRegion region = default;
            var hasDefault = standard != null && standard.TryGet(id, out region);
            if (active.Id != DefaultId)
            {
                if (overlay != null && overlay.TryGet(id, out var replacement)) yield return (active, replacement);
                else if (hasDefault && overlay?.HasInvalidDeclaration(id) != true) yield return (active, region);
            }
            if (hasDefault) yield return (defaults, region);
        }

        internal static bool IsUsableRegion(Ae2Image id, Ae2ImageRegion region, int width, int height) =>
            region.Fits(width, height) &&
            (!Ae2ScreenStyle.IsBoardPart(id) || (region.Width == Ae2TerminalLayout.BoardWidth &&
                region.Height == Ae2ScreenStyle.BoardPartHeight(id) && region.Border == 0)) &&
            (!Ae2ButtonBarAppearance.IsBackground(id) || (region.Width == Ae2TerminalLayout.ButtonBarWidth &&
                region.Height > Ae2TerminalLayout.ButtonBarTopBorder + Ae2TerminalLayout.ButtonBarBottomBorder));
    }
}
