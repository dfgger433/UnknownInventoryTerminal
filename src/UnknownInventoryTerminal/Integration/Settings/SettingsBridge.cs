// SPDX-License-Identifier: GPL-3.0-only

using BepInEx.Configuration;
using CUCoreLib.Data;
using CUCoreLib.Registries;
using UnityEngine;
using System;
using System.Collections.Generic;

namespace UnknownInventoryTerminal
{
    internal static class SettingsBridge
    {
        internal const string ConfigSection = "UnknownInventoryTerminal";
        internal const string LanguageSetting = "Language";
        internal const string TexturePackSetting = "TexturePack";
        internal const string KeepDraggingAfterUseSetting = "KeepDraggingAfterUse";
        // Keep general terminal options in the stock Game tab. Keybinds use the stock
        // Controls/Input tab so all actions can be rebound in one place.
        internal const Setting.SettingCategory MenuCategory = Setting.SettingCategory.Game;
        internal const Setting.SettingCategory KeybindCategory = Setting.SettingCategory.Input;

        internal static ConfigEntry<KeyCode> ToggleKey { get; private set; } = null!;
        private static ConfigEntry<string> _language = null!;
        private static ConfigEntry<string> _texturePack = null!;
        private static IReadOnlyList<TerminalTexturePack> _texturePacks = Array.Empty<TerminalTexturePack>();
        internal static event Action? LanguageChanged;

        internal static IReadOnlyList<TerminalTexturePack> TexturePacks => _texturePacks;
        internal static TerminalTexturePack SelectedTexturePack => TerminalTexturePacks.Find(_texturePacks, _texturePack.Value);
        internal static string TexturePackId => SelectedTexturePack.Id;
        internal static string Language => TerminalText.Language;
        internal static string LanguageLabel() => TerminalText.LanguageName(Language);
        internal static void SetLanguage(string language) => _language.Value = TerminalText.ResolveLanguage(language);
        internal static void SetTexturePack(string id) => _texturePack.Value = TerminalTexturePacks.Find(_texturePacks, id).Id;
        internal static string TexturePackLabel(TerminalTexturePack pack) => pack.DisplayNameFor(TerminalText.Language);

        // Changed by the terminal-style toolbar button, like AE2's client-side TERMINAL_STYLE setting.
        private static ConfigEntry<TerminalHeight>? _terminalHeight;
        internal static TerminalHeight TerminalHeight
        {
            get => _terminalHeight is { } entry && System.Enum.IsDefined(typeof(TerminalHeight), entry.Value) ? entry.Value : TerminalHeight.Small;
            set { if (_terminalHeight != null) _terminalHeight.Value = value; }
        }

        private static ConfigEntry<TerminalSortMode> _sortMode = null!;
        internal static TerminalSortMode SortMode
        {
            get => _sortMode.Value;
            set => _sortMode.Value = value;
        }

        private static ConfigEntry<bool> _rulesDescending = null!;
        internal static bool RulesDescending
        {
            get => _rulesDescending.Value;
            set => _rulesDescending.Value = value;
        }

        private static ConfigEntry<bool> _keepDraggingAfterUse = null!;
        internal static bool KeepDraggingAfterUse
        {
            get => _keepDraggingAfterUse.Value;
            set => _keepDraggingAfterUse.Value = value;
        }

        internal static string Label(string name) => TerminalText.Get("settings." + name);
        internal static string Description(string name) => Label(name + ".description");
        internal static string ChoiceLabel(string name, string key) => Label(name + "." + key);

        internal static void Initialize(ConfigFile config, IReadOnlyList<TerminalTexturePack> texturePacks)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (texturePacks == null) throw new ArgumentNullException(nameof(texturePacks));
            if (texturePacks.Count == 0) throw new ArgumentException("At least the default terminal texture pack is required.", nameof(texturePacks));
            _texturePacks = texturePacks;

            _language = config.Bind(ConfigSection, LanguageSetting, TerminalText.English,
                "Display language for the inventory terminal (en_us or zh_cn).");
            TerminalText.Select(_language.Value);
            _language.SettingChanged += (_, _) =>
            {
                TerminalText.Select(_language.Value);
                LanguageChanged?.Invoke();
            };

            _texturePack = config.Bind(ConfigSection, TexturePackSetting, TerminalTexturePacks.DefaultId,
                "Terminal material pack identifier.");

            ToggleKey = config.Bind(ConfigSection, "ToggleKey", KeyCode.F7,
                "Key used to open or close the inventory terminal.");

            ModOptionsRegistry.Register(ModOptionDefinition.Keybind(
                ConfigSection + ".ToggleKey", Label("ToggleKey"), Description("ToggleKey"), KeybindCategory, ToggleKey.Value,
                value => ToggleKey.Value = value));

            _terminalHeight = config.Bind(ConfigSection, "TerminalStyle", TerminalHeight.Small,
                "Storage height: Small, Medium, Tall or Full share of the rows that fit on the screen (never below 3 rows). " +
                "The terminal-style button in the left toolbar cycles it.");
            _sortMode = config.Bind(ConfigSection, "SortMode", TerminalSortMode.Name,
                "Preferred terminal sort mode: Name, Quantity or Rules. Rules requires Inventory Rule Sorter.");
            _rulesDescending = config.Bind(ConfigSection, "RulesDescending", false,
                "Reverse the order returned by Inventory Rule Sorter in the terminal.");
            _keepDraggingAfterUse = config.Bind(ConfigSection, KeepDraggingAfterUseSetting, true,
                "Keep the same item ready after one Use or Drain click, or continue dragging while the non-mouse drag key is held.");
        }

        internal static bool IsTogglePressed()
        {
            // The stock rebinder accepts mouse buttons, but using them here would toggle
            // the terminal on every inventory click. Keep the setting visible/rebindable
            // while ignoring pointer buttons in the modal's global toggle poll.
            var key = ToggleKey.Value;
            return key != KeyCode.None && key != KeyCode.Mouse0 && key != KeyCode.Mouse1 &&
                key != KeyCode.Mouse2 && key != KeyCode.Mouse3 && key != KeyCode.Mouse4 &&
                key != KeyCode.Mouse5 && key != KeyCode.Mouse6 && Input.GetKeyDown(key);
        }
    }
}
