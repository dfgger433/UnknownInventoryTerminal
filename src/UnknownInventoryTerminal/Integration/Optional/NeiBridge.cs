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
        private static readonly IReadOnlyDictionary<string, double> EmptyStock =
            new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private static object? _providerInstance;
        private static Binding? _binding;
        private static string? _bindingFailure;
        private static bool _warned;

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
            private const BindingFlags AnyInstance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            private const BindingFlags AnyStatic = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;

            private readonly object _plugin;
            private readonly FieldInfo _windowField, _catalogField, _orderPatternsField;
            private readonly MethodInfo _patternsGetter, _getRows, _openMiddleOrder, _lookup, _modalOpenGetter;
            private readonly MethodInfo _rowOutputId, _rowDisplayName, _rowIsLiquid, _rowIsCraftable, _rowRecipe, _recipeName;
            private readonly MethodInfo _tryGetItem, _icon, _color;
            private readonly MethodInfo? _pinyinGetter, _chineseGetter, _neiTextGet;
            private readonly object _patternQuery, _sortByName;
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

                _windowField = RequireField(pluginType, "_window", windowType);
                _catalogField = RequireField(windowType, "_catalog", catalogType);
                _orderPatternsField = RequireField(windowType, "_orderPatterns", libraryType);
                _patternsGetter = RequireGetter(libraryType, "Patterns", typeof(IEnumerable));
                _modalOpenGetter = RequireGetter(windowType, "ModalOpen", typeof(bool));

                _openMiddleOrder = RequireMethod(windowType, "OpenMiddleOrder", typeof(void), new[] { typeof(string) });
                _lookup = RequireMethod(windowType, "Lookup", typeof(void), new[] { typeof(string), typeof(bool), typeof(string[]) });

                _getRows = queryType.GetMethod("GetRows", AnyInstance)
                    ?? throw new MissingMethodException(queryType.FullName, "GetRows");
                if (_getRows.GetParameters().Length != 8)
                    throw new MissingMethodException(queryType.FullName, "GetRows(8 parameters)");
                _patternQuery = Activator.CreateInstance(queryType, nonPublic: true)
                    ?? throw new InvalidOperationException("Could not create OrderPatternQuery.");
                _sortByName = Enum.ToObject(sortType, 0);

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

                _pinyinGetter = FindGetter(pluginType, "Pinyin", typeof(object));
                _chineseGetter = FindGetter(pluginType, "Chinese", typeof(bool));
                var tooltipType = assembly.GetType("NotEnoughItems.NativeTooltip", throwOnError: false);
                var sourceName = tooltipType?.GetMethod("SourceName", AnyStatic, null, new[] { typeof(string) }, null);
                if (sourceName != null && sourceName.ReturnType == typeof(string))
                    _sourceName = (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>), sourceName);
                var textType = assembly.GetType("NotEnoughItems.NeiText", throwOnError: false);
                _neiTextGet = textType?.GetMethod("Get", AnyStatic, null,
                    new[] { typeof(string), typeof(bool), typeof(object[]) }, null);
            }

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
                var library = _orderPatternsField.GetValue(window);
                if (catalog == null || library == null) return null;
                var patterns = _patternsGetter.Invoke(library, null);
                if (patterns == null) return null;
                var pinyin = _pinyinGetter?.Invoke(_plugin, null);
                var rows = _getRows.Invoke(_patternQuery,
                    new[] { catalog, patterns, EmptyStock, query, _sortByName, descending, pinyin, _sourceName }) as IEnumerable;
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
                var chinese = _chineseGetter.Invoke(_plugin, null) is true;
                var text = _neiTextGet.Invoke(null, new object[] { "order.craft_badge", chinese, Array.Empty<object>() }) as string;
                return string.IsNullOrWhiteSpace(text) ? null : text;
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
    }
}
