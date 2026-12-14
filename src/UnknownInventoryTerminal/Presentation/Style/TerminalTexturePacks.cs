// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace UnknownInventoryTerminal
{
    internal sealed class TerminalTexturePack
    {
        private readonly IReadOnlyDictionary<string, string> _names;

        // Keep the string overload for packs created by older callers and tests. A string name
        // is the English fallback in the manifest format used before localized names were added.
        internal TerminalTexturePack(string id, string root, string? displayName, bool dark = false)
        {
            Id = id;
            Root = root;
            Dark = dark;
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!string.IsNullOrWhiteSpace(displayName)) names.Add("en_us", displayName.Trim());
            _names = names;
        }

        internal TerminalTexturePack(string id, string root, IReadOnlyDictionary<string, string> names, bool dark = false)
        {
            if (names == null) throw new ArgumentNullException(nameof(names));
            Id = id;
            Root = root;
            Dark = dark;
            var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in names) copy.Add(entry.Key, entry.Value);
            _names = copy;
        }

        internal string Id { get; }
        internal string Root { get; }
        internal string DisplayName => DisplayNameFor("en_us");
        internal bool Dark { get; }

        internal string DisplayNameFor(string? language)
        {
            if (language != null)
            {
                var normalized = language.Replace('-', '_');
                if (_names.TryGetValue(language, out var localized) || _names.TryGetValue(normalized, out localized))
                    return localized;
            }
            return _names.TryGetValue("en_us", out var english) ? english : Id;
        }
    }

    internal static class TerminalTexturePacks
    {
        internal const string DefaultId = TerminalAssets.DefaultPackId, DarkId = "modernity_dark";

        internal static IReadOnlyList<TerminalTexturePack> Discover(string directory, Action<string>? warn = null)
        {
            // Keep the built-in fallback addressable even when its directory or manifest is missing.
            var packs = new List<TerminalTexturePack> { new(DefaultId, TerminalAssets.PackAssets(directory, DefaultId), (string?)null) };
            string[] directories;
            try { directories = Directory.GetDirectories(directory); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                warn?.Invoke("Cannot enumerate terminal texture pack directories: " + ex.Message);
                return packs.AsReadOnly();
            }

            foreach (var packDirectory in directories.OrderBy(path => Path.GetFileName(path), StringComparer.Ordinal))
            {
                var id = Path.GetFileName(packDirectory) ?? string.Empty;
                if (!IsPackId(id))
                {
                    warn?.Invoke("Ignored terminal texture pack directory with invalid ID: " + id);
                    continue;
                }
                try
                {
                    var manifest = ReadObject(Path.Combine(packDirectory, "pack.json"));
                    var names = ReadNames(manifest["name"]);
                    if ((manifest.TryGetValue("dark", out var dark) && dark.Type != JTokenType.Boolean))
                        throw new InvalidDataException("Expected a plain or localized 'name' and optional boolean 'dark'.");
                    var pack = new TerminalTexturePack(id, TerminalAssets.PackAssets(directory, id), names,
                        id != DefaultId && (bool?)manifest["dark"] == true);
                    if (id == DefaultId) packs[0] = pack;
                    else packs.Add(pack);
                }
                catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
                {
                    warn?.Invoke("Terminal texture pack unavailable (" + id + "): " + ex.Message);
                }
            }
            return packs.AsReadOnly();
        }

        private static JObject ReadObject(string path) => JObject.Parse(File.ReadAllText(path),
            new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

        private static IReadOnlyDictionary<string, string> ReadNames(JToken? token)
        {
            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (token is JValue { Type: JTokenType.String, Value: string name })
            {
                AddName(names, "en_us", name);
                return names;
            }
            if (token is not JObject localized || localized.Count == 0)
                throw new InvalidDataException("Expected a plain or localized 'name'.");

            foreach (var entry in localized.Properties())
            {
                if (!IsLanguageId(entry.Name) || entry.Value is not JValue { Type: JTokenType.String, Value: string value })
                    throw new InvalidDataException("Localized pack names must map language IDs to plain strings.");
                AddName(names, entry.Name, value);
            }
            return names;
        }

        private static void AddName(IDictionary<string, string> names, string language, string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 80 || value.Any(c => char.IsControl(c) || c is '<' or '>'))
                throw new InvalidDataException("Pack names must be plain text between 1 and 80 characters.");
            var normalizedLanguage = language.Replace('-', '_');
            if (names.ContainsKey(normalizedLanguage))
                throw new InvalidDataException("Localized pack names contain a duplicate language ID: " + language);
            names.Add(normalizedLanguage, value.Trim());
        }

        private static bool IsLanguageId(string id) => id.Length is > 0 and <= 32 &&
            id.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or >= '0' and <= '9' or '_' or '-');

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
                if (overlay != null && overlay.TryGet(id, out var replacement))
                {
                    yield return (active, replacement);
                    if (overlay.TryGetFallback(id, out var replacementFallback)) yield return (active, replacementFallback);
                }
                else if (hasDefault && overlay?.HasInvalidDeclaration(id) != true) yield return (active, region);
            }
            if (hasDefault)
            {
                yield return (defaults, region);
                if (standard!.TryGetFallback(id, out var fallback)) yield return (defaults, fallback);
            }
        }

        internal static bool IsUsableRegion(Ae2Image id, Ae2ImageRegion region, int width, int height) =>
            region.Fits(width, height) &&
            (id is not (Ae2Image.BackpackOpen or Ae2Image.BackpackOpenFocus or Ae2Image.BackpackOpenHover or Ae2Image.BackpackOpenDisabled) ||
                (region.Width == Ae2TerminalLayout.ButtonWidth && region.Height == Ae2TerminalLayout.ButtonHeight && region.Border == 0)) &&
            (!Ae2ScreenStyle.IsBoardPart(id) || (region.Width == Ae2TerminalLayout.BoardWidth &&
                region.Height == Ae2ScreenStyle.BoardPartHeight(id) && region.Border == 0)) &&
            (!Ae2ButtonBarAppearance.IsBackground(id) || (region.Width == Ae2TerminalLayout.ButtonBarWidth &&
                region.Height > Ae2TerminalLayout.ButtonBarTopBorder + Ae2TerminalLayout.ButtonBarBottomBorder));
    }
}
