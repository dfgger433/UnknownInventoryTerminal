// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using UnityEngine;

namespace UnknownInventoryTerminal
{
    internal static class NeiBridge
    {
        private const string PluginGuid = "casualtiesunknown.notenoughitems";
        private const BindingFlags AnyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const BindingFlags AnyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
        private static object? _providerInstance;
        private static Binding? _binding;
        private static string? _bindingFailure;
        private static bool _warned;

        // A provider with an incompatible query should still have a visible, disabled control.
        internal static bool HasProvider => _providerInstance != null;

        // Resolve lazily so a provider loaded after this plugin can still supply craftable patterns.
        internal static bool IsAvailable(ManualLogSource log)
        {
            try
            {
                if (Resolve() != null) return true;
                if (_bindingFailure != null) Warn(log, _bindingFailure);
            }
            catch (Exception ex) { Warn(log, (ex.InnerException ?? ex).Message); }
            return false;
        }

        internal static bool IsModalOpen(ManualLogSource log)
        {
            try { return Resolve()?.IsModalOpen() == true; }
            catch (Exception ex) { Warn(log, (ex.InnerException ?? ex).Message); return false; }
        }

        // Artwork is optional independently of the pattern query. NEI owns the texture and
        // resolves it through its active resource pack; do not copy or dispose of it here.
        internal static Texture2D? TryGetPatternIcon(bool encoded)
        {
            try { return Resolve()?.PatternIcon(encoded); }
            catch (Exception) { return null; } // Keep the terminal's own browse glyph as a fallback.
        }

        // Delegates craftable resolution, search filtering, and ordering directly to NEI's OrderPatternQuery.
        internal static IReadOnlyList<CraftableEntry>? TryQueryCraftables(ManualLogSource log, string query, bool descending)
        {
            try
            {
                var binding = Resolve();
                if (binding == null)
                {
                    if (_bindingFailure != null) Warn(log, _bindingFailure);
                    return null;
                }
                var entries = binding.QueryCraftables(query ?? string.Empty, descending);
                _warned = false;
                return entries;
            }
            catch (Exception ex)
            {
                Warn(log, (ex.InnerException ?? ex).Message);
                return null;
            }
        }

        internal static bool TryOpenOrder(ManualLogSource log, string browseId)
        {
            if (string.IsNullOrWhiteSpace(browseId)) return false;
            try
            {
                var binding = Resolve();
                if (binding == null) return false;
                return binding.OpenOrder(browseId);
            }
            catch (Exception ex)
            {
                Warn(log, (ex.InnerException ?? ex).Message);
                return false;
            }
        }

        internal static bool TryLookupRecipe(ManualLogSource log, string browseId, bool usage = false)
        {
            if (string.IsNullOrWhiteSpace(browseId)) return false;
            try
            {
                var binding = Resolve();
                if (binding == null) return false;
                return binding.Lookup(browseId, usage);
            }
            catch (Exception ex)
            {
                Warn(log, (ex.InnerException ?? ex).Message);
                return false;
            }
        }

        private static void Warn(ManualLogSource log, string reason)
        {
            if (_warned) return;
            _warned = true;
            log.LogWarning("Could not delegate craftables to NotEnoughItems: " + reason);
        }

        private static Binding? Resolve()
        {
            var instance = Chainloader.PluginInfos.TryGetValue(PluginGuid, out var plugin) ? plugin.Instance : null;
            if (ReferenceEquals(_providerInstance, instance)) return _binding;

            _providerInstance = instance;
            _binding = null;
            _bindingFailure = null;
            _warned = false;
            if (instance != null)
            {
                try { _binding = new Binding(instance); }
                catch (Exception ex) { _bindingFailure = (ex.InnerException ?? ex).Message; }
            }
            return _binding;
        }

        private sealed class Binding
        {
            private readonly object _plugin;
            private readonly FieldInfo _windowField, _catalogField, _orderPatternsField;
            private readonly FieldInfo? _descriptionIndexField;
            private readonly MethodInfo _patternsGetter, _openMiddleOrder, _lookup, _modalOpenGetter;
            private readonly MethodInfo _rowOutputId, _rowDisplayName, _rowIsLiquid, _rowIsCraftable, _rowRecipe, _recipeName;
            private readonly MethodInfo _tryGetItem, _icon, _color;
            private readonly MethodInfo? _pinyinGetter, _chineseGetter, _neiTextGet, _readDescription, _openLocalLibrary;
            private readonly Func<string, Texture2D?>? _patternIcon;
            private readonly OrderRows _orderRows;
            private readonly Func<string, string>? _sourceName;

            internal Binding(object plugin)
            {
                _plugin = plugin;
                var assembly = plugin.GetType().Assembly;
                var pluginType = plugin.GetType();
                var windowType = FindType(assembly, "NeiWindow");
                var catalogType = FindType(assembly, "Catalog");
                var itemType = FindType(assembly, "CatalogItem");
                var recipeType = FindType(assembly, "Recipe");
                var libraryType = FindType(assembly, "RecipePatternLibrary");
                var queryType = FindType(assembly, "OrderPatternQuery");
                var rowType = FindType(assembly, "OrderPatternRow");
                var sortType = FindType(assembly, "OrderPatternSort");
                var pinyinType = FindType(assembly, "PinyinSearch");

                _windowField = RequireField(pluginType, "_window", windowType);
                _catalogField = RequireField(windowType, "_catalog", catalogType);
                _orderPatternsField = RequireField(windowType, "_orderPatterns", libraryType);
                _patternsGetter = RequireGetter(libraryType, "Patterns", typeof(IEnumerable));
                var openLocal = libraryType.GetMethod("OpenLocal", AnyStatic, null, Type.EmptyTypes, null);
                if (openLocal?.ReturnType == libraryType) _openLocalLibrary = openLocal;
                _modalOpenGetter = RequireGetter(windowType, "ModalOpen", typeof(bool));

                _openMiddleOrder = RequireMethod(windowType, "OpenMiddleOrder", typeof(void), new[] { typeof(string) });
                _lookup = RequireMethod(windowType, "Lookup", typeof(void), new[] { typeof(string), typeof(bool), typeof(string[]) });

                _orderRows = new OrderRows(queryType, rowType, catalogType, _patternsGetter.ReturnType, itemType, sortType, pinyinType);
                if (_orderRows.ReadsDescription)
                {
                    // Use NEI's bounded, game-thread description index instead of expanding tooltips synchronously.
                    _descriptionIndexField = windowType.GetField("_descriptionIndex", AnyInstance);
                    _readDescription = _descriptionIndexField?.FieldType.GetMethod("Get", AnyInstance, null, new[] { itemType }, null);
                    if (_readDescription?.ReturnType != typeof(string)) _readDescription = null;
                }

                _rowOutputId = RequireGetter(rowType, "OutputId", typeof(string));
                _rowDisplayName = RequireGetter(rowType, "DisplayName", typeof(string));
                _rowIsLiquid = RequireGetter(rowType, "IsLiquid", typeof(bool));
                _rowIsCraftable = RequireGetter(rowType, "IsCraftable", typeof(bool));
                _rowRecipe = RequireGetter(rowType, "Recipe", recipeType);
                _recipeName = RequireGetter(recipeType, "Name", typeof(string));

                _icon = RequireGetter(itemType, "Icon", typeof(Sprite));
                _color = FindGetter(itemType, "Color", typeof(Color)) ?? FindGetter(itemType, "IconColor", typeof(Color)) ??
                    RequireGetter(itemType, "IconTint", typeof(Color));
                var tryGetItem = catalogType.GetMethod("TryGetItem", BindingFlags.Public | BindingFlags.Instance | BindingFlags.ExactBinding,
                    binder: null, types: new[] { typeof(string), itemType.MakeByRefType() }, modifiers: null);
                if (tryGetItem == null || tryGetItem.ReturnType != typeof(bool) || tryGetItem.ContainsGenericParameters ||
                    !tryGetItem.GetParameters()[1].IsOut)
                    throw new MissingMethodException(catalogType.FullName, "TryGetItem(string, out CatalogItem)");
                _tryGetItem = tryGetItem;

                _pinyinGetter = FindGetter(pluginType, "Pinyin", pinyinType);
                _chineseGetter = FindGetter(pluginType, "Chinese", typeof(bool));
                var tooltipType = assembly.GetType("NotEnoughItems.NativeTooltip", throwOnError: false);
                var sourceName = tooltipType?.GetMethod("SourceName", AnyStatic, null, new[] { typeof(string) }, null);
                if (sourceName != null && sourceName.ReturnType == typeof(string))
                    _sourceName = (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>), sourceName);
                var textType = assembly.GetType("NotEnoughItems.NeiText", throwOnError: false);
                _neiTextGet = textType?.GetMethod("Get", AnyStatic, null,
                    new[] { typeof(string), typeof(bool), typeof(object[]) }, null);
                var cropFrame = assembly.GetType("NotEnoughItems.NeiSkin")?.GetMethod("CropFrame", AnyStatic, null,
                    new[] { typeof(string) }, null);
                if (cropFrame?.ReturnType == typeof(Texture2D) && !cropFrame.ContainsGenericParameters &&
                    Delegate.CreateDelegate(typeof(Func<string, Texture2D>), cropFrame, throwOnBindFailure: false) is Func<string, Texture2D?> icon)
                    _patternIcon = icon;
            }

            internal Texture2D? PatternIcon(bool encoded) => _patternIcon?.Invoke(encoded ? "order_pattern_encoded" : "order_pattern");

            internal bool IsModalOpen()
            {
                var window = _windowField.GetValue(_plugin);
                return window != null && _modalOpenGetter.Invoke(window, null) is true;
            }

            internal IReadOnlyList<CraftableEntry>? QueryCraftables(string query, bool descending)
            {
                var window = _windowField.GetValue(_plugin);
                if (window == null) return null;
                var catalog = _catalogField.GetValue(window);
                if (catalog == null) return null;
                var library = _orderPatternsField.GetValue(window);
                if (library == null)
                {
                    // NEI normally loads the saved library on first entering order mode. Use its
                    // loader without switching views, then share the same library with NEI edits/reloads.
                    library = _openLocalLibrary?.Invoke(null, null);
                    if (library == null) return null;
                    _orderPatternsField.SetValue(window, library);
                }
                var patterns = _patternsGetter.Invoke(library, null);
                if (patterns == null) return null;
                var pinyin = _pinyinGetter?.Invoke(_plugin, null);
                Delegate? readDescription = null;
                if (query.IndexOf('#') >= 0 && _readDescription != null && _descriptionIndexField?.GetValue(window) is { } index)
                    readDescription = _readDescription.CreateDelegate(_orderRows.DescriptionReaderType, index);
                var rows = _orderRows.Query(catalog, patterns, query, descending, pinyin, _sourceName, readDescription);
                if (rows == null) return null;

                var badge = ReadBadge();
                var result = new List<CraftableEntry>();
                var lookup = new object?[2];
                foreach (var row in rows)
                {
                    if (row == null || _rowIsCraftable.Invoke(row, null) is not true) continue;
                    if (_rowOutputId.Invoke(row, null) is not string outputId || string.IsNullOrWhiteSpace(outputId)) continue;
                    var displayName = (string?)_rowDisplayName.Invoke(row, null);
                    var isLiquid = (bool)_rowIsLiquid.Invoke(row, null)!;
                    var recipe = _rowRecipe.Invoke(row, null);
                    var recipeName = recipe != null ? (string?)_recipeName.Invoke(recipe, null) : null;

                    lookup[0] = outputId;
                    lookup[1] = null;
                    (Sprite, Color)? artwork = null;
                    if (_tryGetItem.Invoke(catalog, lookup) is true && lookup[1] is { } item && _icon.Invoke(item, null) is Sprite sprite)
                        artwork = (sprite, (Color)_color.Invoke(item, null)!);

                    result.Add(new CraftableEntry(outputId, StripPrefix(outputId),
                        string.IsNullOrWhiteSpace(displayName) ? StripPrefix(outputId) : displayName!,
                        artwork, isLiquid, recipeName, badge));
                }
                return result.AsReadOnly();
            }

            internal bool OpenOrder(string browseId)
            {
                var window = _windowField.GetValue(_plugin);
                if (window == null) return false;
                _openMiddleOrder.Invoke(window, new object[] { browseId });
                return true;
            }

            internal bool Lookup(string browseId, bool usage)
            {
                var window = _windowField.GetValue(_plugin);
                if (window == null) return false;
                _lookup.Invoke(window, new object?[] { browseId, usage, null });
                return true;
            }

            private string? ReadBadge()
            {
                if (_neiTextGet == null || _chineseGetter == null) return null;
                try
                {
                    var chinese = _chineseGetter.Invoke(_plugin, null) is true;
                    var text = _neiTextGet.Invoke(null, new object[] { "order.craft_badge", chinese, Array.Empty<object>() }) as string;
                    return string.IsNullOrWhiteSpace(text) ? null : text;
                }
                catch (TargetInvocationException)
                {
                    // NEI's language settings may not be initialized yet. Keep the queried rows.
                    return null;
                }
            }

            private static string StripPrefix(string outputId)
            {
                var colon = outputId.IndexOf(':');
                return colon >= 0 && colon + 1 < outputId.Length ? outputId.Substring(colon + 1) : outputId;
            }

            private static Type FindType(Assembly assembly, string name) =>
                assembly.GetType("NotEnoughItems." + name, throwOnError: true)!;

            private static FieldInfo RequireField(Type owner, string name, Type expected)
            {
                var field = owner.GetField(name, AnyInstance);
                if (field == null || !expected.IsAssignableFrom(field.FieldType))
                    throw new MissingFieldException(owner.FullName, name);
                return field;
            }

            private static MethodInfo RequireMethod(Type owner, string name, Type returnType, Type[] parameterTypes)
            {
                var method = owner.GetMethod(name, AnyInstance, null, parameterTypes, null);
                if (method == null || method.ReturnType != returnType)
                    throw new MissingMethodException(owner.FullName, name);
                return method;
            }

            private static MethodInfo RequireGetter(Type owner, string name, Type expected) =>
                FindGetter(owner, name, expected) ?? throw new MissingMemberException(owner.FullName, name);

            private static MethodInfo? FindGetter(Type owner, string name, Type expected)
            {
                var property = owner.GetProperty(name, AnyInstance);
                if (property == null || property.GetIndexParameters().Length != 0 || !expected.IsAssignableFrom(property.PropertyType))
                    return null;
                return property.GetGetMethod(nonPublic: true);
            }
        }

        // These arguments are the common contract. Newer NEI adds optional description, rule-sort
        // and view inputs; leave the latter at the provider's Name-sort/Terminal-view defaults.
        internal sealed class OrderRows
        {
            private static readonly IReadOnlyDictionary<string, double> EmptyStock =
                new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            private readonly MethodInfo _getRows;
            private readonly MethodInfo? _invalidate;
            private readonly object _query, _sortByName;
            private readonly object?[] _defaults;

            internal Type DescriptionReaderType { get; }
            internal bool ReadsDescription { get; }

            internal OrderRows(Type queryType, Type rowType, Type catalogType, Type patternsType, Type itemType, Type sortType, Type pinyinType)
            {
                DescriptionReaderType = typeof(Func<,>).MakeGenericType(itemType, typeof(string));
                var prefix = new[] { catalogType, patternsType, typeof(IReadOnlyDictionary<string, double>), typeof(string),
                    sortType, typeof(bool), pinyinType, typeof(Func<string, string>) };
                var expectedRows = typeof(IEnumerable<>).MakeGenericType(rowType);
                ParameterInfo[]? selected = null;
                MethodInfo? method = null;
                foreach (var candidate in queryType.GetMethods(AnyInstance))
                {
                    if (candidate.Name != "GetRows" || candidate.IsGenericMethod || !expectedRows.IsAssignableFrom(candidate.ReturnType)) continue;
                    var parameters = candidate.GetParameters();
                    if (parameters.Length < prefix.Length || parameters.Length <= (selected?.Length ?? 0)) continue;
                    bool matches = true;
                    for (int i = 0; i < parameters.Length && matches; i++)
                        matches = i < prefix.Length ? parameters[i].ParameterType == prefix[i] : parameters[i].HasDefaultValue;
                    if (matches) { method = candidate; selected = parameters; }
                }
                _getRows = method ?? throw new MissingMethodException(queryType.FullName, "GetRows for order patterns");
                _defaults = new object?[selected!.Length];
                for (int i = prefix.Length; i < selected.Length; i++) _defaults[i] = Type.Missing;
                ReadsDescription = selected.Length > prefix.Length && selected[prefix.Length].ParameterType == DescriptionReaderType;
                _invalidate = ReadsDescription ? queryType.GetMethod("InvalidateResults", AnyInstance, null, Type.EmptyTypes, null) : null;
                _query = Activator.CreateInstance(queryType, nonPublic: true)
                    ?? throw new InvalidOperationException("Could not create OrderPatternQuery.");
                _sortByName = Enum.Parse(sortType, "Name");
            }

            internal IEnumerable? Query(object catalog, object patterns, string query, bool descending, object? pinyin,
                Func<string, string>? sourceName, Delegate? readDescription)
            {
                var args = (object?[])_defaults.Clone();
                args[0] = catalog;
                args[1] = patterns;
                args[2] = EmptyStock;
                args[3] = query;
                args[4] = _sortByName;
                args[5] = descending;
                args[6] = pinyin;
                args[7] = sourceName;
                if (ReadsDescription && readDescription != null)
                {
                    // NEI invalidates its own query when the shared index publishes; refresh our
                    // separate query cache too so the same # search sees expanded descriptions.
                    _invalidate?.Invoke(_query, null);
                    args[8] = readDescription;
                }
                return _getRows.Invoke(_query, args) as IEnumerable;
            }
        }
    }
}
