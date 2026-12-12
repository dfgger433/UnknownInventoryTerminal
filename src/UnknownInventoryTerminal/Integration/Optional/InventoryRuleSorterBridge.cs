// SPDX-License-Identifier: GPL-3.0-only

using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using UnknownInventoryTerminal.Core;

namespace UnknownInventoryTerminal
{
    internal static class InventoryRuleSorterBridge
    {
        private const string PluginGuid = "casualtiesunknown.inventoryrulesorter";
        private static BaseUnityPlugin? _provider;
        private static Binding? _binding;

        // Resolve after BepInEx has loaded the plugins, avoiding a dependency cycle with NEI.
        internal static bool IsAvailable(ManualLogSource log) => Resolve(log) != null;

        internal static IReadOnlyList<InventoryRow>? TrySort(ManualLogSource log, IReadOnlyList<InventoryRow> rows, bool descending = false)
        {
            var binding = Resolve(log);
            if (binding == null) return null;
            if (rows.Count < 2) return rows;
            try { return binding.Sort(rows, descending); }
            catch (Exception ex)
            {
                Disable(log, ex);
                return null;
            }
        }

        private static Binding? Resolve(ManualLogSource log)
        {
            var provider = Chainloader.PluginInfos.TryGetValue(PluginGuid, out var info) ? info.Instance : null;
            if (!provider || !provider!.isActiveAndEnabled) provider = null;
            if (ReferenceEquals(_provider, provider)) return _binding;

            _provider = provider;
            _binding = null;
            if (provider != null)
            {
                try { _binding = new Binding(provider.GetType().Assembly); }
                catch (Exception ex) { Disable(log, ex); }
            }
            return _binding;
        }

        private static void Disable(ManualLogSource log, Exception error)
        {
            _binding = null;
            log.LogWarning("Inventory Rule Sorter integration unavailable: " + (error.InnerException ?? error).Message);
        }

        private sealed class Binding
        {
            private readonly Type _itemInfoType;
            private readonly MethodInfo _describe, _sort;
            private readonly ConstructorInfo _metadataConstructor;
            private readonly PropertyInfo?[] _metadataProperties;
            private readonly MethodInfo? _withRuntimeState, _withCraftingRoles, _withLiquidQualities;
            private readonly PropertyInfo[] _runtimeProperties;
            private readonly PropertyInfo? _craftingRoles, _liquidQualities;

            internal Binding(Assembly assembly)
            {
                _itemInfoType = Find("ItemInfo");
                var profile = Find("SortProfile");
                _describe = Require(Find("GameItemCatalog"), "Describe", _itemInfoType, typeof(Item));
                _sort = Require(Find("InventorySortApi"), "Sort", typeof(IReadOnlyList<>).MakeGenericType(_itemInfoType),
                    typeof(IEnumerable<>).MakeGenericType(_itemInfoType), profile);

                // These copy methods were added across sorter versions. The constructor only covers definition metadata.
                _withRuntimeState = CopyMethod("WithRuntimeState", typeof(int?), typeof(int?), typeof(string),
                    typeof(double?), typeof(double?), typeof(string), typeof(double?), typeof(double?),
                    typeof(IEnumerable<KeyValuePair<string, double>>));
                _runtimeProperties = _withRuntimeState?.GetParameters().Select(p =>
                    _itemInfoType.GetProperty(p.Name!, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                    ?? throw new MissingMemberException(_itemInfoType.FullName, p.Name)).ToArray() ?? Array.Empty<PropertyInfo>();
                _craftingRoles = _itemInfoType.GetProperty("CraftingRoles");
                if (_craftingRoles != null) _withCraftingRoles = CopyMethod("WithCraftingRoles", _craftingRoles.PropertyType);
                _liquidQualities = _itemInfoType.GetProperty("LiquidQualities");
                _withLiquidQualities = CopyMethod("WithLiquidQualities", typeof(Func<string, IEnumerable<string>>));

                foreach (var constructor in _itemInfoType.GetConstructors().OrderByDescending(c => c.GetParameters().Length))
                {
                    var parameters = constructor.GetParameters();
                    if (!parameters.Any(p => IsCount(p))) continue;
                    var properties = parameters.Select(p => IsCount(p) ? null : _itemInfoType.GetProperty(p.Name!,
                        BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)).ToArray();
                    if (parameters.Where((p, i) => !IsCount(p) && (properties[i]?.GetMethod == null ||
                            !p.ParameterType.IsAssignableFrom(properties[i]!.PropertyType))).Any()) continue;
                    _metadataConstructor = constructor;
                    _metadataProperties = properties;
                    return;
                }
                throw new MissingMethodException(_itemInfoType.FullName, "ItemInfo constructor with group count");

                Type Find(string name) => assembly.GetType("InventoryRuleSorter." + name, throwOnError: true)!;
                MethodInfo? CopyMethod(string name, params Type[] parameters) => _itemInfoType.GetMethod(name,
                    BindingFlags.Public | BindingFlags.Instance, null, parameters, null) is { } method &&
                    method.ReturnType == _itemInfoType ? method : null;
            }

            internal IReadOnlyList<InventoryRow> Sort(IReadOnlyList<InventoryRow> rows, bool descending)
            {
                var metadata = Array.CreateInstance(_itemInfoType, rows.Count);
                var rowByMetadata = new Dictionary<object, InventoryRow>(rows.Count);
                for (var i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    var source = _describe.Invoke(null, new[] { row.First.NativeItem })!;
                    var projected = WithGroupCount(source, row.Count);
                    metadata.SetValue(projected, i);
                    rowByMetadata.Add(projected, row);
                }

                // A null profile makes the provider apply its current saved rules.
                var ordered = (IEnumerable)_sort.Invoke(null, new object?[] { metadata, null })!;
                var result = new List<InventoryRow>(rows.Count);
                foreach (var item in ordered)
                {
                    if (item == null || !rowByMetadata.TryGetValue(item, out var row))
                        throw new InvalidOperationException("Inventory Rule Sorter returned an unknown or duplicate group.");
                    result.Add(row);
                    rowByMetadata.Remove(item);
                }
                if (rowByMetadata.Count != 0) throw new InvalidOperationException("Inventory Rule Sorter omitted groups.");
                if (descending) result.Reverse();
                return result;
            }

            private object WithGroupCount(object source, int count)
            {
                var arguments = new object?[_metadataProperties.Length];
                for (var i = 0; i < arguments.Length; i++)
                    arguments[i] = _metadataProperties[i] is { } property ? property.GetValue(source) : count;
                var metadata = _metadataConstructor.Invoke(arguments);

                if (_withRuntimeState != null)
                {
                    var state = new object?[_runtimeProperties.Length];
                    for (var i = 0; i < state.Length; i++)
                    {
                        var value = _runtimeProperties[i].GetValue(source);
                        // An empty contents argument makes the sorter infer zero volume, even for non-containers.
                        state[i] = value is IReadOnlyDictionary<string, double> { Count: 0 } ? null : value;
                    }
                    metadata = _withRuntimeState.Invoke(metadata, state)!;
                }
                if (_withCraftingRoles != null && _craftingRoles!.GetValue(source) is { } roles)
                    metadata = _withCraftingRoles.Invoke(metadata, new[] { roles })!;
                if (_withLiquidQualities != null && _liquidQualities?.GetValue(source) is IReadOnlyList<string> { Count: > 0 } qualities)
                {
                    // The catalog has already resolved the union of qualities for this exact mixture.
                    Func<string, IEnumerable<string>> resolve = _ => qualities;
                    metadata = _withLiquidQualities.Invoke(metadata, new object[] { resolve })!;
                }
                return metadata;
            }

            private static bool IsCount(ParameterInfo parameter) => parameter.Name == "count" && parameter.ParameterType == typeof(int?);

            private static MethodInfo Require(Type owner, string name, Type returnType, params Type[] parameters) =>
                owner.GetMethods(BindingFlags.Public | BindingFlags.Static).SingleOrDefault(method => method.Name == name &&
                    !method.IsGenericMethod && method.ReturnType == returnType &&
                    method.GetParameters().Select(p => p.ParameterType).SequenceEqual(parameters))
                ?? throw new MissingMethodException(owner.FullName, name);
        }
    }
}
