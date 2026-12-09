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

        internal static IReadOnlyList<InventoryRow>? TrySort(ManualLogSource log, IReadOnlyList<InventoryRow> rows)
        {
            var binding = Resolve(log);
            if (binding == null) return null;
            if (rows.Count < 2) return rows;
            try { return binding.Sort(rows); }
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

            internal Binding(Assembly assembly)
            {
                _itemInfoType = Find("ItemInfo");
                var profile = Find("SortProfile");
                _describe = Require(Find("GameItemCatalog"), "Describe", _itemInfoType, typeof(Item));
                _sort = Require(Find("InventorySortApi"), "Sort", typeof(IReadOnlyList<>).MakeGenericType(_itemInfoType),
                    typeof(IEnumerable<>).MakeGenericType(_itemInfoType), profile);

                // Copy the provider's metadata, including any runtime fields supported by its version,
                // and replace Count with the number of visible instances in this terminal group.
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
            }

            internal IReadOnlyList<InventoryRow> Sort(IReadOnlyList<InventoryRow> rows)
            {
                var metadata = Array.CreateInstance(_itemInfoType, rows.Count);
                var rowByMetadata = new Dictionary<object, InventoryRow>(rows.Count);
                var arguments = new object?[_metadataProperties.Length];
                for (var i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    var source = _describe.Invoke(null, new[] { row.First.NativeItem });
                    for (var j = 0; j < arguments.Length; j++)
                        arguments[j] = _metadataProperties[j] is { } property ? property.GetValue(source) : row.Count;
                    var projected = _metadataConstructor.Invoke(arguments);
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
                return result;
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
