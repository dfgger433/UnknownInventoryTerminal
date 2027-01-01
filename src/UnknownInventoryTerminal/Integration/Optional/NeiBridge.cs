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

        // NEI already declares a soft dependency on us. Resolve lazily to avoid a dependency cycle.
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

        // A direct sidebar order still uses the terminal as its host. Changing IsOpen
        // would cause NEI to reset its draft on the next DetectSurface.
        internal readonly struct InputState(bool order, bool modal, bool producing, bool keyboard, bool pointer)
        {
            internal bool Order { get; } = order;
            internal bool Modal { get; } = modal;
            internal bool BlocksToggle => Order || Modal || producing || Keyboard;
            internal bool Keyboard { get; } = keyboard;
            internal bool BlocksClick => Order || Modal || producing || pointer;
        }

        internal static InputState ReadInput(ManualLogSource log)
        {
            try { return Resolve()?.ReadInput() ?? default; }
            catch (Exception ex) { Warn(log, (ex.InnerException ?? ex).Message); return default; }
        }

        internal static bool IsOrderActive(ManualLogSource log)
        {
            try { return Resolve()?.IsOrderActive() == true; }
            catch (Exception ex) { Warn(log, (ex.InnerException ?? ex).Message); return false; }
        }

        internal static void BackFromOrder(ManualLogSource log)
        {
            try { Resolve()?.BackFromOrder(); }
            catch (Exception ex) { Warn(log, (ex.InnerException ?? ex).Message); }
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

        internal enum OrderState { Waiting, Finished, Abandoned }

        internal sealed class OrderReturn(object provider, object window, string browseId)
        {
            internal OrderState Poll(ManualLogSource log)
            {
                try
                {
                    var binding = Resolve();
                    if (binding != null && ReferenceEquals(provider, _providerInstance))
                        return binding.ReadOrderState(window, browseId);
                }
                catch (Exception ex) { Warn(log, (ex.InnerException ?? ex).Message); }
                return OrderState.Abandoned;
            }
        }

        internal static OrderReturn? TryOpenOrder(ManualLogSource log, string browseId, Func<bool> returnToBackpack)
        {
            if (string.IsNullOrWhiteSpace(browseId)) return null;
            try
            {
                return Resolve()?.OpenOrder(log, browseId, returnToBackpack);
            }
            catch (Exception ex)
            {
                Warn(log, (ex.InnerException ?? ex).Message);
                return null;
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
            private readonly MethodInfo _patternsGetter, _modalOpenGetter;
            private readonly MethodInfo? _orderMode, _overlayActive, _ownsKeyboard, _ownsPointer, _back, _nativeInventory;
            private readonly FieldInfo? _producing;
            private readonly MethodInfo? _queryPatterns;
            private readonly Lazy<RecipeLookup> _lookup;
            private readonly Lazy<PatternOrders> _orders;
            private readonly MethodInfo _rowOutputId, _rowDisplayName, _rowIsLiquid, _rowIsCraftable, _rowRecipe, _recipeName;
            private readonly MethodInfo _tryGetItem, _icon, _color;
            private readonly MethodInfo? _pinyinGetter, _chineseGetter, _neiTextGet, _readDescription, _openLocalLibrary;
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
                _queryPatterns = FindGetter(windowType, "QueryPatterns", libraryType);
                var openLocal = libraryType.GetMethod("OpenLocal", AnyStatic, null, Type.EmptyTypes, null);
                if (openLocal?.ReturnType == libraryType) _openLocalLibrary = openLocal;
                _modalOpenGetter = RequireGetter(windowType, "ModalOpen", typeof(bool));
                _orderMode = FindGetter(windowType, "OrderMode", typeof(bool));
                _overlayActive = FindGetter(pluginType, "OverlayActive", typeof(bool));
                _ownsKeyboard = FindGetter(pluginType, "OwnsKeyboard", typeof(bool));
                _ownsPointer = FindGetter(pluginType, "OwnsPointer", typeof(bool));
                _nativeInventory = FindGetter(pluginType, "IsNativeInventory", typeof(bool));
                _producing = windowType.GetField("_producing", AnyInstance);
                _back = windowType.GetMethod("Back", AnyInstance, null, Type.EmptyTypes, null);

                // A change to either action must not disable the other action or browsing.
                _orders = new Lazy<PatternOrders>(() => new PatternOrders(pluginType, windowType));
                _lookup = new Lazy<RecipeLookup>(() => new RecipeLookup(windowType));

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
            }

            internal bool IsModalOpen()
            {
                var window = _windowField.GetValue(_plugin);
                return window != null && _modalOpenGetter.Invoke(window, null) is true;
            }

            internal bool IsOrderActive() => _windowField.GetValue(_plugin) is { } window &&
                _orderMode?.Invoke(window, null) is true && _overlayActive?.Invoke(_plugin, null) is not false;

            internal InputState ReadInput()
            {
                var window = _windowField.GetValue(_plugin);
                if (window == null || _overlayActive?.Invoke(_plugin, null) is false) return default;
                return new InputState(_orderMode?.Invoke(window, null) is true, _modalOpenGetter.Invoke(window, null) is true,
                    _producing?.GetValue(window) is true, _ownsKeyboard?.Invoke(_plugin, null) is true,
                    _ownsPointer?.Invoke(_plugin, null) is true);
            }

            internal void BackFromOrder()
            {
                // NEI handles pause itself on the backpack, but not on a terminal host.
                if (ReadInput() is { Order: true, Keyboard: false } && _nativeInventory?.Invoke(_plugin, null) is false)
                    _back?.Invoke(_windowField.GetValue(_plugin), null);
            }

            internal IReadOnlyList<CraftableEntry>? QueryCraftables(string query, bool descending)
            {
                var window = _windowField.GetValue(_plugin);
                if (window == null) return null;
                var catalog = _catalogField.GetValue(window);
                if (catalog == null) return null;
                // Use the same read-only first load as OrderApi.GetPatterns, without migrating files
                // or converting the entire library to public snapshots on each search.
                var library = _queryPatterns != null ? _queryPatterns.Invoke(window, null) : _orderPatternsField.GetValue(window);
                if (library == null && _queryPatterns == null)
                {
                    library = _openLocalLibrary?.Invoke(null, null);
                    if (library == null) return null;
                    _orderPatternsField.SetValue(window, library);
                }
                if (library == null) return null;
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

            internal OrderReturn? OpenOrder(ManualLogSource log, string browseId, Func<bool> returnToBackpack)
            {
                var window = _windowField.GetValue(_plugin);
                if (window == null || _modalOpenGetter.Invoke(window, null) is true) return null;
                var orders = _orders.Value;
                var api = orders.Api;
                bool LegacyResolved() => _orderPatternsField.GetValue(window) is { } library &&
                    _catalogField.GetValue(window) is { } catalog && orders.Legacy.Value.Resolve.Invoke(library, new[] { browseId, catalog }) != null;

                // NEI chooses the execution surface at confirmation. While the terminal owns it,
                // even a valid order opens the game's crafting panel instead of using the backpack.
                if (orders.OverlayActive.Invoke(_plugin, null) is not true || orders.RequirePanel.Invoke(_plugin, null) is true ||
                    orders.AcceptsOrder.Invoke(window, null) is not true ||
                    api?.IsAvailable() == false || (api?.OpenDraft == null && !LegacyResolved()) ||
                    !returnToBackpack()) return null;

                // A host change resets NEI's view. Refresh before opening the quantity editor.
                orders.DetectSurface.Invoke(_plugin, new object[] { true });
                if (orders.IsInventory.Invoke(_plugin, null) is not true || orders.OverlayActive.Invoke(_plugin, null) is not true ||
                    !ReferenceEquals(_windowField.GetValue(_plugin), window) || _modalOpenGetter.Invoke(window, null) is true) return null;
                if (api?.OpenDraft is { } openDraft)
                {
                    if (!openDraft(browseId, 1, out var reason))
                    {
                        log.LogWarning("NEI rejected the order request: " + reason);
                        return null;
                    }
                }
                else
                {
                    var legacy = orders.Legacy.Value;
                    if (legacy.SearchFocused?.Invoke(window, null) is true || legacy.RequestBlock?.Invoke(_plugin, null) != null)
                        return null;
                    legacy.SwitchMode(window);
                    // Entering legacy order mode reloads the library. Never open a recipe for a stale pattern.
                    if (!LegacyResolved())
                    {
                        legacy.SwitchMode(window);
                        return null;
                    }
                    legacy.OpenAmount.Invoke(window, new object[] { browseId, "library" });
                }
                return new OrderReturn(_plugin, window, browseId);
            }

            internal OrderState ReadOrderState(object window, string browseId)
            {
                var orders = _orders.Value;
                if (!ReferenceEquals(_windowField.GetValue(_plugin), window) || orders.IsInventory.Invoke(_plugin, null) is not true ||
                    orders.OverlayActive.Invoke(_plugin, null) is not true) return OrderState.Abandoned;

                // Only our draft borrowed the backpack. Back from quantity, cancelling a
                // recipe choice and some successful jobs all land on NEI's library.
                // Returning the host lets DetectSurface clear that page without toggling it.
                if (orders.OrderMode.Invoke(window, null) is true)
                {
                    var product = orders.Product.GetValue(window) as string;
                    var awaiting = orders.AwaitingPattern?.GetValue(window) as string;
                    var library = orders.LibraryVisible?.Invoke(window, null) as bool?;
                    if (product == null && (library == true || library == null && awaiting == null))
                        return orders.Producing.GetValue(window) is true ? OrderState.Waiting : OrderState.Finished;
                    return string.Equals(product ?? awaiting, browseId, StringComparison.OrdinalIgnoreCase)
                        ? OrderState.Waiting : OrderState.Abandoned;
                }
                if (_modalOpenGetter.Invoke(window, null) is true) return OrderState.Abandoned;

                // StartPatternOrder leaves order mode BEFORE starting the coroutine. Switching
                // hosts while it runs would invalidate NEI's backpack context and stop the job.
                return orders.Producing.GetValue(window) is true ? OrderState.Waiting : OrderState.Finished;
            }

            private sealed class PatternOrders(Type plugin, Type window)
            {
                internal readonly OrderApiV1? Api = OrderApiV1.Bind(plugin.Assembly);
                internal readonly Lazy<LegacyOrders> Legacy = new(() => new LegacyOrders(plugin, window));
                internal readonly MethodInfo OverlayActive = RequireGetter(plugin, "OverlayActive", typeof(bool));
                internal readonly MethodInfo RequirePanel = RequireGetter(plugin, "DebugRequireCraftingPanel", typeof(bool));
                internal readonly MethodInfo IsInventory = RequireGetter(plugin, "IsNativeInventory", typeof(bool));
                internal readonly MethodInfo DetectSurface = RequireMethod(plugin, "DetectSurface", typeof(void), new[] { typeof(bool) });
                internal readonly MethodInfo AcceptsOrder = RequireGetter(window, "AcceptsMiddleOrder", typeof(bool));
                internal readonly MethodInfo OrderMode = RequireGetter(window, "OrderMode", typeof(bool));
                internal readonly MethodInfo? LibraryVisible = FindGetter(window, "OrderLibraryVisible", typeof(bool));
                internal readonly FieldInfo Product = RequireField(window, "_orderProduct", typeof(string));
                internal readonly FieldInfo? AwaitingPattern = window.GetField("_awaitingOrderPattern", AnyInstance);
                internal readonly FieldInfo Producing = RequireField(window, "_producing", typeof(bool));
            }

            private sealed class LegacyOrders(Type plugin, Type window)
            {
                internal readonly MethodInfo Resolve = RequireMethod(FindType(window.Assembly, "RecipePatternLibrary"), "Resolve",
                    FindType(window.Assembly, "Recipe"), new[] { typeof(string), FindType(window.Assembly, "Catalog") });
                internal readonly MethodInfo? RequestBlock = plugin.GetMethod("OrderRequestBlock", AnyInstance, null, Type.EmptyTypes, null);
                internal readonly MethodInfo? SearchFocused = FindGetter(window, "SearchFocused", typeof(bool));
                internal readonly MethodInfo OpenAmount = RequireMethod(window, "OpenOrderAmount", typeof(void), new[] { typeof(string), typeof(string) });
                // NEI 0.10 added the reloadPatterns parameter, before exposing the quantity API.
                private readonly MethodInfo _switchMode = window.GetMethod("SwitchOrderMode", AnyInstance, null,
                    new[] { typeof(string), typeof(bool) }, null) ??
                    RequireMethod(window, "SwitchOrderMode", typeof(void), new[] { typeof(string) });

                internal void SwitchMode(object target) => _switchMode.Invoke(target, _switchMode.GetParameters().Length == 2
                    ? new object[] { "library", true } : new object[] { "library" });
            }

            internal bool Lookup(string browseId, bool usage)
            {
                var window = _windowField.GetValue(_plugin);
                if (window == null) return false;
                _lookup.Value.Invoke(window, browseId, usage);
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

        internal sealed class RecipeLookup
        {
            private readonly MethodInfo _method;
            private readonly bool _takesContents;

            internal RecipeLookup(Type window)
            {
                // Ordinary lookup does not request container inspection (LookupShortcut does).
                var bookmark = window.Assembly.GetType("NotEnoughItems.BookmarkItemData");
                _method = Find(typeof(string), typeof(bool)) ??
                    (bookmark == null ? null : Find(typeof(string), typeof(bool), bookmark)) ??
                    Find(typeof(string), typeof(bool), typeof(string[])) ??
                    throw new MissingMethodException(window.FullName, "Lookup");
                _takesContents = _method.GetParameters().Length == 3;

                MethodInfo? Find(params Type[] signature)
                {
                    var method = window.GetMethod("Lookup", AnyInstance | BindingFlags.ExactBinding, null, signature, null);
                    return method?.ReturnType == typeof(void) && !method.ContainsGenericParameters ? method : null;
                }
            }

            internal void Invoke(object window, string id, bool usage) => _method.Invoke(window,
                _takesContents ? new object?[] { id, usage, null } : new object[] { id, usage });
        }

        internal sealed class OrderApiV1
        {
            private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;
            internal delegate bool QuantityRequest(string outputId, int initialQuantity, out string? reason);
            private readonly Func<bool> _available;
            internal readonly QuantityRequest? OpenDraft;

            internal static OrderApiV1? Bind(Assembly assembly) =>
                assembly.GetType("NotEnoughItems.OrderApi") is { } type ? new OrderApiV1(type) : null;

            internal OrderApiV1(Type type)
            {
                if (type.GetProperty("ApiVersion", PublicStatic)?.GetValue(null) is not 1)
                    throw new NotSupportedException("Unsupported NEI OrderApi version.");
                var available = type.GetProperty("IsAvailable", PublicStatic)?.GetGetMethod();
                if (available?.ReturnType != typeof(bool)) throw new MissingMemberException(type.FullName, "IsAvailable");
                _available = (Func<bool>)available.CreateDelegate(typeof(Func<bool>));

                // All three generations report v1. Choose once by signature, never retry a
                // rejected request or submit a one-unit plan in place of the player's choice.
                var signature = new[] { typeof(string), typeof(int), typeof(string).MakeByRefType() };
                const BindingFlags flags = PublicStatic | BindingFlags.ExactBinding;
                var open = Find("TryOpenOrder") ?? Find("TryOpenOrderQuantity");
                if (open != null) OpenDraft = (QuantityRequest)open.CreateDelegate(typeof(QuantityRequest));
                else if (type.GetMember("TryOpenOrderQuantity", PublicStatic).Length != 0 ||
                         type.GetMember("TryOpenOrder", PublicStatic).Length != 0 || Find("TryRequestOrder") == null)
                    throw new MissingMethodException(type.FullName, "TryOpenOrderQuantity(string, int, out string)");

                MethodInfo? Find(string name)
                {
                    var method = type.GetMethod(name, flags, null, signature, null);
                    return method?.ReturnType == typeof(bool) && !method.ContainsGenericParameters &&
                        method.GetParameters()[2].IsOut ? method : null;
                }
            }

            internal bool IsAvailable() => _available();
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
