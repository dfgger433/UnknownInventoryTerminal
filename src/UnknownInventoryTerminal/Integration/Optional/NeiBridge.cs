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
        private static Assembly? _providerAssembly;
        private static Binding? _binding;
        private static string? _bindingFailure;
        private static bool _warned;

        // Resolve lazily so a provider loaded after this plugin can still supply recipes.
        internal static bool IsAvailable
        {
            get
            {
                try { return Resolve() != null; }
                catch (Exception) { return false; }
            }
        }

        internal static IReadOnlyList<CraftableEntry> CaptureCraftables(ManualLogSource log) =>
            TryCaptureCraftables(log) ?? Array.Empty<CraftableEntry>();

        // A successful empty snapshot is distinct from an unavailable provider or a read error.
        internal static IReadOnlyList<CraftableEntry>? TryCaptureCraftables(ManualLogSource log)
        {
            try
            {
                var binding = Resolve();
                if (binding == null)
                {
                    if (_bindingFailure != null) Warn(log, _bindingFailure);
                    return null;
                }
                var entries = binding.Capture();
                _warned = false;
                return entries;
            }
            catch (Exception ex)
            {
                Warn(log, (ex.InnerException ?? ex).Message);
                return null;
            }
        }

        private static void Warn(ManualLogSource log, string reason)
        {
            if (_warned) return;
            _warned = true;
            log.LogWarning("Could not read NotEnoughItems recipe outputs: " + reason);
        }

        private static Binding? Resolve()
        {
            var assembly = Chainloader.PluginInfos.TryGetValue(PluginGuid, out var plugin) && plugin.Instance != null
                ? plugin.Instance.GetType().Assembly : null;
            if (_providerAssembly == assembly) return _binding;

            _providerAssembly = assembly;
            _binding = null;
            _bindingFailure = null;
            _warned = false;
            if (assembly != null)
            {
                try { _binding = new Binding(assembly); }
                catch (Exception ex) { _bindingFailure = ex.Message; }
            }
            return _binding;
        }

        private sealed class Binding
        {
            private readonly MethodInfo _shared, _recipes, _outputs, _itemId, _displayName, _isLiquid;
            private readonly MethodInfo _tryGetItem, _icon, _color;
            private readonly MethodInfo? _revision, _browseId, _catalogDisplayName, _isRepair, _amount;
            private object? _cachedCatalog;
            private int? _cachedRevision;
            private IReadOnlyList<CraftableEntry> _cachedEntries = Array.Empty<CraftableEntry>();

            internal Binding(Assembly assembly)
            {
                Assembly = assembly;
                var catalog = FindType("Catalog");
                var recipe = FindType("Recipe");
                var output = FindType("RecipeOutput");
                var item = FindType("CatalogItem");

                _shared = RequireGetter(catalog, "Shared", catalog, isStatic: true);
                _recipes = RequireGetter(catalog, "Recipes", typeof(IEnumerable));
                _outputs = RequireGetter(recipe, "Outputs", typeof(IEnumerable));
                _itemId = RequireGetter(output, "ItemId", typeof(string));
                _displayName = RequireGetter(output, "DisplayName", typeof(string));
                _isLiquid = RequireGetter(output, "IsLiquid", typeof(bool));
                _icon = RequireGetter(item, "Icon", typeof(Sprite));
                _color = FindGetter(item, "Color", typeof(Color)) ?? FindGetter(item, "IconColor", typeof(Color)) ??
                    RequireGetter(item, "IconTint", typeof(Color));
                _revision = FindGetter(catalog, "Revision", typeof(int));
                _browseId = FindGetter(output, "BrowseId", typeof(string));
                _catalogDisplayName = FindGetter(item, "DisplayName", typeof(string));
                _isRepair = FindGetter(recipe, "IsRepair", typeof(bool));
                _amount = FindGetter(output, "Amount", typeof(int));

                var tryGetItem = catalog.GetMethod("TryGetItem", BindingFlags.Public | BindingFlags.Instance | BindingFlags.ExactBinding,
                    binder: null, types: new[] { typeof(string), item.MakeByRefType() }, modifiers: null);
                if (tryGetItem == null || tryGetItem.ReturnType != typeof(bool) || tryGetItem.ContainsGenericParameters ||
                    !tryGetItem.GetParameters()[1].IsOut)
                    throw new MissingMethodException(catalog.FullName, "TryGetItem(string, out CatalogItem)");
                _tryGetItem = tryGetItem;
            }

            internal Assembly Assembly { get; }

            internal IReadOnlyList<CraftableEntry>? Capture()
            {
                var catalog = _shared.Invoke(null, null);
                if (catalog == null) return null;
                var revision = (int?)_revision?.Invoke(catalog, null);
                if (revision.HasValue && ReferenceEquals(_cachedCatalog, catalog) && _cachedRevision == revision)
                    return _cachedEntries;

                var entries = new List<CraftableEntry>();
                var lookup = new object?[2];
                foreach (var recipe in ReadSequence(_recipes, catalog))
                {
                    if (recipe == null || _isRepair?.Invoke(recipe, null) is true) continue;
                    foreach (var output in ReadSequence(_outputs, recipe))
                    {
                        if (output == null || _amount?.Invoke(output, null) is int amount && amount <= 0) continue;
                        if (_itemId.Invoke(output, null) is not string id || string.IsNullOrWhiteSpace(id)) continue;
                        var name = (string?)_displayName.Invoke(output, null);
                        var liquid = (bool)_isLiquid.Invoke(output, null)!;
                        // NEI's qualified ID distinguishes liquids and items that share a raw ID.
                        lookup[0] = (string?)_browseId?.Invoke(output, null) ?? id;
                        lookup[1] = null;
                        (Sprite, Color)? artwork = null;
                        if (_tryGetItem.Invoke(catalog, lookup) is true && lookup[1] is { } item)
                        {
                            if (string.IsNullOrWhiteSpace(name)) name = (string?)_catalogDisplayName?.Invoke(item, null);
                            if (_icon.Invoke(item, null) is Sprite sprite)
                                artwork = (sprite, (Color)_color.Invoke(item, null)!);
                        }
                        entries.Add(new CraftableEntry(id, string.IsNullOrWhiteSpace(name) ? id : name!, artwork, liquid));
                    }
                }
                var snapshot = entries.AsReadOnly();
                // Publish only complete snapshots, so a transient provider failure can be retried.
                if (revision.HasValue)
                {
                    _cachedCatalog = catalog;
                    _cachedRevision = revision;
                    _cachedEntries = snapshot;
                }
                return snapshot;
            }

            private Type FindType(string name) => Assembly.GetType("NotEnoughItems." + name, throwOnError: true)!;
        }

        private static IEnumerable ReadSequence(MethodInfo getter, object instance) =>
            getter.Invoke(instance, null) as IEnumerable ?? throw new InvalidOperationException(getter.Name + " returned no sequence.");

        private static MethodInfo RequireGetter(Type owner, string name, Type expected, bool isStatic = false) =>
            FindGetter(owner, name, expected, isStatic) ?? throw new MissingMemberException(owner.FullName, name);

        private static MethodInfo? FindGetter(Type owner, string name, Type expected, bool isStatic = false)
        {
            var property = owner.GetProperty(name, BindingFlags.Public | (isStatic ? BindingFlags.Static : BindingFlags.Instance));
            if (property == null || property.GetIndexParameters().Length != 0 || !expected.IsAssignableFrom(property.PropertyType))
                return null;
            return property.GetGetMethod();
        }
    }
}
